#!/usr/bin/env node
/* -----------------------------------------------------------------------------
   simtest.js — head-less test bench for the match AI.

   It runs complete 90 minute matches of Preview/sim.js (the JavaScript twin of
   the code in Assets/Scripts) and compares the result with the numbers a real
   football match produces.  Run it after every AI change:

       node tools/simtest.js            # 5 matches, pass / fail table
       node tools/simtest.js 20         # 20 matches
       node tools/simtest.js 1 --trace  # one match with the full commentary

   Exit code 0 = every check inside its range.

   IMPORTANT — what the numbers mean
   The simulated match is time compressed: the clock runs about 30x faster than
   real time (TUNE.match.timeScale), so one match is roughly three minutes of
   real play that reports as 90 minutes.  Every number below is therefore "per
   simulated match", which is about a third of a real 90 minute match.  The
   limits are a *regression fence*: they are set a little below what the model
   does today, so any change that makes the football visibly worse trips them.
----------------------------------------------------------------------------- */
const path = require('path');
const fs = require('fs');

// works both from the repository (Game/tools) and from a helper folder next to
// the checkout (../tools)
const simPath = [path.join(__dirname, '..', 'Preview', 'sim.js'),
                 path.join(__dirname, '..', 'Game', 'Preview', 'sim.js')].find(p => fs.existsSync(p));
if (!simPath) { console.error('simtest: cannot find Preview/sim.js'); process.exit(2); }
const { Match, TUNE } = require(simPath);

const MATCHES = parseInt(process.argv[2] || '5', 10);
const TRACE = process.argv.includes('--trace');

const pct = (a, b) => (b > 0 ? Math.round((100 * a) / b) : 0);
const avg = a => (a.length ? a.reduce((x, y) => x + y, 0) / a.length : 0);

/* ---------------------------------------------------------------- one match */
function runOne(opts) {
  const m = new Match(opts);
  m.decisionCounts = {};
  let samples = 0, ballX = 0, frames = 0;
  let left = 0, right = 0, ownThirdCount = 0, ownThirdTotal = 0;

  for (let i = 0; i < 60000; i++) {
    m.step(1 / 30);
    frames++;
    if (m.state === 'Full') break;
    if (i % 15 === 0) {
      ballX += m.ball.pos.x * m.attackDir(0);
      samples++;
      if (m.ball.pos.x < 0) left++; else right++;
      if (m.ball.owner) {
        const pr = m.attackProgress(m.ball.owner.pos, m.ball.owner.team.index);
        ownThirdTotal++;
        if (pr < 0.33) ownThirdCount++;
      }
    }
  }

  const st = i => m.stats[i];
  const totalPasses = st(0).passes + st(1).passes;
  const totalPassOk = st(0).passesOk + st(1).passesOk;
  const d = m.decisionCounts || {};
  const plain = k => Object.entries(d).filter(([n]) => n.indexOf('near:') !== 0 && n === k)
                                   .reduce((a, [, v]) => a + v, 0);
  const kinds = Object.keys(d).filter(k => k.indexOf('near:') !== 0 && d[k] > 0).length;
  const total = Object.keys(d).filter(k => k.indexOf('near:') !== 0).reduce((a, k) => a + d[k], 0);

  return {
    m,
    frames,
    leftShare: samples ? left / samples : 0.5,
    rightShare: samples ? right / samples : 0.5,
    ownThird: ownThirdTotal ? (100 * ownThirdCount) / ownThirdTotal : 0,
    score: m.score.slice(),
    passes: [st(0).passes, st(1).passes],
    passAcc: pct(totalPassOk, totalPasses),
    shots: [st(0).shots, st(1).shots],
    onTarget: [st(0).onTarget, st(1).onTarget],
    crosses: [st(0).crosses, st(1).crosses],
    tackles: [st(0).tackles, st(1).tackles],
    interceptions: [st(0).interceptions, st(1).interceptions],
    headers: [st(0).headers, st(1).headers],
    fouls: [st(0).fouls, st(1).fouls],
    offsides: [st(0).offsides, st(1).offsides],
    possession: [st(0).possession, st(1).possession],
    maxChasers: Math.max(m.maxConvergence[0], m.maxConvergence[1]),
    avgChasers: Math.max(m.averageConvergence(0), m.averageConvergence(1)),
    mix: {
      pass: plain('PASS'), through: plain('THROUGH'), cross: plain('CROSS'),
      dribble: plain('DRIBBLE'), shoot: plain('SHOOT'), hold: plain('HOLD'),
      clear: plain('CLEAR'), total, kinds
    }
  };
}

/* ------------------------------------------------- the football we want ---- */
const TARGETS = [
  ['passes / team',        r => avg([r.passes[0], r.passes[1]]),      10,   45,  'the ball must be passed around, not carried by one man'],
  ['pass accuracy %',      r => r.passAcc,                            45,   92,  'a fair pass finds its man'],
  ['shots / team',         r => avg([r.shots[0], r.shots[1]]),        0.6,  10,  'a team gets shots away'],
  ['shots on target %',    r => pct(r.onTarget[0] + r.onTarget[1], r.shots[0] + r.shots[1]), 20, 90, 'shots hit the target'],
  ['goals (both)',         r => r.score[0] + r.score[1],              0.1,  7,   'a football match has goals in it'],
  ['crosses / team',       r => avg([r.crosses[0], r.crosses[1]]),    0.25, 10,  'wide players put balls into the box'],
  ['tackles / team',       r => avg([r.tackles[0], r.tackles[1]]),    3,    30,  'duels are won and lost all over the pitch'],
  ['interceptions / team', r => avg([r.interceptions[0], r.interceptions[1]]), 2, 25, 'passing lanes get cut out'],
  ['headers / team',       r => avg([r.headers[0], r.headers[1]]),    1,    20,  'aerial duels happen'],
  ['offside / team',       r => avg([r.offsides[0], r.offsides[1]]),  0,    5,   'strikers are caught offside occasionally'],
  ['possession share %',   r => pct(r.possession[0], r.possession[0] + r.possession[1]), 33, 67, 'possession is usually 40-60%'],
  ['ball in both halves',  r => Math.min(pct(r.leftShare, 1), pct(r.rightShare, 1)), 15, 50, 'the play has to reach both ends'],
  ['own third share %',    r => r.ownThird,                           0,    62,  'possession must not be stuck in your own third'],
  // ---- the anti "everybody chases the ball" rule -------------------------
  ['max players chasing',  r => r.maxChasers,                         0,    3,   'no more than three players run at the ball'],
  ['avg players chasing',  r => r.avgChasers,                         0,    1.6, 'on average less than 1.6 players run at the ball'],
  // ---- the mix of on-ball actions: "pick the action that fits" -----------
  ['pass share of decisions %', r => pct(r.mix.pass + r.mix.through, r.mix.total), 45, 88, 'most on-ball decisions are passes'],
  ['dribble share %',           r => pct(r.mix.dribble, r.mix.total),  5,   40,  'carrying the ball stays a real option'],
  ['shoot + cross share %',     r => pct(r.mix.shoot + r.mix.cross, r.mix.total), 0.5, 25, 'the final third produces shots and crosses'],
  ['action variety',            r => r.mix.kinds,                      4,   8,   'the AI uses several different actions, not one']
];

/* ------------------------------------------------------------------ run ---- */
const results = [];
for (let i = 0; i < MATCHES; i++) {
  results.push(runOne(i === 1
    ? { home: { formation: '4-4-2', style: 'HighPress' }, away: { formation: '4-2-3-1', style: 'Counter' } }
    : (i === 2 ? { home: { formation: '3-5-2', style: 'Defensive' }, away: { formation: '4-3-3', style: 'Possession' } }
               : {})));
}
const pick = fn => avg(results.map(fn));

console.log('matches played:', MATCHES, ' |', results.map(r => r.score.join('-')).join(' ') + '\n');
console.log('  ' + 'CHECKS'.padEnd(30) + 'VALUE'.padStart(8) + '   RANGE');
let failed = 0;
const w = Math.max(...TARGETS.map(t => t[0].length));
for (const [name, fn, lo, hi, why] of TARGETS) {
  const v = pick(fn);
  const ok = v >= lo && v <= hi;
  if (!ok) failed++;
  console.log(`  ${ok ? 'PASS' : 'FAIL'}  ${name.padEnd(w)} ${v.toFixed(2).padStart(9)}   ${String(lo).padStart(4)} … ${String(hi).padEnd(4)}` +
              (ok ? '' : '   <- ' + why));
}

/* decision mix over all matches */
const mix = {};
for (const r of results) for (const k of Object.keys(r.mix)) mix[k] = (mix[k] || 0) + r.mix[k];
const mixTotal = mix.total || 1;
console.log('\non-ball decision mix (share of all decisions):');
for (const k of ['pass', 'dribble', 'through', 'cross', 'shoot', 'hold', 'clear']) {
  const v = mix[k] || 0;
  console.log('  ' + (k + '        ').slice(0, 9) + (100 * v / mixTotal).toFixed(1).padStart(6) + '%   ' +
              '#'.repeat(Math.round(46 * v / mixTotal)));
}

if (TRACE) {
  for (const r of results) {
    console.log('\n--- ' + r.score.join('-') + '  (' + r.m.clock.toFixed(0) + "') ---");
    console.log(r.m.events.map(e => "  " + Math.floor(e.minute) + "'  " + (e.text || e.fa || '')).join('\n'));
  }
}

if (failed) console.log(`\n${failed} CHECK(S) FAILED`);
else console.log('\nALL CHECKS PASSED');
process.exit(failed ? 1 : 0);

#!/usr/bin/env node
/* -----------------------------------------------------------------------------
   simdiag.js — frame by frame picture of what the AI is actually doing.

       node tools/simdiag.js            # 200 samples, 1 match
       node tools/simdiag.js 400 2      # 400 samples, 2 matches

   Prints, for every sample: the clock, the match state, what the ball is doing,
   who owns it, the ball height and speed, the distance of the closest player to
   the ball and what that player decided to do.  Use it when simtest says a
   number is wrong and you need to see *why*.
----------------------------------------------------------------------------- */
const path = require('path');
const fs = require('fs');
const simPath = [path.join(__dirname, '..', 'Preview', 'sim.js'),
                 path.join(__dirname, '..', 'Game', 'Preview', 'sim.js')].find(p => fs.existsSync(p));
const { Match, TUNE } = require(simPath);

const SAMPLES = parseInt(process.argv[2] || '200', 10);
const MATCHES = parseInt(process.argv[3] || '1', 10);
const d2 = (a, b) => Math.hypot(a.x - b.x, a.z - b.z);

for (let k = 0; k < MATCHES; k++) {
  const m = new Match({});
  const rows = [];
  let frames = 0;
  for (let i = 0; i < 60000; i++) {
    m.step(1 / 30);
    frames++;
    if (m.state === 'Full') break;
    if (i % Math.max(1, Math.floor(5400 / SAMPLES)) !== 0) continue;
    const b = m.ball;
    let near = null, nd = 1e9;
    for (const p of m.allPlayers()) { const d = d2(p.pos, b.pos); if (d < nd) { nd = d; near = p; } }
    rows.push([m.clock.toFixed(1), m.state, b.intent, b.owner ? 'T' + b.owner.team.index : '-',
               b.pos.y.toFixed(1), b.speed.toFixed(1), nd.toFixed(1),
               near.decision, near.isGoalkeeper ? 'GK' : near.slot.role]);
  }
  const counts = {};
  for (const r of rows) { const key = r[1] + '/' + r[2]; counts[key] = (counts[key] || 0) + 1; }
  console.log(`\n=== match ${k + 1}: ${m.score.join('-')} after ${m.clock.toFixed(0)}' (${frames} frames) ===`);
  console.log('state / ball intent mix:');
  for (const [key, n] of Object.entries(counts).sort((a, b) => b[1] - a[1]).slice(0, 12))
    console.log('   ' + key.padEnd(22) + String((100 * n / rows.length).toFixed(0)).padStart(4) + '%');

  const dist = rows.map(r => parseFloat(r[6]));
  console.log(`closest player: avg ${(dist.reduce((a, b) => a + b, 0) / dist.length).toFixed(2)} m` +
              `  min ${Math.min(...dist).toFixed(2)}` +
              `  |  under 1.2 m ${(100 * dist.filter(x => x < 1.2).length / dist.length).toFixed(0)}%`);
  const h = rows.map(r => parseFloat(r[4])), v = rows.map(r => parseFloat(r[5]));
  console.log(`ball: avg height ${(h.reduce((a, b) => a + b, 0) / h.length).toFixed(2)} m` +
              `  avg speed ${(v.reduce((a, b) => a + b, 0) / v.length).toFixed(1)} m/s`);
  const decisions = {};
  for (const r of rows) decisions[r[7]] = (decisions[r[7]] || 0) + 1;
  console.log('decision of the player closest to the ball: ' +
    Object.entries(decisions).sort((a, b) => b[1] - a[1]).map(([k, n]) => k + ' ' + n).join(', '));

  console.log('\nclock  state      intent        own   y    spd   near  decision');
  for (const r of rows.slice(0, 40)) console.log(r.join('  '));
}

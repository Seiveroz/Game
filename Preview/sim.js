/* -----------------------------------------------------------------------------
   sim.js — JavaScript twin of the Unity match AI (Assets/Scripts).
   It runs the SAME decision logic as PlayerBrain.cs / TeamController.cs in a
   light 2D + height simulation, so the behaviour can be watched in a browser and
   tested head-less with node (tools/simtest.js).

   It is a port, not a toy: formations, chase permits, marking, pressing, the
   passing / dribbling / crossing / heading utility model and the physics
   constants come from the Unity project.
----------------------------------------------------------------------------- */
(function (root, factory) {
  if (typeof module === 'object' && module.exports) module.exports = factory();
  else root.FLSim = factory();
})(typeof self !== 'undefined' ? self : this, function () {

  // ---------------------------------------------------------------- helpers
  const clamp = (v, a, b) => v < a ? a : (v > b ? b : v);
  const clamp01 = v => clamp(v, 0, 1);
  const lerp = (a, b, t) => a + (b - a) * t;
  const dist2 = (a, b) => Math.hypot(a.x - b.x, a.z - b.z);
  const dist2sq = (a, b) => (a.x - b.x) * (a.x - b.x) + (a.z - b.z) * (a.z - b.z);
  const norm2 = (v) => { const m = Math.hypot(v.x, v.z); return m > 1e-6 ? { x: v.x / m, z: v.z / m } : { x: 0, z: 0 }; };
  const rnd = (a, b) => a + Math.random() * (b - a);
  const gauss = () => (Math.random() + Math.random() - 1);

  const PITCH = {
    length: 105, width: 68, halfLength: 52.5, halfWidth: 34,
    goalWidth: 7.32, goalHeight: 2.44, penaltyDepth: 16.5, penaltyWidth: 40.32,
    goalAreaDepth: 5.5, goalAreaWidth: 18.32, penaltySpot: 11, centreCircle: 9.15,
    ballRadius: 0.11, G: 9.81
  };

  const TUNE = {
    ball: { mass: 0.43, airDrag: 0.0135, magnus: 0.0032, rollFriction: 0.12, bounce: 0.62 },
    move: { walk: 2.6, jog: 4.8, sprint: 7.9, accel: 9.5, decel: 13, turn: 520, sprintTurn: 300,
            maxStamina: 100, sprintDrain: 8.5, recovery: 4.2, sprintGate: 18 },
    dribble: { touchDistance: 1.15, sprintTouchDistance: 2.6, touchInterval: 0.34, controlRadius: 1.15,
               tackleRadius: 1.05, touchCooldown: 0.26, baseError: 0.16, carryTransfer: 0.92 },
    pass: { short: 15, medium: 19, long: 25, leadFactor: 0.85, baseError: 0.09, through: 17, min: 3.5, max: 45 },
    shot: { max: 32, min: 17, baseError: 0.14, targetHeight: 0.35, maxDistance: 30, minAngle: 12 },
    cross: { wide: 17, min: 16, max: 24, leadAhead: 1.6, curl: 0.55, minTargets: 1 },
    header: { minBallHeight: 1.35, contactRadius: 0.62, headerPower: 15, clearancePower: 22 },
    defend: { pressRadius: 11, coverDistance: 6.5, coverDepth: 4.5, lineHeight: 0.36, compactness: 0.72,
              markRadius: 14, tackleBaseSuccess: 0.55, foulChance: 0.16 },
    ai: { thinkInterval: 0.08, reactionTime: 0.28, maxChasersLoose: 3, maxPressers: 2,
          riskBias: 0.45, dribbleBias: 1.0, crossBias: 1.15, shootBias: 1.0, holdBias: 0.9,
          supportDistance: 13, supportRadius: 22, offBallSpeedRatio: 0.92 },
    match: { minutesPerHalf: 45, timeScale: 0.75, restartDelay: 1.1, offside: true, offsideMargin: 0.35 }
  };

  // ---------------------------------------------------------------- formations
  function slot(name, role, x, z, af, hw, br) { return { name, role, x, z, af, hw, br }; }
  const FORMATIONS = {
    '4-3-3': [slot('GK','GK',0.035,0,0,0,0), slot('RB','RB',0.24,0.72,0.35,0.75,0.05),
      slot('RCB','CB',0.18,0.24,0.10,0.20,0.55), slot('LCB','CB',0.18,-0.24,0.10,0.20,0.55),
      slot('LB','LB',0.24,-0.72,0.35,0.75,0.05), slot('DM','DM',0.36,0,0.25,0.20,0.15),
      slot('RCM','CM',0.50,0.28,0.55,0.35,0.45), slot('LCM','CM',0.50,-0.28,0.55,0.35,0.45),
      slot('RW','RW',0.72,0.78,0.85,0.90,0.35), slot('ST','ST',0.82,0,0.90,0.15,0.95),
      slot('LW','LW',0.72,-0.78,0.85,0.90,0.35)],
    '4-4-2': [slot('GK','GK',0.035,0,0,0,0), slot('RB','RB',0.23,0.70,0.30,0.70,0.05),
      slot('RCB','CB',0.17,0.24,0.08,0.20,0.55), slot('LCB','CB',0.17,-0.24,0.08,0.20,0.55),
      slot('LB','LB',0.23,-0.70,0.30,0.70,0.05), slot('RM','RW',0.52,0.82,0.60,0.95,0.30),
      slot('RCM','CM',0.44,0.26,0.40,0.30,0.40), slot('LCM','CM',0.44,-0.26,0.40,0.30,0.40),
      slot('LM','LW',0.52,-0.82,0.60,0.95,0.30), slot('RST','ST',0.79,0.16,0.85,0.10,0.95),
      slot('LST','ST',0.79,-0.16,0.85,0.10,0.95)],
    '4-2-3-1': [slot('GK','GK',0.035,0,0,0,0), slot('RB','RB',0.24,0.72,0.35,0.75,0.05),
      slot('RCB','CB',0.18,0.24,0.08,0.20,0.55), slot('LCB','CB',0.18,-0.24,0.08,0.20,0.55),
      slot('LB','LB',0.24,-0.72,0.35,0.75,0.05), slot('RDM','DM',0.36,0.20,0.20,0.25,0.10),
      slot('LDM','DM',0.36,-0.20,0.20,0.25,0.10), slot('RW','RW',0.60,0.82,0.80,0.90,0.30),
      slot('AM','AM',0.62,0,0.80,0.25,0.70), slot('LW','LW',0.60,-0.82,0.80,0.90,0.30),
      slot('ST','ST',0.83,0,0.90,0.15,0.95)],
    '3-5-2': [slot('GK','GK',0.035,0,0,0,0), slot('RCB','CB',0.18,0.30,0.10,0.25,0.55),
      slot('CB','CB',0.16,0,0.08,0.15,0.55), slot('LCB','CB',0.18,-0.30,0.10,0.25,0.55),
      slot('RWB','RB',0.50,0.88,0.65,0.95,0.15), slot('RCM','CM',0.44,0.30,0.45,0.30,0.40),
      slot('DM','DM',0.36,0,0.20,0.15,0.10), slot('LCM','CM',0.44,-0.30,0.45,0.30,0.40),
      slot('LWB','LB',0.50,-0.88,0.65,0.95,0.15), slot('RST','ST',0.80,0.18,0.85,0.10,0.95),
      slot('LST','ST',0.80,-0.18,0.85,0.10,0.95)]
  };

  const STYLES = {
    Balanced:     { lineHeight:0.42, attackWidth:1.00, defendWidth:0.78, defendDepth:0.85, press:0.55, maxPressers:2, tempo:1.00, directness:0.45, risk:0.45, shotRange:0.40, crossTendency:0.55, dribbleTendency:0.50 },
    Possession:   { lineHeight:0.50, attackWidth:1.12, defendWidth:0.85, defendDepth:0.80, press:0.60, maxPressers:2, tempo:0.85, directness:0.22, risk:0.35, shotRange:0.28, crossTendency:0.35, dribbleTendency:0.45 },
    Counter:      { lineHeight:0.32, attackWidth:0.95, defendWidth:0.72, defendDepth:0.95, press:0.35, maxPressers:1, tempo:1.20, directness:0.80, risk:0.55, shotRange:0.50, crossTendency:0.60, dribbleTendency:0.60 },
    HighPress:    { lineHeight:0.62, attackWidth:1.05, defendWidth:0.80, defendDepth:0.72, press:0.95, maxPressers:3, tempo:1.15, directness:0.50, risk:0.60, shotRange:0.50, crossTendency:0.55, dribbleTendency:0.50 },
    Defensive:    { lineHeight:0.24, attackWidth:0.90, defendWidth:0.66, defendDepth:1.00, press:0.20, maxPressers:1, tempo:0.90, directness:0.62, risk:0.22, shotRange:0.30, crossTendency:0.40, dribbleTendency:0.30 },
    AllOutAttack: { lineHeight:0.70, attackWidth:1.20, defendWidth:0.85, defendDepth:0.70, press:0.85, maxPressers:3, tempo:1.30, directness:0.60, risk:0.80, shotRange:0.75, crossTendency:0.80, dribbleTendency:0.70 }
  };

  const ROLES = ['GK','CB','LB','RB','DM','CM','AM','LW','RW','ST'];
  const FIRST = ['Ali','Reza','Mehdi','Amir','Sardar','Karim','Omid','Vahid','Luca','Diego','Marco','Joao','Pedro','Andres','Kevin','Youssef','Omar','Musa','Noah','Jonas','Felix','Adam'];
  const LAST = ['Ahmadi','Karimi','Rezaei','Hosseini','Mohammadi','Sadeghi','Jafari','Rossi','Silva','Garcia','Martinez','Muller','Kovac','Yilmaz','Demir','Rahman','Diallo','Okafor','Nakamura','Kim'];

  function makeAttributes(role, overall) {
    const v = o => clamp(overall + o + rnd(-6, 6), 25, 96);
    let t, p, m;
    switch (role) {
      case 'GK': t = -22; p = -1; m = -4; break;
      case 'CB': t = -4; p = 1; m = 0; break;
      case 'LB': case 'RB': t = -2; p = 2; m = 0; break;
      case 'DM': t = 2; p = 0; m = 2; break;
      case 'CM': t = 6; p = -2; m = 3; break;
      case 'AM': t = 9; p = -6; m = 3; break;
      case 'LW': case 'RW': t = 7; p = -4; m = 2; break;
      default: t = 6; p = 0; m = 2; break;
    }
    const a = {
      role,
      name: FIRST[(Math.random() * FIRST.length) | 0] + ' ' + LAST[(Math.random() * LAST.length) | 0],
      passing: v(role === 'CM' || role === 'AM' ? t + 4 : t - 4),
      vision: v(role === 'CM' || role === 'AM' ? t + 4 : t - 6),
      dribbling: v(role === 'LW' || role === 'RW' || role === 'AM' ? t + 6 : t - 6),
      ballControl: v(role === 'ST' || role === 'AM' || role === 'CM' ? t + 3 : t - 4),
      finishing: v(role === 'ST' || role === 'LW' || role === 'RW' ? t + 7 : t - 10),
      longShots: v(role === 'CM' || role === 'AM' || role === 'ST' ? t + 2 : t - 12),
      crossing: v(role === 'LW' || role === 'RW' || role === 'LB' || role === 'RB' ? t + 7 : t - 8),
      heading: v(role === 'CB' || role === 'ST' || role === 'GK' ? t + 6 : t - 6),
      tackling: v(role === 'CB' || role === 'DM' || role === 'LB' || role === 'RB' ? t + 7 : t - 14),
      marking: v(role === 'CB' || role === 'DM' || role === 'LB' || role === 'RB' ? t + 6 : t - 15),
      pace: v(role === 'LW' || role === 'RW' || role === 'LB' || role === 'RB' ? p + 8 : role === 'GK' ? p - 20 : p),
      acceleration: v(role === 'LW' || role === 'RW' || role === 'ST' ? p + 6 : role === 'GK' ? p - 20 : p),
      stamina: v(role === 'CM' || role === 'DM' || role === 'LB' || role === 'RB' ? p + 6 : p),
      strength: v(role === 'CB' || role === 'ST' || role === 'GK' ? p + 8 : p - 4),
      agility: v(role === 'LW' || role === 'RW' || role === 'AM' ? p + 6 : p - 2),
      jumping: v(role === 'CB' || role === 'ST' || role === 'GK' ? p + 7 : p - 4),
      decisions: v(m + 2), composure: v(role === 'ST' || role === 'AM' || role === 'CB' ? m + 4 : m),
      positioning: v(role === 'CB' || role === 'DM' || role === 'GK' ? m + 5 : m - 3),
      workRate: clamp(rnd(overall - 18, overall + 18), 30, 99),
      height: role === 'GK' ? rnd(1.84, 1.97) : role === 'CB' ? rnd(1.80, 1.94) : rnd(1.68, 1.90)
    };
    a.sprintSpeed = lerp(5.4, 8.7, (a.pace - 1) / 98);
    a.jogSpeed = lerp(3.6, 5.2, (a.pace - 1) / 98);
    a.controlQuality = lerp(0.45, 1, (a.ballControl * 0.6 + a.dribbling * 0.4 - 1) / 98);
    a.passQuality = lerp(0.42, 1, (a.passing * 0.7 + a.vision * 0.3 - 1) / 98);
    a.shotQuality = lerp(0.40, 1, (a.finishing * 0.6 + a.longShots * 0.25 + a.composure * 0.15 - 1) / 98);
    a.crossQuality = lerp(0.40, 1, (a.crossing * 0.75 + a.vision * 0.25 - 1) / 98);
    a.headerQuality = lerp(0.38, 1, (a.heading * 0.6 + a.jumping * 0.25 + a.strength * 0.15 - 1) / 98);
    a.tackleQuality = lerp(0.38, 1, (a.tackling * 0.65 + a.marking * 0.20 + a.strength * 0.15 - 1) / 98);
    a.reactionSpeed = lerp(0.62, 1.5, (a.decisions * 0.5 + a.positioning * 0.2 + a.ballControl * 0.3 - 1) / 98);
    return a;
  }

  // ---------------------------------------------------------------- player
  class Player {
    faceTo(p, team) {
      const d = team ? { x: p.x - this.pos.x, z: p.z - this.pos.z } : { x: p.x - this.pos.x, z: p.z - this.pos.z };
      const m = Math.hypot(d.x, d.z);
      if (m > 0.2) this.facing = { x: d.x / m, z: d.z / m };
    }

    constructor(team, slotIndex, overall) {
      this.team = team;
      this.slotIndex = slotIndex;
      this.slot = team.formation[slotIndex];
      this.attrs = makeAttributes(this.slot.role, overall + rnd(-6, 6));
      this.pos = { x: 0, y: 0, z: 0 };
      this.vel = { x: 0, z: 0 };
      this.facing = { x: 1, z: 0 };
      this.stamina = 100;
      this.touchCooldown = 0;
      this.controlTimer = 0;      // first touch: he cannot kick again until it is settled
      this.commitTimer = 0; this.commitChoice = null;
      // --- every timer/field the simulation reads must exist from frame one;
      //     an undefined field silently becomes NaN and freezes that player.
      this.tackleCooldown = 0;
      this.stunTimer = 0;
      this.aerialTimer = 0;
      this.aerialPoint = null;
      this.aerialScore = -1;
      this.boxRunTimer = 0;
      this.runCooldown = 0;
      this.receiveTimer = 0;
      this.receivePoint = null;
      this.holdTimer = 0;
      this.saveCooldown = 0;
      this.claimCooldown = 0;
      this.moveTarget = null;
      this.moveIntensity = 0.8;
      this.lookAt = null;
      this.runTarget = null;
      this.thinkTimer = 0;
      this.decision = 'IDLE';
      this.carryDir = { x: 0, z: 0 };
      this.tackleCooldown = 0;
      this.thinkTimer = Math.random() * 0.1;
      this.decision = '-';
      this.carryDir = { x: 1, z: 0 };
      this.chasePermit = false;
      this.isPresser = false;
      this.isCover = false;
      this.markTarget = null;
      this.aerialTimer = 0;
      this.aerialPoint = null;
      this.aerialScore = 0;
      this.boxRunTimer = 0;
      this.runCooldown = 0;
      this.stunTimer = 0;
      // every field a brain touches must exist: NaN creeps in through undefined
      this.holdTimer = 0;
      this.saveCooldown = 0;
      this.receiveTimer = 0;
      this.receivePoint = null;
      this.runTarget = null;
      this.moveTarget = null;
      this.moveIntensity = 0.8;
      this.lookAt = null;
      this.decision = 'IDLE';
      this.aerial = false;
      this.stats = { goals:0, assists:0, passes:0, passesOk:0, shots:0, crosses:0, crossesOk:0, dribbles:0, dribblesOk:0, tackles:0, tacklesOk:0, interceptions:0, headers:0, distance:0, touches:0 };
      this.isGoalkeeper = this.slot.role === 'GK';
    }
    get speed() { return Math.hypot(this.vel.x, this.vel.z); }
    get headHeight() { return this.pos.y + this.attrs.height * 0.94; }
  }

  // ---------------------------------------------------------------- ball
  class Ball {
    constructor() { this.pos = { x: 0, y: PITCH.ballRadius, z: 0 }; this.vel = { x: 0, y: 0, z: 0 }; this.spin = { x: 0, y: 0, z: 0 }; this.owner = null; this.lastTouch = null; this.lastKicker = null; this.intent = 'None'; this.intendedReceiver = null; this.timeSinceKick = 99; }
    get speed() { return Math.hypot(this.vel.x, this.vel.y, this.vel.z); }
  }

  // ---------------------------------------------------------------- team
  class Team {
    constructor(index, setup, match) {
      this.index = index; this.setup = setup; this.match = match;
      this.formation = FORMATIONS[setup.formation] || FORMATIONS['4-3-3'];
      this.tactics = Object.assign({}, STYLES[setup.style] || STYLES.Balanced);
      this.players = [];
      for (let i = 0; i < this.formation.length; i++) this.players.push(new Player(this, i, setup.overall));
      this.keeper = this.players[0];
      this.phase = 'LooseBall';
      this.inPossession = false;
      this.presser = null; this.cover = null; this.firstChaser = null;
      this.chasers = [];
      this.blockShiftX = 0; this.defensiveLineX = 0; this.offsideLimitX = 0;
      this.counterPress = 0; this.shapeTimer = 0;
    }
    get dir() { return this.match.attackDir(this.index); }
    get ownGoal() { return { x: this.dir > 0 ? -PITCH.halfLength : PITCH.halfLength, z: 0 }; }
    get attackGoal() { return { x: this.dir > 0 ? PITCH.halfLength : -PITCH.halfLength, z: 0 }; }
    slotWorld(s) {
      const ball = this.match.ball;
      const ownGoalX = this.ownGoal.x;
      // the front men stay high: they only take part of the block shift
      const shift = this.blockShiftX * (s.af > 0.75 ? 0.35 : s.af > 0.55 ? 0.7 : 1);
      let x = ownGoalX + this.dir * s.x * PITCH.length + shift;
      const wf = this.inPossession ? this.tactics.attackWidth : this.tactics.defendWidth;
      let z = s.z * PITCH.halfWidth * wf;
      if (!this.inPossession) z += clamp(ball.pos.z - z, -12, 12) * (1 - s.hw) * 0.35;
      if (!this.inPossession && (s.role === 'CB' || s.role === 'LB' || s.role === 'RB'))
        x = this.dir > 0 ? Math.min(x, this.defensiveLineX) : Math.max(x, this.defensiveLineX);
      return { x: clamp(x, -PITCH.halfLength + 0.5, PITCH.halfLength - 0.5), z: clamp(z, -PITCH.halfWidth + 0.4, PITCH.halfWidth - 0.4) };
    }
    hasPermit(p) { return !!p && (p === this.presser || p === this.cover || p === this.firstChaser || this.chasers.includes(p)); }
  }

  // ---------------------------------------------------------------- match
  class Match {
    constructor(opts) {
      opts = opts || {};
      this.home = Object.assign({ name: 'Tehran FC', short: 'TEH', formation: '4-3-3', style: 'Balanced', overall: 74, color: '#d81f2a' }, opts.home || {});
      this.away = Object.assign({ name: 'Persia United', short: 'PRU', formation: '4-4-2', style: 'Counter', overall: 72, color: '#1f57d8' }, opts.away || {});
      this.teams = [new Team(0, this.home, this), new Team(1, this.away, this)];
      this.ball = new Ball();
      this.clock = 0; this.half = 1; this.score = [0, 0];
      this.state = 'KickOff';
      this.restart = { type: 'KickOff', team: 0, timer: 1.4, pos: { x: 0, z: 0 } };
      this.stats = [this.blankTeamStats(), this.blankTeamStats()];
      this.events = [];
      this.flip = 1;
      this.possessionTeam = -1;
      this.lastPasser = [null, null]; this.lastPasserTime = [-99, -99];
      this.time = 0;
      this.offsides = [0, 0];
      this.lastHeaderTime = -9;
      this.decisionCounts = {}; this.kickLengths = { pass: [], through: [], cross: [], clear: [] };
      this.pendingOffside = null;
      this.maxConvergence = [0, 0];      // how many players of a team ran at the ball (AI test metric)
      this.convergenceSamples = [0, 0];
      this.convergenceFrames = 0;
      this.goalCelebration = 0;
      this.lastGoal = null;
      this.placedKickoff(0);
    }

    blankTeamStats() {
      return { goals:0, shots:0, onTarget:0, passes:0, passesOk:0, crosses:0, crossesOk:0, dribbles:0, dribblesOk:0,
               tackles:0, tacklesOk:0, interceptions:0, headers:0, fouls:0, offsides:0, possession:0, touches:0, distance:0 };
    }
    attackDir(teamIndex) { return (teamIndex === 0 ? 1 : -1) * this.flip; }
    attackProgress(p, teamIndex) { return clamp01((p.x * this.attackDir(teamIndex) + PITCH.halfLength) / PITCH.length); }
    ownGoal(teamIndex) { return { x: this.attackDir(teamIndex) > 0 ? -PITCH.halfLength : PITCH.halfLength, z: 0 }; }
    attackGoal(teamIndex) { return { x: this.attackDir(teamIndex) > 0 ? PITCH.halfLength : -PITCH.halfLength, z: 0 }; }

    log(text) { this.events.push({ minute: Math.floor(this.minute()), text }); if (this.events.length > 60) this.events.shift(); }
    minute() { return (this.half - 1) * TUNE.match.minutesPerHalf + Math.min(this.clock, TUNE.match.minutesPerHalf); }

    // ------------------------------------------------------------- restarts
    placedKickoff(team) {
      this.ball.owner = null; this.ball.lastKicker = null; this.ball.lastTouch = null;
      this.pendingOffside = null;
      this.ball.pos = { x: 0, y: PITCH.ballRadius, z: 0 };
      this.ball.vel = { x: 0, y: 0, z: 0 };
      this.restart = { type: 'KickOff', team, timer: 1.4, pos: { x: 0, z: 0 } };
      this.state = 'Restart';
      this.positionForRestart({ x: 0, z: 0 }, team, 9.15);
    }
    restartThrow(team, where) {
      const z = Math.sign(where.z || 1) * (PITCH.halfWidth - 0.15);
      const pos = { x: clamp(where.x, -PITCH.halfLength + 1, PITCH.halfLength - 1), y: PITCH.ballRadius, z };
      this.ball.pos = pos; this.ball.vel = { x:0, y:0, z:0 }; this.ball.owner = null;
      this.restart = { type: 'ThrowIn', team, timer: 0.7, pos };
      this.state = 'Restart'; this.positionForRestart(pos, team, 3);
      this.stats[team].touches++;
    }
    restartCorner(team, where) {
      const x = Math.sign(where.x || 1) * (PITCH.halfLength - 0.3);
      const z = Math.sign(where.z || 1) * (PITCH.halfWidth - 0.3);
      const pos = { x, y: PITCH.ballRadius, z };
      this.ball.pos = pos; this.ball.vel = { x:0, y:0, z:0 }; this.ball.owner = null;
      this.restart = { type: 'Corner', team, timer: 1.0, pos };
      this.state = 'Restart'; this.positionForRestart(pos, team, 3);
    }
    restartGoalKick(team, where) {
      const dir = this.attackDir(team);
      const x = this.ownGoal(team).x + dir * (PITCH.goalAreaDepth * 0.7);
      const z = clamp(where.z, -PITCH.goalAreaWidth * 0.4, PITCH.goalAreaWidth * 0.4);
      const pos = { x, y: PITCH.ballRadius, z };
      this.ball.pos = pos; this.ball.vel = { x:0, y:0, z:0 }; this.ball.owner = null;
      this.restart = { type: 'GoalKick', team, timer: 1.0, pos };
      this.state = 'Restart'; this.positionForRestart(pos, team, 9.15);
      const gk = this.teams[team].keeper; gk.pos = { x, y: 0, z: clamp(z, -3, 3) };
    }
    positionForRestart(ballPos, team, minDistance) {
      for (const t of this.teams) {
        const attacking = t.index === team;
        for (const p of t.players) {
          let pos = t.slotWorld(p.slot);
          const away = { x: pos.x - ballPos.x, z: pos.z - ballPos.z };
          const d = Math.hypot(away.x, away.z);
          if (d < minDistance) {
            const n = d > 0.1 ? { x: away.x / d, z: away.z / d } : norm2({ x: t.ownGoal.x - ballPos.x, z: -ballPos.z });
            pos = { x: ballPos.x + n.x * minDistance, z: ballPos.z + n.z * minDistance };
          }
          if (attacking && Math.abs(ballPos.z) > PITCH.halfWidth - 12 && p.slot.br > 0.4) {
            const goal = this.attackGoal(t.index);
            const inward = -this.attackDir(t.index);
            pos = { x: goal.x + inward * rnd(5, 11), z: rnd(-6, 6) };
          }
          p.pos.x = clamp(pos.x, -PITCH.halfLength + 0.5, PITCH.halfLength - 0.5);
          p.pos.z = clamp(pos.z, -PITCH.halfWidth + 0.4, PITCH.halfWidth - 0.4);
          p.pos.y = 0; p.vel = { x: 0, z: 0 };
        }
      }
    }

    // ------------------------------------------------------------- main step
    step(dt) {
      this.time += dt;
      if (this.state === 'Goal') {
        this.goalCelebration -= dt;
        if (this.goalCelebration <= 0) {
          this.placedKickoff(this.pendingKickoff);
        }
        return;
      }

      // the clock
      if (this.state === 'Play' || this.state === 'Restart') {
        this.clock += dt * TUNE.match.timeScale;
        const poss = this.ball.owner ? this.ball.owner.team.index : this.possessionTeam;
        if (poss >= 0) this.stats[poss].possession += dt;
      }

      if (this.state === 'Restart') {
        this.restart.timer -= dt;
        this.tickPlayers(dt, true);
        if (this.restart.timer <= 0) this.takeRestart();
        return;
      }

      this.tickPlayers(dt, false);
      this.updateBallPhysics(dt);
      this.updateBallFlight(dt);
      this.updatePossession(dt);
      this.checkRules();
      this.trackConvergence(dt);

      if (this.half === 1 && this.clock >= TUNE.match.minutesPerHalf) this.halfTime();
      else if (this.half === 2 && this.clock >= TUNE.match.minutesPerHalf) { if (this.state !== 'Full') this.fullTime(); }
    }

    halfTime() {
      this.flip = -1; this.clock = 0; this.half = 2;
      this.log('نیمه دوم آغاز شد / Second half begins');
      this.placedKickoff(1);
    }
    fullTime() {
      this.state = 'Full';
      this.log('پایان بازی / Full time ' + this.score[0] + ' - ' + this.score[1]);
    }

    // ------------------------------------------------------------- player ticks
    tickPlayers(dt, setPiece) {
      for (const t of this.teams) t.counterPress = Math.max(0, t.counterPress - dt);
      for (const t of this.teams) this.computeShape(t);
      for (const t of this.teams) this.computeChasePermits(t);
      for (const t of this.teams) this.computeMarking(t);
      this.keeperSystem(dt, setPiece);
      for (const p of this.allPlayers()) this.think(p, dt, setPiece);
      if (!setPiece) { this.headerSystem(dt); this.tackleSystem(dt); this.interceptionSystem(dt); this.offsideSystem(dt); }
      for (const p of this.allPlayers()) this.movePlayer(p, dt);
      if (!setPiece) this.dribbleSystem(dt);
    }
    allPlayers() { return this.teams[0].players.concat(this.teams[1].players); }

    computeShape(team) {
      const ball = this.ball;
      const dir = team.dir;
      const ownGoalX = team.ownGoal.x;
      const ballFromOwn = clamp01((ball.pos.x * dir + PITCH.halfLength) / PITCH.length);
      // the block slides with the ball, but much less than the ball itself moves:
      // a team pushed back into its own third still keeps a centre forward high
      let shift = clamp((ballFromOwn - 0.5) * PITCH.length * 0.42, -16, 30);
      if (!team.inPossession) {
        const behind = (ball.pos.x - ownGoalX) * dir;
        shift = Math.min(shift, Math.max(-16, behind - PITCH.length * 0.28));
      }
      team.blockShiftX = shift;

      let lh = team.tactics.lineHeight;
      if (!team.inPossession) lh = lerp(lh * 0.75, lh * 1.25, clamp01(1 - ballFromOwn * 1.4));
      let lineX = ownGoalX + dir * PITCH.length * clamp(lh, 0.12, 0.8);
      const ballLimit = ball.pos.x + dir * 1.5;
      lineX = dir > 0 ? Math.min(lineX, ballLimit) : Math.max(lineX, ballLimit);
      const minLine = ownGoalX + dir * PITCH.penaltyDepth * 0.85;
      lineX = dir > 0 ? Math.max(lineX, minLine) : Math.min(lineX, minLine);
      team.defensiveLineX = lineX;

      // offside line = the second last opponent (+ the ball)
      const opp = this.teams[1 - team.index];
      let best1 = dir > 0 ? -1e9 : 1e9, best2 = best1;
      for (const o of opp.players) {
        const x = o.pos.x;
        if (dir > 0) { if (x > best1) { best2 = best1; best1 = x; } else if (x > best2) best2 = x; }
        else { if (x < best1) { best2 = best1; best1 = x; } else if (x < best2) best2 = x; }
      }
      team.offsideLimitX = dir > 0 ? Math.max(best2, ball.pos.x) : Math.min(best2, ball.pos.x);
    }

    updatePhase() {
      const ball = this.ball;
      let ownerTeam = ball.owner ? ball.owner.team.index : -1;
      const inFlight = !ball.owner && ['Pass','ThroughBall','Cross','Shot','Clearance','ThrowIn'].includes(ball.intent);
      const lastTeam = ball.lastTouch ? ball.lastTouch.team.index : -1;
      for (const t of this.teams) {
        let phase;
        if (ownerTeam === t.index) phase = 'InPossession';
        else if (ownerTeam >= 0) phase = 'OutOfPossession';
        else if (inFlight) phase = lastTeam === t.index ? 'InPossession' : 'OutOfPossession';
        else phase = 'LooseBall';
        t.phase = phase;
        t.inPossession = phase === 'InPossession';
        if (t.phase === 'OutOfPossession' && this.lastOwnerTeam === t.index) t.counterPress = 2.2;

      }
      this.lastOwnerTeam = ownerTeam >= 0 ? ownerTeam : this.lastOwnerTeam;
    }

    computeChasePermits(team) {
      this.updatePhase();
      const ball = this.ball;
      const soon = this.predictBall(0.35);
      const pressRadius = TUNE.defend.pressRadius * lerp(0.55, 1.35, team.tactics.press);
      let budget = team.phase === 'LooseBall' ? TUNE.ai.maxChasersLoose : team.tactics.maxPressers;
      // no frantic chase inside the opponent's own third: keep the block instead
      const ballProgressForAttacker = this.attackProgress(ball.pos, 1 - team.index);
      if (!team.inPossession && ballProgressForAttacker < 0.28) budget = 1;
      if (team.counterPress > 0) budget = Math.max(budget, 3);
      const insideOwnBox = this.insidePenaltyArea(ball.pos, team.index);
      if (insideOwnBox) budget = Math.max(budget, 2);
      budget = Math.min(budget, 3);

      team.presser = null; team.cover = null; team.firstChaser = null; team.chasers = [];
      const outfield = team.players.filter(p => !p.isGoalkeeper && p.stunTimer <= 0);
      outfield.sort((a, b) => this.chaseScore(a, soon) - this.chaseScore(b, soon));

      if (team.inPossession) {
        if (!ball.owner && ball.intent !== 'None') {
          const receiver = ball.intendedReceiver;
          if (receiver && receiver.team === team) team.firstChaser = receiver;
          else if (outfield.length) team.firstChaser = outfield[0];
        }
        for (const p of team.players) { p.chasePermit = p === team.firstChaser; p.isPresser = false; p.isCover = false; }
        return;
      }

      const loose = team.phase === 'LooseBall';
      for (const p of outfield) {
        if (team.chasers.length >= budget) break;
        const d = dist2(p.pos, soon);
        const role = p.slot.role;
        const extra = lerp(6, -8, p.slot.af);
        if (!loose && d > pressRadius + extra) continue;
        if (team.chasers.length === 0) { team.presser = p; team.firstChaser = p; team.chasers.push(p); }
        else if (team.chasers.length === 1 && !loose) { team.cover = p; team.chasers.push(p); }
        else team.chasers.push(p);
      }
      if (team.counterPress > 0 && team.chasers.length < 3) {
        let extra = 0;
        for (const p of outfield) {
          if (team.chasers.length + extra >= 3) break;
          if (team.chasers.includes(p)) continue;
          if (dist2(p.pos, soon) > TUNE.defend.pressRadius * 0.8) continue;
          team.chasers.push(p); extra++;
        }
      }
      for (const p of team.players) {
        p.chasePermit = team.chasers.includes(p);
        p.isPresser = p === team.presser;
        p.isCover = p === team.cover;
      }
    }

    chaseScore(p, ballSoon) {
      let d = dist2(p.pos, ballSoon);
      const role = p.slot.role;
      if (role === 'CB' || role === 'DM' || role === 'CM') d *= 0.85;
      if (role === 'ST') d *= 1.25;
      if (role === 'AM' || role === 'LW' || role === 'RW') d *= 1.12;
      d -= (p.attrs.pace - 60) * 0.03;
      return d;
    }

    computeMarking(team) {
      for (const p of team.players) p.markTarget = null;
      if (team.inPossession) return;
      const opp = this.teams[1 - team.index];
      const carrier = this.ball.owner;
      const threats = opp.players.filter(o => o !== opp.keeper && o !== carrier)
        .sort((a, b) => this.threat(team, b) - this.threat(team, a));
      const free = team.players.filter(p => !p.isGoalkeeper && !team.chasers.includes(p) &&
        ['CB','LB','RB','DM','CM'].includes(p.slot.role));
      for (const atk of threats) {
        if (!free.length) break;
        const progress = this.attackProgress(atk.pos, opp.index);
        if (progress < 0.45 && !this.insidePenaltyArea(atk.pos, team.index)) continue;
        let bi = -1, bd = 1e9;
        for (let i = 0; i < free.length; i++) {
          const d = dist2(free[i].pos, atk.pos);
          if (d < bd && d < TUNE.defend.markRadius) { bd = d; bi = i; }
        }
        if (bi < 0) continue;
        free[bi].markTarget = atk;
        free.splice(bi, 1);
      }
    }
    threat(team, o) {
      const gd = dist2(o.pos, this.ownGoal(team.index));
      const advanced = this.attackProgress(o.pos, o.team.index);
      return -gd * 0.4 + advanced * 30 + (o.attrs.pace / 99) * 8 + (o.attrs.finishing / 99) * 10;
    }

    // ------------------------------------------------------------- brains
    think(p, dt, setPiece) {
      if (p.isGoalkeeper) return;                       // keepers use keeperSystem()
      if (setPiece) { p.moveTarget = null; return; }
      p.thinkTimer -= dt;
      if (p.thinkTimer > 0) return;
      p.thinkTimer = TUNE.ai.thinkInterval + TUNE.ai.reactionTime * (1 - p.attrs.reactionSpeed);
      if (p.thinkTimer < 0.02) p.thinkTimer = 0.02;
      if (this.ball.owner === p) this.onBall(p);
      else this.offBall(p);
    }

    pressureOn(p) {
      let worst = 0;
      for (const o of this.teams[1 - p.team.index].players) {
        const d = dist2(o.pos, p.pos);
        if (d < 7) worst += 1 - d / 7;
      }
      return clamp01(worst * 0.42);
    }

    onBall(p, dt) {
      dt = dt || 1 / 30;
      const ball = this.ball;
      const myPos = p.pos, bp = ball.pos;

      // ---- commitment: a dribble is an action you carry out, not a coin toss
      if (p.commitTimer > 0) {
        p.commitTimer -= dt;
        const pressure0 = this.pressureOn(p);
        if (p.commitChoice === 'DRIBBLE') {
          if (pressure0 > 0.72) { p.commitTimer = 0; p.commitChoice = null; }
          else {
            p.decision = 'DRIBBLE (carry)';          // already counted when the run started
            return;
          }
        } else if (p.commitChoice === 'HOLD') {
          if (pressure0 < 0.45) { p.commitTimer = 0; p.commitChoice = null; }
          else { p.decision = 'HOLD'; return; }
        } else { p.commitTimer = 0; p.commitChoice = null; }
      }

      // ---- first touch: get the ball under control before doing anything else
      if (p.controlTimer > 0) {
        p.decision = 'FIRST TOUCH';
        const opp = this.nearestOpponent(p);
        if (opp && dist2(opp.pos, p.pos) < 4)
          p.carryDir = norm2({ x: p.pos.x - opp.pos.x, z: p.pos.z - opp.pos.z });   // shield it
        else if (p.carryDir) { /* keep running with it */ }
        return;
      }
      const pressure = this.pressureOn(p);
      const tac = p.team.tactics;
      const goal = p.team.attackGoal;
      const distGoal = dist2(bp, goal);
      const angle = this.shotAngle(bp, p.team.index);
      const progress = this.attackProgress(myPos, p.team.index);

      // ---- shoot
      let shootScore = -1;
      if (distGoal < TUNE.shot.maxDistance && angle > TUNE.shot.minAngle) {
        const xg = this.expectedGoals(bp, p.team.index, pressure);
        // a goal is the whole point of the game: shooting has to be attractive
        shootScore = 1.6 + xg * 15 * (0.55 + p.attrs.shotQuality) * lerp(0.7, 1.35, tac.shotRange) * TUNE.ai.shootBias;
        if (distGoal < 22 && angle > 15) shootScore += 1.7;      // in shooting range: let fly
        if (distGoal < 16 && angle > 20) shootScore += 2.0;
        if (distGoal < 10) shootScore += 1.6;
        if (this.insidePenaltyArea(bp, 1 - p.team.index)) shootScore += 3.2;   // in the box: shoot!
        if (p.attrs.role === 'ST' || p.attrs.role === 'LW' || p.attrs.role === 'RW' || p.attrs.role === 'AM') shootScore += 0.5;
        if (angle < 18) shootScore -= 1.6;                        // a very tight angle
        if (progress > 0.62) shootScore += 0.7;                  // the final third: have a go
        if (pressure > 0.6) shootScore -= 0.5;
        if (p.isGoalkeeper) shootScore = -1;
      }

      // ---- pass / through
      let bestPass = null, bestPassScore = -1;
      let bestThrough = null, bestThroughPoint = null, bestThroughScore = -1;
      for (const m of p.team.players) {
        if (m === p) continue;
        const d = dist2(myPos, m.pos);
        if (d < 2 || d > TUNE.pass.max * 0.78) continue;
        if (m.isGoalkeeper && progress > 0.45) continue;
        const lane = this.passLaneScore(p, m);
        if (lane.risk > 0.86 && d < 18) continue;            // do not pass straight into a defender
        const gain = this.attackProgress(m.pos, p.team.index) - progress;
        if (m.isGoalkeeper && progress > 0.5) continue;
        const rq = m.attrs.controlQuality * 0.6 + m.attrs.positioning / 99 * 0.4;
        const space = this.nearestOpponentDistance(m, 12);
        const keep = clamp01(lane.score * 1.15);            // chance the pass is kept
        const gainValue = Math.max(-0.6, gain) * 7.0;
        // expected value: keep it and gain, or lose it and hand over the ball
        let score = keep * (2.3 + gainValue) + rq * 0.7 + clamp01(space / 9) * 1.1;
        score -= (1 - keep) * (1.3 + this.attackProgress(m.pos, p.team.index) * 1.1);
        score -= d * 0.045;
        if (pressure > 0.35) score += 0.6;                  // under pressure, pass
        if (gain < -0.02) score += 0.3;                     // a safe ball backwards is fine
        if (d < 20) score += 0.45;                 // the passing range football lives in
        // a pass into the penalty area is worth more than any sideways ball
        // switching the play: the free man on the far side is worth finding
        const otherSide = Math.sign(m.pos.z) !== Math.sign(myPos.z) && Math.abs(m.pos.z - myPos.z) > 18;
        if (otherSide && this.nearestOpponentDistance(m, 8) > 5) score += 1.6;
        // finding the free winger in the final third is how crosses are born
        const progTarget = this.attackProgress(m.pos, p.team.index);
        if (m.slot && m.slot.hw > 0.6 && progTarget > 0.5 && this.nearestOpponentDistance(m, 8) > 4) score += 1.2;
        if (this.insidePenaltyArea(m.pos, 1 - p.team.index)) score += 1.7;
        else if (m.pos.x * p.team.dir > (PITCH.halfLength - 30) * p.team.dir) score += 0.5;
        if (tac.risk > 0.6 && gain > 0.15) score += 0.45;   // a direct team looks forward
        if (score > bestPassScore) { bestPassScore = score; bestPass = m; }

        if (gain > -0.02) {
          const sp = this.spaceBehindDefence(p, m);
          if (sp) {
            const sd = dist2(m.pos, sp);
            if (sd > 4 && sd < 30) {
              let ts = 1.5 + (m.attrs.pace / 99) * 1.5 + this.attackProgress(sp, p.team.index) * 1.9
                     - lane.risk * 1.15 * lerp(2.6, 1.0, tac.risk) + tac.directness * 0.9;
              ts *= lerp(0.35, 1.2, p.attrs.vision / 99);
              ts *= 0.8;                                    // a through ball is a risk: less often than a pass
              if (ts > bestThroughScore) { bestThroughScore = ts; bestThrough = m; bestThroughPoint = sp; }
            }
          }
        }
      }

      // ---- cross
      let crossScore = -1;
      if (this.inCrossZone(p)) {
        const appeal = this.crossAppeal(p);
        if (appeal > 0.1 || pressure > 0.55)
          crossScore = 0.7 + appeal * 4.6 * lerp(0.6, 1.5, tac.crossTendency) * TUNE.ai.crossBias;
      }

      // ---- dribble
      const dribbleDir = this.bestDribbleDirection(p);
      const inBox = this.insidePenaltyArea(bp, 1 - p.team.index);
      // carrying the ball is a first class option: beat a man, run into space
      let dribbleScore = 0.95 + dribbleDir.score * 0.95 * lerp(0.7, 1.35, tac.dribbleTendency) * TUNE.ai.dribbleBias;
      dribbleScore *= lerp(0.8, 1.25, p.attrs.controlQuality);
      dribbleScore -= pressure * 1.25;
      if (dribbleDir.score > 1.5) dribbleScore += 0.55;      // space in front: go at them
      if (dribbleDir.score < 0.85) dribbleScore -= 1.5;      // no space = do not walk into trouble
      if (progress < 0.3 && pressure > 0.4) dribbleScore -= 1.5;   // never dribble out of your own box
      if (progress > 0.35 && progress < 0.85 && dribbleDir.score > 1.1) dribbleScore += 0.35;
      if (inBox) dribbleScore -= 1.9;                        // in the box you shoot or you pass

      // ---- hold / clear
      let holdScore = 0.18 * TUNE.ai.holdBias;
      if (pressure > 0.5) holdScore += 1.1;
      if (p.isGoalkeeper) holdScore = 0;
      let clearScore = -1;
      if (progress < 0.28 && pressure > 0.6) clearScore = 1.6 + pressure * 1.8 + (p.slot.role === 'CB' ? 0.8 : 0);

      // ---- pick the action -------------------------------------------------
      // Every option is scored, then the choice is drawn with a probability
      // proportional to that score times a context multiplier.  Football is not
      // deterministic: the same situation is sometimes passed, sometimes carried.
      // The multipliers are what keep the *mix* football-like (a defender in his
      // own box clears, a winger in the final third crosses, a striker in the box
      // shoots) instead of one rule swallowing every other option.
      const options = [
        ['SHOOT', shootScore], ['PASS', bestPassScore],
        ['THROUGH', bestThrough ? bestThroughScore : -1], ['CROSS', crossScore],
        ['DRIBBLE', dribbleScore], ['HOLD', holdScore], ['CLEAR', clearScore]
      ];
      const mult = { SHOOT: 1, PASS: 1.5, THROUGH: 1, CROSS: 1, DRIBBLE: 1, HOLD: 0.55, CLEAR: 0.4 };
      if (progress < 0.3) { mult.CLEAR = 2.6; mult.DRIBBLE = 0.5; mult.THROUGH = 0.45; mult.SHOOT = 0; }
      if (progress > 0.6) { mult.SHOOT = 2.4; mult.CLEAR = 0; mult.DRIBBLE = 0.9; }
      if (progress > 0.75) { mult.SHOOT = 2.2; mult.THROUGH = 1.3; }
      if (this.inCrossZone(p)) mult.CROSS = 2.6;
      if (this.inCrossZone(p) && progress > 0.62) {
        const tgt = this.findCrossTarget(p);
        if (tgt && tgt.target) mult.CROSS = 4.5;                // a man is waiting in the box
      }
      if (distGoal < 26) { mult.SHOOT = 5.0; mult.CROSS = 1.4; }      // shooting range: have a go
      if (inBox) { mult.SHOOT = 6.0; mult.DRIBBLE = 0.35; mult.CLEAR = 0; }
      if (pressure > 0.6) { mult.HOLD = 0.5; mult.PASS = 1.5; }

      let total = 0;
      const weights = [];
      for (const [k, v] of options) {
        const w = Math.max(0, (v + 1.05) * (mult[k] || 1));
        weights.push([k, w]); total += w;
      }
      let roll = Math.random() * total, choice = 'HOLD', best = holdScore;
      for (const [k, w] of weights) {
        roll -= w;
        if (roll <= 0) { choice = k; break; }
      }
      best = { SHOOT: shootScore, PASS: bestPassScore, THROUGH: bestThroughScore, CROSS: crossScore,
               DRIBBLE: dribbleScore, HOLD: holdScore, CLEAR: clearScore }[choice];
      if (choice === 'THROUGH' && !bestThrough) choice = bestPass ? 'PASS' : 'HOLD';
      p.decision = choice + ' ' + best.toFixed(1);
      if (this.debugScores)
        this.debugScores.push({ choice, progress, distGoal, z: myPos.z, crossZone: this.inCrossZone(p), shoot: shootScore, pass: bestPassScore,
                                through: bestThroughScore, cross: crossScore, dribble: dribbleScore,
                                hold: holdScore, clear: clearScore, pressure, angle });
      if (this.decisionCounts) {
        this.decisionCounts[choice] = (this.decisionCounts[choice] || 0) + 1;
        if (distGoal < 30) this.decisionCounts['near:' + choice] = (this.decisionCounts['near:' + choice] || 0) + 1;
      }

      switch (choice) {
        case 'SHOOT': {
          const aim = this.aimAtGoal(bp, p.team.index);
          const power = clamp01(lerp(0.55, 1, clamp01((distGoal - 6) / 20)) * (0.75 + 0.3 * p.attrs.shotQuality));
          this.kickShot(p, aim, power);
          break;
        }
        case 'CROSS': this.crossExecute(p, true); break;
        case 'THROUGH':
          if (bestThrough) {
            this.markOffsideRisk(p, bestThrough);
            bestThrough.boxRunTimer = 1.6; bestThrough.runTarget = bestThroughPoint;
            this.kickPass(p, bestThroughPoint, 'ThroughBall', bestThrough);
          } else if (bestPass) this.kickPass(p, bestPass.pos, 'Short', bestPass);
          break;
        case 'PASS':
          if (bestPass) {
            const d = dist2(myPos, bestPass.pos);
            let type = d > 30 ? 'Long' : 'Short';
            if (tac.directness > 0.7 && d > 18) type = 'Lofted';
            if (progress > 0.35) this.markOffsideRisk(p, bestPass);
            this.kickPass(p, bestPass.pos, type, bestPass);
          }
          break;
        case 'CLEAR': {
          const up = norm2({ x: lerp(myPos.x, p.team.attackGoal.x, 0.4) - myPos.x, z: -myPos.z });
          this.kickClear(p, up, 1);
          break;
        }
        case 'DRIBBLE': {
          p.carryDir = { x: dribbleDir.dir.x, z: dribbleDir.dir.z };
          p.commitTimer = 0.7 + Math.random() * 0.8; p.commitChoice = 'DRIBBLE';
          const sp = this.spaceAhead(p, p.carryDir, 14);
          if (sp.blocked === 0 && sp.nearest > 9 && p.attrs.pace > 70) this.knockOn(p, p.carryDir, clamp(sp.nearest * 0.45, 4, 9));
          break;
        }
        default: {  // HOLD: shield the ball away from the nearest opponent
          if (holdScore > 0.5) { p.commitTimer = 0.35; p.commitChoice = 'HOLD'; }
          const opp = this.nearestOpponent(p);
          const away = opp ? norm2({ x: p.pos.x - opp.pos.x, z: p.pos.z - opp.pos.z }) : norm2({ x: p.team.attackGoal.x - p.pos.x, z: -p.pos.z });
          p.carryDir = norm2({ x: lerp(p.facing.x, away.x, 0.45), z: lerp(p.facing.z, away.z, 0.45) });
          break;
        }
      }
      if (choice !== 'PASS' && choice !== 'THROUGH' && choice !== 'CROSS') p.team.match.possessionTeam = p.team.index;
    }

    offBall(p) {
      const team = p.team, ball = this.ball;
      const ballSoon = this.predictBall(0.4);

      if (p.aerialTimer > 0 && p.aerialPoint) { p.decision = 'AERIAL'; this.attackBall(p, p.aerialPoint, 1); return; }

      const ballComing = ['Pass','ThroughBall','Cross'].includes(ball.intent);
      if (ball.intendedReceiver === p && p.receiveTimer > 0 && ballComing) {
        // the pass has my name on it: go to where it will arrive
        p.decision = 'RECEIVE';
        const land = this.landingPoint(ball, 2.6);
        const aim = land || p.receivePoint || ballSoon;
        this.attackBall(p, { x: aim.x, z: aim.z }, 1);
        return;
      }
      if (ballComing && ball.lastKicker && ball.lastKicker.team === team) {
        if (dist2(p.pos, ballSoon) < 9 && team.hasPermit(p)) {
          p.decision = 'COLLECT';
          this.attackBall(p, this.interceptPoint(p, 1.4), 1);
          return;
        }
      }

      // rebound in the box: the attackers nearest to it go for the kill
      if (!ball.owner && team.inPossession && this.insidePenaltyArea(ball.pos, 1 - team.index)
          && p.slot.af > 0.5 && dist2(p.pos, ball.pos) < 14) {
        p.decision = 'BOX CRASH'; this.attackBall(p, ballSoon, 1); return;
      }

      if (team.phase === 'LooseBall') {
        if (team.hasPermit(p)) { p.decision = 'CHASE LOOSE'; this.attackBall(p, ballSoon, 1); return; }
        p.decision = 'HOLD SHAPE'; this.holdShape(p, 1); return;
      }

      if (!team.inPossession) {
        if (p.isPresser) { p.decision = 'PRESS'; this.pressBall(p, ballSoon); return; }
        if (p.isCover) { p.decision = 'COVER'; this.coverPresser(p, ballSoon); return; }
        if (p.markTarget) { p.decision = 'MARK'; this.markOpponent(p, p.markTarget); return; }
        if (team.hasPermit(p)) { p.decision = 'PRESS'; this.pressBall(p, ballSoon); return; }
        p.decision = 'HOLD LINE'; this.holdShape(p, 0.85); return;
      }
      p.decision = 'SUPPORT';
      this.supportPlay(p, ballSoon);
    }

    // ---- off ball helpers ------------------------------------------------
    /* where the ball will touch the ground next (null if it is already low) */
    landingPoint(b, maxT) {
      if (b.pos.y < 0.35 && b.vel.y <= 0.5) return { x: b.pos.x, z: b.pos.z, t: 0 };
      let dt = 1 / 24, x = b.pos.x, y = b.pos.y, z = b.pos.z, vx = b.vel.x, vy = b.vel.y, vz = b.vel.z;
      for (let t = 0; t < maxT; t += dt) {
        vy -= PITCH.G * dt;
        x += vx * dt; y += vy * dt; z += vz * dt;
        if (y <= PITCH.ballRadius) return { x, z, t };
      }
      return null;
    }

    attackBall(p, point, intensity) { p.moveTarget = point; p.moveIntensity = intensity; p.lookAt = point; p.carryDir = norm2({ x: point.x - p.pos.x, z: point.z - p.pos.z }); }
    interceptPoint(p, maxT) {
      const b = this.ball;
      let best = { x: b.pos.x, z: b.pos.z }, bestGap = 1e9;
      for (let t = 0.1; t <= maxT; t += 0.15) {
        const bp = this.predictBall(t);
        const need = dist2(p.pos, bp) / Math.max(2, p.attrs.sprintSpeed * 0.95);
        const gap = need - t;
        if (gap < bestGap) { bestGap = gap; best = bp; }
      }
      return best;
    }
    pressBall(p, ballSoon) {
      const carrier = this.ball.owner;
      let target = carrier ? { x: carrier.pos.x, z: carrier.pos.z } : ballSoon;
      if (carrier) {
        const toGoal = norm2({ x: p.team.ownGoal.x - carrier.pos.x, z: -carrier.pos.z });
        target = { x: carrier.pos.x - toGoal.x * 0.75 + carrier.vel.x * 0.25, z: carrier.pos.z - toGoal.z * 0.75 + carrier.vel.z * 0.25 };
      }
      p.moveTarget = target; p.moveIntensity = 1; p.lookAt = this.ball.pos;
      p.carryDir = norm2({ x: this.ball.pos.x - p.pos.x, z: this.ball.pos.z - p.pos.z });
    }
    coverPresser(p, ballSoon) {
      const toGoal = norm2({ x: p.team.ownGoal.x - ballSoon.x, z: -ballSoon.z });
      const target = { x: ballSoon.x + toGoal.x * TUNE.defend.coverDepth, z: (ballSoon.z + toGoal.z * TUNE.defend.coverDepth) * 0.7 };
      p.moveTarget = target; p.moveIntensity = 0.9; p.lookAt = ballSoon;
    }
    markOpponent(p, target) {
      const toGoal = norm2({ x: p.team.ownGoal.x - target.pos.x, z: -target.pos.z });
      const tp = { x: target.pos.x + toGoal.x * 1.7 + target.vel.x * 0.35, z: target.pos.z + toGoal.z * 1.7 + target.vel.z * 0.35 };
      p.moveTarget = tp; p.moveIntensity = dist2(p.pos, tp) > 5 ? 0.95 : 0.7; p.lookAt = target.pos;
    }
    holdShape(p, intensity) {
      const team = p.team;
      let target = team.slotWorld(p.slot);
      const drift = team.inPossession ? 0.28 : 0.22;
      if (team.inPossession && p.slot.hw > 0.6) {
        const flag = Math.sign(p.slot.z) * (PITCH.halfWidth - 3.5);
        target.z = lerp(target.z, flag, 0.85);
        if (this.ball.pos.x * team.dir > 10) target.x = Math.max(target.x, this.ball.pos.x - team.dir * 2);
      }
      if (p.slot.hw > 0.6) target.z = lerp(target.z, p.slot.z * PITCH.halfWidth, 0.75);
      else target.z = lerp(target.z, this.ball.pos.z * 0.75, (1 - p.slot.hw) * drift * 2);
      if (p.slot.af > 0.8 && !team.inPossession) target.x = team.slotWorld(p.slot).x;   // stay high
      if (!team.inPossession && ['CB','LB','RB'].includes(p.slot.role))
        target.x = team.dir > 0 ? Math.max(target.x, team.defensiveLineX - 0.5) : Math.min(target.x, team.defensiveLineX + 0.5);
      if (team.inPossession) {
        const limit = team.offsideLimitX - team.dir * 0.6;
        if (team.dir > 0) target.x = Math.min(target.x, limit); else target.x = Math.max(target.x, limit);
      }
      p.moveTarget = target; p.moveIntensity = intensity * 0.85; p.lookAt = this.ball.pos;
      if (!team.inPossession) p.carryDir = norm2({ x: this.ball.pos.x - p.pos.x, z: this.ball.pos.z - p.pos.z });
    }
    supportPlay(p, ballSoon) {
      const team = p.team, ball = this.ball;
      const carrier = ball.owner;
      const progress = this.attackProgress(ball.pos, team.index);
      const slotPos = team.slotWorld(p.slot);

      // box run when a cross is coming
      const crossSituation = ball.intent === 'Cross'
        || (ball.lastTouch && Math.abs(ball.lastTouch.pos.z) > PITCH.halfWidth - TUNE.cross.wide && progress > 0.6)
        || (progress > 0.66 && carrier && this.pressureOn(carrier) < 0.6 && carrier.facing.x * team.dir > 0.25);
      if (crossSituation && p.slot.br > 0.3 && p.boxRunTimer <= 0 && p.runCooldown <= 0 && progress > 0.45) {
        p.boxRunTimer = 2.4; p.runCooldown = 4.5;
        const goal = team.attackGoal;
        p.runTarget = { x: goal.x - team.dir * 7, z: rnd(-5, 5) };
      }
      if (p.boxRunTimer > 0 && p.slot.br > 0.3) { p.decision = 'BOX RUN'; this.attackBall(p, p.runTarget || slotPos, 1); return; }

      // run in behind
      if (carrier && p.slot.af > 0.6 && p.boxRunTimer <= 0 && p.runCooldown <= 0 && progress > 0.42) {
        const carrierFree = this.pressureOn(carrier) < 0.55;
        const facingGoal = (carrier.facing.x * team.dir) > 0.2;
        if (carrierFree && facingGoal && Math.random() < 0.5 && this.attackProgress(p.pos, team.index) < 0.78) {
          p.runCooldown = lerp(6, 2.5, p.attrs.workRate / 99);
          p.boxRunTimer = 2.8;
          const run = norm2({ x: team.attackGoal.x - p.pos.x, z: -p.pos.z });
          let t = { x: p.pos.x + run.x * rnd(10, 18), z: p.pos.z + run.z * rnd(10, 18) };
          const limit = team.offsideLimitX - team.dir * 0.8;
          t.x = team.dir > 0 ? Math.min(t.x, limit) : Math.max(t.x, limit);
          p.runTarget = t;
        }
      }
      if (p.boxRunTimer > 0) { p.decision = 'RUN BEHIND'; this.attackBall(p, p.runTarget, 1); return; }

      // overlap down the flank
      if (p.slot.hw > 0.6 && carrier && progress > 0.45 && p.runCooldown <= 0) {
        const onMyFlank = Math.sign(ball.pos.z) === Math.sign(p.slot.z);
        if (onMyFlank && p.pos.x * team.dir < ball.pos.x * team.dir) {
          const dirGoal = norm2({ x: team.attackGoal.x - p.pos.x, z: -p.pos.z });
          const sp = this.spaceAhead(p, dirGoal, 18);
          if (sp.space > 0.45 && sp.blocked === 0) {
            p.decision = 'OVERLAP';
            let t = { x: ball.pos.x + team.dir * 14, z: lerp(ball.pos.z, p.slot.z * PITCH.halfWidth, 0.8) };
            const limit = team.offsideLimitX - team.dir * 0.8;
            t.x = team.dir > 0 ? Math.min(t.x, limit) : Math.max(t.x, limit);
            p.moveTarget = t; p.moveIntensity = 1; p.lookAt = ball.pos; p.runCooldown = 3.5;
            return;
          }
        }
      }

      // ---- attackers look for space ahead of the ball -----------------------
      // this is what turns possession into chances: a forward who keeps finding
      // room between the lines gives the carrier a forward pass to play
      if (p.slot.af > 0.55 && carrier) {
        const spot = this.findSpace(p, slotPos);
        if (spot) {
          p.decision = 'FIND SPACE';
          p.moveTarget = spot; p.moveIntensity = 0.85; p.lookAt = ball.pos;
          p.carryDir = norm2({ x: spot.x - p.pos.x, z: spot.z - p.pos.z });
          return;
        }
      }

      // normal support: offer a passing angle, never break the shape, never offside
      let support = { x: slotPos.x, z: slotPos.z };
      if (carrier && dist2(p.pos, ball.pos) < TUNE.ai.supportRadius) {
        const toMe = norm2({ x: p.pos.x - ball.pos.x, z: p.pos.z - ball.pos.z });
        const side = { x: -toMe.z, z: toMe.x };
        const carrierToGoal = norm2({ x: team.attackGoal.x - ball.pos.x, z: -ball.pos.z });
        const sign = (side.x * carrierToGoal.x + side.z * carrierToGoal.z) >= 0 ? 1 : -1;
        const offset = norm2({ x: side.x * sign * 0.75 + carrierToGoal.x * 0.65, z: side.z * sign * 0.75 + carrierToGoal.z * 0.65 });
        const want = clamp(TUNE.ai.supportDistance, 7, 18);
        support = { x: ball.pos.x + offset.x * want, z: ball.pos.z + offset.z * want };
        support.x = lerp(slotPos.x, support.x, 0.45); support.z = lerp(slotPos.z, support.z, 0.45);
      }
      const limit = team.offsideLimitX - team.dir * 0.7;
      support.x = team.dir > 0 ? Math.min(support.x, limit) : Math.max(support.x, limit);
      p.moveTarget = support; p.moveIntensity = TUNE.ai.offBallSpeedRatio; p.lookAt = ball.pos;
      p.carryDir = norm2({ x: support.x - p.pos.x, z: support.z - p.pos.z });
    }

    /* score a grid of possible positions and pick the one that offers the most:
       room from defenders, a progressive position and a playable distance from
       the ball — this is the off ball decision that creates attacks */
    findSpace(p, slotPos) {
      const team = p.team, ball = this.ball;
      const dir = team.dir;
      if (!team.inPossession) return null;
      const ballX = ball.pos.x, ballZ = ball.pos.z;
      const progress = this.attackProgress(ball.pos, team.index);
      if (progress < 0.18) return null;                  // too deep to matter
      let best = null, bs = p.slot.af > 0.75 ? 1.2 : 0.9; // only move for a real gain
      const depth = p.slot.af > 0.75 ? 34 : 24;
      for (let dx = 8; dx <= depth; dx += 6) {
        for (let dz = -26; dz <= 26; dz += 6.5) {
          const cand = { x: ballX + dir * dx, z: ballZ + dz };
          if (Math.abs(cand.x) > PITCH.halfLength - 2 || Math.abs(cand.z) > PITCH.halfWidth - 3) continue;
          const gain = this.attackProgress(cand, team.index) - progress;
          if (gain < 0.02) continue;
          const limit = team.offsideLimitX - dir * 0.8;
          const offside = dir > 0 ? cand.x > limit : cand.x < limit;
          const room = this.nearestOpponentDistanceTo(cand, team, 20);
          const lane = this.passLaneScore(p, { pos: cand, team, attrs: p.attrs, isGoalkeeper: false });
          let score = Math.min(room, 12) * 0.42 + gain * 8 + lane.score * 1.6 - Math.hypot(cand.x - ballX, cand.z - ballZ) * 0.055;
          if (offside) score -= 5;
          if (Math.abs(cand.z) > PITCH.halfWidth - 8) score -= 0.5;
          if (this.insidePenaltyArea(cand, 1 - team.index) && p.slot.af > 0.75) score += 0.8;
          if (score > bs) { bs = score; best = cand; }
        }
      }
      if (!best) return null;
      // do not shuffle for nothing: only move if the new spot is clearly better
      const here = this.nearestOpponentDistanceTo(p.pos, team, 20);
      if (dist2(p.pos, best) < 4 && here > 5) return null;
      return best;
    }

    // ---- movement ---------------------------------------------------------
    movePlayer(p, dt) {
      if (p.stunTimer > 0) { p.stunTimer -= dt; p.moveTarget = null; }
      if (p.touchCooldown > 0) p.touchCooldown -= dt;
      if (p.receiveTimer > 0) p.receiveTimer -= dt;
      if (p.controlTimer > 0) p.controlTimer -= dt;
      if (p.tackleCooldown > 0) p.tackleCooldown -= dt;
      if (p.aerialTimer > 0) p.aerialTimer -= dt;
      if (p.boxRunTimer > 0) p.boxRunTimer -= dt;
      if (p.runCooldown > 0) p.runCooldown -= dt;

      let wanted = { x: 0, z: 0 };
      let intensity = 0;
      if (p.moveTarget) {
        const d = { x: p.moveTarget.x - p.pos.x, z: p.moveTarget.z - p.pos.z };
        const m = Math.hypot(d.x, d.z);
        if (m > 0.25) {
          const dirn = { x: d.x / m, z: d.z / m };
          intensity = clamp01(p.moveIntensity === undefined ? 0.8 : p.moveIntensity);
          let top = p.attrs.sprintSpeed;
          const staminaEffect = lerp(0.72, 1, clamp01(p.stamina / 100));
          let base = intensity <= 0.55 ? lerp(0, p.attrs.jogSpeed, intensity / 0.55)
                                       : lerp(p.attrs.jogSpeed, top, (intensity - 0.55) / 0.45);
          wanted = { x: dirn.x * base * staminaEffect, z: dirn.z * base * staminaEffect };
        }
      }
      // separation (players never merge)
      for (const o of this.allPlayers()) {
        if (o === p) continue;
        const dx = p.pos.x - o.pos.x, dz = p.pos.z - o.pos.z;
        const dd = Math.hypot(dx, dz);
        if (dd < 1.25 && dd > 0.001) {
          const push = (1.25 - dd) / 1.25;
          wanted.x += (dx / dd) * push * 2.4;
          wanted.z += (dz / dd) * push * 2.4;
        }
      }

      const accel = TUNE.move.accel * lerp(0.72, 1.35, (p.attrs.acceleration - 1) / 98);
      const decel = TUNE.move.decel;
      a(p, wanted, accel, decel, dt);

      // stamina
      const canSprint = p.stamina > TUNE.move.sprintGate;
      const eff = canSprint ? intensity : Math.min(intensity, 0.72);
      if (eff > 0.82) p.stamina -= TUNE.move.sprintDrain * dt * clamp01(eff);
      else p.stamina += TUNE.move.recovery * dt * (1 - clamp01(p.speed / 6) * 0.6);
      p.stamina = clamp(p.stamina, 0, TUNE.move.maxStamina);

      // integrate + facing
      const before = { x: p.pos.x, z: p.pos.z };
      p.pos.x += p.vel.x * dt;
      p.pos.z += p.vel.z * dt;
      const speed = p.speed;
      if (speed > 0.2) {
        const turn = eff > 0.82 ? TUNE.move.sprintTurn : TUNE.move.turn;
        const wantedFacing = norm2({ x: p.vel.x, z: p.vel.z });
        p.facing = steer(p.facing, wantedFacing, turn, dt);
      } else if (p.lookAt) {
        p.facing = steer(p.facing, norm2({ x: p.lookAt.x - p.pos.x, z: p.lookAt.z - p.pos.z }), 720, dt);
      }
      p.pos.x = clamp(p.pos.x, -PITCH.halfLength - 6, PITCH.halfLength + 6);
      p.pos.z = clamp(p.pos.z, -PITCH.halfWidth - 6, PITCH.halfWidth + 6);
      const moved = Math.min(dist2(p.pos, before), 1.5);
      p.stats.distance += moved;
      this.stats[p.team.index].distance += moved;
    }

    // ---- ball physics -------------------------------------------------------
    predictBall(t) {
      let x = this.ball.pos.x + this.ball.vel.x * t;
      let y = this.ball.pos.y + this.ball.vel.y * t - 0.5 * PITCH.G * t * t;
      let z = this.ball.pos.z + this.ball.vel.z * t;
      if (y < PITCH.ballRadius) y = PITCH.ballRadius;
      return { x, y, z };
    }
    updateBallPhysics(dt) {
      const b = this.ball;
      if (b.owner) { b.timeSinceKick += dt; return; }
      b.timeSinceKick += dt;
      const v = b.vel;
      const speed = b.speed;
      let ax = 0, ay = -PITCH.G, az = 0;
      if (speed > 0.01) {
        const k = TUNE.ball.airDrag / TUNE.ball.mass;
        ax -= v.x * speed * k; ay -= v.y * speed * k; az -= v.z * speed * k;
      }
      if (speed > 1) {
        const m = TUNE.ball.magnus;
        ax += (b.spin.y * v.z - b.spin.z * v.y) * m;
        ay += (b.spin.z * v.x - b.spin.x * v.z) * m;
        az += (b.spin.x * v.y - b.spin.y * v.x) * m;
      }
      const grounded = b.pos.y <= PITCH.ballRadius + 0.06 && Math.abs(v.y) < 1.2;
      if (grounded) {
        const fs = Math.hypot(v.x, v.z);
        if (fs > 0.02) {
          const dec = TUNE.ball.rollFriction * PITCH.G * dt;
          const factor = Math.max(0, (fs - dec)) / fs;
          v.x *= factor; v.z *= factor;
        } else { v.x *= 0.5; v.z *= 0.5; }
        b.spin.x *= 0.5; b.spin.y *= 0.5; b.spin.z *= 0.5;
      }
      v.x += ax * dt; v.y += ay * dt; v.z += az * dt;
      b.pos.x += v.x * dt; b.pos.y += v.y * dt; b.pos.z += v.z * dt;

      // ground bounce
      if (b.pos.y < PITCH.ballRadius) {
        b.pos.y = PITCH.ballRadius;
        if (v.y < 0) v.y = -v.y * TUNE.ball.bounce;
        if (Math.abs(v.y) < 0.6) v.y = 0;
      }
      // players deflect the ball (players have no physical colliders in the simulation)
      for (const p of this.allPlayers()) {
        if (b.owner === p) continue;
        if (b.intendedReceiver === p) continue;          // he controls it instead
        const d = dist2(p.pos, b.pos);
        if (d > 0.55 || b.pos.y > 2.1) continue;
        const toward = (b.vel.x * (p.pos.x - b.pos.x) + b.vel.z * (p.pos.z - b.pos.z)) > 0;
        if (!toward || speed < 4) continue;
        const away = norm2({ x: b.pos.x - p.pos.x, z: b.pos.z - p.pos.z });
        v.x = away.x * Math.max(1.5, speed * 0.4);
        v.z = away.z * Math.max(1.5, speed * 0.4);
        v.y = 0.6;
        b.spin = { x: 0, y: 0, z: 0 };
        b.lastTouch = p;
      }
    }

    updatePossession(dt) {
      const b = this.ball;
      if (b.owner) {
        if (dist2(b.owner.pos, b.pos) > 3 || b.pos.y > 1.35) b.owner = null;
        return;
      }
      let best = null, bestScore = 1e9;
      for (const p of this.allPlayers()) {
        if (p.touchCooldown > 0 || p.stunTimer > 0) continue;
        if (b.intendedReceiver === p) bestScore = 1.2;
        const d = dist2(p.pos, b.pos);
        let reach = TUNE.dribble.controlRadius * (p.isGoalkeeper ? 1.6 : 1);
        if (b.intendedReceiver === p) reach *= 1.6;               // he is expecting it
        if (d > reach) continue;
        if (b.pos.y > 1.4 * (p.attrs.height / 1.8)) continue;
        let score = d;
        if (b.intendedReceiver === p) score -= 0.45;
        if (b.lastTouch === p) score -= 0.1;
        const facingDot = p.facing.x * (b.pos.x - p.pos.x) + p.facing.z * (b.pos.z - p.pos.z);
        if (facingDot < 0) score += 0.35;
        if (score < bestScore) { bestScore = score; best = p; }
      }
      if (best && b.timeSinceKick > 0.05 && !(b.intendedReceiver === best && b.timeSinceKick < 0.06)) {
        const speed = b.speed;
        const quality = best.attrs.controlQuality * (best.isGoalkeeper ? 1.25 : 1);
        const difficulty = clamp01(speed / 26) * 0.75 + clamp01(b.pos.y / 2.2) * 0.25;
        let chance = clamp01(quality * 1.35 - difficulty + 0.35);
        if (b.intendedReceiver === best) chance = clamp01(chance + 0.55);   // the pass was meant for him
        if (b.pos.y > 1.2 && b.intendedReceiver === best) chance = clamp01(chance + 0.15);
        if (Math.random() < chance) this.setOwner(best);
        else {
          const away = norm2({ x: b.pos.x - best.pos.x, z: b.pos.z - best.pos.z });
          b.vel = { x: away.x * Math.max(2.5, speed * 0.45), y: 0.8, z: away.z * Math.max(2.5, speed * 0.45) };
          b.spin = { x: 0, y: 0, z: 0 };
          b.lastTouch = best;
        }
      }
    }
    /* A pass is completed the moment a team mate touches it -- not only when he
       manages to take it under control.  Headers and volleys count too, which is
       why this is called from every kind of touch exactly once per flight. */
    noteTouchOutcome(b, p) {
      if (b.passResolved) return;
      const intent = b.intent;
      if (!['Pass', 'ThroughBall', 'Cross'].includes(intent)) return;
      const last = b.lastKicker;
      if (!last || last === p || b.timeSinceKick > 5) return;
      b.passResolved = true;
      if (last.team === p.team) {
        if (intent === 'Cross') { last.stats.crossesOk++; this.stats[p.team.index].crossesOk++; }
        else { last.stats.passesOk++; this.stats[p.team.index].passesOk++; }
        this.lastPasser[p.team.index] = last;
        this.lastPasserTime[p.team.index] = this.time;
      } else {
        this.stats[p.team.index].interceptions++;
        p.stats.interceptions++;
      }
    }
    setOwner(p) {
      const b = this.ball;
      const intentBefore = b.intent;      // remember what the ball was doing
      this.noteTouchOutcome(b, p);
      if (this.pendingOffside && this.pendingOffside.player === p && this.time - this.pendingOffside.time < 4) { this.punishOffside(); return; }
      // a first touch takes time: the better the control, the shorter it is
      const wasLoose = !b.owner;
      p.controlTimer = (wasLoose ? 0.16 : 0.06) + 0.30 * (1 - clamp01(p.attrs.controlQuality));
      b.owner = p;
      b.lastTouch = p;
      p.receiveTimer = 0; p.receivePoint = null;
      b.intent = 'DribbleTouch';
      b.intendedReceiver = null;
      p.stats.touches++;
      this.stats[p.team.index].touches++;
      b.vel.x *= 0.55; b.vel.z *= 0.55;
      this.pendingIntent = null;
      this.possessionTeam = p.team.index;
    }

    dribbleSystem(dt) {
      const b = this.ball;
      const p = b.owner;
      if (!p || p.touchCooldown > 0) return;
      if (p.isGoalkeeper && p.holdTimer > 0) return;
      if (b.timeSinceKick < 0.04) return;
      if (b.pos.y > 1.35) return;
      const sprinting = p.speed > 5.9;
      let desired = sprinting ? TUNE.dribble.sprintTouchDistance : TUNE.dribble.touchDistance;
      desired *= lerp(1.22, 0.85, p.attrs.controlQuality);
      desired *= lerp(1, 0.78, this.pressureOn(p));
      desired = clamp(desired, 0.55, 4.5);
      const d = dist2(p.pos, b.pos);
      if (b.timeSinceKick >= TUNE.dribble.touchInterval * 0.92 || d > desired * 1.45) {
        if (d > desired * 2.2) return;
        const dir = norm2(p.carryDir.x === 0 && p.carryDir.z === 0 ? p.facing : p.carryDir);
        const wantedSpeed = Math.max(p.speed * TUNE.dribble.carryTransfer, 2.2);
        let finalDist = lerp(wantedSpeed * TUNE.dribble.touchInterval, desired, 0.45);
        finalDist = clamp(finalDist, 0.5, sprinting ? 4.5 : 2.6);
        this.ballTouch(p, dir, finalDist);
      }
    }
    ballTouch(p, dir, distMeters) {
      this.noteTouchOutcome(this.ball, p);
      const b = this.ball;
      const time = TUNE.dribble.touchInterval;
      const speed = clamp(distMeters / time, 2.5, 13);
      const error = (1 - p.attrs.controlQuality) * TUNE.dribble.baseError;
      const aErr = (Math.random() * 2 - 1) * error * 14 * Math.PI / 180;
      const ca = Math.cos(aErr), sa = Math.sin(aErr);
      const dx = dir.x * ca - dir.z * sa, dz = dir.x * sa + dir.z * ca;
      b.vel = { x: dx * speed, y: 0.15, z: dz * speed };
      b.spin = { x: 0, y: -speed * 0.6, z: 0 };
      b.owner = p;
      b.timeSinceKick = 0;
      p.touchCooldown = TUNE.dribble.touchCooldown;
      p.stats.dribbles++;
      this.stats[p.team.index].dribbles++;
      if (Math.random() < 0.7) { p.stats.dribblesOk++; this.stats[p.team.index].dribblesOk++; }
    }
    knockOn(p, dir, distance) {
      const wanted = norm2(dir);
      this.ballTouch(p, wanted, clamp(distance, 3, 12));
      p.carryDir = wanted;
    }

    // ---- goalkeeping -------------------------------------------------------
    keeperSystem(dt, setPiece) {
      for (const t of this.teams) {
        const gk = t.keeper, b = this.ball, dir = t.dir, goalX = t.ownGoal.x;
        if (!gk) continue;
        if (gk.holdTimer > 0) {
          gk.holdTimer -= dt;
          gk.vel = { x: 0, z: 0 };
          gk.moveTarget = { x: gk.pos.x, z: gk.pos.z };
          gk.moveIntensity = 0;
          if (gk.holdTimer <= 0) this.keeperDistribute(gk);
          continue;
        }
        if (gk.stunTimer > 0 || setPiece) continue;

        const owner = this.ball.owner;
        const oppOwns = owner && owner.team !== t;
        const distGoal = dist2(b.pos, { x: goalX, z: 0 });
        const inBox = this.insidePenaltyArea(b.pos, t.index);
        const home = this.keeperHome(t, distGoal);

        // --- 1) shot stopping -------------------------------------------------
        let saving = false;
        if (!owner && b.speed > 4) {
          const toGoal = (goalX + dir * 0.35) - b.pos.x;
          if (b.vel.x !== 0 && Math.sign(b.vel.x) === Math.sign(toGoal)) {
            const tc = toGoal / b.vel.x;
            if (tc > 0 && tc < 1.5) {
              const cp = this.predictBall(tc);
              if (Math.abs(cp.z) < PITCH.goalWidth / 2 + 1.2 && cp.y < PITCH.goalHeight + 0.9) {
                saving = true;
                gk.moveTarget = { x: goalX + dir * 0.7, z: clamp(cp.z, -PITCH.goalWidth / 2 - 1.2, PITCH.goalWidth / 2 + 1.2) };
                gk.moveIntensity = 1;
                if (tc < 0.34 && gk.saveCooldown <= 0) this.keeperSave(gk, cp, tc);   // he gets a dive in
              }
            }
          }
        }
        if (saving) { gk.lookAt = b.pos; continue; }

        // --- 2) an opponent is carrying the ball towards the goal ------------
        if (oppOwns) {
          const dCarrier = dist2(gk.pos, owner.pos);
          const carrierGoalDist = dist2(owner.pos, { x: goalX, z: 0 });
          const mine = this.closestTeammate(owner, t) === gk;
          if ((inBox || distGoal < 26) && (dCarrier < 15 && (mine || carrierGoalDist < 18))) {
            const towardGoal = norm2({ x: goalX - owner.pos.x, z: -owner.pos.z });
            const stand = { x: owner.pos.x + owner.vel.x * 0.2 - towardGoal.x * 0.4,
                            z: owner.pos.z + owner.vel.z * 0.2 - towardGoal.z * 0.4 };
            gk.moveTarget = stand; gk.moveIntensity = 1; gk.lookAt = owner.pos;
            if (dCarrier < 1.9 && gk.saveCooldown <= 0) this.keeperSmother(gk, owner, inBox);
            continue;
          }
        }

        // --- 3) a loose ball in the box ---------------------------------------
        if (!owner && inBox && b.pos.y < 2.6 && this.closestPlayer(b.pos) === gk) {
          gk.moveTarget = { x: b.pos.x, z: b.pos.z }; gk.moveIntensity = 1; gk.lookAt = b.pos;
          if (dist2(gk.pos, b.pos) < 1.5 && b.pos.y < 2.3) {
            this.setOwner(gk);
            gk.holdTimer = 0.55;
            this.log('دروازه‌بان توپ را گرفت / Keeper claims the ball');
          }
          continue;
        }

        // --- 4) normal positioning -------------------------------------------
        gk.moveTarget = home; gk.moveIntensity = dist2(gk.pos, home) > 5 ? 0.95 : 0.6; gk.lookAt = b.pos;
        gk.carryDir = norm2({ x: home.x - gk.pos.x, z: home.z - gk.pos.z });
      }
    }

    keeperHome(t, distGoal) {
      const goal = t.ownGoal, dir = t.dir;
      const ball = this.ball.pos;
      const depth = distGoal < 14 ? 1.0 : distGoal < 30 ? lerp(1.0, 4.5, (distGoal - 14) / 16) : lerp(4.5, 10, clamp01((distGoal - 30) / 45));
      const toBall = norm2({ x: ball.x - goal.x, z: ball.z - goal.z });
      const pos = { x: goal.x + toBall.x * depth, z: goal.z + toBall.z * depth * 0.55 };
      pos.z = clamp(pos.z, -(PITCH.goalWidth / 2 + 5), PITCH.goalWidth / 2 + 5);
      const minDepth = goal.x + dir * 0.45;
      pos.x = dir > 0 ? Math.max(pos.x, minDepth) : Math.min(pos.x, minDepth);
      return pos;
    }

    keeperSave(gk, crossPoint, tc) {
      const b = this.ball;
      gk.saveCooldown = 0.55;
      const dz = Math.abs(crossPoint.z - gk.pos.z);
      const dy = Math.max(0, crossPoint.y - (gk.headHeight - 0.75));
      const reach = (0.62 + (gk.attrs.height - 1.8) * 1.5) * (0.85 + 0.35 * gk.attrs.agility / 99);
      const dist = Math.hypot(dz, dy);
      let chance = clamp01(0.92 - (dist / (reach + 0.7)) * 1.0);
      chance *= lerp(0.5, 0.98, clamp01(gk.attrs.controlQuality / 0.9));
      chance *= lerp(1, 0.72, clamp01(b.speed / 34));
      if (Math.random() > chance) return;
      this.stats[gk.team.index].saves = (this.stats[gk.team.index].saves || 0) + 1;
      const catchIt = Math.random() < clamp01(0.45 + gk.attrs.controlQuality * 0.45 - (b.speed > 22 ? 0.25 : 0));
      if (catchIt) {
        this.setOwner(gk);
        gk.holdTimer = 1.1;
        this.log('مهار / Save by ' + gk.attrs.name);
      } else {
        const away = norm2({ x: -gk.team.dir, z: Math.sign(b.vel.z || (Math.random() - 0.5)) * 1.1 });
        this.applyKick(b, { x: away.x * Math.max(5, b.speed * 0.35), y: 1.4, z: away.z * Math.max(5, b.speed * 0.35) }, { x: 0, y: 0, z: 0 }, gk, 'Clearance', null);
        this.log('دفع توپ / Parried by ' + gk.attrs.name);
      }
      gk.stunTimer = catchIt ? 0 : 0.35;
    }

    /* inside the six yard box the keeper's hands win almost every time: it must
       be very hard to simply walk the ball into the net */
    keeperSmother(gk, carrier, inBox) {
      gk.saveCooldown = 0.75;
      const inSixYard = dist2(carrier.pos, { x: gk.team.ownGoal.x, z: 0 }) < 6.5;
      const atk = (gk.attrs.tackleQuality + gk.attrs.controlQuality) * 0.5;
      const def = carrier.attrs.controlQuality * 0.55 + clamp01(carrier.speed / 9) * 0.35;
      let chance = clamp01(0.42 + (atk - def) * 1.1);
      if (inSixYard) chance = clamp01(chance + 0.42);
      if (Math.random() < chance) {
        this.setOwner(gk);
        gk.holdTimer = 1.2;
        carrier.stunTimer = 0.5;
        this.log('دروازه‌بان توپ را جمع کرد / Keeper smothers at the feet of ' + carrier.attrs.name);
      } else if (Math.random() < 0.3) {
        this.stats[gk.team.index].fouls++;
        this.log('خطا / Foul by the keeper on ' + carrier.attrs.name);
        this.freeKick(carrier.team.index, this.ball.pos);
        gk.stunTimer = 0.5;
      } else {
        // the ball squirms loose in the scramble instead of a free run at goal
        carrier.touchCooldown = 0.25;
        carrier.stunTimer = 0.2;
        const away = rotate2(norm2({ x: gk.pos.x - carrier.pos.x, z: gk.pos.z - carrier.pos.z }), rnd(-0.8, 0.8));
        this.applyKick(this.ball, { x: away.x * rnd(4, 9), y: 1.0, z: away.z * rnd(4, 9) }, { x: 0, y: 0, z: 0 }, gk, 'Clearance', null);
        gk.stunTimer = 0.45;
      }
    }

    keeperDistribute(gk) {
      const t = gk.team;
      const target = this.bestForwardTarget(t, gk.pos);
      const long = dist2(gk.pos, target) > 26;
      this.kickPass(gk, target, long ? 'Lofted' : 'Short', null);
      this.log('شروع مجدد / Keeper restarts play');
    }

    closestTeammate(p, team) {
      let best = null, bd = 1e9;
      for (const m of team.players) {
        if (m === p) continue;
        const d = dist2(m.pos, p.pos);
        if (d < bd) { bd = d; best = m; }
      }
      return best;
    }
    closestPlayer(pos) {
      let best = null, bd = 1e9;
      for (const m of this.allPlayers()) {
        const d = dist2(m.pos, pos);
        if (d < bd) { bd = d; best = m; }
      }
      return best;
    }

    // ---- kicking -----------------------------------------------------------
    passSpeed(d) {
      if (d < 12) return lerp(9, TUNE.pass.short, d / 12);
      if (d < 26) return lerp(TUNE.pass.short, TUNE.pass.medium, (d - 12) / 14);
      return lerp(TUNE.pass.medium, TUNE.pass.long, clamp01((d - 26) / 25));
    }
    errorDegrees(base, quality, distance, pressure, fatigue) {
      const dist = clamp01((distance - 6) / 39);
      return base * 62 * (1 - clamp01(quality)) * (0.55 + dist * 1.15) * (1 + pressure * 1.05) * (1 + fatigue * 0.5);
    }
    kickPass(p, targetPoint, type, receiver) {
      const b = this.ball;
      const from = { x: b.pos.x, y: b.pos.y, z: b.pos.z };
      let distance = Math.hypot(targetPoint.x - from.x, targetPoint.z - from.z);
      let speed = type === 'ThroughBall' ? TUNE.pass.through : this.passSpeed(distance);
      // aim where the receiver will BE, not where he is now
      let aim = receiver
        ? this.meetPoint(receiver, from, speed)
        : { x: targetPoint.x, y: 0.15, z: targetPoint.z };
      if (type === 'ThroughBall') { aim.x = targetPoint.x; aim.z = targetPoint.z; aim.y = 0.15; }
      distance = Math.hypot(aim.x - from.x, aim.z - from.z);
      speed = type === 'ThroughBall' ? TUNE.pass.through : this.passSpeed(distance);
      let loft = type === 'Lofted' || distance > 32;
      if (receiver && distance < 32) aim.y = 0.15;
      const pressure = this.pressureOn(p);
      let errDeg = this.errorDegrees(TUNE.pass.baseError, p.attrs.passQuality, distance, pressure, 1 - p.stamina / 100);
      if (loft) errDeg *= 0.8;
      const dir = rotate2(norm2({ x: aim.x - from.x, z: aim.z - from.z }), (Math.random() + Math.random() - 1) * errDeg * Math.PI / 180);
      speed *= 1 + (Math.random() + Math.random() - 1) * 0.06 * (1.2 - p.attrs.passQuality);
      speed = Math.max(6, speed);
      const style = loft ? 'lofted' : (distance > 18 || type === 'ThroughBall' ? 'driven' : 'ground');
      const launch = this.solveKick(from, { x: aim.x, y: aim.y, z: aim.z }, style);
      this.applyKick(b, launch, { x: 0, y: -Math.hypot(launch.x, launch.z) * 0.25, z: 0 }, p,
                     type === 'ThroughBall' ? 'ThroughBall' : 'Pass', receiver);
      if (receiver) { receiver.receivePoint = { x: aim.x, z: aim.z }; receiver.receiveTimer = 2.6; }
      p.stats.passes++; this.stats[p.team.index].passes++;
      this.pendingIntent = type === 'ThroughBall' ? 'ThroughBall' : 'Pass';
    }
    kickShot(p, aim, power) {
      const b = this.ball;
      const from = { x: b.pos.x, y: b.pos.y, z: b.pos.z };
      const speed = lerp(TUNE.shot.min, TUNE.shot.max, clamp01(power)) * (0.9 + 0.2 * (p.attrs.finishing / 99));
      const distance = Math.hypot(aim.x - from.x, aim.z - from.z);
      let errDeg = this.errorDegrees(TUNE.shot.baseError, p.attrs.shotQuality, distance, this.pressureOn(p), 1 - p.stamina / 100);
      errDeg *= lerp(1, 1.7, clamp01((distance - 14) / 16));
      const dir = rotate2(norm2({ x: aim.x - from.x, z: aim.z - from.z }), (Math.random() + Math.random() - 1) * errDeg * Math.PI / 180);
      let v = this.solveKick(from, { x: from.x + dir.x * distance, y: aim.y, z: from.z + dir.z * distance }, 'driven');
      if (v) { const m = Math.hypot(v.x, v.z) || 1; const boost = clamp(speed / m, 0.6, 2.2); v = { x: v.x * boost, y: v.y * boost, z: v.z * boost }; }
      this.applyKick(b, v, { x: 0, y: -8 * (0.5 + Math.random()), z: 0 }, p, 'Shot', null);
      p.stats.shots++; this.stats[p.team.index].shots++;
      const onTarget = this.shotOnTarget(from, v, p.team.index);
      if (onTarget) this.stats[p.team.index].onTarget++;
      this.pendingIntent = 'Shot';
      this.lastShot = { shooter: p, onTarget, time: this.time };
    }
    crossExecute(p, useTargets) {
      const aim = this.findCrossTarget(p);
      const b = this.ball;
      const from = { x: b.pos.x, y: b.pos.y, z: b.pos.z };
      const target = aim ? aim.point : { x: p.team.attackGoal.x - p.team.dir * 8, y: 0.4, z: 0 };
      const distance = Math.hypot(target.x - from.x, target.z - from.z);
      const errDeg = this.errorDegrees(0.11, p.attrs.crossQuality, distance, this.pressureOn(p), 1 - p.stamina / 100) * 0.85;
      const dir = rotate2(norm2({ x: target.x - from.x, z: target.z - from.z }), (Math.random() + Math.random() - 1) * errDeg * Math.PI / 180);
      const loft = aim ? aim.lofted : true;
      const aimPoint = { x: from.x + dir.x * distance, y: Math.max(1.1, target.y), z: from.z + dir.z * distance };
      const v = this.solveKick(from, aimPoint, loft ? 'lofted' : 'driven');
      const curlSign = -Math.sign(p.pos.z || 1);
      this.applyKick(b, v, { x: 0, y: curlSign * TUNE.cross.curl * 55, z: 0 }, p, 'Cross', null);
      p.stats.crosses++; this.stats[p.team.index].crosses++;
      this.pendingIntent = 'Cross';
      this.lastCross = { from: p, time: this.time, point: target };
    }
    /* a clearance is aimed at a SPOT on the pitch, not in a direction: a
       defender hacks it upfield towards the flank so it stays in play */
    kickClear(p, dir, power) {
      const b = this.ball;
      const team = p.team;
      const upfield = dist2({ x: b.pos.x, z: b.pos.z }, team.attackGoal) > 55 ? 34 : 42;
      const lateral = this.nearestTouchline(b.pos.z) * 0.35;
      let target = { x: b.pos.x + team.dir * upfield * lerp(0.75, 1.05, clamp01(power)), y: 0, z: b.pos.z + lateral };
      target = this.clampInside(target, 4);
      const from = { x: b.pos.x, y: b.pos.y, z: b.pos.z };
      const errDeg = this.errorDegrees(0.10, p.attrs.tackleQuality * 0.7 + 0.3, 30, this.pressureOn(p), 1 - p.stamina / 100) * 0.7;
      const d = rotate2(norm2({ x: target.x - from.x, z: target.z - from.z }), (Math.random() + Math.random() - 1) * errDeg * Math.PI / 180);
      const dist = Math.max(12, Math.hypot(target.x - from.x, target.z - from.z));
      const v = this.solveKick(from, { x: from.x + d.x * dist, y: 0.2, z: from.z + d.z * dist }, 'lofted');
      this.applyKick(b, v, { x: 0, y: 0, z: 0 }, p, 'Clearance', null);
      this.pendingIntent = 'Clearance';
    }

    /* helpers: keep a target point on the pitch, and the near touchline side */
    clampInside(pt, margin) {
      return { x: clamp(pt.x, -PITCH.halfLength + margin, PITCH.halfLength - margin),
               y: pt.y || 0,
               z: clamp(pt.z, -PITCH.halfWidth + margin, PITCH.halfWidth - margin) };
    }
    nearestTouchline(z) { return z >= 0 ? -1 : 1; }
    restartKick(p, targetPoint, lofted, speed, kind, receiver) {
      const b = this.ball;
      const from = { x: b.pos.x, y: b.pos.y, z: b.pos.z };
      const target = this.clampInside({ x: targetPoint.x, y: Math.max(0.15, targetPoint.y || 0), z: targetPoint.z }, 1.5);
      const dist = dist2(from, target);
      const v = this.solveKick(from, target, lofted ? 'lofted' : 'ground');
      this.applyKick(b, v, { x: 0, y: 0, z: 0 }, p, kind || 'Pass', receiver || null);
      this.pendingIntent = (kind === 'KickOff' || kind === 'GoalKick' || kind === 'FreeKick') ? 'Pass' : (kind || 'Pass');
      if (receiver) this.markOffsideRisk(p, receiver);
    }
    /* Integrate a flight with the same physics the ball uses, and return where
       it ends up: used to solve how hard a kick has to be. */
    simulateFlight(from, vel, maxT) {
      const dragK = TUNE.ball.airDrag / TUNE.ball.mass;
      let px = from.x, py = from.y, pz = from.z;
      let vx = vel.x, vy = vel.y, vz = vel.z;
      const dt = 1 / 24;
      let bounces = 0, settled = 0;
      for (let t = 0; t < maxT; t += dt) {
        const sp = Math.hypot(vx, vy, vz);
        if (sp > 0.01) {
          const k = dragK * sp * dt;
          vx -= vx * k; vy -= vy * k; vz -= vz * k;
        }
        vy -= PITCH.G * dt;
        px += vx * dt; py += vy * dt; pz += vz * dt;
        if (py < PITCH.ballRadius) {
          py = PITCH.ballRadius;
          if (vy < 0) { vy = -vy * TUNE.ball.bounce; bounces++; }
          if (Math.abs(vy) < 0.7) vy = 0;
          // rolling friction once it is on the ground
          const fs = Math.hypot(vx, vz);
          if (fs > 0.02) {
            const dec = TUNE.ball.rollFriction * PITCH.G * dt;
            const f = Math.max(0, fs - dec) / fs;
            vx *= f; vz *= f;
          }
        }
        if (bounces > 0 && Math.hypot(vx, vy, vz) < 1.2) { settled++; if (settled > 4) break; }
      }
      return { x: px, y: py, z: pz };
    }

    /* The kick: pick the launch angle for the kind of ball we want, then solve
       the speed so it arrives at the target.  ground = pass, driven = hard pass
       or shot, lofted = cross / clearance / long ball. */
    solveKick(from, to, style, power) {
      const targetDist = Math.max(0.5, Math.hypot(to.x - from.x, to.z - from.z));
      const dir = norm2({ x: to.x - from.x, z: to.z - from.z });
      let angleDeg;
      if (style === 'driven') angleDeg = targetDist > 24 ? 11 : 7;
      else if (style === 'lofted') angleDeg = clamp(18 + targetDist * 0.55, 22, 42);
      else angleDeg = targetDist > 26 ? 8 : targetDist > 14 ? 5.5 : 3.5;
      const a = angleDeg * Math.PI / 180;
      const target = { x: to.x, y: Math.max(PITCH.ballRadius, to.y || 0), z: to.z };
      let lo = 5, hi = 38;
      let best = null, bestErr = 1e9;
      for (let i = 0; i < 14; i++) {
        const v = (lo + hi) * 0.5;
        const vel = { x: dir.x * Math.cos(a) * v, y: Math.sin(a) * v, z: dir.z * Math.cos(a) * v };
        const land = this.simulateFlight(from, vel, 5.0);
        const err = dist2(land, target);
        if (err < bestErr) { bestErr = err; best = vel; }
        if (dist2(land, { x: from.x, z: from.z }) < targetDist) lo = v; else hi = v;
      }
      if (power && best) {
        const m = Math.hypot(best.x, best.z) || 1;
        best = { x: best.x * power, y: best.y * power, z: best.z * power };
      }
      return best;
    }

    /* where a moving player and the ball can actually meet */
    meetPoint(receiver, from, speed) {
      let t = dist2(from, receiver.pos) / Math.max(6, speed);
      let pt = { x: receiver.pos.x, z: receiver.pos.z };
      for (let i = 0; i < 4; i++) {
        pt = { x: receiver.pos.x + receiver.vel.x * t, z: receiver.pos.z + receiver.vel.z * t };
        t = dist2(from, pt) / Math.max(6, speed);
      }
      return { x: pt.x, y: 0.15, z: pt.z };
    }
    applyKick(b, velocity, spin, kicker, intent, receiver) {
      b.vel = velocity; b.spin = spin; b.owner = null;
      b.lastKicker = kicker; b.lastTouch = kicker; b.intent = intent; b.intendedReceiver = receiver; b.timeSinceKick = 0;
      b.passResolved = false;
      kicker.touchCooldown = TUNE.dribble.touchCooldown;
      kicker.stats.touches++; this.stats[kicker.team.index].touches++;
    }

    // ---- headers -----------------------------------------------------------
    headerSystem(dt) {
      const b = this.ball;
      if (b.owner || b.pos.y < TUNE.header.minBallHeight * 0.75) {
        for (const p of this.allPlayers()) p.aerialTimer = 0;
        return;
      }
      // who can reach the ball in time?
      for (const p of this.allPlayers()) {
        if (p.isGoalkeeper || p.stunTimer > 0) continue;
        const tArrive = timeToHeight(b, Math.max(TUNE.header.minBallHeight, p.headHeight * 0.92));
        if (tArrive < 0 || tArrive > 2.4) continue;
        const bp = this.predictBall(tArrive);
        const runTime = dist2(p.pos, bp) / Math.max(2, p.attrs.sprintSpeed * 0.95);
        if (runTime > tArrive + 0.32) { p.aerialTimer = 0; continue; }
        p.aerialTimer = tArrive + 0.35;
        p.aerialPoint = bp;
      }
      // contact resolution
      let best = null, bestScore = -1e9;
      for (const p of this.allPlayers()) {
        if (p.isGoalkeeper || p.stunTimer > 0 || p.touchCooldown > 0) continue;
        const dy = b.pos.y - p.headHeight;
        if (dy < -0.45 || dy > 0.75) continue;
        if (dist2(p.pos, b.pos) > TUNE.header.contactRadius + 0.35) continue;
        if (b.pos.y < TUNE.header.minBallHeight + 0.15) continue;    // really a header, not a shin
        if (b.vel.y > 2.0) continue;                                 // only when it is coming down
        if (this.time - this.lastHeaderTime < 0.4) continue;
        const score = p.attrs.headerQuality * 3 + (p.aerialTimer > 0 ? 0.9 : 0) - Math.abs(dy) * 1.2 - dist2(p.pos, b.pos) * 0.6 + Math.random() * 0.35;
        if (score > bestScore) { bestScore = score; best = p; }
      }
      if (!best) return;
      this.lastHeaderTime = this.time;
      this.executeHeader(best);
    }
    executeHeader(p) {
      this.noteTouchOutcome(this.ball, p);
      const b = this.ball;
      const inOppBox = this.insidePenaltyArea(b.pos, 1 - p.team.index);
      const inOwnBox = this.insidePenaltyArea(b.pos, p.team.index);
      let dir, power;
      const quality = p.attrs.headerQuality;
      if (inOppBox && !inOwnBox) {
        const goal = p.team.attackGoal;
        const side = Math.random() < 0.5 ? -1 : 1;
        const aim = { x: goal.x, y: lerp(0.6, 1.9, Math.random()), z: side * lerp(1.6, 3.2, Math.random()) };
        dir = norm2({ x: aim.x - b.pos.x, z: aim.z - b.pos.z });
        power = lerp(8, TUNE.header.headerPower, quality) * lerp(0.8, 1.15, clamp01(p.speed / 6));
      } else if (inOwnBox) {
        const away = norm2({ x: b.pos.x - p.team.ownGoal.x, z: -b.pos.z });
        const lateral = Math.sign(b.pos.z || (Math.random() < 0.5 ? -1 : 1));
        dir = norm2({ x: away.x * 0.6, z: away.z * 0.6 + lateral * 0.75 });
        power = TUNE.header.clearancePower * (0.75 + 0.35 * quality);
      } else {
        const mate = this.bestKnockDownTarget(p);
        if (mate) { dir = norm2({ x: mate.pos.x + mate.vel.x * 0.4 - b.pos.x, z: mate.pos.z + mate.vel.z * 0.4 - b.pos.z }); power = 7 + 5 * quality; }
        else { dir = norm2({ x: p.team.attackGoal.x - b.pos.x, z: -b.pos.z }); power = 10 + 6 * quality; }
      }
      const errDeg = (1 - quality) * 26 + this.pressureOn(p) * 6;
      const d = rotate2(dir, (Math.random() + Math.random() - 1) * errDeg * Math.PI / 180);
      const up = inOwnBox ? 0.55 : 0.25;
      const v = { x: d.x * Math.cos(up) * power, y: Math.sin(up) * power, z: d.z * Math.cos(up) * power };
      this.applyKick(b, v, { x: 0, y: 0, z: 0 }, p, inOwnBox ? 'Clearance' : 'Cross', null);
      p.stats.headers++; this.stats[p.team.index].headers++;
      p.touchCooldown = 0.35; p.aerialTimer = 0;
      this.pendingIntent = 'Cross';
      if (inOppBox && Math.hypot(v.x, v.z) > 6) this.log('ضربه سر / Header by ' + p.attrs.name);
    }
    bestKnockDownTarget(p) {
      let best = null, bs = -1e9;
      for (const m of p.team.players) {
        if (m === p) continue;
        const d = dist2(m.pos, p.pos);
        if (d > 22) continue;
        const s = -d * 0.1 + m.attrs.controlQuality * 1.2 + this.nearestOpponentDistance(m, 10) * 0.15;
        if (s > bs) { bs = s; best = m; }
      }
      return best;
    }

    // ---- tackling / interceptions -------------------------------------------
    tackleSystem(dt) {
      const b = this.ball;
      if (b.owner) {
        const carrier = b.owner;
        if (carrier.isGoalkeeper && carrier.holdTimer > 0) return;
        const defTeam = this.teams[1 - carrier.team.index];
        for (const d of defTeam.players) {
          if (d.isGoalkeeper || d.tackleCooldown > 0 || d.stunTimer > 0) continue;
          // ---- roles: only the man who has committed to the ball dives in ----
          // Everybody else jockeys, holds his shape and waits for the ball to
          // come to him.  This is why the whole team no longer piles in.
          const committed = d === defTeam.presser || d.isPresser || d.isCover ||
                            defTeam.chasers.includes(d) || d.markTarget === carrier;
          if (!committed) continue;
          // a tackle is aimed at the MAN, not at the ball: the ball is pushed
          // a couple of metres ahead of the dribbler by every touch
          const dd = Math.min(dist2(d.pos, b.pos), dist2(d.pos, carrier.pos));
          if (dd > TUNE.dribble.tackleRadius * 1.9) continue;
          d.tackleCooldown = 1.1;
          const attack = d.attrs.tackleQuality * 1.15;
          const defence = carrier.attrs.controlQuality * 0.95 + (carrier.speed > 5 ? 0.14 : 0);
          const goalSide = dot(norm2({ x: d.team.ownGoal.x - d.pos.x, z: -d.pos.z }), norm2({ x: carrier.pos.x - d.pos.x, z: carrier.pos.z - d.pos.z })) > 0.3 ? 0.12 : 0;
          const chance = clamp01(TUNE.defend.tackleBaseSuccess + (attack - defence) * 0.55 + goalSide);
          d.stats.tackles++; this.stats[d.team.index].tackles++;
          if (Math.random() < chance) {
            d.stats.tacklesOk++; this.stats[d.team.index].tacklesOk++;
            const away = norm2({ x: b.pos.x - carrier.pos.x, z: b.pos.z - carrier.pos.z });
            if (Math.random() < 0.5) { this.setOwner(d); }
            else {
              this.applyKick(b, { x: away.x * rnd(4, 9), y: 0.4, z: away.z * rnd(4, 9) }, { x:0,y:0,z:0 }, d, 'Clearance', null);
            }
            carrier.stunTimer = 0.35;
            carrier.vel = { x: 0, z: 0 };
            this.log('تکل / Tackle by ' + d.attrs.name);
          } else if (Math.random() < TUNE.defend.foulChance) {
            this.stats[d.team.index].fouls++;
            this.log('خطا / Foul by ' + d.attrs.name);
            this.freeKick(carrier.team.index, b.pos);
            return;
          } else d.tackleCooldown = 2.1;   // beaten: back off before trying again
        }
      }
    }
    interceptionSystem(dt) {
      const b = this.ball;
      if (b.owner) return;
      const speed = b.speed;
      if (speed < 3.5) return;
      if (!['Pass','ThroughBall','Cross','Shot'].includes(b.intent)) return;
      const vdir = norm2({ x: b.vel.x, z: b.vel.z });
      for (const d of this.allPlayers()) {
        if (d.tackleCooldown > 0 || d.stunTimer > 0) continue;
        if (b.lastKicker && d.team === b.lastKicker.team) continue;
        if (b.pos.y > 2.3) continue;
        const dist = dist2(d.pos, b.pos);
        const reach = 1.25 + (d.attrs.height - 1.8) * 0.6;
        if (dist > reach) continue;
        if (dot(norm2({ x: d.pos.x - b.pos.x, z: d.pos.z - b.pos.z }), vdir) < 0.25) continue;
        const quality = d.attrs.controlQuality * 0.6 + d.attrs.positioning / 99 * 0.4;
        const difficulty = clamp01(speed / 26);
        const block = b.intent === 'Shot';
        let chance = block ? 0.55 * quality : 0.85 * quality * (1.15 - difficulty);
        chance *= clamp01(1.25 - dist / reach * 0.6);
        if (Math.random() < chance * dt * 0.32) {
          this.stats[d.team.index].interceptions++;
          d.stats.interceptions++;
          if (d.attrs.controlQuality * (1.1 - difficulty) > 0.55 && Math.random() < 0.6) this.setOwner(d);
          else {
            const away = rotate2(norm2({ x: b.pos.x - d.pos.x, z: b.pos.z - d.pos.z }), rnd(-0.9, 0.9));
            this.applyKick(b, { x: away.x * Math.max(3, speed * 0.35), y: 0.7, z: away.z * Math.max(3, speed * 0.35) }, { x:0,y:0,z:0 }, d, 'Clearance', null);
          }
          d.tackleCooldown = 0.6;
          this.log((block ? 'بلاک / Block by ' : 'قطع توپ / Interception by ') + d.attrs.name);
        }
      }
    }
    freeKick(team, where) {
      const pos = { x: clamp(where.x, -PITCH.halfLength + 1, PITCH.halfLength - 1), y: PITCH.ballRadius, z: clamp(where.z, -PITCH.halfWidth + 0.5, PITCH.halfWidth - 0.5) };
      this.ball.pos = pos; this.ball.vel = { x: 0, y: 0, z: 0 }; this.ball.owner = null;
      this.restart = { type: 'FreeKick', team, timer: 1.0, pos };
      this.state = 'Restart';
      this.positionForRestart(pos, team, 9.15);
    }

    takeRestart() {
      const r = this.restart;
      const team = this.teams[r.team];
      const taker = r.type === 'GoalKick' ? team.keeper : this.nearestTaker(team, r.pos);
      if (taker) {
        taker.pos.x = r.pos.x - team.dir * 0.8;
        taker.pos.z = r.pos.z;
        taker.vel = { x: 0, z: 0 };
        taker.faceTo(r, team);
      }
      this.ball.owner = null;
      this.ball.timeSinceKick = 0;

      if (r.type === 'Corner') {
        this.crossExecute(taker, true);
      } else if (r.type === 'ThrowIn') {
        this.takeThrowIn(taker);
      } else if (r.type === 'KickOff') {
        this.takeKickOff(taker, team);
      } else if (r.type === 'GoalKick') {
        this.takeGoalKick(taker, team, r.pos);
      } else {
        const target = this.bestForwardTarget(team, r.pos);
        this.restartKick(taker, target, false, 0, 'FreeKick');
      }
      this.state = 'Play';
    }

    /* a kick off is a short pass to the nearest teammate, exactly like real life */
    takeKickOff(taker, team) {
      let best = null, bd = 1e9;
      for (const m of team.players) {
        if (m === taker || m.isGoalkeeper) continue;
        const d = dist2(taker.pos, m.pos);
        if (d < 4) continue;
        if (d < bd) { bd = d; best = m; }
      }
      const target = best ? { x: best.pos.x + best.vel.x * 0.25, y: 0, z: best.pos.z + best.vel.z * 0.25 }
                          : { x: taker.pos.x - team.dir * 12, y: 0, z: taker.pos.z };
      this.restartKick(taker, this.clampInside(target, 3), false, 0, 'KickOff', best);
    }

    /* the keeper plays it out from the back to a defender or a midfielder */
    takeGoalKick(taker, team, where) {
      let best = null, bs = -1e9;
      for (const m of team.players) {
        if (m === taker) continue;
        const d = dist2(taker.pos, m.pos);
        if (d < 8 || d > 46) continue;
        const room = this.nearestOpponentDistance(m, 16);
        const gain = this.attackProgress(m.pos, team.index) * 5;
        const score = room * 1.1 - d * 0.12 + gain + (m.slot.role === 'CB' || m.slot.role === 'LB' || m.slot.role === 'RB' ? 2.5 : 0);
        if (score > bs) { bs = score; best = m; }
      }
      const target = best ? { x: best.pos.x + best.vel.x * 0.4, y: 0, z: best.pos.z + best.vel.z * 0.4 }
                          : { x: taker.pos.x + team.dir * 26, y: 0, z: taker.pos.z * 0.4 };
      const dist = dist2(taker.pos, target);
      this.restartKick(taker, this.clampInside(target, 4), dist > 26, 0, 'GoalKick', best);
    }

    /* a throw in goes to a teammate standing 5-22 m away INSIDE the pitch, with a
       proper arc so it lands at his feet — not a flat rocket out of play */
    takeThrowIn(taker) {
      const t = taker.team, b = this.ball;
      const side = Math.sign(b.pos.z) || 1;
      let best = null, bs = -1e9;
      for (const m of t.players) {
        if (m === taker) continue;
        const d = dist2(b.pos, m.pos);
        if (d < 4 || d > 22) continue;
        if (Math.sign(m.pos.z) !== side) continue;
        const room = this.nearestOpponentDistance(m, 14);
        const gain = this.attackProgress(m.pos, t.index) * 6;
        const score = room * 0.9 - d * 0.22 + gain + (m.slot.role === 'ST' || m.slot.hw > 0.6 ? 1.2 : 0);
        if (score > bs) { bs = score; best = m; }
      }
      let target = best ? { x: best.pos.x + best.vel.x * 0.3, y: 0.1, z: best.pos.z + best.vel.z * 0.3 }
                        : { x: b.pos.x + t.dir * 12, y: 0.1, z: b.pos.z - side * 8 };
      target = this.clampInside(target, 2.5);
      const from = { x: b.pos.x, y: b.pos.y, z: b.pos.z };
      const dist = dist2(from, target);
      const v = this.solveKick(from, target, dist > 12 ? 'lofted' : 'ground');
      this.applyKick(b, v, { x: 0, y: 0, z: 0 }, taker, 'ThrowIn', best || null);
      this.pendingIntent = 'ThrowIn';
      this.markOffsideRisk(taker, best);
    }

    nearestTaker(team, pos) {
      let best = null, bd = 1e9;
      for (const p of team.players) {
        if (p === team.keeper) continue;
        const d = dist2(p.pos, pos) - (['LB','RB','LW','RW'].includes(p.slot.role) ? 3 : 0);
        if (d < bd) { bd = d; best = p; }
      }
      return best || team.keeper;
    }
    bestForwardTarget(team, from) {
      let best = null, bs = -1e9;
      for (const p of team.players) {
        if (p === team.keeper) continue;
        const d = dist2(from, p.pos);
        if (d < 6 || d > 55) continue;
        const s = this.nearestOpponentDistance(p, 14) * 0.4 + this.attackProgress(p.pos, team.index) * 8 - d * 0.05;
        if (s > bs) { bs = s; best = p; }
      }
      if (best) return best.pos;
      return { x: from.x + team.dir * 22, z: rnd(-14, 14) };
    }

    // ---- rules --------------------------------------------------------------
    checkRules() {
      const b = this.ball;
      if (b.owner) return;
      // goal?
      for (let d = 0; d < 2; d++) {
        const lineX = this.ownGoal(d).x;
        const dir = this.attackDir(d);
        const crossed = dir > 0 ? b.pos.x < lineX + PITCH.ballRadius * 0.4 : b.pos.x > lineX - PITCH.ballRadius * 0.4;
        if (crossed && Math.abs(b.pos.z) < PITCH.goalWidth / 2 && b.pos.y < PITCH.goalHeight) { this.goal(1 - d); return; }
      }
      if (Math.abs(b.pos.z) > PITCH.halfWidth + PITCH.ballRadius * 0.6) {
        const last = b.lastTouch ? b.lastTouch.team.index : 0;
        this.restartThrow(1 - last, b.pos);
        return;
      }
      if (Math.abs(b.pos.x) > PITCH.halfLength + PITCH.ballRadius * 0.6) {
        const last = b.lastTouch ? b.lastTouch.team.index : 0;
        const defending = this.attackDir(0) > 0 ? (b.pos.x < 0 ? 0 : 1) : (b.pos.x < 0 ? 1 : 0);
        if (last === defending) this.restartCorner(1 - defending, b.pos);
        else this.restartGoalKick(defending, b.pos);
      }
      // offside is handled by offsideSystem() right after this
    }
    goal(team) {
      this.score[team]++;
      const scorer = this.ball.lastTouch;
      let assist = null;
      if (scorer && scorer.team.index === team) {
        if (this.pendingIntent !== 'Shot') { scorer.stats.shots++; this.stats[team].shots++; this.stats[team].onTarget++; }
        scorer.stats.goals++;
        const a = this.lastPasser[team];
        if (a && a !== scorer && this.time - this.lastPasserTime[team] < 12) { assist = a; a.stats.assists++; }
      }
      this.stats[team].goals++;
      this.log('⚽ گل / GOAL ' + team + ' — ' + (scorer ? scorer.attrs.name : '?') + (assist ? ' (پاس ' + assist.attrs.name + ')' : ''));
      this.lastGoal = { team, scorer, assist, minute: Math.floor(this.minute()) };
      this.pendingKickoff = 1 - team;
      this.state = 'Goal';
      this.goalCelebration = 2.5;
      this.placedKickoffLater = true;
    }

    /* which players can reach the ball in the air, and when — this is what sends
       attackers into the box for a cross instead of watching it fly past */
    updateBallFlight(dt) {
      const b = this.ball;
      if (b.owner || b.pos.y < TUNE.header.minBallHeight * 0.75) {
        for (const p of this.allPlayers()) if (p.aerialTimer < 0.05) p.aerialTimer = 0;
        return;
      }
      let best = 1e9;
      for (const p of this.allPlayers()) {
        if (p.isGoalkeeper || p.stunTimer > 0) continue;
        const targetH = Math.max(TUNE.header.minBallHeight, p.headHeight * 0.92);
        const tArr = timeToHeight(b, targetH);
        if (tArr < 0 || tArr > 2.6) { if (p.aerialTimer < 0.05) p.aerialTimer = 0; continue; }
        const bp = this.predictBall(tArr);
        const run = dist2(p.pos, bp);
        const arrive = run / Math.max(2, p.attrs.sprintSpeed * (0.78 + 0.22 * p.attrs.acceleration / 99));
        if (arrive > tArr + 0.40) { if (p.aerialTimer < 0.05) p.aerialTimer = 0; continue; }
        p.aerialTimer = tArr + 0.30;
        p.aerialPoint = bp;
        p.aerialScore = arrive + run * 0.03;
        if (p.aerialScore < best) best = p.aerialScore;
      }
      for (const p of this.allPlayers())
        if (p.aerialTimer > 0 && p.aerialScore > best + 0.55) p.aerialTimer = 0;
    }

    /* offside is judged the moment the pass is played, punished on the touch */
    offsideSystem(dt) {
      if (!TUNE.match.offside) return;
      const o = this.pendingOffside;
      if (!o) return;
      if (this.time - o.time > 4) { this.pendingOffside = null; return; }
      if (this.ball.owner === o.player) this.punishOffside();
    }
    markOffsideRisk(passer, receiver) {
      if (!receiver) return;
      const t = receiver.team;
      const limit = t.offsideLimitX - t.dir * TUNE.match.offsideMargin;
      const beyond = t.dir > 0 ? receiver.pos.x > limit : receiver.pos.x < limit;
      const inOppHalf = t.dir > 0 ? receiver.pos.x > 0.5 : receiver.pos.x < -0.5;
      if (beyond && inOppHalf && receiver !== t.keeper)
        this.pendingOffside = { player: receiver, team: t, time: this.time };
    }
    punishOffside() {
      const o = this.pendingOffside;
      this.pendingOffside = null;
      if (!o) return;
      this.stats[o.team.index].offsides++;
      this.log('آفساید / Offside — ' + o.player.attrs.name);
      this.freeKick(1 - o.team.index, o.player.pos);
    }

    // ---- geometry helpers ----------------------------------------------------
    insidePenaltyArea(p, defendingTeam) {
      const goalX = this.ownGoal(defendingTeam).x;
      const dir = this.attackDir(defendingTeam);
      const dx = (p.x - goalX) * dir;
      return dx >= 0 && dx <= PITCH.penaltyDepth && Math.abs(p.z) <= PITCH.penaltyWidth / 2;
    }
    nearestOpponentDistance(p, maxSearch) {
      return this.nearestOpponentDistanceTo(p.pos, p.team, maxSearch);
    }
    nearestOpponentDistanceTo(point, team, maxSearch) {
      let best = maxSearch;
      for (const o of this.allPlayers()) {
        if (o.team === team) continue;
        const d = dist2(o.pos, point);
        if (d < best) best = d;
      }
      return best;
    }
    nearestOpponent(p) {
      let best = null, bd = 1e9;
      for (const o of this.allPlayers()) {
        if (o.team === p.team) continue;
        const d = dist2(o.pos, p.pos);
        if (d < bd) { bd = d; best = o; }
      }
      return best;
    }
    shotAngle(from, teamIndex) {
      const goal = this.attackGoal(teamIndex);
      const a = { x: goal.x - from.x, z: (goal.z - PITCH.goalWidth / 2) - from.z };
      const b = { x: goal.x - from.x, z: (goal.z + PITCH.goalWidth / 2) - from.z };
      const na = Math.hypot(a.x, a.z), nb = Math.hypot(b.x, b.z);
      if (na < 0.01 || nb < 0.01) return 0;
      const cosA = clamp((a.x * b.x + a.z * b.z) / (na * nb), -1, 1);
      return Math.acos(cosA) * 180 / Math.PI;
    }
    expectedGoals(from, teamIndex, pressure) {
      const goal = this.attackGoal(teamIndex);
      const d = dist2(from, goal);
      const angle = this.shotAngle(from, teamIndex);
      const distFactor = clamp01(1 - d / 30);
      const angleFactor = clamp01(angle / 45);
      let xg = Math.pow(distFactor, 1.7) * (0.35 + 0.65 * angleFactor) * 0.55;
      xg *= (1 - pressure * 0.45);
      return clamp(xg, 0.01, 0.85);
    }
    shotOnTarget(from, v, teamIndex) {
      const goal = this.attackGoal(teamIndex);
      if (Math.abs(v.x) < 0.001) return false;
      const t = (goal.x - from.x) / v.x;
      if (t < 0) return false;
      const p = { x: from.x + v.x * t, y: from.y + v.y * t - 0.5 * PITCH.G * t * t, z: from.z + v.z * t };
      return Math.abs(p.z) < PITCH.goalWidth / 2 + 0.25 && p.y < PITCH.goalHeight + 0.25;
    }
    /* how safe is the pass?  Only a defender genuinely standing in the lane cuts
       a pass out, and he has to be close to the line AND in the ball's path.  The
       old version treated any defender within two metres as a wall, which made
       forward passes score zero and left the AI passing sideways for ever. */
    passLaneScore(passer, receiver) {
      const a = passer.pos, b = receiver.pos;
      const ab = { x: b.x - a.x, z: b.z - a.z };
      const length = Math.hypot(ab.x, ab.z);
      if (length < 1.5) return { score: 0, risk: 1 };
      const dir = { x: ab.x / length, z: ab.z / length };
      const laneWidth = 1.35;
      let threat = 0;
      for (const o of this.allPlayers()) {
        if (o.team === passer.team) continue;
        const rel = { x: o.pos.x - a.x, z: o.pos.z - a.z };
        const along = rel.x * dir.x + rel.z * dir.z;
        if (along < 0.5 || along > length - 0.5) continue;
        const perp = Math.hypot(rel.x - dir.x * along, rel.z - dir.z * along);
        if (perp >= laneWidth) continue;
        const centre = 1 - perp / laneWidth;                    // dead centre = worst
        const near = 0.5 + 0.5 * (along / length);              // near the receiver = worst
        const t = centre * near * lerp(0.8, 1.25, o.attrs.positioning / 99);
        if (t > threat) threat = t;
      }
      const risk = clamp01(threat);
      const receiverSpace = clamp01((this.nearestOpponentDistance(receiver, 12) - 1.2) / 7.0);
      let lane = (1 - risk * 0.9) * (0.45 + 0.55 * receiverSpace);
      lane *= lerp(1.1, 0.62, clamp01((length - 12) / 33));     // long passes are riskier
      if (length < 8) lane *= 1.15;
      return { score: Math.max(lane, 0.04), risk };
    }
    /* a through ball is only on if the receiver can actually get there first:
       the target is limited to what he covers while the ball travels */
    spaceBehindDefence(passer, receiver, ballSpeed) {
      const goal = this.attackGoal(passer.team.index);
      const dirToGoal = norm2({ x: goal.x - receiver.pos.x, z: -receiver.pos.z });
      const maxRun = receiver.attrs.sprintSpeed * 0.85 * (dist2(passer.pos, receiver.pos) / Math.max(8, ballSpeed || 17) + 0.55);
      let best = null, bs = -1e9;
      for (let d = 5; d <= Math.min(24, Math.max(8, maxRun)); d += 3) {
       for (const lat of [0, -5, 5, -9, 9]) {
        const perp = { x: -dirToGoal.z, z: dirToGoal.x };                 // across the pitch
        const pt = { x: receiver.pos.x + dirToGoal.x * d + perp.x * lat,
                     z: receiver.pos.z + dirToGoal.z * d + perp.z * lat };
        if (Math.abs(pt.z) > PITCH.halfWidth - 1 || Math.abs(pt.x) > PITCH.halfLength - 1) continue;
        if (this.attackProgress(pt, passer.team.index) < this.attackProgress(receiver.pos, passer.team.index)) continue;
        let nearest = 30;
        for (const o of this.allPlayers()) {
          if (o.team === passer.team) continue;
          nearest = Math.min(nearest, dist2(o.pos, pt));
        }
        const runGap = dist2(receiver.pos, pt) / Math.max(2, receiver.attrs.sprintSpeed);
        let score = nearest * 1.4 + this.attackProgress(pt, passer.team.index) * 8 - runGap * 2.2;
        const limit = receiver.team.offsideLimitX - receiver.team.dir * TUNE.match.offsideMargin;
        const offside = receiver.team.dir > 0 ? pt.x > limit : pt.x < limit;
        if (offside) score -= 14;
        if (score > bs) { bs = score; best = pt; }
       }
      }
      return bs > 6 ? best : null;
    }
    inWideZone(p) { return Math.abs(p.pos.z) > PITCH.halfWidth - TUNE.cross.wide * 0.8; }
    inCrossZone(p) { return this.inWideZone(p) && this.attackProgress(p.pos, p.team.index) > 0.45; }
    crossAppeal(p) {
      if (!this.inCrossZone(p)) return 0;
      const progress = this.attackProgress(p.pos, p.team.index);
      const target = this.findCrossTarget(p);
      if (!target) return 0;
      let laneBlock = 0;
      const toBox = { x: target.point.x - p.pos.x, z: target.point.z - p.pos.z };
      const m = Math.hypot(toBox.x, toBox.z) || 1;
      const dir = { x: toBox.x / m, z: toBox.z / m };
      for (const o of this.allPlayers()) {
        if (o.team === p.team) continue;
        const rel = { x: o.pos.x - p.pos.x, z: o.pos.z - p.pos.z };
        const along = rel.x * dir.x + rel.z * dir.z;
        if (along < 0.5 || along > m) continue;
        const lat = Math.hypot(rel.x - dir.x * along, rel.z - dir.z * along);
        if (lat < 1.6) laneBlock += 1 - lat / 1.6;
      }
      const appeal = 0.45 + clamp01((progress - 0.55) / 0.4) * 0.5 + clamp01(this.crossTargetQuality(target.target, p) * 0.5) - clamp01(laneBlock * 0.6);
      return clamp01(appeal);
    }
    crossTargetQuality(target, crosser) {
      if (!target) return 0;
      const goal = this.attackGoal(crosser.team.index);
      const d = dist2(target.pos, goal);
      const nearGoal = clamp01(1 - d / 25);
      const marking = this.nearestOpponentDistance(target, 12);
      const unmarked = clamp01((marking - 1.2) / 4.8);
      return clamp01(nearGoal * 0.35 + target.attrs.headerQuality * 0.3 + unmarked * 0.35);
    }
    findCrossTarget(p) {
      const goal = p.team.attackGoal;
      let best = null, bs = -1e9;
      for (const m of p.team.players) {
        if (m === p || m.isGoalkeeper) continue;
        const dg = dist2(m.pos, goal);
        if (dg > 24) continue;
        if (!this.insidePenaltyArea(m.pos, 1 - p.team.index) && dg > 17) continue;
        let score = clamp01(1 - dg / 22) * 1.5 + m.attrs.headerQuality * 1.2;
        const marking = this.nearestOpponentDistance(m, 14);
        score += clamp01((marking - 1) / 6) * 1.3;
        const towardsGoal = dot(norm2({ x: m.vel.x, z: m.vel.z }), norm2({ x: goal.x - m.pos.x, z: -m.pos.z }));
        score += clamp01(towardsGoal) * 0.8;
        if (m.aerialTimer > 0) score += 0.5;
        if (m.boxRunTimer > 0) score += 0.45;
        if (this.attackProgress(m.pos, p.team.index) < 0.62) score -= 1;
        if (score > bs) { bs = score; best = m; }
      }
      if (!best) {
        const pt = { x: goal.x - p.team.dir * 8, y: 0.4, z: 0 };
        return { target: null, point: pt, lofted: false };
      }
      const towardsGoalDir = norm2({ x: goal.x - best.pos.x, z: -best.pos.z });
      const point = {
        x: best.pos.x + best.vel.x * 0.55 + towardsGoalDir.x * TUNE.cross.leadAhead,
        y: best.attrs.height > 1.85 ? 2.0 : 1.7,
        z: best.pos.z + best.vel.z * 0.55 + towardsGoalDir.z * TUNE.cross.leadAhead
      };
      const distToGoal = dist2(p.pos, goal);
      return { target: best, point, lofted: distToGoal > 14 ? true : Math.random() > 0.55 };
    }
    spaceAhead(p, dir, maxDist) {
      let nearest = maxDist, blocked = 0;
      const d = norm2(dir);
      for (const o of this.allPlayers()) {
        if (o.team === p.team) continue;
        const rel = { x: o.pos.x - p.pos.x, z: o.pos.z - p.pos.z };
        const along = rel.x * d.x + rel.z * d.z;
        if (along < 0 || along > maxDist) continue;
        const lat = Math.hypot(rel.x - d.x * along, rel.z - d.z * along);
        if (lat < 2.2) { blocked++; if (along < nearest) nearest = along; }
      }
      return { space: clamp01(nearest / maxDist), nearest, blocked };
    }
    dribbleScore(p, dir) {
      const sp = this.spaceAhead(p, dir, 16);
      const attackDir = p.team.dir;
      const progress = clamp01(dir.x * attackDir * 0.5 + 0.5);
      const advanced = this.attackProgress(p.pos, p.team.index);
      let score = sp.space * 1.35 + progress * 0.9 + advanced * 0.25 - sp.blocked * 0.55;
      if (sp.nearest < 3) score -= 0.6;
      score *= lerp(0.55, 1.25, p.attrs.controlQuality);
      score *= lerp(0.75, 1, clamp01(p.stamina / 100));
      return score;
    }
    bestDribbleDirection(p) {
      const goal = p.team.attackGoal;
      const goalAngle = Math.atan2(goal.z - p.pos.z, goal.x - p.pos.x);
      let best = { x: p.carryDir.x, z: p.carryDir.z }, bs = -1e9;
      for (let i = -4; i <= 4; i++) {
        const a = goalAngle + i * (20 * Math.PI / 180);
        const dir = { x: Math.cos(a), z: Math.sin(a) };
        let s = this.dribbleScore(p, dir);
        const probe = { x: p.pos.x + dir.x * 6, z: p.pos.z + dir.z * 6 };
        if (Math.abs(probe.z) > PITCH.halfWidth - 0.5 || Math.abs(probe.x) > PITCH.halfLength - 0.5) s -= 0.8;
        if (s > bs) { bs = s; best = dir; }
      }
      return { dir: best, score: bs };
    }
    aimAtGoal(from, teamIndex) {
      const goal = this.attackGoal(teamIndex);
      const gk = this.teams[1 - teamIndex].keeper;
      // shoot into the corner the keeper has left open - not down the middle
      const side = gk.pos.z > 0 ? -1 : 1;
      return { x: goal.x, y: rnd(0.35, PITCH.goalHeight * 0.7), z: side * rnd(2.2, PITCH.goalWidth / 2 - 0.25) };
    }

    // ---- AI metrics -----------------------------------------------------------
    trackConvergence(dt) {
      // "everybody chasing the ball" is measured by what the players decided to do,
      // which is what the eye sees on the pitch
      const ballSeeking = ['CHASE LOOSE', 'COLLECT', 'PRESS', 'BOX CRASH', 'AERIAL', 'RECEIVE'];
      const b = this.ball;
      for (const t of this.teams) {
        let converging = 0;
        for (const p of t.players) {
          if (p.isGoalkeeper) continue;
          if (['CHASE LOOSE', 'COLLECT', 'PRESS'].includes(p.decision)) converging++;
        }
        if (converging > this.maxConvergence[t.index]) this.maxConvergence[t.index] = converging;
        this.convergenceSamples[t.index] += converging;

      }
      this.convergenceFrames++;
    }
    averageConvergence(teamIndex) { return this.convergenceFrames ? this.convergenceSamples[teamIndex] / this.convergenceFrames : 0; }
  }

  // ---------------------------------------------------------------- vector math
  function a(p, wanted, accel, decel, dt) {
    const diff = { x: wanted.x - p.vel.x, z: wanted.z - p.vel.z };
    const m = Math.hypot(diff.x, diff.z);
    const wantedMag = Math.hypot(wanted.x, wanted.z);
    const currentMag = Math.hypot(p.vel.x, p.vel.z);
    const maxChange = (wantedMag < currentMag ? decel : accel) * dt;
    if (m > maxChange && m > 1e-6) {
      p.vel.x += diff.x / m * maxChange;
      p.vel.z += diff.z / m * maxChange;
    } else { p.vel.x = wanted.x; p.vel.z = wanted.z; }
  }
  function steer(current, wanted, maxTurnDeg, dt) {
    const c = norm2(current), w = norm2(wanted);
    if (w.x === 0 && w.z === 0) return c;
    const dotv = clamp(c.x * w.x + c.z * w.z, -1, 1);
    const ang = Math.acos(dotv) * 180 / Math.PI;
    if (ang < 0.01) return w;
    const step = Math.min(1, (maxTurnDeg * dt) / ang);
    const cross = c.x * w.z - c.z * w.x;
    const sign = cross >= 0 ? 1 : -1;
    const rot = sign * ang * step * Math.PI / 180;
    return rotate2(c, rot);
  }
  function rotate2(v, rad) {
    const c = Math.cos(rad), s = Math.sin(rad);
    return { x: v.x * c - v.z * s, z: v.x * s + v.z * c };
  }
  function dot(a2, b2) { return a2.x * b2.x + a2.z * b2.z; }
  function timeToHeight(b, y) {
    const dy = y - b.pos.y;
    const disc = b.vel.y * b.vel.y - 2 * PITCH.G * dy;
    if (disc < 0) return -1;
    const sq = Math.sqrt(disc);
    const t = (b.vel.y + sq) / PITCH.G;
    return t > 0 ? t : -1;
  }

  return { Match, PITCH, TUNE, FORMATIONS, STYLES };
});

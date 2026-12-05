/* The Personal Trainer: an opponent whose Elo adapts to how well you play. Port of src/Trainer.cs.
   Saved as trainer.txt (same format as the Windows version) in the browser's storage.
   TrainerGame holds the rules of one game exactly as in MainForm: the Elo changes live after every
   move, but it is only saved when a full game is finished; middlegame / endgame training never
   changes the Elo or the record. */
(function (root) {
  'use strict';
  var node = typeof require !== 'undefined';
  var Store = node ? require('./storage.js') : root.Store;
  var Lang = node ? require('./lang.js') : root.Lang;

  var START_ELO = 800, MIN_ELO = 400, MAX_ELO = 3200;
  var COLOR_KEYS = ['white', 'black', 'random', 'alternate'];
  var FILE = 'trainer.txt';
  var FULL_GAME = 'full', MIDDLEGAME = 'middle', ENDGAME = 'end';

  function clamp(elo) { return Math.max(MIN_ELO, Math.min(MAX_ELO, elo)); }

  function TrainerProfile() {
    this.elo = START_ELO;
    this.games = this.wins = this.draws = this.losses = 0;
    this.nextGameWhite = true;
    this.colorChoice = 3;   // 0 White, 1 Black, 2 random, 3 alternate
    this.showIntro = this.showMiddleIntro = this.showEndIntro = true;
  }
  /* Your color for the next game (remembers whose turn it is when alternating). */
  TrainerProfile.prototype.takeNextColor = function (rnd) {
    if (this.colorChoice === 0) return true;
    if (this.colorChoice === 1) return false;
    if (this.colorChoice === 2) return (rnd || Math.random)() < 0.5;
    var white = this.nextGameWhite;
    this.nextGameWhite = !white;
    return white;
  };
  TrainerProfile.load = function () {
    var t = new TrainerProfile(), s = Store.readSettings(FILE);
    Object.keys(s).forEach(function (k) {
      var v = s[k];
      if (k === 'NextColor') t.nextGameWhite = v !== 'black';
      else if (k === 'Color' && COLOR_KEYS.indexOf(v) >= 0) t.colorChoice = COLOR_KEYS.indexOf(v);
      else if (k === 'ShowIntro') t.showIntro = v !== 'no';
      else if (k === 'ShowMiddlegameIntro') t.showMiddleIntro = v !== 'no';
      else if (k === 'ShowEndgameIntro') t.showEndIntro = v !== 'no';
      else if (/^-?\d+$/.test(v)) {
        var n = parseInt(v, 10);
        if (k === 'Elo') t.elo = clamp(n);
        else if (k === 'Games') t.games = n;
        else if (k === 'Wins') t.wins = n;
        else if (k === 'Draws') t.draws = n;
        else if (k === 'Losses') t.losses = n;
      }
    });
    return t;
  };
  TrainerProfile.prototype.save = function () {
    function yn(b) { return b ? 'yes' : 'no'; }
    Store.writeSettings(FILE, {
      Elo: this.elo, Games: this.games, Wins: this.wins, Draws: this.draws, Losses: this.losses,
      NextColor: this.nextGameWhite ? 'white' : 'black', Color: COLOR_KEYS[this.colorChoice],
      ShowIntro: yn(this.showIntro), ShowMiddlegameIntro: yn(this.showMiddleIntro), ShowEndgameIntro: yn(this.showEndIntro)
    });
  };

  // ----- Rating rules -----
  /* How the trainer's Elo changes after one of your moves (centipawn loss). */
  function deltaForMove(loss) {
    if (loss <= 20) return 6;      // excellent / best move
    if (loss <= 50) return 3;      // good
    if (loss <= 100) return -1;    // inaccuracy
    if (loss <= 250) return -5;    // mistake
    return -10;                    // blunder
  }
  function qualityName(loss) {
    if (loss <= 20) return 'Excellent move!';
    if (loss <= 50) return 'Good move';
    if (loss <= 100) return 'Inaccuracy';
    if (loss <= 250) return 'Mistake';
    return 'Blunder';
  }
  /* Change at the end of a game, from your view: +1 win, 0 draw, -1 loss. */
  function deltaForResult(outcome) { return outcome > 0 ? 40 : outcome < 0 ? -40 : 5; }
  /* Scores are capped so that "winning by a lot" vs "even more" doesn't count as a blunder. */
  function loss(best, mine) {
    best = Math.max(-1000, Math.min(1000, best));
    mine = Math.max(-1000, Math.min(1000, mine));
    return Math.max(0, best - mine);
  }
  /* Beating a computer at least 400 Elo above your trainer: +40 for every full 400 Elo. */
  function computerWinBonus(computerElo, rating) {
    var steps = computerElo >= rating ? Math.floor((computerElo - rating) / 400) : -1;
    return steps >= 1 ? 40 * steps : 0;
  }

  /* One game against the trainer (full game, middlegame or endgame training). */
  function TrainerGame(kind) {
    this.kind = kind || FULL_GAME;
    this.profile = null;
    this.elo = START_ELO;
    this.keptElo = START_ELO;   // the saved Elo at the start of the game
    this.humanWhite = true;
    this.scored = false;
  }
  Object.defineProperty(TrainerGame.prototype, 'practice', { get: function () { return this.kind !== FULL_GAME; } });
  TrainerGame.prototype.start = function (rnd) {
    this.profile = TrainerProfile.load();
    this.humanWhite = this.profile.takeNextColor(rnd);
    this.profile.save();
    this.keptElo = this.elo = this.profile.elo;
    this.scored = false;
    return this.humanWhite;
  };
  /* The new Elo is only written to storage when a full game is finished (final). */
  TrainerGame.prototype.changeElo = function (delta, final) {
    this.profile.elo = clamp(this.profile.elo + delta);
    this.saveProfile(final);
    this.elo = this.profile.elo;
  };
  TrainerGame.prototype.saveProfile = function (final) {
    if (final && !this.practice) { this.profile.save(); return; }
    var live = this.profile.elo;
    this.profile.elo = this.keptElo;
    this.profile.save();
    this.profile.elo = live;
  };
  /* After one of your moves was judged: returns {text, delta, good}. */
  TrainerGame.prototype.moveJudged = function (cpLoss) {
    var t = Lang.t;
    if (this.practice) return { text: t(qualityName(cpLoss)), delta: 0, good: cpLoss <= 50 };
    var d = deltaForMove(cpLoss);
    this.changeElo(d);
    return { text: t(qualityName(cpLoss)) + '   ' + t('Trainer') + ' ' + (d > 0 ? '+' : '') + d + ' → ' + this.elo + ' Elo',
      delta: d, good: d > 0 };
  };
  /* Game over: you = +1 win, 0 draw, -1 loss; head = the result line. Returns the texts of the
     message box and the Elo pop-up ({box, eloBefore, eloAfter, reason}). */
  TrainerGame.prototype.finish = function (you, head) {
    var t = Lang.t, f = Lang.f;
    if (this.scored) return null;
    this.scored = true;
    var before = this.profile.elo;
    if (this.practice) {
      return { box: head + '\n\n' + f('Your rating stays at {0} Elo – only full games against the Personal Trainer change it.', this.keptElo),
        eloBefore: 0, eloAfter: 0, reason: null };
    }
    var p = this.profile;
    p.games++;
    if (you > 0) p.wins++; else if (you < 0) p.losses++; else p.draws++;
    this.changeElo(deltaForResult(you), true);
    var moves = before - this.keptElo, res = p.elo - before, eloBefore = this.keptElo;
    this.keptElo = p.elo;
    function sign(v) { return (v >= 0 ? '+' : '−') + Math.abs(v); }
    var reason = t('Your moves: ' + sign(moves) + '   ·   ' + (you > 0 ? 'Win' : you < 0 ? 'Loss' : 'Draw') + ': ' + sign(res));
    var box = head + '\n\n' + f('Trainer rating: {0} → {1} Elo', before, p.elo) + '\n' +
      f('Your record: {0} wins, {1} draws, {2} losses', p.wins, p.draws, p.losses);
    return { box: box, eloBefore: eloBefore, eloAfter: p.elo, reason: reason };
  };

  var Trainer = { START_ELO: START_ELO, MIN_ELO: MIN_ELO, MAX_ELO: MAX_ELO, FULL_GAME: FULL_GAME, MIDDLEGAME: MIDDLEGAME,
    ENDGAME: ENDGAME, clamp: clamp, TrainerProfile: TrainerProfile, TrainerGame: TrainerGame, deltaForMove: deltaForMove,
    qualityName: qualityName, deltaForResult: deltaForResult, loss: loss, computerWinBonus: computerWinBonus };
  if (node && typeof module !== 'undefined') module.exports = Trainer; else root.Trainer = Trainer;
})(typeof self !== 'undefined' ? self : this);

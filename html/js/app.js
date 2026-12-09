/* Main screen: start menu, game screen and saved-games list. Port of src/MainForm.cs (linux/chess/window.py). */
(function (root) {
  'use strict';
  var Pal = Theme.Pal, C = Theme.C, css = Theme.css, el = UI.el, t = function (s) { return Lang.t(s); }, f = Lang.f;
  var Position = Rules.Position, ONGOING = Rules.ONGOING;
  var FRIEND = 'friend', COMPUTER = 'computer', TRAINER = 'trainer', REPLAY = 'replay';
  var OPENING_PHASE_PLIES = 24;
  var FULL = Trainer.FULL_GAME, MIDDLE = Trainer.MIDDLEGAME, END = Trainer.ENDGAME;
  var an = root.Analysis;

  var S = {
    history: [Position.start()], idx: 0, viewIdx: 0, mode: FRIEND, humanWhite: true, flipped: false, elo: 1200,
    searchGen: 0, thinking: false, currentSave: null, dirty: false, replayGame: null, flash: null, flashColor: null,
    tg: null, statsScored: false, assisted: false, opening: null, inBook: false, hintFor: null, hintMove: null,
    hintRunning: false, evalCache: new WeakMap(), evalGen: 0, evalRunning: false, trainerKind: FULL, generating: false,
    endgamePromptShown: false, trainingFinished: false, selected: -1, selMoves: [], dragging: false, dragMoved: false,
    dragPt: null, downPt: null, screen: 'menu', lastElo: 1200, lastColor: 0, lastOpening: null, listSel: -1, listGames: []
  };
  var flashTimer = null;
  var rnd = Math.random;

  // ---------------------------------------------------------------- translatable texts
  var tr = [];   // [element, key, kind]
  function tx(e, key, kind) { tr.push([e, key, kind || 'text']); setTr(e, key, kind || 'text'); return e; }
  function setTr(e, key, kind) {
    if (kind === 'text') e.textContent = t(key);
    else if (kind === 'title') { e.title = t(key); e.setAttribute('aria-label', t(key)); }
  }
  function retranslate() { tr.forEach(function (x) { setTr(x[0], x[1], x[2]); }); }
  var colored = [];   // [button, colorFunction]
  function btn(key, colorFn, onClick, cls) {
    var b = UI.button(key, colorFn(), onClick, cls);
    tx(b, key);
    colored.push([b, colorFn]);
    return b;
  }

  // ---------------------------------------------------------------- building
  var app = document.getElementById('app');
  function badges(container) {
    var g = el('div', { class: 'badge-group' });
    [['brilliant', 'Brilliant moves – what does !! mean?', function () { Dialogs.showBrilliantInfo(); }],
      ['design', 'Design – change the board and the pieces', design],
      ['gear', 'Settings', function () { Dialogs.showSettings().then(function (ok) { if (ok) applyColors(); }); }],
      ['stats', 'Stats', function () { Dialogs.showStats(Games.PlayerStats.current(), Trainer.TrainerProfile.load().elo); }]
    ].forEach(function (e) { g.appendChild(tx(UI.badge(e[0], e[1], e[2]), e[1], 'title')); });
    container.appendChild(g);
    return g;
  }
  function design() { Dialogs.showDesign().then(function () { Gfx.clearPieceCache(); repaintAll(); }); }
  function learn() { return Learn.open(); }
  function langBadge() { return tx(UI.badge('language', 'Language', function () { Dialogs.chooseLanguage(false); }), 'Language', 'title'); }
  function learnBadge() { return tx(UI.badge('learn', 'Learn Chess – how the pieces move, rules and exercises', learn), 'Learn Chess – how the pieces move, rules and exercises', 'title'); }
  var fullBadges = [];
  function fullBadge() {
    var b = tx(UI.badge('fullscreen', 'Fullscreen on / off (F11)', toggleFullscreen), 'Fullscreen on / off (F11)', 'title');
    fullBadges.push(b);
    return b;
  }

  // menu
  var menu = el('div', { class: 'screen menu' });
  var menuTop = el('div', { class: 'topbar' });
  badges(menuTop);
  var menuRight = el('div', { class: 'badge-group' });
  [fullBadge(), langBadge(), learnBadge()].forEach(function (b) { menuRight.appendChild(b); });
  menuTop.appendChild(menuRight);
  menu.appendChild(menuTop);
  var menuInner = el('div', { class: 'menu-inner' });
  menuInner.appendChild(UI.paintBox(120, 120, function (g, w) { Gfx.drawIcon(g, w); }, null, 'menu-icon'));
  menuInner.appendChild(tx(el('div', { class: 'menu-title' }), 'Chess'));
  menuInner.appendChild(tx(el('div', { class: 'menu-sub' }), 'Choose how you want to play'));
  var bFriend = btn('Play a Friend  (1 vs 1)', Pal.green, startFriend, 'mode');
  var bCpu = btn('Play the Computer', Pal.menuBlue, startComputer, 'mode');
  var bOpen = btn('Openings', Pal.menuTeal, startOpenings, 'mode');
  var bTrainer = UI.button('', Pal.menuPurple(), function () { startTrainer(FULL); }, 'mode trainer');
  colored.push([bTrainer, Pal.menuPurple]);
  var bMiddle = UI.button('', Pal.menuPurpleDim(), function () { startTrainer(MIDDLE); }, 'mode small3');
  var bEnd = UI.button('', Pal.menuPurpleDim(), function () { startTrainer(END); }, 'mode small3');
  var bSaved = btn('Saved Games', Pal.menuBrown, showSavedList, 'mode');
  var row3 = el('div', { class: 'row3' }, [bMiddle, bTrainer, bEnd]);
  menuInner.appendChild(el('div', { class: 'menu-buttons' }, [bFriend, bCpu, bOpen, row3, bSaved]));
  menu.appendChild(menuInner);

  // game
  var game = el('div', { class: 'screen game' });
  var status = el('div', { class: 'status' });
  var statusLeft = badges(status);
  statusLeft.classList.add('left');
  var statusText = el('div', { class: 'status-text' });
  var statusRight = el('div', { class: 'badge-group right' });
  var hintLamp = tx(UI.badge('lamp', 'Hint – show the best move (Play the Computer only)', requestHint), 'Hint – show the best move (Play the Computer only)', 'title');
  var modeGear = tx(UI.badge('gear', 'Settings for this mode (evaluation bar)', modeSettings, 40), 'Settings for this mode (evaluation bar)', 'title');
  [langBadge(), learnBadge(), hintLamp, modeGear].forEach(function (b) { statusRight.appendChild(b); });
  status.appendChild(statusText);
  status.appendChild(statusRight);
  var caps = el('canvas', { class: 'caps' });
  var viewWrap = el('div', { class: 'board-wrap' });
  var view = el('canvas', { class: 'board' });
  viewWrap.appendChild(view);
  var bar = el('div', { class: 'bar' });
  var bViewBack = btn('◀  Review', Pal.view, function () { viewTo(S.viewIdx - 1); });
  var bLive = btn('Current', Pal.view, function () { viewTo(S.idx); });
  var bViewFwd = btn('Review  ▶', Pal.view, function () { viewTo(S.viewIdx + 1); });
  var bSave = btn('Save', Pal.green, function () { saveGame(); });
  var bUndo = btn('↶  Undo', Pal.btn, undo);
  var bRedo = btn('Redo  ↷', Pal.btn, redo);
  var bNew = btn('New Game', Pal.btn, askNewGame);
  var bMenu = btn('Menu', Pal.btn, menuClicked);
  var bFirst = btn('|◀  Start', Pal.view, function () { viewTo(0); });
  var bLast = btn('End  ▶|', Pal.view, function () { viewTo(S.idx); });
  var bToList = btn('Back to List', Pal.btn, showSavedList);
  [bViewBack, bLive, bViewFwd, bSave, bUndo, bRedo, bNew, bMenu, bFirst, bLast, bToList].forEach(function (b) { b.classList.add('barbtn'); });
  [status, caps, viewWrap, bar].forEach(function (x) { game.appendChild(x); });

  // saved games list
  var list = el('div', { class: 'screen list' });
  list.appendChild(tx(el('div', { class: 'list-title' }), 'Saved Games'));
  var COLS = ['Name', 'Opponent', 'Date', 'Moves', 'Result'];
  var table = el('table', { class: 'games' }), thead = el('thead'), tbody = el('tbody');
  var hr = el('tr');
  COLS.forEach(function (c, i) { hr.appendChild(tx(el('th', { class: 'c' + i }), c)); });
  thead.appendChild(hr); table.appendChild(thead); table.appendChild(tbody);
  var tableWrap = el('div', { class: 'table-wrap' }, [table]);
  var listEmpty = tx(el('div', { class: 'list-empty' }), 'No saved games yet.\n\nStart a game and click "Save".');
  list.appendChild(tableWrap); list.appendChild(listEmpty);
  var bOpenGame = btn('Open  ▶', Pal.green, openSelected), bDelete = btn('Delete', Pal.danger, deleteSelected);
  var bListMenu = btn('Menu', Pal.btn, showMenu);
  list.appendChild(el('div', { class: 'list-bar' }, [bOpenGame, bDelete, bListMenu]));

  [menu, game, list].forEach(function (x) { app.appendChild(x); });

  // ---------------------------------------------------------------- colors, language, fullscreen
  function applyColors() {
    UI.applyPalette();
    colored.forEach(function (x) { UI.colors(x[0], x[1]()); });
    showMenuColors();
    updateListButtons();
    refreshUI(false);
    repaintAll();
  }
  function repaintAll() {
    document.querySelectorAll('canvas.paintbox, button.badge').forEach(function (c) { if (c.repaint) c.repaint(c.isFull); });
    fullBadges.forEach(function (b) { b.repaint(isFullscreen()); });
    drawBoard(); drawCaps();
  }
  function languageChanged() {
    retranslate();
    showMenuColors();
    if (S.screen === 'game') { setupBar(); refreshUI(false); }
    if (S.screen === 'list') showSavedList();
    updateTitle();
    repaintAll();
  }
  function isFullscreen() { return !!(document.fullscreenElement || document.webkitFullscreenElement); }
  function toggleFullscreen() {
    try {
      if (isFullscreen()) (document.exitFullscreen || document.webkitExitFullscreen).call(document);
      else {
        var d = document.documentElement, rq = d.requestFullscreen || d.webkitRequestFullscreen;
        if (rq) { var r = rq.call(d); if (r && r.catch) r.catch(function () { /* not allowed */ }); }
      }
    } catch (e) { /* not supported (e.g. iPhone) */ }
  }
  document.addEventListener('fullscreenchange', function () { fullBadges.forEach(function (b) { b.repaint(isFullscreen()); }); });
  document.addEventListener('webkitfullscreenchange', function () { fullBadges.forEach(function (b) { b.repaint(isFullscreen()); }); });

  // ---------------------------------------------------------------- screens
  function showScreen(name) {
    S.flash = null;
    clearTimeout(flashTimer);
    S.screen = name;
    menu.style.display = name === 'menu' ? '' : 'none';
    game.style.display = name === 'game' ? '' : 'none';
    list.style.display = name === 'list' ? '' : 'none';
    updateTitle();
    if (name === 'game') requestAnimationFrame(function () { drawBoard(); drawCaps(); });
  }
  function trainerTitle() { return S.trainerKind === MIDDLE ? 'Middlegame Training' : S.trainerKind === END ? 'Endgame Training' : 'Personal Trainer'; }
  function updateTitle() {
    var title;
    if (S.screen !== 'game') title = t('Chess');
    else if (S.mode === FRIEND) title = t('Chess – playing a friend');
    else if (S.mode === COMPUTER && S.opening) title = t('Chess') + ' – ' + S.opening.name + ' (' + S.elo + ' Elo)';
    else if (S.mode === COMPUTER) title = t('Chess – playing the computer (' + S.elo + ' Elo)');
    else if (S.mode === TRAINER) title = t('Chess') + ' – ' + t(trainerTitle()) + ' (' + S.elo + ' Elo)';
    else title = t('Chess') + ' – ' + (S.replayGame ? S.replayGame.name : t('replay'));
    document.title = title;
  }
  function showMenu() { showMenuColors(); showScreen('menu'); }
  function menuClicked() { confirmLeave().then(function (ok) { if (ok) { cancelThinking(); showMenu(); } }); }
  function trainingUnlocked(p) { return p.games >= 1; }
  function showMenuColors() {
    var profile = Trainer.TrainerProfile.load();
    bTrainer.textContent = t('Personal Trainer') + '\n' + profile.elo + ' Elo';
    var unlocked = trainingUnlocked(profile);
    bMiddle.textContent = t(unlocked ? 'Middlegame\nTraining' : 'Middlegame\n(locked)');
    bEnd.textContent = t(unlocked ? 'Endgame\nTraining' : 'Endgame\n(locked)');
    var c = unlocked ? Pal.menuPurple() : Pal.locked();
    [bMiddle, bEnd].forEach(function (b) {
      UI.colors(b, c, unlocked ? Pal.textOn(c) : Pal.lockedText());
      b.title = unlocked ? '' : t('Finish one game against your Personal Trainer to unlock');
    });
  }

  // ---------------------------------------------------------------- starting games
  function startFriend() {
    S.mode = FRIEND; S.opening = null; S.flipped = false; S.humanWhite = true;
    newGame(); setupBar(); showScreen('game'); refreshUI(false);
  }
  function startComputer() {
    Dialogs.askComputerSetup(S.lastElo, S.lastColor).then(function (r) {
      if (!r) return;
      S.opening = null; S.lastElo = r[0]; S.lastColor = r[1];
      S.elo = r[0];
      S.humanWhite = r[1] === 0 || (r[1] === 2 && rnd() < 0.5);
      S.flipped = !S.humanWhite;
      S.mode = COMPUTER;
      newGame(); setupBar(); showScreen('game'); refreshUI(false);
      maybeComputerMove();
    });
  }
  function startOpenings() {
    Dialogs.askOpening(S.lastOpening).then(function (op) {
      if (!op) return;
      S.lastOpening = S.opening = op;
      S.inBook = false;
      S.elo = Trainer.TrainerProfile.load().elo;
      S.humanWhite = !op.computerWhite;
      S.flipped = !S.humanWhite;
      S.mode = COMPUTER;
      newGame(); setupBar(); showScreen('game');
      var first = op.yourFirstMove(), side;
      if (S.humanWhite) side = first ? f('you play White, start with {0}', first) : t('you play White');
      else side = t('you play Black');
      showFlash(op.name + ' – ' + side, Pal.menuTeal());
      maybeComputerMove();
    });
  }
  function isCpu() { return S.mode === COMPUTER || S.mode === TRAINER; }
  function cpuName() { return S.mode === TRAINER ? 'trainer' : 'computer'; }
  function practiceTraining() { return S.mode === TRAINER && S.trainerKind !== FULL; }

  function startTrainer(kind) {
    var profile = Trainer.TrainerProfile.load();
    if (kind !== FULL && !trainingUnlocked(profile)) {
      UI.msg((kind === MIDDLE ? 'Middlegame' : 'Endgame') + ' Training is locked.\n\n' +
        'Play at least one full game against your Personal Trainer first – to the end (checkmate or a draw). Then Middlegame and Endgame Training are unlocked.',
        'Locked', 'ok', 'info');
      return;
    }
    var show = kind === FULL ? profile.showIntro : kind === MIDDLE ? profile.showMiddleIntro : profile.showEndIntro;
    var ask = show ? Dialogs.showTrainerIntro(kind, profile.elo, profile.colorChoice).then(function (r) {
      if (!r) return null;
      if (r[1]) { if (kind === FULL) profile.showIntro = false; else if (kind === MIDDLE) profile.showMiddleIntro = false; else profile.showEndIntro = false; }
      return r[0];
    }) : Dialogs.askTrainerColor(profile.colorChoice);
    ask.then(function (color) {
      if (color === null || color === undefined) return;
      profile.colorChoice = color;
      profile.save();
      S.mode = TRAINER; S.opening = null; S.trainerKind = kind;
      setupBar(); showScreen('game');
      newTrainerGame();
    });
  }
  function newTrainerGame() {
    S.tg = new Trainer.TrainerGame(S.trainerKind);
    S.humanWhite = S.tg.start(rnd);
    S.elo = S.tg.elo;
    S.flipped = !S.humanWhite;
    var youPlay = t('You play ' + (S.humanWhite ? 'White' : 'Black') + ' – Trainer: ' + S.elo + ' Elo');
    newGame(null);
    if (S.trainerKind === FULL) { showFlash(youPlay, Pal.accentPurple()); maybeComputerMove(); return; }
    S.generating = true;
    S.searchGen++;
    var gen = S.searchGen, kind = S.trainerKind;
    refreshUI(false);
    var cancelled = function () { return gen !== S.searchGen; };
    var work = kind === MIDDLE ? Training.middlegame(an, rnd, cancelled) : Training.endgame(an, rnd, cancelled);
    work.catch(function () { return null; }).then(function (pos) {
      if (gen !== S.searchGen || S.mode !== TRAINER || S.trainerKind !== kind) return;
      S.generating = false;
      newGame(pos || null);
      showFlash(youPlay, Pal.accentPurple());
      maybeComputerMove();
    });
  }

  // ---------------------------------------------------------------- saved games
  function showSavedList() {
    tbody.innerHTML = '';
    var found = [];
    try { found = Games.allGames(); } catch (e) { UI.msg(t('Could not load saved games:') + '\n' + e, 'Error'); }
    S.listGames = found;
    S.listSel = found.length ? 0 : -1;
    found.forEach(function (g, i) {
      var tr2 = el('tr');
      [g.name, g.opponent, Games.fmtDate(g.date), String(g.moves.length), t(g.result)].forEach(function (v, k) { tr2.appendChild(el('td', { class: 'c' + k, text: v })); });
      tr2.addEventListener('click', function () { S.listSel = i; markSel(); });
      tr2.addEventListener('dblclick', function () { S.listSel = i; openSelected(); });
      tbody.appendChild(tr2);
    });
    tableWrap.style.display = found.length ? '' : 'none';
    listEmpty.style.display = found.length ? 'none' : '';
    markSel();
    showScreen('list');
  }
  function markSel() {
    Array.prototype.forEach.call(tbody.children, function (r, i) { r.classList.toggle('sel', i === S.listSel); });
    updateListButtons();
  }
  function selectedGame() { return S.listSel >= 0 ? S.listGames[S.listSel] : null; }
  function updateListButtons() {
    var sel = !!selectedGame();
    UI.setEnabled(bOpenGame, sel, Pal.green(), Pal.greenOff());
    UI.setEnabled(bDelete, sel, Pal.danger(), Pal.btnOff());
  }
  function openSelected() {
    var g = selectedGame();
    if (!g) return;
    S.mode = REPLAY; S.replayGame = g; S.flipped = g.blackAtBottom;
    cancelThinking();
    S.history = Games.replay(g);
    S.idx = S.history.length - 1;
    S.viewIdx = 0;
    clearSelection(); setupBar(); showScreen('game'); refreshUI(false);
  }
  function deleteSelected() {
    var g = selectedGame();
    if (!g) return;
    UI.msg(f('Really delete "{0}"?\nThis cannot be undone.', g.name), 'Delete game', 'yesno', 'warning', 1).then(function (r) {
      if (r !== 'yes') return;
      try { Games.remove(g); } catch (e) { UI.msg(t('Could not delete the game:') + '\n' + e, 'Error'); }
      showSavedList();
    });
  }
  function setupBar() {
    bar.innerHTML = '';
    var cells;
    if (S.mode === REPLAY) {
      UI.setText(bViewBack, '◀  Back'); UI.setText(bViewFwd, 'Next  ▶');
      cells = [bFirst, bViewBack, bViewFwd, bLast, bToList, null, null, bMenu];
    } else {
      UI.setText(bViewBack, '◀  Review'); UI.setText(bViewFwd, 'Review  ▶');
      cells = [bViewBack, bLive, bViewFwd, bSave, bUndo, bRedo, bNew, bMenu];
    }
    tr.forEach(function (x) { if (x[0] === bViewBack) x[1] = S.mode === REPLAY ? '◀  Back' : '◀  Review'; if (x[0] === bViewFwd) x[1] = S.mode === REPLAY ? 'Next  ▶' : 'Review  ▶'; });
    cells.forEach(function (b) { bar.appendChild(b || el('div')); });
  }

  // ---------------------------------------------------------------- game flow
  function newGame(start) {
    cancelThinking();
    S.history = [start || Position.start()];
    S.idx = S.viewIdx = 0;
    S.dirty = false; S.currentSave = null;
    S.statsScored = S.assisted = S.inBook = false;
    S.evalCache = new WeakMap(); S.evalGen++;
    S.generating = false;
    S.endgamePromptShown = S.trainingFinished = false;
    S.hintFor = null;
    clearSelection();
    refreshUI(false);
  }
  function resultAt(i) { return Rules.resultInHistory(S.history, i); }
  function checkMiddlegameOver() {
    if (S.mode !== TRAINER || S.trainerKind !== MIDDLE) return Promise.resolve(false);
    if (S.endgamePromptShown || S.trainingFinished || S.generating) return Promise.resolve(false);
    if (resultAt(S.idx) !== ONGOING || !Training.isEndgame(S.history[S.idx])) return Promise.resolve(false);
    S.endgamePromptShown = true;
    drawBoard();
    return UI.msg("You've reached the endgame – the middlegame training is complete!\n\nDo you want to keep playing until the end?",
      'Middlegame complete', 'yesno', 'question').then(function (r) {
      if (r === 'yes') return false;
      return finishTraining().then(function () { return true; });
    });
  }
  function finishTraining() {
    cancelThinking();
    S.trainingFinished = true;
    var evalP = an.available() ? an.evaluate(S.history, S.idx, null, 12).then(function (s) {
      var you = S.history[S.idx].whiteToMove === S.humanWhite ? s : -s;
      var verdict = you > 60 ? 'you are better' : you < -60 ? 'the trainer is better' : 'about equal';
      return '\n\n' + t('Final evaluation:') + ' ' + formatEval(you) + '  (' + t(verdict) + ')';
    }).catch(function () { return ''; }) : Promise.resolve('');
    return evalP.then(function (evalText) {
      refreshUI(false);
      return UI.msg(t('Training finished.') + evalText + '\n\n' + f('Trainer rating: {0} Elo', S.elo) + '\n\n' +
        t('Click "New Game" for a fresh middlegame position.'), 'Middlegame training', 'ok', 'info');
    });
  }
  function formatEval(cp) {
    if (cp > 9000) return t('you have a forced mate');
    if (cp < -9000) return t('the trainer has a forced mate');
    var v = cp / 100;
    return cp === 0 ? '0.0' : (v > 0 ? '+' : '') + v.toFixed(1);
  }
  function askNewGame() {
    confirmLeave().then(function (ok) {
      if (!ok) return;
      if (S.mode === TRAINER) { newTrainerGame(); return; }
      newGame();
      maybeComputerMove();
    });
  }
  function confirmLeave() {
    if (S.screen !== 'game' || S.mode === REPLAY) return Promise.resolve(true);
    if (S.dirty && S.idx > 0) {
      return UI.msg('Do you want to save the game first?', 'Save game', 'yesnocancel', 'question', 1).then(function (r) {
        if (r === 'cancel') return false;
        if (r === 'yes') return saveGame();
        return true;
      });
    }
    return Promise.resolve(true);
  }
  function resultText(i) {
    var p = S.history[i], res = resultAt(i);
    if (res === Rules.CHECKMATE) return 'Checkmate – ' + (p.whiteToMove ? 'Black' : 'White') + ' wins';
    if (res === Rules.STALEMATE) return 'Draw – stalemate';
    if (res === Rules.INSUFFICIENT_MATERIAL) return 'Draw – insufficient material';
    if (res === Rules.FIFTY_MOVES) return 'Draw – 50-move rule';
    if (res === Rules.REPETITION) return 'Draw – threefold repetition';
    return S.trainingFinished && i === S.idx ? 'training finished' : 'unfinished';
  }
  function saveGame() {
    if (S.mode === REPLAY || S.idx === 0) return Promise.resolve(true);
    var date = Games.fmtDate(new Date());
    var ask;
    if (!S.currentSave) {
      var suggestion;
      if (S.mode === COMPUTER && S.opening) suggestion = S.opening.name + ' (' + S.elo + ' Elo), ' + date;
      else if (S.mode === COMPUTER) suggestion = 'vs Computer (' + S.elo + ' Elo), ' + date;
      else if (S.mode === TRAINER) suggestion = trainerTitle() + ' vs Trainer (' + S.elo + ' Elo), ' + date;
      else suggestion = 'Game from ' + date;
      ask = Dialogs.askName(suggestion).then(function (name) {
        if (name === null || name === undefined) return false;
        S.currentSave = new Games.SavedGame();
        S.currentSave.name = name;
        return true;
      });
    } else ask = Promise.resolve(true);
    return ask.then(function (ok) {
      if (!ok) return false;
      var s = S.currentSave;
      if (isCpu()) s.opponent = (S.mode === TRAINER ? 'Trainer ' : 'Computer ') + S.elo + ' (you: ' + (S.humanWhite ? 'White' : 'Black') + ')';
      else s.opponent = 'Friend';
      if (practiceTraining()) s.opponent = (S.trainerKind === MIDDLE ? 'Middlegame: ' : 'Endgame: ') + s.opponent;
      s.blackAtBottom = S.flipped;
      s.startFen = Rules.repetitionKey(S.history[0]) === Rules.repetitionKey(Position.start()) ? null : S.history[0].toFen();
      s.date = new Date();
      s.moves = S.history.slice(1, S.idx + 1).map(function (h) { return Rules.Move(h.lastFrom, h.lastTo, h.lastPromo); });
      s.result = resultText(S.idx);
      s.brilliant = [];
      for (var i = 1; i <= S.idx; i++) if (S.history[i].brilliant) s.brilliant.push(i);
      try { Games.save(s); } catch (e) {
        UI.msg(t('Could not save the game:') + '\n' + e, 'Error', 'ok', 'error');
        return false;
      }
      S.dirty = false;
      showFlash('Game saved ✓', Pal.accentGreen());
      return true;
    });
  }
  function showFlash(text, color) { setFlash(text, color); refreshUI(false); }
  function setFlash(text, color) {
    S.flash = text; S.flashColor = color;
    clearTimeout(flashTimer);
    flashTimer = setTimeout(function () { S.flash = null; refreshUI(false); }, 3500);
  }
  function viewTo(v) {
    v = Math.max(0, Math.min(S.idx, v));
    if (v === S.viewIdx) return;
    S.viewIdx = v;
    clearSelection();
    refreshUI(false);
  }
  function canUndo() {
    if (S.mode === REPLAY || S.mode === TRAINER) return false;
    if (S.mode === FRIEND) return S.idx > 0;
    for (var j = S.idx - 1; j >= 0; j--) if (S.history[j].whiteToMove === S.humanWhite) return true;
    return false;
  }
  function undo() {
    if (!canUndo()) return;
    if (S.mode === COMPUTER) S.assisted = true;
    cancelThinking();
    S.idx--;
    if (S.mode === COMPUTER) while (S.idx > 0 && S.history[S.idx].whiteToMove !== S.humanWhite) S.idx--;
    S.viewIdx = S.idx; S.dirty = true;
    clearSelection(); refreshUI(false); maybeComputerMove();
  }
  function redo() {
    if (S.mode === REPLAY || S.mode === TRAINER || S.idx >= S.history.length - 1) return;
    cancelThinking();
    S.idx++;
    if (S.mode === COMPUTER) while (S.idx < S.history.length - 1 && S.history[S.idx].whiteToMove !== S.humanWhite) S.idx++;
    S.viewIdx = S.idx; S.dirty = true;
    clearSelection(); refreshUI(false); maybeComputerMove();
  }
  function clearSelection() { S.selected = -1; S.selMoves = []; S.dragging = false; }
  function cur() { return S.history[S.viewIdx]; }
  function viewing() { return S.viewIdx !== S.idx; }
  function canInteract() {
    if (S.mode === REPLAY || viewing() || S.thinking || S.generating || S.trainingFinished) return false;
    if (isCpu() && cur().whiteToMove !== S.humanWhite) return false;
    return resultAt(S.viewIdx) === ONGOING;
  }
  function select(sq) { S.selected = sq; S.selMoves = Rules.legalMoves(cur()).filter(function (m) { return m.from === sq; }); }
  function isTarget(sq) { return S.selMoves.some(function (m) { return m.to === sq; }); }
  function moveSound(before, after) {
    if (Rules.inCheck(after)) { Sounds.check(); return; }
    var b = 0, a = 0;
    for (var k = 1; k <= 5; k++) { b += before.capturedByWhite[k] + before.capturedByBlack[k]; a += after.capturedByWhite[k] + after.capturedByBlack[k]; }
    if (a > b) Sounds.capture();
  }
  function push(nxt, follow) {
    moveSound(S.history[S.idx], nxt);
    S.history.length = S.idx + 1;
    S.history.push(nxt);
    S.idx++;
    if (follow) S.viewIdx = S.idx;
    S.dirty = true;
  }
  function makeMove(to) {
    var cands = S.selMoves.filter(function (m) { return m.to === to; });
    if (!cands.length) return;
    var pick = Promise.resolve(cands[0]);
    if (cands.length > 1) {
      S.dragging = false;
      drawBoard();
      pick = Dialogs.askPromotion(cur().whiteToMove).then(function (promo) {
        return cands.filter(function (m) { return m.promo === promo; })[0] || cands[0];
      });
    }
    var from = cur();
    pick.then(function (mv) {
      if (cur() !== from || !canInteract()) return;
      push(Rules.apply(cur(), mv), true);
      clearSelection();
      checkBrilliant(S.idx);
      refreshUI(true);
      checkMiddlegameOver().then(function (done) { if (!done) maybeComputerMove(); });
    });
  }
  function checkBrilliant(i) {
    if (!an.available() || i < 1) return;
    var target = S.history[i];
    if (Judge.sacrificeSize(S.history[i - 1], target) < 200) return;
    var snap = S.history.slice(0, i + 1);
    Judge.isBrilliant(an, snap, i).catch(function () { return false; }).then(function (ok) {
      if (!ok || i >= S.history.length || S.history[i] !== target) return;
      target.brilliant = true;
      if (S.currentSave) S.dirty = true;
      if (isCpu()) { var st = Games.PlayerStats.current(); st.brilliant++; st.save(); }
      setFlash('Brilliant move!!', Theme.BRILLIANT);
      refreshUI(false);
    });
  }

  // ---------------------------------------------------------------- computer opponent
  function cancelThinking() { S.searchGen++; S.thinking = false; }
  function delay(ms) { return new Promise(function (r) { setTimeout(r, Math.max(0, ms)); }); }
  function maybeComputerMove() {
    if (!isCpu() || S.thinking || S.generating || S.trainingFinished || S.screen !== 'game') return;
    var p = S.history[S.idx];
    if (p.whiteToMove === S.humanWhite || resultAt(S.idx) !== ONGOING) return;
    S.thinking = true;
    S.searchGen++;
    var gen = S.searchGen, snap = S.history.slice(0, S.idx + 1), at = S.idx, e = S.elo, book = null;
    if (S.mode === COMPUTER && S.opening) {
      book = S.opening.bookMove(snap[at], rnd);
      if (book) setFlash(S.opening.name + (book[1] ? ' – ' + book[1] : ''), Pal.menuTeal());
      else if (S.inBook) setFlash(at < OPENING_PHASE_PLIES ? 'Left the known lines – the computer keeps to the ideas of the opening'
        : 'End of the known lines – the computer plays on by itself', Pal.accentOrange());
      S.inBook = !!book;
    }
    var op = S.mode === COMPUTER ? S.opening : null;
    var openingPhase = !!op && !book && at < OPENING_PHASE_PLIES;
    var judge = S.mode === TRAINER && at > 0 && snap[at - 1].whiteToMove === S.humanWhite;
    var practice = practiceTraining();
    refreshUI(false);
    var start = Date.now(), loss = -1, elo = e;
    var judging = judge ? Judge.moveLoss(an, snap, at - 1).catch(function () { return -1; }) : Promise.resolve(-1);
    judging.then(function (l) {
      loss = l;
      if (gen !== S.searchGen) throw new Error('cancelled');
      if (loss >= 0 && !practice) elo = Trainer.clamp(elo + Trainer.deltaForMove(loss));
      if (book) return book[0];
      if (openingPhase) return Judge.openingStyleMove(an, op, snap, at);
      if (elo >= 1320 && an.available()) return an.bestMove(snap, at, elo, elo >= 3200 ? 1500 : 800);
      return an.builtinBest(snap[at], elo);
    }).catch(function (err) {
      if (gen !== S.searchGen) throw err;
      return an.builtinBest(snap[at], 1400);
    }).then(function (m) {
      return delay(600 - (Date.now() - start)).then(function () { onComputerMove(gen, at, m, loss); });
    }).catch(function () {
      if (gen === S.searchGen) { S.thinking = false; refreshUI(false); }
    });
  }
  function onComputerMove(gen, at, m, loss) {
    if (gen !== S.searchGen || at !== S.idx || !isCpu() || S.trainingFinished) return;
    S.thinking = false;
    if (loss >= 0 && S.mode === TRAINER && S.tg) {
      var j = S.tg.moveJudged(loss);
      S.elo = S.tg.elo;
      setFlash(j.text, j.good ? Pal.accentGreen() : Pal.accentOrange());
    }
    if (!m || m.from < 0) { refreshUI(false); return; }
    var legal = Rules.legalMoves(S.history[S.idx]).filter(function (x) { return x.from === m.from && x.to === m.to && (x.promo || 0) === (m.promo || 0); })[0];
    if (!legal) { refreshUI(false); return; }
    var nxt = Rules.apply(S.history[S.idx], legal);
    var follow = S.viewIdx === S.idx || Rules.result(nxt) !== ONGOING;
    push(nxt, follow);
    refreshUI(follow);
    checkMiddlegameOver();
  }

  // ---------------------------------------------------------------- status and buttons
  function statusMessage() {
    var p = cur(), res = resultAt(S.viewIdx), col = Pal.text(), blue = Pal.accentBlue(), text;
    if (S.mode === REPLAY) {
      text = f('Move {0} of {1}', S.viewIdx, S.idx);
      if (S.viewIdx === S.idx && res !== ONGOING) text += '  –  ' + t(resultText(S.viewIdx));
      col = blue;
    } else {
      var humanToMove = p.whiteToMove === S.humanWhite;
      if (res === Rules.CHECKMATE) {
        if (isCpu()) text = humanToMove ? t('Checkmate! The ' + cpuName() + ' wins.') : t('Checkmate! You win!');
        else text = t('Checkmate! ' + (p.whiteToMove ? 'Black' : 'White') + ' wins.');
        col = Pal.accentYellow();
      } else if (res !== ONGOING) {
        text = t(resultText(S.viewIdx) + '.'); col = blue;
      } else {
        if (isCpu()) text = t(humanToMove ? 'Your move' : (S.mode === TRAINER ? 'Trainer' : 'Computer') + ' is thinking …');
        else text = t((p.whiteToMove ? 'White' : 'Black') + ' to move');
        if (S.mode === TRAINER) text += '   ·   ' + f('Trainer {0} Elo', S.elo);
        if (Rules.inCheck(p)) { text += ' – ' + t('Check!'); col = Pal.accentRed(); }
      }
      if (S.trainingFinished && res === ONGOING) { text = t('Training finished – click New Game for a new position'); col = Pal.accentPurple(); }
      if (viewing()) { text = f('Reviewing: move {0} of {1}', S.viewIdx, S.idx); col = blue; }
    }
    if (S.flash !== null) { text = t(S.flash); col = S.flashColor; }
    if (S.generating) {
      text = t('Setting up a new ' + (S.trainerKind === MIDDLE ? 'middlegame' : 'endgame') + ' position …');
      col = Pal.accentPurple();
    }
    return [text, col];
  }
  function refreshUI(announce) {
    if (!S.history.length) return;
    var p = cur(), res = resultAt(S.viewIdx), m = statusMessage();
    statusText.textContent = m[0];
    statusText.style.color = css(m[1]);
    UI.setEnabled(bViewBack, S.viewIdx > 0, Pal.view(), Pal.viewOff());
    UI.setEnabled(bViewFwd, S.viewIdx < S.idx, Pal.view(), Pal.viewOff());
    UI.setEnabled(bFirst, S.viewIdx > 0, Pal.view(), Pal.viewOff());
    UI.setEnabled(bLast, S.viewIdx < S.idx, Pal.view(), Pal.viewOff());
    UI.setEnabled(bLive, viewing(), Pal.view(), Pal.viewOff());
    UI.setEnabled(bUndo, canUndo(), Pal.btn(), Pal.btnOff());
    UI.setEnabled(bRedo, S.mode !== REPLAY && S.idx < S.history.length - 1, Pal.btn(), Pal.btnOff());
    UI.setEnabled(bSave, S.mode !== REPLAY && S.idx > 0, Pal.green(), Pal.greenOff());
    [bNew, bMenu, bToList].forEach(function (b) { UI.setEnabled(b, true, Pal.btn(), Pal.btnOff()); });
    updateTitle();
    modeGear.style.display = modeKey() ? '' : 'none';
    hintLamp.style.display = hintsAllowed() ? '' : 'none';
    requestEval();
    drawBoard(); drawCaps();
    if (announce && res !== ONGOING && S.mode !== REPLAY) announceEnd(p, res, m[0]);
  }
  function announceEnd(p, res, text) {
    var box = text, eloBefore = 0, eloAfter = 0, reason = null;
    var you = res === Rules.CHECKMATE ? (p.whiteToMove === S.humanWhite ? -1 : 1) : 0;
    if (!S.statsScored && isCpu()) {
      S.statsScored = true;
      var st = Games.PlayerStats.current();
      if (S.humanWhite) st.whiteGames++; else st.blackGames++;
      if (S.mode === COMPUTER && !S.opening) {
        st.addComputerGame(S.elo, you);
        var tp = Trainer.TrainerProfile.load();
        var bonus = you > 0 ? Trainer.computerWinBonus(S.elo, tp.elo) : 0;
        if (bonus > 0 && S.assisted) box += '\n\n' + t('No Elo bonus this time – you used a hint or took back a move.');
        else if (bonus > 0) {
          var before = tp.elo;
          tp.elo = Trainer.clamp(tp.elo + bonus);
          tp.save();
          eloBefore = before; eloAfter = tp.elo;
          reason = t('You beat a computer ' + (S.elo - before) + ' Elo stronger than you!');
        }
      } else if (S.mode === TRAINER && S.trainerKind === FULL) {
        if (you > 0) st.trainerWins++; else if (you < 0) st.trainerLosses++;
      } else if (you > 0 && S.trainerKind === MIDDLE) st.middleWins++;
      else if (you > 0 && S.trainerKind === END) st.endWins++;
      st.save();
    }
    if (S.mode === TRAINER && S.tg) {
      var head = t(you > 0 ? 'Checkmate! You win!' : you < 0 ? 'Checkmate! The trainer wins.' : resultText(S.viewIdx) + '.');
      var r = S.tg.finish(you, head);
      if (r) {
        box = r.box;
        if (r.reason) { eloBefore = r.eloBefore; eloAfter = r.eloAfter; reason = r.reason; }
        S.elo = S.tg.elo;
        updateTitle();
      }
    }
    drawBoard();
    UI.msg(box, 'Game over', 'ok', 'info').then(function () {
      if (reason !== null) Dialogs.showEloChange(eloBefore, eloAfter, reason);
    });
  }

  // ---------------------------------------------------------------- hints, mode settings, evaluation bar
  function hintsAllowed() { return S.mode === COMPUTER && !S.opening; }
  function requestHint() {
    if (!hintsAllowed() || S.hintRunning || viewing() || S.thinking) return;
    if (cur().whiteToMove !== S.humanWhite || resultAt(S.idx) !== ONGOING) return;
    if (S.hintFor === cur()) return;
    S.hintRunning = true;
    showFlash('Looking for the best move …', Pal.accentYellow());
    var snap = S.history.slice(0, S.idx + 1), at = S.idx, target = S.history[S.idx];
    var job = an.available() ? an.bestMove(snap, at, 3200, 1000) : an.builtinBest(target, 3200);
    job.catch(function () { return null; }).then(function (m) {
      S.hintRunning = false;
      if (!m || S.idx >= S.history.length || S.history[S.idx] !== target) { refreshUI(false); return; }
      S.hintFor = target; S.hintMove = m; S.assisted = true;
      showFlash(t('Hint:') + ' ' + Rules.squareName(m.from) + ' → ' + Rules.squareName(m.to), Pal.accentYellow());
    });
  }
  function modeKey() {
    if (S.mode === FRIEND) return 'Friend';
    if (S.mode === COMPUTER) return S.opening ? 'Openings' : 'Computer';
    if (S.mode === TRAINER) return S.trainerKind === MIDDLE ? 'Middlegame' : S.trainerKind === END ? 'Endgame' : 'Trainer';
    return null;
  }
  function modeTitle() {
    return { Friend: 'Play a Friend', Computer: 'Play the Computer', Openings: 'Openings', Trainer: 'Personal Trainer',
      Middlegame: 'Middlegame Training', Endgame: 'Endgame Training' }[modeKey()] || 'Game';
  }
  function modeSettings() {
    if (!modeKey()) return;
    Dialogs.showModeSettings(modeKey(), modeTitle()).then(function (ok) { if (ok) { requestEval(); drawBoard(); } });
  }
  function evalBarOn() { return S.screen === 'game' && Theme.evalBar(modeKey()) && !S.generating; }
  function cachedEval(p) { var v = S.evalCache.get(p); return v === undefined ? null : v; }
  function requestEval() {
    if (!evalBarOn() || S.evalRunning) return;
    var p = S.history[S.viewIdx];
    if (cachedEval(p) !== null || resultAt(S.viewIdx) !== ONGOING) return;
    S.evalRunning = true;
    var gen = S.evalGen, snap = S.history.slice(0, S.viewIdx + 1), at = S.viewIdx, ok = true;
    var job = an.available() ? an.evaluate(snap, at, null, 13) : an.builtinAnalyze(snap[at], null, 3);
    job.catch(function () { ok = false; return 0; }).then(function (s) {
      if (!snap[at].whiteToMove) s = -s;
      S.evalRunning = false;
      if (ok && gen === S.evalGen) S.evalCache.set(snap[at], s);
      drawBoard();
      if (ok) requestEval();
    });
  }

  // ---------------------------------------------------------------- board geometry and input
  function viewSize() { return [viewWrap.clientWidth, viewWrap.clientHeight]; }
  function geometry() {
    var wh = viewSize(), w = wh[0], h = wh[1];
    var barW = evalBarOn() ? Math.max(14, Math.min(22, Math.floor(Math.min(w, h) / 24))) + 8 : 0;
    var sz = Math.max(8, Math.floor((Math.min(w - barW, h) - 8) / 8));
    return { sz: sz, ox: Math.floor((w - sz * 8 - barW) / 2) + barW, oy: Math.floor((h - sz * 8) / 2), bar: barW };
  }
  function toScreen(sq) { var r = sq >> 3, c = sq & 7; return S.flipped ? [7 - r, 7 - c] : [r, c]; }
  function hit(x, y) {
    var G = geometry();
    if (x < G.ox || y < G.oy) return -1;
    var c = Math.floor((x - G.ox) / G.sz), r = Math.floor((y - G.oy) / G.sz);
    if (c > 7 || r > 7) return -1;
    if (S.flipped) { r = 7 - r; c = 7 - c; }
    return r * 8 + c;
  }
  function ownPiece(sq) {
    if (sq < 0 || !canInteract()) return false;
    var v = cur().b[sq];
    return cur().whiteToMove ? v > 0 : v < 0;
  }
  function pt(e) { var r = view.getBoundingClientRect(); return [e.clientX - r.left, e.clientY - r.top]; }
  view.addEventListener('pointerdown', function (e) {
    if (e.button !== 0) { clearSelection(); drawBoard(); return; }
    var p = pt(e), sq = hit(p[0], p[1]);
    if (S.selected >= 0 && isTarget(sq)) { makeMove(sq); return; }
    if (ownPiece(sq)) {
      select(sq);
      S.dragging = true; S.dragMoved = false;
      S.downPt = S.dragPt = p;
      try { view.setPointerCapture(e.pointerId); } catch (x) { /* ignore */ }
    } else clearSelection();
    drawBoard();
  });
  view.addEventListener('pointermove', function (e) {
    var p = pt(e), sq = hit(p[0], p[1]);
    view.style.cursor = ownPiece(sq) || isTarget(sq) ? 'pointer' : 'default';
    if (!S.dragging) return;
    if (Math.abs(p[0] - S.downPt[0]) + Math.abs(p[1] - S.downPt[1]) > 4) S.dragMoved = true;
    S.dragPt = p;
    drawBoard();
  });
  function pointerUp(e) {
    if (!S.dragging) return;
    S.dragging = false;
    var p = pt(e), sq = hit(p[0], p[1]);
    if (S.dragMoved && sq !== S.selected) {
      if (isTarget(sq)) { makeMove(sq); return; }
      clearSelection();
    }
    drawBoard();
  }
  view.addEventListener('pointerup', pointerUp);
  view.addEventListener('pointercancel', function () { S.dragging = false; drawBoard(); });
  view.addEventListener('contextmenu', function (e) { e.preventDefault(); });

  // ---------------------------------------------------------------- drawing
  var drawQueued = false;
  function drawBoard() {
    if (drawQueued) return;
    drawQueued = true;
    requestAnimationFrame(function () { drawQueued = false; paintBoard(); });
  }
  function paintBoard() {
    if (S.screen !== 'game') return;
    var wh = viewSize();
    if (wh[0] <= 0 || wh[1] <= 0) return;
    var g = Gfx.setup(view, wh[0], wh[1]), G = geometry(), sz = G.sz, ox = G.ox, oy = G.oy, p = cur();
    if (evalBarOn()) drawEvalBar(g, G);
    var checkSq = Rules.inCheck(p) ? Rules.kingSquare(p, p.whiteToMove) : -1, bt = Theme.board();
    var coordFont = Gfx.font(Math.max(9, sz / 6.5), true);
    for (var sq = 0; sq < 64; sq++) {
      var r = sq >> 3, c = sq & 7, s = toScreen(sq), x = ox + s[1] * sz, y = oy + s[0] * sz, light = (r + c) % 2 === 0;
      Gfx.fillBoardSquare(g, x, y, sz, light, s[0], s[1]);
      if (Theme.highlightLastMove && sq === p.lastTo) { g.fillStyle = 'rgba(255,235,60,0.47)'; g.fillRect(x, y, sz, sz); }
      if (sq === S.selected) { g.fillStyle = 'rgba(120,200,80,0.59)'; g.fillRect(x, y, sz, sz); }
      if (sq === checkSq) {
        var gr = g.createRadialGradient(x + sz / 2, y + sz / 2, 0, x + sz / 2, y + sz / 2, sz * 0.65);
        gr.addColorStop(0, 'rgba(255,0,0,0.9)'); gr.addColorStop(1, 'rgba(255,0,0,0)');
        g.fillStyle = gr; g.fillRect(x, y, sz, sz);
      }
      g.font = coordFont;
      g.fillStyle = css(light ? bt.dark : bt.light);
      if (s[1] === 0) { g.textAlign = 'left'; g.textBaseline = 'top'; g.fillText(String(8 - r), x + 2, y + 1); }
      if (s[0] === 7) { g.textAlign = 'right'; g.textBaseline = 'bottom'; g.fillText('abcdefgh'[c], x + sz - 2, y + sz - 1); }
      if (!(S.dragging && S.dragMoved && sq === S.selected)) Gfx.drawPiece(g, p.b[sq], x, y, sz, sz);
    }
    S.selMoves.forEach(function (m) {
      if (m.promo !== 0 && m.promo !== Rules.Q) return;
      var s2 = toScreen(m.to), x2 = ox + s2[1] * sz, y2 = oy + s2[0] * sz;
      var capture = p.b[m.to] !== 0 || (Math.abs(p.b[m.from]) === Rules.P && m.to === p.ep);
      g.beginPath();
      if (capture) {
        g.strokeStyle = 'rgba(20,60,20,0.43)'; g.lineWidth = sz * 0.08;
        g.arc(x2 + sz / 2, y2 + sz / 2, sz * 0.44, 0, Math.PI * 2); g.stroke();
      } else {
        g.fillStyle = 'rgba(20,60,20,0.35)';
        g.arc(x2 + sz / 2, y2 + sz / 2, sz * 0.15, 0, Math.PI * 2); g.fill();
      }
    });
    drawHint(g, G);
    if (p.brilliant && p.lastTo >= 0) {
      var s3 = toScreen(p.lastTo), d = sz * 0.5;
      Gfx.drawBrilliantBadge(g, ox + (s3[1] + 1) * sz - d * 0.75, oy + s3[0] * sz - d * 0.25, d);
    }
    if (S.dragging && S.dragMoved && S.selected >= 0) {
      Gfx.drawPiece(g, p.b[S.selected], S.dragPt[0] - sz * 0.55, S.dragPt[1] - sz * 0.55, sz * 1.1, sz * 1.1);
    }
    g.strokeStyle = css(Pal.frame()); g.lineWidth = 2;
    g.strokeRect(ox - 1, oy - 1, sz * 8 + 2, sz * 8 + 2);
  }
  function drawEvalBar(g, G) {
    var bw = G.bar - 8, x = G.ox - bw - 6, y = G.oy, h = G.sz * 8;
    var res = resultAt(S.viewIdx), p = cur(), known = true, s = cachedEval(p), white, label;
    if (res === Rules.CHECKMATE) { white = p.whiteToMove ? 0 : 1; label = p.whiteToMove ? '0-1' : '1-0'; }
    else if (res !== ONGOING) { white = 0.5; label = '½'; }
    else if (s !== null) {
      if (Math.abs(s) > 9000) { white = s > 0 ? 1 : 0; label = 'M' + (10000 - Math.abs(s)); }
      else {
        white = Math.max(0.04, Math.min(0.96, 1 / (1 + Math.exp(-s / 250))));
        var pawns = Math.abs(s) / 100;
        label = pawns >= 10 ? String(Math.floor(pawns)) : pawns.toFixed(1);
        if (s !== 0) label = (s > 0 ? '+' : '−') + label;
      }
    } else { white = 0.5; label = '…'; known = false; }
    var wh = Math.round(h * white), W = 'rgb(240,240,236)', Bk = 'rgb(52,52,56)';
    if (S.flipped) { g.fillStyle = W; g.fillRect(x, y, bw, wh); g.fillStyle = Bk; g.fillRect(x, y + wh, bw, h - wh); }
    else { g.fillStyle = Bk; g.fillRect(x, y, bw, h - wh); g.fillStyle = W; g.fillRect(x, y + h - wh, bw, wh); }
    g.strokeStyle = 'rgba(128,128,128,0.43)'; g.lineWidth = 1; g.strokeRect(x + 0.5, y + 0.5, bw - 1, h - 1);
    var whiteLeads = white >= 0.5, atBottom = whiteLeads !== S.flipped;
    g.font = Gfx.font(Math.max(8, bw * 0.42), true);
    g.fillStyle = known && !whiteLeads ? W : Bk;
    g.textAlign = 'center';
    g.textBaseline = atBottom ? 'bottom' : 'top';
    g.save(); g.translate(x + bw / 2, atBottom ? y + h - 3 : y + 3);
    if (g.measureText(label).width > bw) g.scale(bw / (g.measureText(label).width + 2), 1);
    g.fillText(label, 0, 0); g.restore();
  }
  function drawHint(g, G) {
    if (!S.hintFor || S.hintFor !== cur() || S.viewIdx !== S.idx) return;
    var sz = G.sz, a = toScreen(S.hintMove.from), b = toScreen(S.hintMove.to);
    g.fillStyle = 'rgba(255,200,40,0.43)';
    [a, b].forEach(function (s) { g.fillRect(G.ox + s[1] * sz, G.oy + s[0] * sz, sz, sz); });
    var ax = G.ox + a[1] * sz + sz / 2, ay = G.oy + a[0] * sz + sz / 2, bx = G.ox + b[1] * sz + sz / 2, by = G.oy + b[0] * sz + sz / 2;
    var width = Math.max(3, sz * 0.14), dx = bx - ax, dy = by - ay, ln = Math.hypot(dx, dy) || 1, ux = dx / ln, uy = dy / ln, head = width * 3;
    var baseX = bx - ux * head, baseY = by - uy * head;
    g.strokeStyle = g.fillStyle = 'rgba(240,160,20,0.78)';
    g.lineWidth = width; g.lineCap = 'round';
    g.beginPath(); g.moveTo(ax, ay); g.lineTo(baseX, baseY); g.stroke();
    var nx = -uy * head / 2, ny = ux * head / 2;
    g.beginPath(); g.moveTo(bx, by); g.lineTo(baseX + nx, baseY + ny); g.lineTo(baseX - nx, baseY - ny); g.closePath(); g.fill();
  }
  function drawCaps() {
    if (S.screen !== 'game') return;
    var w = caps.clientWidth, h = caps.clientHeight;
    if (w <= 0 || h <= 0) return;
    var g = Gfx.setup(caps, w, h), p = cur(), balance = Rules.materialBalance(p), rowH = h / 2;
    var wName = t('White'), bName = t('Black');
    if (isCpu()) {
      var cpu = ' (' + t(S.mode === TRAINER ? 'Trainer' : 'CPU') + ')', you = ' (' + t('You') + ')';
      wName += S.humanWhite ? you : cpu; bName += S.humanWhite ? cpu : you;
    }
    captureRow(g, w, wName, bName, p.capturedByWhite, false, Math.max(balance, 0), 0, rowH);
    captureRow(g, w, bName, wName, p.capturedByBlack, true, Math.max(-balance, 0), rowH, rowH);
  }
  function captureRow(g, w, name, other, captured, piecesWhite, lead, y, h) {
    var G = geometry(), x = Math.max(8, G.ox);
    g.font = Gfx.font(h * 0.4, true); g.textBaseline = 'middle'; g.textAlign = 'left';
    g.fillStyle = css(Pal.textDim());
    g.fillText(name + ':', x, y + h / 2);
    x += Math.max(g.measureText(name + ':').width, g.measureText(other + ':').width) + 8;
    var ps = h * 0.9, py = y + (h - ps) / 2, items = [], cx = x + 6;
    [Rules.Q, Rules.R, Rules.B, Rules.N, Rules.P].forEach(function (k) {
      var n = captured[k];
      if (!n) return;
      for (var i = 0; i < n; i++) { items.push([cx, k]); cx += ps * 0.5; }
      cx += ps * 0.3;
    });
    if (items.length) {
      var right = items[items.length - 1][0] + ps + 6, th = h - 6, rad = Math.min(th, 14) / 2;
      Gfx.roundRect(g, x, y + 3, right - x, th, rad);
      g.fillStyle = css(Theme.board().light); g.fill();
      items.forEach(function (it) { Gfx.drawPiece(g, piecesWhite ? it[1] : -it[1], it[0], py, ps, ps, true); });
      x = right + 4;
    } else {
      g.font = Gfx.font(h * 0.34, false, true);
      g.fillStyle = css(Pal.textFaint());
      var s = t('nothing captured yet');
      g.fillText(s, x, y + h / 2);
      x += g.measureText(s).width;
    }
    if (lead > 0) {
      g.font = Gfx.font(h * 0.46, true);
      g.fillStyle = css(Pal.accentGreen());
      g.fillText('+' + lead, x + (items.length ? 4 : 10), y + h / 2);
    }
  }
  new ResizeObserver(function () { drawBoard(); drawCaps(); }).observe(game);

  // ---------------------------------------------------------------- keys and leaving
  document.addEventListener('keydown', function (e) {
    if (UI.dialogOpen()) return;
    if (e.key === 'F11') { e.preventDefault(); toggleFullscreen(); return; }
    if (S.screen === 'list') {
      if (e.key === 'Enter') openSelected();
      else if (e.key === 'Delete') deleteSelected();
      else if (e.key === 'ArrowDown' && S.listSel < S.listGames.length - 1) { S.listSel++; markSel(); e.preventDefault(); }
      else if (e.key === 'ArrowUp' && S.listSel > 0) { S.listSel--; markSel(); e.preventDefault(); }
      return;
    }
    if (S.screen !== 'game') return;
    var ctrl = e.ctrlKey || e.metaKey, k = e.key.toLowerCase();
    if (e.key === 'ArrowLeft') viewTo(S.viewIdx - 1);
    else if (e.key === 'ArrowRight') viewTo(S.viewIdx + 1);
    else if (e.key === 'Home') viewTo(0);
    else if (e.key === 'End' || e.key === 'Escape') viewTo(S.idx);
    else if (ctrl && k === 'z') undo();
    else if (ctrl && k === 'y') redo();
    else if (ctrl && k === 's') saveGame();
    else return;
    e.preventDefault();
  });
  root.addEventListener('beforeunload', function (e) {
    if (S.screen === 'game' && S.mode !== REPLAY && S.dirty && S.idx > 1) { e.preventDefault(); e.returnValue = ''; }
  });

  // ---------------------------------------------------------------- start
  function loadFont() {
    if (!root.CHESS_FONT_B64 || typeof FontFace === 'undefined') return Promise.resolve();
    try {
      var bin = atob(root.CHESS_FONT_B64), u = new Uint8Array(bin.length);
      for (var i = 0; i < bin.length; i++) u[i] = bin.charCodeAt(i);
      var face = new FontFace('ChessGlyphs', u.buffer);
      return face.load().then(function (ff) { document.fonts.add(ff); }).catch(function () { /* system font */ });
    } catch (e) { return Promise.resolve(); }
  }
  function registerServiceWorker() {
    if (!/^https?:$/.test(location.protocol) || !('serviceWorker' in navigator)) return;
    var link = document.createElement('link');
    link.rel = 'manifest'; link.href = 'manifest.json';
    document.head.appendChild(link);
    root.addEventListener('load', function () { navigator.serviceWorker.register('sw.js').catch(function () { /* offline cache not available */ }); });
  }
  function start() {
    registerServiceWorker();
    Theme.loadCustom().catch(function () { /* no IndexedDB */ }).then(function () {
      Theme.load();
      Lang.load();
      UI.applyPalette();
      return loadFont();
    }).then(function () {
      Gfx.clearPieceCache();
      applyColors();
      retranslate();
      Lang.onChange(languageChanged);
      an.init().then(function (ok) { document.documentElement.setAttribute('data-engine', ok ? 'stockfish' : 'built-in'); });
      showMenu();
      document.body.classList.add('ready');
      var first = Lang.isChosen() ? Promise.resolve() : Dialogs.chooseLanguage(true);
      return first.then(function () { if (!Welcome.alreadyShown()) return Welcome.show(learn); });
    });
  }
  root.App = { state: S, start: start, startFriend: startFriend, showMenu: showMenu, refresh: function () { refreshUI(false); } };
  start();
})(typeof self !== 'undefined' ? self : this);

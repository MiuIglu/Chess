/* "Welcome to Chess Offline": shown once at the first start, then a short tour of every button.
   Port of src/Welcome.cs (same texts). */
(function (root) {
  'use strict';
  var Pal = Theme.Pal, css = Theme.css, el = UI.el, t = function (s) { return Lang.t(s); };
  var GITHUB_URL = 'https://github.com/MiuIglu/Chess', FLAG = 'welcome-shown.txt';
  var W = {};
  W.alreadyShown = function () { return Store.exists(FLAG); };

  /* Small colored square with a symbol – stands for one of the big menu buttons. */
  function tourIcon(color, symbol) {
    return UI.paintBox(46, 46, function (g, w, h) {
      Gfx.roundRect(g, 2, 2, w - 5, h - 5, 10); g.fillStyle = css(color); g.fill();
      g.fillStyle = css(Pal.textOn(color)); g.font = Gfx.font(symbol.length > 2 ? 15 : 23, true);
      g.textAlign = 'center'; g.textBaseline = 'middle'; g.fillText(symbol, w / 2 - 1, h / 2);
    }, null, 'tour-icon');
  }
  function badgeIcon(name) { var b = UI.badge(name, '', null, 46); b.disabled = true; b.classList.add('static'); return b; }
  function link() { return el('a', { class: 'gh-link', href: GITHUB_URL, target: '_blank', rel: 'noopener', text: GITHUB_URL }); }

  W.show = function (openLearn) {
    var d = new UI.Dialog('Welcome to Chess Offline', 880, { noClose: true, cls: 'welcome' });
    var pages = [], page = 0;
    function newPage() { var p = el('div', { class: 'wpage' }); pages.push(p); d.add(p); return p; }
    // page 1: welcome
    var p1 = newPage();
    var icon = UI.paintBox(150, 150, function (g, w) { Gfx.drawIcon(g, w); }, null, 'welcome-icon');
    p1.appendChild(icon);
    p1.appendChild(UI.label('Welcome to Chess Offline', 'title center'));
    p1.appendChild(UI.label('Play chess on your computer – no internet, no account, no ads.', 'soft big center'));
    p1.appendChild(UI.label('Click Continue for a short tour: it shows you everything the game can do.', 'dim center'));
    p1.appendChild(UI.label('Free and open source – the whole code is on GitHub.', 'bold center', Pal.accentGreen()));
    p1.appendChild(UI.label('Created by @MiuIglu', 'bold big center'));
    p1.appendChild(UI.label('Made with the help of Claude (AI by Anthropic)', 'dim small center'));
    p1.appendChild(el('div', { class: 'center' }, [link()]));
    // pages 2 and 3: the tour
    function listPage(title, rows, footer) {
      var p = newPage();
      p.appendChild(UI.label(title, 'h1'));
      rows.forEach(function (r) {
        p.appendChild(el('div', { class: 'tour-row' }, [r[0](), el('div', {}, [UI.label(r[1], 'bold big'), UI.label(r[2], 'soft')])]));
      });
      if (footer) p.appendChild(UI.label(footer, 'dim italic'));
    }
    listPage('Ways to play', [
      [function () { return tourIcon(Pal.green(), '1v1'); }, 'Play a Friend  (1 vs 1)', 'Two players on one computer – you take turns making your moves.'],
      [function () { return tourIcon(Pal.menuBlue(), '♚'); }, 'Play the Computer', 'Choose how strong the computer is: from beginner up to Stockfish at full strength.'],
      [function () { return tourIcon(Pal.menuTeal(), '♜'); }, 'Openings', 'Practise famous openings: the computer plays the real lines, so you learn them by playing.'],
      [function () { return tourIcon(Pal.menuPurple(), 'Elo'); }, 'Personal Trainer', 'An opponent that adapts to you. Good moves make it stronger – its Elo is your rating.'],
      [function () { return tourIcon(Pal.menuPurpleDim(), '♛'); }, 'Middlegame & Endgame Training', 'Start right in the middle or at the end of a game. Unlocked after your first full game against the trainer.'],
      [function () { return tourIcon(Pal.menuBrown(), '▤'); }, 'Saved Games', 'Save any game with the Save button and watch it again later, move by move.']
    ], null);
    listPage('The round buttons at the top', [
      [function () { return badgeIcon('learn'); }, 'Learn Chess', 'How every piece moves, special rules like en passant and castling – with exercises.'],
      [function () { return badgeIcon('language'); }, 'Language', 'Change the language of the game at any time.'],
      [function () { return badgeIcon('brilliant'); }, 'Brilliant moves', 'Find out what a brilliant move (!!) is and when you get one.'],
      [function () { return badgeIcon('design'); }, 'Design', 'Change the board and the pieces – or upload your own pictures.'],
      [function () { return badgeIcon('gear'); }, 'Settings', 'Sounds, dark or light mode and the colors of the buttons.'],
      [function () { return badgeIcon('stats'); }, 'Stats', 'Your rating, your wins and losses and your brilliant moves.'],
      [function () { return badgeIcon('fullscreen'); }, 'Fullscreen', 'Play in fullscreen – also with the F11 key. Esc leaves fullscreen.']
    ], 'During a game you can also save it, take back moves and look at earlier moves.');
    // page 4: ready
    var p4 = newPage();
    p4.appendChild(UI.label('Ready to play?', 'title center'));
    p4.appendChild(UI.label('New to chess? No problem: learn how every piece moves and try it out with exercises.', 'soft big center'));
    var learnB = UI.button("♞  I don't know how to play chess", Theme.C(214, 128, 30), function () { openLearn(); }, 'learn-big');
    UI.colors(learnB, Theme.C(214, 128, 30), Theme.C(255, 255, 255));
    p4.appendChild(el('div', { class: 'center' }, [learnB]));
    p4.appendChild(UI.label('You can open this any time with the round knight button at the top right.', 'dim center'));
    p4.appendChild(UI.label('Source code, updates and help on GitHub:', 'dim center'));
    p4.appendChild(el('div', { class: 'center' }, [link()]));

    var back = UI.button('◀  Back', Pal.btn(), function () { go(page - 1); });
    var dots = el('div', { class: 'dots' });
    var nextB = UI.button('Continue  ▶', Pal.green(), function () { if (page === pages.length - 1) d.close(true); else go(page + 1); });
    d.foot.classList.add('spread');
    d.foot.appendChild(back); d.foot.appendChild(dots); d.foot.appendChild(nextB);
    d.defaultButton = nextB;
    function go(p) {
      page = Math.max(0, Math.min(pages.length - 1, p));
      pages.forEach(function (pg, i) { pg.style.display = i === page ? '' : 'none'; });
      back.style.visibility = page > 0 ? 'visible' : 'hidden';
      UI.setText(nextB, page === pages.length - 1 ? "Let's play!" : 'Continue  ▶');
      dots.innerHTML = '';
      pages.forEach(function (x, i) { dots.appendChild(el('span', { class: 'dot' + (i === page ? ' on' : '') })); });
      d.body.scrollTop = 0;
    }
    go(0);
    return d.show().then(function () {
      var n = new Date();
      Store.writeText(FLAG, n.getFullYear() + '-' + (n.getMonth() < 9 ? '0' : '') + (n.getMonth() + 1) + '-' + (n.getDate() < 10 ? '0' : '') + n.getDate());
    });
  };

  root.Welcome = W;
})(typeof self !== 'undefined' ? self : this);

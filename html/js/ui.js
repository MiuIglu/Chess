/* Small UI toolkit in the app's style: flat colored buttons, round badges, dialogs and message boxes.
   Port of src/Msg.cs and the controls of src/Program.cs (FlatButton, RoundBadge, Dialog). */
(function (root) {
  'use strict';
  var Pal = Theme.Pal, css = Theme.css, t = function (s) { return Lang.t(s); };
  var UI = {};

  UI.el = function (tag, attrs, children) {
    var e = document.createElement(tag);
    if (attrs) Object.keys(attrs).forEach(function (k) {
      var v = attrs[k];
      if (k === 'class') e.className = v;
      else if (k === 'text') e.textContent = v;
      else if (k === 'style') Object.assign(e.style, v);
      else if (k.indexOf('on') === 0) e.addEventListener(k.substring(2), v);
      else e.setAttribute(k, v);
    });
    (children || []).forEach(function (c) { if (c) e.appendChild(typeof c === 'string' ? document.createTextNode(c) : c); });
    return e;
  };
  var el = UI.el;

  /* CSS variables from the palette (dark / light mode and your own colors). */
  UI.applyPalette = function () {
    var r = document.documentElement.style;
    r.setProperty('--bg', css(Pal.background())); r.setProperty('--panel', css(Pal.panel())); r.setProperty('--frame', css(Pal.frame()));
    r.setProperty('--text', css(Pal.text())); r.setProperty('--text-soft', css(Pal.textSoft())); r.setProperty('--text-dim', css(Pal.textDim()));
    r.setProperty('--text-faint', css(Pal.textFaint())); r.setProperty('--btn', css(Pal.btn())); r.setProperty('--view', css(Pal.view()));
    r.setProperty('--view-text', css(Pal.textOn(Pal.view()))); r.setProperty('--btn-text', css(Pal.textOn(Pal.btn())));
    r.setProperty('--hover', css(Pal.blend(Pal.btn(), Pal.text(), 0.12)));
    var meta = document.querySelector('meta[name=theme-color]');
    if (meta) meta.setAttribute('content', css(Pal.background()));
    document.documentElement.style.colorScheme = Pal.darkBackground() ? 'dark' : 'light';
  };

  // ---------------------------------------------------------------- buttons
  /* Flat colored button; the text color is readable on its background. Text is translated. */
  UI.button = function (text, back, onClick, cls) {
    var b = el('button', { class: 'flat' + (cls ? ' ' + cls : ''), type: 'button' });
    UI.setText(b, text);
    UI.colors(b, back || Pal.btn());
    if (onClick) b.addEventListener('click', function (e) { if (!b.disabled) onClick(e); });
    return b;
  };
  UI.setText = function (b, text) { b.textContent = t(text); };
  UI.colors = function (b, back, fore, offBack) {
    fore = fore || Pal.textOn(back);
    var off = offBack || back;
    b.style.setProperty('--b', css(back));
    b.style.setProperty('--f', css(fore));
    b.style.setProperty('--h', css(Pal.blend(back, Pal.textOn(back), 0.12)));
    b.style.setProperty('--p', css(Pal.blend(back, [0, 0, 0, 255], 0.15)));
    b.style.setProperty('--ob', css(off));
    b.style.setProperty('--of', css(Pal.blend(fore, off, 0.45)));
  };
  /* Like SetEnabled in MainForm: a disabled button takes the faded color. */
  UI.setEnabled = function (b, on, onColor, offColor) { b.disabled = !on; UI.colors(b, onColor, Pal.textOn(onColor), offColor); };

  /* Radio buttons that look like buttons; returns {el, value(), buttons}. */
  UI.toggles = function (names, current, cls) {
    var wrap = el('div', { class: 'toggles' + (cls ? ' ' + cls : '') }), value = current, buttons = [];
    names.forEach(function (n, i) {
      var b = el('button', { class: 'toggle', type: 'button', text: t(n) });
      b.addEventListener('click', function () { value = i; buttons.forEach(function (x, k) { x.classList.toggle('on', k === i); }); if (wrap.onchange) wrap.onchange(i); });
      b.classList.toggle('on', i === current);
      buttons.push(b);
      wrap.appendChild(b);
    });
    return { el: wrap, value: function () { return value; }, buttons: buttons };
  };
  UI.check = function (text, checked, cls) {
    var input = el('input', { type: 'checkbox' });
    input.checked = !!checked;
    var lab = el('label', { class: 'check' + (cls ? ' ' + cls : '') }, [input, el('span', { text: t(text) })]);
    return { el: lab, input: input };
  };
  UI.label = function (text, cls, color, raw) {
    var l = el('div', { class: 'lbl' + (cls ? ' ' + cls : '') });
    l.textContent = raw ? text : t(text);
    if (color) l.style.color = css(color);
    return l;
  };

  /* Round badge button painted on a canvas (Gfx.paint[name]). */
  UI.badge = function (name, tip, onClick, size) {
    size = size || 46;
    var b = el('button', { class: 'badge', type: 'button', title: t(tip || ''), 'aria-label': t(tip || name) });
    var cv = el('canvas');
    b.appendChild(cv);
    b.style.width = b.style.height = size + 'px';
    b.repaint = function (arg) { var g = Gfx.setup(cv, size, size); Gfx.paint[name](g, size, arg); };
    b.repaint();
    if (onClick) b.addEventListener('click', onClick);
    return b;
  };

  /* A canvas painted by a function (g, w, h); clicks call onClick(x, y). */
  UI.paintBox = function (w, h, paint, onClick, cls) {
    var cv = el('canvas', { class: 'paintbox' + (cls ? ' ' + cls : '') });
    cv.repaint = function () { var g = Gfx.setup(cv, w, h); paint(g, w, h); };
    cv.repaint();
    if (onClick) {
      cv.style.cursor = 'pointer';
      cv.addEventListener('click', function (e) { var r = cv.getBoundingClientRect(); onClick((e.clientX - r.left) * w / r.width, (e.clientY - r.top) * h / r.height); });
    }
    return cv;
  };

  // ---------------------------------------------------------------- dialogs
  var stack = [];
  /* A modal window. body: append the content; foot: the buttons. show() resolves with the value given to close(). */
  function Dialog(title, width, opts) {
    opts = opts || {};
    var self = this;
    this.overlay = el('div', { class: 'overlay' });
    this.box = el('div', { class: 'dialog' + (opts.cls ? ' ' + opts.cls : ''), role: 'dialog' });
    this.box.style.maxWidth = (width || 480) + 'px';
    if (title !== null) {
      this.head = el('div', { class: 'dlg-title' }, [el('span', { text: opts.rawTitle ? title : t(title) })]);
      if (!opts.noClose) this.head.appendChild(el('button', { class: 'dlg-x', type: 'button', 'aria-label': t('Cancel'), text: '✕', onclick: function () { self.close(opts.cancelValue); } }));
      this.box.appendChild(this.head);
    }
    this.body = el('div', { class: 'dlg-body' });
    this.foot = el('div', { class: 'dlg-foot' });
    this.box.appendChild(this.body);
    this.box.appendChild(this.foot);
    this.overlay.appendChild(this.box);
    this.cancelValue = opts.cancelValue;
    this.noClose = !!opts.noClose;
    this.defaultButton = null;
  }
  Dialog.prototype.button = function (text, color, value, isDefault) {
    var self = this;
    var b = UI.button(text, color, function () { self.close(typeof value === 'function' ? value() : value); });
    this.foot.appendChild(b);
    if (isDefault) this.defaultButton = b;
    return b;
  };
  Dialog.prototype.add = function (node) { this.body.appendChild(node); return node; };
  Dialog.prototype.show = function () {
    var self = this;
    return new Promise(function (resolve) {
      self.resolve = resolve;
      document.body.appendChild(self.overlay);
      stack.push(self);
      if (self.defaultButton) setTimeout(function () { try { self.defaultButton.focus({ preventScroll: true }); } catch (e) { /* ignore */ } }, 0);
    });
  };
  Dialog.prototype.close = function (value) {
    if (!this.resolve) return;
    var r = this.resolve;
    this.resolve = null;
    if (this.overlay.parentNode) this.overlay.parentNode.removeChild(this.overlay);
    stack.splice(stack.indexOf(this), 1);
    r(value);
  };
  UI.Dialog = Dialog;
  UI.dialogOpen = function () { return stack.length > 0; };
  document.addEventListener('keydown', function (e) {
    var d = stack[stack.length - 1];
    if (!d) return;
    if (e.key === 'Escape' && !d.noClose) { e.preventDefault(); d.close(d.cancelValue); }
    else if (e.key === 'Enter' && d.defaultButton && document.activeElement && document.activeElement.tagName !== 'TEXTAREA' &&
      document.activeElement.tagName !== 'BUTTON') { e.preventDefault(); d.defaultButton.click(); }
  });

  // ---------------------------------------------------------------- message box
  var ICONS = { info: ['rgb(27,160,150)', 'i'], warning: ['rgb(232,160,40)', '!'], error: ['rgb(205,60,50)', '×'], question: ['rgb(70,130,210)', '?'] };
  var BUTTONS = { ok: ['OK'], yesno: ['Yes', 'No'], yesnocancel: ['Yes', 'No', 'Cancel'], okcancel: ['OK', 'Cancel'] };
  /* Message box with translated buttons. Resolves {result: 'ok'|'yes'|'no'|'cancel', checked}. */
  UI.msgWithCheck = function (text, caption, buttons, icon, dflt, checkText) {
    var names = BUTTONS[buttons || 'ok'];
    dflt = Math.min(dflt || 0, names.length - 1);
    var closed = names.indexOf('Cancel') >= 0 ? 'cancel' : names[names.length - 1].toLowerCase();
    var d = new Dialog(caption, 480, { cancelValue: closed });
    var ic = ICONS[icon || 'info'] || ICONS.info;
    var row = el('div', { class: 'msg-row' }, [el('div', { class: 'msg-icon', text: ic[1], style: { background: ic[0] } }), el('div', { class: 'msg-text', text: t(text) })]);
    d.add(row);
    var chk = checkText ? UI.check(checkText, false, 'dim') : null;
    if (chk) d.add(chk.el);
    names.forEach(function (n, i) { d.button(n, i === dflt ? Pal.green() : Pal.btn(), n.toLowerCase(), i === dflt); });
    return d.show().then(function (r) { return { result: r || closed, checked: !!(chk && chk.input.checked) }; });
  };
  UI.msg = function (text, caption, buttons, icon, dflt) {
    return UI.msgWithCheck(text, caption, buttons, icon, dflt, null).then(function (r) { return r.result; });
  };

  root.UI = UI;
})(typeof self !== 'undefined' ? self : this);

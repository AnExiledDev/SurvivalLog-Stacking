// Stacking's split picker. Runs in Root.html, the document every game page iframe sits in, and draws over all of
// them in the same colours as the other mods' windows. Shows which stack is being split, asks how many units of a dropped stack to
// move and answers through vuplex.postMessage("slmod|stacking|split|<token>|<units>" or "slmod|stacking|cancel|<token>").
// Says "slmod|stacking|shown|<token>" once the picker is on screen and again whenever the plugin checks on it, or
// "slmod|stacking|gone|<token>" when it is not; the plugin gives the game its keys and clicks back on gone or silence.
// Driven by window.__slstacking. The plugin sends this whole script ahead of every call, so it installs itself once,
// and says "slmod|stacking|ready" when it does: after a reload, that tells the plugin any picker it had open is gone.
(function () {
  if (window.__slstacking) return;

  var PREFIX = 'slmod|stacking|';

  var ui = null;
  // The plugin sends the picker's words in the game's language with every open (Texts.cs); English stands in until then.
  var words = { title: 'Split stack', hint: 'How many to move: 1 to {0}', half: 'Half', max: 'Max', cancel: 'Cancel', split: 'Split', left: 'Left in this stack: {0}' };
  var asked = null;

  function send(message) {
    try {
      if (window.vuplex) window.vuplex.postMessage(PREFIX + message);
    } catch (e) {}
  }

  function el(tag, className, text) {
    var node = document.createElement(tag);

    if (className) node.className = className;
    if (text != null) node.textContent = text;

    return node;
  }

  function button(text, action, extraClass) {
    var node = el('button', 'sls-btn' + (extraClass ? ' ' + extraClass : ''), text);
    node.setAttribute('data-act', action);

    return node;
  }

  // Flat on purpose: shadows, filters and gradients are slow in the game's web view.
  var CSS = [
    '#sls-root{position:fixed;inset:0;z-index:2147483002;display:none;align-items:center;justify-content:center;background:#0000008c;font:13px/1.35 "Noto Sans SC","Microsoft YaHei","PingFang SC",sans-serif;color:#ece6da;user-select:none}',
    '#sls-root *{box-sizing:border-box}',
    '#sls-root [hidden]{display:none}',
    '.sls-plate{width:380px;overflow:hidden;border-radius:14px;border:1px solid #ffffff1c;background:#17130f}',
    '.sls-head{display:flex;align-items:center;gap:12px;padding:12px 16px;background:#211b16;border-bottom:1px solid #ffffff1c}',
    '.sls-ic{flex:none;width:48px;height:48px;padding:4px;border-radius:9px;border:1px solid #ffffff1c;background:#2c251e}',
    '.sls-ic img{display:block;width:100%;height:100%;object-fit:contain}',
    '.sls-names{min-width:0;flex:1}',
    '.sls-title{font-size:17px;font-weight:700;color:#f4efe6}',
    '.sls-item{color:#a9a196;overflow-wrap:anywhere}',
    '.sls-body{display:flex;flex-direction:column;gap:12px;padding:14px 16px}',
    '.sls-hint,.sls-left{color:#a9a196}',
    '.sls-row{display:flex;align-items:center;gap:8px}',
    '.sls-num{flex:none;width:72px;height:34px;padding:0 6px;font:inherit;font-size:16px;font-weight:700;text-align:center;color:#ffc933;background:#0e0b09;border:1px solid #ffffff1c;border-radius:8px;outline:none;user-select:text}',
    '.sls-num:focus{border-color:#c9a46a}',
    '.sls-num::-webkit-inner-spin-button,.sls-num::-webkit-outer-spin-button{-webkit-appearance:none;margin:0}',
    '.sls-range{flex:1;min-width:0;margin-left:6px;accent-color:#ffc933;cursor:pointer}',
    '.sls-quick,.sls-foot{display:flex;gap:8px}',
    '.sls-quick .sls-btn{flex:1}',
    '.sls-foot{align-items:center;justify-content:flex-end;padding:12px 16px;background:#211b16;border-top:1px solid #ffffff1c}',
    '.sls-left{flex:1;min-width:0}',
    '.sls-btn{font:inherit;color:#ece6da;min-height:34px;padding:6px 14px;border-radius:8px;border:1px solid #ffffff1c;background:#40372d;cursor:pointer}',
    '.sls-btn:hover{background:#5a4d3e}',
    '.sls-btn.sls-step{flex:none;width:34px;padding:0;font-size:18px;line-height:1}',
    '.sls-btn.sls-go{font-weight:700;color:#17130f;background:#ffc933;border-color:#ffc933}',
    '.sls-btn.sls-go:hover{background:#ffd75e}'
  ].join('\n');

  function build() {
    if (ui && document.body.contains(ui.root)) return;

    addStyle();

    var root = el('div');
    root.id = 'sls-root';
    var plate = el('div', 'sls-plate');

    var head = el('div', 'sls-head');
    var tile = el('div', 'sls-ic');
    var picture = el('img');
    var names = el('div', 'sls-names');
    var title = el('div', 'sls-title', words.title);
    var item = el('div', 'sls-item');
    // A picture that will not load leaves no empty frame behind.
    picture.addEventListener('error', function () { tile.hidden = true; });
    tile.appendChild(picture);
    names.appendChild(title);
    names.appendChild(item);
    head.appendChild(tile);
    head.appendChild(names);

    var hint = el('div', 'sls-hint');
    var row = el('div', 'sls-row');
    var number = el('input', 'sls-num');
    number.type = 'number';
    number.min = '1';
    var slider = el('input', 'sls-range');
    slider.type = 'range';
    slider.min = '1';
    row.appendChild(button('-', 'less', 'sls-step'));
    row.appendChild(number);
    row.appendChild(button('+', 'more', 'sls-step'));
    row.appendChild(slider);

    var quick = el('div', 'sls-quick');
    quick.appendChild(button('1', 'one'));
    quick.appendChild(button(words.half, 'half'));
    quick.appendChild(button(words.max, 'max'));

    var body = el('div', 'sls-body');
    body.appendChild(hint);
    body.appendChild(row);
    body.appendChild(quick);

    var foot = el('div', 'sls-foot');
    var left = el('div', 'sls-left');
    foot.appendChild(left);
    foot.appendChild(button(words.cancel, 'cancel'));
    foot.appendChild(button(words.split, 'split', 'sls-go'));

    plate.appendChild(head);
    plate.appendChild(body);
    plate.appendChild(foot);
    root.appendChild(plate);

    document.body.appendChild(root);
    // Exiled's Toolkit draws the picker at the player's UI size; the backdrop fills the screen at any size, so the
    // plate is what has to fit.
    (window.ExiledToolkitReady = window.ExiledToolkitReady || []).push(function (etk) {
      etk.size(root, { mod: 'Stacking', fit: plate });
    });

    // Nothing under the picker may see its clicks; a press on the dimmed area around it cancels. A press on the plate
    // itself keeps the focus in the number box, so typing and Enter still reach it.
    root.addEventListener('mousedown', function (e) {
      e.stopPropagation();

      if (e.target === root) cancel();
      else if (!e.target.closest('input,button')) e.preventDefault();
    });
    root.addEventListener('click', onClick);
    number.addEventListener('input', function () {
      var units = parseInt(number.value, 10);

      if (isNaN(units)) return;

      slider.value = String(clamp(units));
      showLeft(clamp(units));
    });
    slider.addEventListener('input', function () {
      number.value = slider.value;
      showLeft(clamp(parseInt(slider.value, 10)));
    });

    ui = { root: root, title: title, tile: tile, picture: picture, item: item, hint: hint, number: number, slider: slider, left: left };
  }

  // The style outlives a lost root, so a rebuild must not stack another copy of it.
  function addStyle() {
    if (document.getElementById('sls-style')) return;

    var style = el('style');
    style.id = 'sls-style';
    style.textContent = CSS;
    document.head.appendChild(style);
  }

  function onClick(e) {
    var target = e.target.closest('[data-act]');

    if (!target || !asked) return;

    e.stopPropagation();
    var act = target.getAttribute('data-act');

    if (act === 'less') setUnits(typedUnits() - 1);
    else if (act === 'more') setUnits(typedUnits() + 1);
    else if (act === 'one') setUnits(1);
    else if (act === 'half') setUnits(asked.suggested);
    else if (act === 'max') setUnits(asked.max);
    else if (act === 'cancel') cancel();
    else if (act === 'split') commit();
  }

  // Listens on the whole window, ahead of the page, so Enter and Esc work wherever the focus went, and no key typed
  // into the picker reaches the page under it.
  function onKey(e) {
    if (!asked) return;

    e.stopPropagation();

    if (e.key === 'Enter') {
      e.preventDefault();
      commit();
    } else if (e.key === 'Escape') {
      e.preventDefault();
      cancel();
    }
  }

  function clamp(units) {
    return Math.min(asked.max, Math.max(1, units));
  }

  // What the number box holds; the slider still has the last good number while the box is empty.
  function typedUnits() {
    var units = parseInt(ui.number.value, 10);

    return isNaN(units) ? parseInt(ui.slider.value, 10) : units;
  }

  function showLeft(units) {
    ui.left.textContent = asked.count > 0 ? words.left.replace('{0}', asked.count - units) : '';
  }

  function setUnits(units) {
    var value = String(clamp(units));
    ui.number.value = value;
    ui.slider.value = value;
    showLeft(clamp(units));
    ui.number.focus();
    ui.number.select();
  }

  function commit() {
    if (!asked) return;

    var units = parseInt(ui.number.value, 10);

    if (isNaN(units)) {
      setUnits(asked.suggested);

      return;
    }

    // Clamped before hide(), which forgets the stack's size.
    var answer = 'split|' + asked.token + '|' + clamp(units);
    hide();
    send(answer);
  }

  function cancel() {
    if (!asked) return;

    var token = asked.token;
    hide();
    send('cancel|' + token);
  }

  function hide() {
    asked = null;

    if (ui) ui.root.style.display = 'none';
  }

  // stack is the one being split: {name, icon, count}. The picker still works without its name or picture.
  function open(token, max, suggested, said, stack) {
    if (said) words = said;

    build();
    relabel();
    asked = { token: token, max: max, suggested: suggested, count: stack ? stack.count : 0 };
    showStack(stack || {});
    ui.hint.textContent = words.hint.replace('{0}', max);
    ui.number.max = String(max);
    ui.slider.max = String(max);
    ui.root.style.display = 'flex';
    setUnits(suggested);
    send('shown|' + token);
  }

  function showStack(stack) {
    ui.item.textContent = stack.name ? stack.name + ' x' + stack.count : '';
    ui.tile.hidden = !stack.icon;

    // Without this, a picture that failed to load last time fails without a word and leaves an empty frame.
    ui.picture.removeAttribute('src');

    if (stack.icon) ui.picture.src = stack.icon;
  }

  // A picker built in one language keeps its nodes when the game switches to the other, so its words are set at every open.
  function relabel() {
    ui.title.textContent = words.title;

    ['half', 'max', 'cancel', 'split'].forEach(function (action) {
      var node = ui.root.querySelector('[data-act="' + action + '"]');

      if (node) node.textContent = words[action];
    });
  }

  // Closed by the plugin (the bag closed, Esc, or no answer in time): no answer is sent.
  function close() {
    hide();
  }

  function check(token) {
    send((isShowing(token) ? 'shown|' : 'gone|') + token);
  }

  function isShowing(token) {
    return !!asked && asked.token === token && !!ui && document.body.contains(ui.root) && ui.root.style.display === 'flex';
  }

  window.__slstacking = { open: open, close: close, check: check };
  window.addEventListener('keydown', onKey, true);
  send('ready');
})();

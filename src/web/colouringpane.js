'use strict';
// Manage colouring, the page of its pane (docs/plans/executed/46-PLAN-colouring-sets.md 3.8): docked in a frame of its window's
// page, or floating, laid out as Manage filters (filterspane.js). Its window's page sends the colouring sets, the fields
// there are, the kept filter sets (Lines from filter...) and, opened for a pane, that pane with the set it uses
// (`colouring`). At the left the sets, each with its key and whether new panes get it. At the right the set chosen: its
// name, its colourings in order (on/off, name, a sample in its look); under them the colouring chosen: its name and look
// (text colour, background, each with the palette or a colour of its own and an intensity; bold, italic) and its
// filter's lines, the line chosen edited with Manage filters' own code (filterlines.js). Every change is written
// (`save`), and the panes using that set follow at once.

let colouring = { sets: [], default: null };
let fields = [];         // [{ id, title, kind (filters.js filterKind), slow }]: for the lines
let filterKept = [];     // the kept filter sets, [{ name, lines }]: Lines from filter...
let pane = null;         // { id, title, set, before }: the pane it was opened for, the set it uses now and when it opened
let chosen = null;       // the set chosen: its name
let chosenC = 0;         // the colouring chosen (its editor shows); picked: the colourings chosen for Copy to set
let picked = new Set([0]);
let chosenLine = 0;
let keyNote = '';

const manageEl = document.getElementById('manage');
const fieldOf = id => fields.find(f => f.id === id) ?? { id, title: id.split('.').pop(), kind: 'text', slow: slowField(id) };
const titleOf = id => fieldOf(id).title;
const clone = x => JSON.parse(JSON.stringify(x));
const setNamed = name => colouring.sets.find(s => s.name.toLowerCase() === String(name ?? '').toLowerCase());
const saveColouring = (next, renamed = null) => toWindow({ kind: 'save', colouring: next, renamed });

paneHandlers.colouring = m => {
  colouring = m.colouring ?? colouring;
  colouring.sets ??= [];
  fields = m.fields ?? fields;
  filterKept = m.filters ?? filterKept;
  if (m.pane !== undefined) {
    pane = m.pane;
    // Opened for a pane: the set it uses chosen.
    if (m.pane && m.paneFirst && setNamed(pane.set)) { chosen = setNamed(pane.set).name; choose(0); }
  }
  if (m.split) manageEl.style.setProperty('--cs-left', `${m.split}px`);
  if (m.splitTop) manageEl.style.setProperty('--co-top', `${m.splitTop}px`);
  if (!setNamed(chosen)) { chosen = colouring.sets[0]?.name ?? null; choose(0); }
  draw();
};
paneHandlers.keyRefused = m => { keyNote = m.text ?? ''; draw(); };

// A name or a Yes asked of the window's page: its answer.
let asks = 0;
const asked = new Map();
function askWindowPage(m) {
  const req = ++asks;
  toWindow({ kind: 'ask', req, ...m });
  return new Promise(resolve => asked.set(req, resolve));
}
paneHandlers.answer = m => { asked.get(m.req)?.(m.value ?? null); asked.delete(m.req); };
const askText = (title, value) => askWindowPage({ what: 'text', title, value });
const askYes = async title => !!await askWindowPage({ what: 'yes', title });

const chosenSet = () => setNamed(chosen);
const chosenColouring = () => chosenSet()?.colourings?.[chosenC] ?? null;
function choose(k) {
  chosenC = k;
  picked = new Set([k]);
  chosenLine = 0;
}

// A change of the set chosen, written; the panes using it follow. A shipped set is read-only (3.9): nothing.
function changeSet(edit) {
  const set = clone(chosenSet());
  if (!set || set.shipped) return;
  edit(set);
  chosenC = Math.max(0, Math.min(chosenC, set.colourings.length - 1));
  saveColouring({ ...colouring, sets: colouring.sets.map(s => s.name === chosen ? set : s) });
}
// The colouring chosen changed (filterlines.js calls `change` for its lines, `changeLine` for the line chosen).
function change(edit) {
  changeSet(set => {
    const c = set.colourings[chosenC];
    if (!c) return;
    edit(c);
    chosenLine = Math.max(0, Math.min(chosenLine, c.lines.length - 1));
  });
}
const changeLine = edit => change(c => { if (c.lines[chosenLine]) edit(c.lines[chosenLine]); });

function draw() {
  drawSets();
  drawColourings();
  drawLook();
  drawLines();
  drawEditor();
  drawBottom();
  lockShipped();
}

// A shipped set chosen (3.9): what would change it disabled, a note to Duplicate it; choosing a colouring or a line,
// Copy to and dragging out still work.
function lockShipped() {
  const shipped = !!chosenSet()?.shipped;
  manageEl.classList.toggle('co-readonly', shipped);
  if (!shipped) return;
  for (const c of manageEl.querySelectorAll('.cs-set input, .cs-set select, .cs-set button'))
    if (!c.closest('.co-copy')) c.disabled = true;
}

// ---------- The sets ----------

function drawSets() {
  const list = manageEl.querySelector('.cs-setlist');
  list.replaceChildren(...colouring.sets.map((s, k) => {
    // Shown in the list (pane.js shownBox): off, the set is left out of the Colouring drop-down and menus only. Kept by
    // name in colouring.json's hidden, as a shipped set is not saved; a shipped set can be hidden too.
    const hidden = !!colouring.hidden?.includes(s.name);
    const shown = shownBox(!hidden, on => saveColouring({ ...colouring,
      hidden: [...(colouring.hidden ?? []).filter(n => n !== s.name), ...(on ? [] : [s.name])] }));
    const row = el('div', { className: 'cs-row cs-setrow' + (s.name === chosen ? ' selected' : '') + (hidden ? ' cs-hidden' : '') },
      shown, el('span', { className: 'cs-name', textContent: s.name }),
      s.shipped ? el('span', { className: 'fl-key', textContent: 'shipped', title: 'Shipped with Foldex, new with every version; read-only: Duplicate... to change it' }) : null,
      s.key ? el('span', { className: 'fl-key', textContent: s.key }) : null,
      s.name === colouring.default ? el('span', { className: 'fl-marks', textContent: 'default' }) : null);
    row.dataset.i = k;
    row.addEventListener('click', e => { chosen = s.name; choose(0); keyNote = ''; draw(); editBeside(e, '.cs-setname .fl-name'); });
    // Colourings dragged onto a set: copied to its end (as Copy to set).
    row.addEventListener('dragover', e => { if (dragging && s.name !== chosen && !s.shipped) { e.preventDefault(); row.classList.add('co-drop'); } });
    row.addEventListener('dragleave', () => row.classList.remove('co-drop'));
    row.addEventListener('drop', e => { e.preventDefault(); row.classList.remove('co-drop'); if (dragging) copyTo(s.name); });
    return row;
  }));
  const at = colouring.sets.findIndex(s => s.name === chosen);
  // A shipped set stays where it is, and yours below them.
  const mine = at >= 0 && !colouring.sets[at].shipped;
  manageEl.querySelector('.cs-sets .up').disabled = !mine || at <= 0 || !!colouring.sets[at - 1]?.shipped;
  manageEl.querySelector('.cs-sets .down').disabled = !mine || at >= colouring.sets.length - 1;
  const set = chosenSet();
  const others = name => colouring.sets.filter(s => s.name.toLowerCase() !== name.toLowerCase());
  manageEl.querySelector('.cs-setbuttons').replaceChildren(
    button('New...', async () => {
      const name = (await askText('Name of the new colouring set', ''))?.trim();
      if (!name || setNamed(name)) return;
      chosen = name;
      choose(0);
      saveColouring({ ...colouring, sets: [...colouring.sets, { name, colourings: [] }] });
    }, true, 'A new colouring set, empty'),
    button('Duplicate...', async () => {
      const name = (await askText('Name of the copy', `${set.name} (2)`))?.trim();
      if (!name || setNamed(name)) return;
      chosen = name;
      saveColouring({ ...colouring, sets: [...colouring.sets, { ...clone(set), name, key: undefined, shipped: undefined }] });
    }, !!set, set?.shipped ? 'A copy of your own, to change' : ''),
    copyFromProfile(),
    button('Delete...', async () => {
      if (!await askYes(`Delete the colouring set ${set.name}? Panes coloured by it are coloured by none.`)) return;
      chosen = null;
      saveColouring({ ...colouring, default: colouring.default === set.name ? null : colouring.default, sets: others(set.name),
        hidden: (colouring.hidden ?? []).filter(n => n !== set.name) });
    }, !!set && !set.shipped, set?.shipped ? 'A shipped set cannot be deleted' : ''));
  const extra = manageEl.querySelector('.fl-setextra');
  if (!set) return void extra.replaceChildren();
  extra.replaceChildren(
    set.shipped ? el('div', { className: 'fl-note', textContent: 'Shipped with Foldex and new with every version: read-only. Duplicate... makes one of your own to change.' })
      : el('div', { className: 'fl-row' }, el('span', { className: 'cs-caption', textContent: 'Key' }), keyField(set), keyNote ? el('span', { className: 'fl-note', textContent: keyNote }) : null),
    el('div', { className: 'fl-row' }, check('Default for new panes', colouring.default === set.name,
      on => saveColouring({ ...colouring, default: on ? set.name : null }), 'A new pane or tab starts coloured by this set')));
}

// A set's key: focused, it takes the next key pressed (keys.js strokeOf); Backspace or Del takes the key away. The window
// refuses a key that keys.json, a bookmark or a filter set has (keyRefused).
function keyField(set) {
  const box = el('input', { className: 'key-field', readOnly: true, spellcheck: false, value: set.key ?? '', placeholder: 'press a key' });
  box.addEventListener('keydown', e => {
    if (['Control', 'Shift', 'Alt', 'Meta', 'Tab'].includes(e.key)) return;
    e.preventDefault();
    e.stopPropagation();
    keyNote = '';
    if ((e.key === 'Backspace' || e.key === 'Delete') && !e.ctrlKey && !e.altKey) return toWindow({ kind: 'setKey', name: set.name, key: null });
    const stroke = strokeOf(e);
    if (stroke) toWindow({ kind: 'setKey', name: set.name, key: stroke });
  }, true);
  return box;
}

function moveSet(from, to) {
  const sets = [...colouring.sets];
  sets.splice(to, 0, ...sets.splice(from, 1));
  saveColouring({ ...colouring, sets });
}

// The set's name, at the top of the right part: a name typed renames it (the panes using it keep it, by its new name);
// empty, or one another set has: as it was.
function nameField() {
  const set = chosenSet();
  const box = el('input', { className: 'fl-name', value: set?.name ?? '', spellcheck: false, disabled: !set, title: 'The name of this colouring set' });
  let done = false;
  const commit = () => {
    if (done || !set) return;
    done = true;
    const name = box.value.trim();
    if (!name || name === set.name || setNamed(name) && setNamed(name) !== set) { box.value = set.name; done = false; return; }
    chosen = name;
    saveColouring({ ...colouring, default: colouring.default === set.name ? name : colouring.default,
      hidden: (colouring.hidden ?? []).map(n => n === set.name ? name : n),   // not shown in the list: still not, by its new name
      sets: colouring.sets.map(s => s === set ? { ...s, name } : s) }, [set.name, name]);
  };
  box.addEventListener('keydown', e => {
    if (e.key === 'Enter') { e.preventDefault(); commit(); }
    else if (e.key === 'Escape') { e.preventDefault(); box.value = set?.name ?? ''; box.blur(); }
  });
  box.addEventListener('blur', commit);
  return box;
}

// ---------- The colourings of the set chosen ----------

let dragging = null;   // the colourings dragged onto a set at the left: their places

function drawColourings() {
  const set = chosenSet(), list = manageEl.querySelector('.co-colourings');
  const label = manageEl.querySelector('.cs-setname');
  const name = nameField();
  label.replaceChildren(el('span', { className: 'cs-caption', textContent: 'Name' }), name);
  const all = set?.colourings ?? [];
  list.replaceChildren(...all.map((c, k) => {
    const on = el('input', { type: 'checkbox', checked: !c.off, title: 'On: this colouring colours; off: skipped' });
    on.addEventListener('click', e => e.stopPropagation());
    on.addEventListener('change', () => changeSet(s => { if (on.checked) delete s.colourings[k].off; else s.colourings[k].off = true; }));
    const row = el('div', { className: 'cs-row co-row' + (picked.has(k) ? ' selected' : '') + (c.off ? ' co-off' : ''), draggable: true },
      on, el('span', { className: 'cs-name', textContent: c.name || '(no name)' }), sample(c));
    // A click chooses it; Ctrl adds it to the ones chosen or takes it out; Shift: all from the one chosen to it.
    row.addEventListener('click', e => {
      if (e.ctrlKey) {
        if (picked.has(k) && picked.size > 1) picked.delete(k);
        else picked.add(k);
        chosenC = k;
      } else if (e.shiftKey) {
        const [a, b] = [Math.min(chosenC, k), Math.max(chosenC, k)];
        picked = new Set(Array.from({ length: b - a + 1 }, (_, i) => a + i));
      } else choose(k);
      chosenLine = 0;
      draw();
      if (!e.ctrlKey && !e.shiftKey) editBeside(e, '.co-look .fl-name');
    });
    row.addEventListener('dragstart', e => {
      if (!picked.has(k)) choose(k);
      dragging = [...picked].sort((a, b) => a - b);
      e.dataTransfer.effectAllowed = 'copy';
      e.dataTransfer.setData('text/plain', 'colourings');
    });
    row.addEventListener('dragend', () => { dragging = null; });
    return row;
  }));
  manageEl.querySelector('.co-colouring-arrows .up').disabled = !set || chosenC <= 0;
  manageEl.querySelector('.co-colouring-arrows .down').disabled = !set || chosenC >= all.length - 1;
  const targets = colouring.sets.filter(s => s.name !== chosen && !s.shipped);
  const to = select(targets.map(s => [s.name, s.name]), targets[0]?.name ?? '', () => {}, 'The set the colourings chosen are copied to');
  manageEl.querySelector('.co-colouringbuttons').replaceChildren(
    button('Add', () => changeSet(s => {
      const at = Math.min(chosenC + 1, s.colourings.length);
      s.colourings.splice(at, 0, { name: 'New colouring', text: { named: 'blue', intensity: 100 }, lines: [newFilterLine()] });
      choose(at);
    }), !!set, 'A new colouring after the one chosen'),
    button('Duplicate', () => changeSet(s => {
      s.colourings.splice(chosenC + 1, 0, { ...clone(s.colourings[chosenC]), name: `${s.colourings[chosenC].name} (2)` });
      choose(chosenC + 1);
    }), !!all.length),
    button('Remove', () => changeSet(s => {
      s.colourings = s.colourings.filter((_, k) => !picked.has(k));
      choose(Math.min(chosenC, s.colourings.length - 1));
    }), !!all.length, 'The colourings chosen out of the set'),
    el('span', { className: 'co-copy' }, button('Copy to', () => { dragging = [...picked].sort((a, b) => a - b); copyTo(to.value); },
      !!all.length && targets.length > 0, 'Copies of the colourings chosen (Ctrl and Shift clicks), each with its filter, at the end of the set picked'), to));
}

// Copy from profile...: a whole colouring set of another profile (not a shipped one: every profile has those) copied
// in as a set of this one: the profile chosen (its password asked when it has one), then its set, then the name here.
// Its key stays behind (it may be taken here).
function copyFromProfile() {
  return fromProfileButton('colouring', async (p, r) => {
    const data = await askWindowPage({ what: 'profileData', profile: p.number });
    const sets = (data?.sets ?? []).filter(s => !s.shipped);
    openMenu(r.left, r.bottom, sets.length ? sets.map(o => ({ label: o.name, run: async () => {
      const name = (await askText(`Name of the copy of ${o.name} (profile ${p.name})`, setNamed(o.name) ? `${o.name} (2)` : o.name))?.trim();
      if (!name || setNamed(name)) return;
      chosen = name;
      choose(0);
      saveColouring({ ...colouring, sets: [...colouring.sets, { ...clone(o), name, key: undefined, shipped: undefined }] });
    } })) : [{ label: `${p.name} has no colouring sets of its own`, enabled: false }]);
  });
}

// The colourings chosen copied to the end of another set, in their order (dragged onto it, or Copy to).
function copyTo(name) {
  const from = chosenSet(), target = setNamed(name), at = dragging ?? [];
  dragging = null;
  if (!from || !target || target === from || target.shipped || !at.length) return;
  const copies = at.map(k => clone(from.colourings[k])).filter(Boolean);
  saveColouring({ ...colouring, sets: colouring.sets.map(s => s === target ? { ...s, colourings: [...s.colourings, ...copies] } : s) });
}

// A sample in a colouring's look, as a row draws it (colouring.js colouringLook, colouringOn; app.css): a tree's
// expander, an icon, the name and the size, each coloured when the colouring is for it.
function sample(c) {
  const tree = el('span', { className: 'cell co-sampletree', textContent: '-' });   // the Tree column (plan 55 3.8)
  const icon = el('span', { className: 'co-sampleicon' });
  const name = el('span', { className: 'cell has-name', textContent: 'name.ext' }), size = el('span', { className: 'cell', textContent: '12 KB' });
  // The other columns the colouring is for (Source control, a property, ...): a cell each, so it shows on them too.
  const own = (Array.isArray(c.columns) ? c.columns : []).filter(p => !['tree', 'icon', 'name', 'size'].includes(p))
    .map(p => [el('span', { className: 'cell', textContent: SampleText[p] ?? titleOf(p) }), p]);
  const row = el('div', { className: 'row co-sample' }, tree, icon, name, size, ...own.map(([cell]) => cell));
  const { parts } = colouringLook([{ test: () => true, c }], {}, ['tree', 'icon', 'name', 'size', ...own.map(([, p]) => p)]);
  if (!parts) return row;
  colouringOn(row, parts.line, { back: true });
  for (const [place, col] of [[tree, 'tree'], [icon, 'icon'], [name, 'name'], [size, 'size'], ...own]) {
    const look = parts.at(col);
    colouringOn(place, look, { text: col !== 'icon', back: !!look.back && look.back !== parts.line.back });
  }
  return row;
}

// A sample cell's text for a column whose title would be long or say little.
const SampleText = { scm: 'M', attributes: 'A', ext: 'ext', type: 'Text Document', modified: '13-12-2026' };

// The places a colouring can be for: the icon, then every column (the fields that are a column); Foldex's own columns
// as boxes, Windows' properties (many) picked from a list and shown as boxes once ticked.
const columnFields = () => fields.filter(f => !FilterOnlyFields.some(o => o.id === f.id));
const columnPlaces = c => [['tree', 'Tree'], ['icon', 'Icon'], ...columnFields().filter(f => !f.id.includes('.') || c.columns.includes(f.id)).map(f => [f.id, f.title])];

// A colouring's columns (3.1, 3.8): All, the full line; or Selection, the places ticked.
function columnsEditor(c) {
  const chosen = Array.isArray(c.columns);
  const which = select([['all', 'All (the full line)'], ['some', 'Selection']], chosen ? 'some' : 'all',
    v => change(x => { if (v === 'all') delete x.columns; else x.columns = ['name']; }), 'The full line, or only the columns and the icon ticked');
  const rows = [el('div', { className: 'fl-row' }, el('span', { className: 'cs-caption', textContent: 'Columns' }), which)];
  if (chosen) {
    const grid = el('div', { className: 'fl-attrs co-columns' });
    const tick = (id, on) => change(x => { x.columns = on ? [...new Set([...(x.columns ?? []), id])] : (x.columns ?? []).filter(k => k !== id); });
    for (const [id, title] of columnPlaces(c)) grid.append(check(title, c.columns.includes(id), on => tick(id, on)));
    rows.push(grid);
    const more = columnFields().filter(f => f.id.includes('.') && !c.columns.includes(f.id)).sort((p, q) => p.title.localeCompare(q.title));
    if (more.length) rows.push(el('div', { className: 'fl-row' }, select([['', 'A Windows property column...'], ...more.map(f => [f.id, f.title])], '',
      v => { if (v) tick(v, true); }, 'A column of a Windows property, ticked')));
    if (!c.columns.length) rows.push(el('div', { className: 'fl-note', textContent: 'Nothing ticked: this colouring colours nothing.' }));
  }
  return rows;
}

// ---------- The colouring chosen: its name and look ----------

function drawLook() {
  const c = chosenColouring(), box = manageEl.querySelector('.co-look');
  manageEl.querySelector('.co-colouring').hidden = !c;
  if (!c) return box.replaceChildren();
  const nameBox = el('input', { className: 'fl-name', value: c.name ?? '', spellcheck: false, title: 'The name of this colouring' });
  nameBox.addEventListener('change', () => change(x => { x.name = nameBox.value.trim(); }));
  const state = (value, set) => select([['', 'as the theme'], ['on', 'on'], ['off', 'off']], value === true ? 'on' : value === false ? 'off' : '',
    v => change(x => set(x, v === '' ? undefined : v === 'on')));
  const lines = [
    el('div', { className: 'fl-row' }, el('span', { className: 'cs-caption', textContent: 'Name' }), nameBox),
    ...columnsEditor(c),
    el('div', { className: 'fl-row' }, el('span', { className: 'cs-caption', textContent: 'Text' }), picker(c.text, v => change(x => { if (v) x.text = v; else delete x.text; }))),
    el('div', { className: 'fl-row' }, el('span', { className: 'cs-caption', textContent: 'Background' }), picker(c.back, v => change(x => { if (v) x.back = v; else delete x.back; }), true)),
    el('div', { className: 'fl-row' }, el('span', { className: 'cs-caption', textContent: 'Bold' }),
      state(c.bold, (x, v) => { if (v === undefined) delete x.bold; else x.bold = v; }),
      el('span', { className: 'cs-caption', textContent: 'Italic' }),
      state(c.italic, (x, v) => { if (v === undefined) delete x.italic; else x.italic = v; })),
    el('div', { className: 'fl-row' }, el('span', { className: 'cs-caption', textContent: 'Sample' }), sample(c)),
  ];
  box.replaceChildren(...lines);
}

// A colour: none (unset), a named colour of the theme (it follows the theme: Theme, its own colours; Contrast, colours
// that read on its background), or a colour of its own; with its intensity, 0 to 100 %: lower mixes it with what the
// row has without it. A background (`corners`) also how round its corners are: 0 % square to 100 % fully round.
function picker(value, set, corners = false) {
  const wrap = el('span', { className: 'co-picker' });
  const named = value?.named ?? (value?.slot != null ? ColouringNames[1][1][value.slot]?.[0] : null);
  const kind = !value ? '' : named ?? 'own';
  const which = el('select', { title: 'A colour of the theme (it follows the theme) or one of its own' });
  which.append(el('option', { value: '', textContent: 'none' }),
    ...ColouringNames.map(([group, names]) => el('optgroup', { label: group }, ...names.map(([id, name]) => el('option', { value: id, textContent: name })))),
    el('option', { value: 'own', textContent: 'its own...' }));
  which.value = kind;
  which.addEventListener('change', () => {
    const v = which.value, intensity = value?.intensity ?? 100, round = value?.round ? { round: value.round } : {};
    set(v === '' ? null : v === 'own' ? { colour: value?.colour ?? '#808080', intensity, ...round } : { named: v, intensity, ...round });
  });
  wrap.append(which);
  if (value) {
    const swatch = el('span', { className: 'co-swatch', title: 'The colour at 100 %' });
    swatch.style.background = colouringCss(value);
    wrap.append(swatch);
    if (value.colour) {
      const own = el('input', { type: 'color', value: value.colour, title: 'The colour of its own' });
      own.addEventListener('change', () => set({ ...value, colour: own.value }));
      wrap.append(own);
    }
    const range = el('input', { type: 'range', min: 0, max: 100, step: 5, value: value.intensity ?? 100, title: 'Intensity: 100 % the colour itself, lower mixed with the row\'s own' });
    const shown = el('span', { className: 'co-intensity', textContent: `${value.intensity ?? 100} %` });
    range.addEventListener('input', () => { shown.textContent = `${range.value} %`; });
    range.addEventListener('change', () => set({ ...value, intensity: Number(range.value) }));
    wrap.append(range, shown);
    if (corners) {
      const round = el('input', { type: 'range', min: 0, max: 100, step: 10, value: value.round ?? 0,
        title: 'Corners: 0 % square, 100 % fully round (of half the row\'s height)' });
      const roundShown = el('span', { className: 'co-intensity', textContent: `${value.round ?? 0} %` });
      round.addEventListener('input', () => { roundShown.textContent = `${round.value} %`; });
      round.addEventListener('change', () => {
        const next = { ...value };
        if (Number(round.value) > 0) next.round = Number(round.value); else delete next.round;
        set(next);
      });
      wrap.append(el('span', { className: 'cs-caption', textContent: 'Corners' }), round, roundShown);
    }
  }
  return wrap;
}

// ---------- The filter of the colouring chosen ----------

function drawLines() {
  const c = chosenColouring(), list = manageEl.querySelector('.fl-lines');
  const lines = c?.lines ?? [];
  drawLineRows(list, lines, chosenLine, k => { chosenLine = k; drawLines(); drawEditor(); lockShipped(); });
  const problem = c ? filterProblem({ lines }) : null, p = manageEl.querySelector('.fl-problem');
  p.hidden = !problem && !(c && lines.some(l => l.field === 'contents'));
  p.textContent = problem ? `${problem} Until it is right, this colouring colours nothing.`
    : c && lines.some(l => l.field === 'contents') ? 'A Contents line reads every file: a colouring with one colours nothing.' : '';
  manageEl.querySelector('.co-line-arrows .up').disabled = !c || chosenLine <= 0;
  manageEl.querySelector('.co-line-arrows .down').disabled = !c || chosenLine >= lines.length - 1;
  const fromFilter = select([['', 'Lines from filter...'], ...filterKept.map(s => [s.name, s.name])], '', v => {
    const kept = filterKept.find(s => s.name === v);
    if (kept) change(x => { x.lines = clone(kept.lines); chosenLine = 0; });
  }, 'A copy of a kept filter set\'s lines in place of these (not a link to it)');
  manageEl.querySelector('.fl-linebuttons').replaceChildren(
    button('Add', () => change(x => { x.lines.splice(Math.min(chosenLine + 1, x.lines.length), 0, newFilterLine()); chosenLine = Math.min(chosenLine + 1, x.lines.length - 1); }),
      !!c, 'A new line after the one chosen, joined with And'),
    button('Remove', () => change(x => { x.lines.splice(chosenLine, 1); }), !!lines.length, 'The line chosen out of the filter'),
    ...(filterKept.length && c ? [fromFilter] : []));
}

function drawEditor() {
  const c = chosenColouring(), line = c?.lines?.[chosenLine], box = manageEl.querySelector('.fl-editor');
  drawLineEditor(box, line, c ? 'No lines: this colouring colours nothing. Add makes one.' : '', chosenLine);
}

// ---------- The buttons at the bottom ----------

// Opened for a pane: the set chosen used there, none there, or what it had when Manage colouring opened for it. Always:
// the set chosen used in every pane of this window that can be coloured (its trees, lists and scraps).
function drawBottom() {
  const set = chosenSet();
  manageEl.querySelector('.fl-bottom').replaceChildren(
    button('Use in all panes', () => toWindow({ kind: 'applyAll', name: set.name }), !!set,
      'Every tree, list and scrap of this window coloured by this set (other windows keep theirs)'),
    ...(pane ? [
      button(`Use in ${pane.title}`, () => toWindow({ kind: 'apply', id: pane.id, name: set.name }),
        !!set && pane.set !== set.name, `The pane ${pane.title} coloured by this set`),
      button('None', () => toWindow({ kind: 'apply', id: pane.id, name: null }), !!pane.set, `The pane ${pane.title} not coloured`),
      button('Cancel', () => toWindow({ kind: 'apply', id: pane.id, name: pane.before ?? null }), true,
        `What the pane ${pane.title} had when Manage colouring opened for it, back`),
    ] : []),
    button('Close', () => toWindow({ kind: 'close' })));
}

// ---------- The arrows, the keys, the line between the parts ----------

manageEl.querySelector('.cs-sets .up').addEventListener('click', () => {
  const at = colouring.sets.findIndex(s => s.name === chosen);
  if (at > 0) moveSet(at, at - 1);
});
manageEl.querySelector('.cs-sets .down').addEventListener('click', () => {
  const at = colouring.sets.findIndex(s => s.name === chosen);
  if (at >= 0 && at < colouring.sets.length - 1) moveSet(at, at + 1);
});
manageEl.querySelector('.co-colouring-arrows .up').addEventListener('click', () => changeSet(s => {
  if (chosenC > 0) { s.colourings.splice(chosenC - 1, 0, ...s.colourings.splice(chosenC, 1)); choose(chosenC - 1); }
}));
manageEl.querySelector('.co-colouring-arrows .down').addEventListener('click', () => changeSet(s => {
  if (chosenC < s.colourings.length - 1) { s.colourings.splice(chosenC + 1, 0, ...s.colourings.splice(chosenC, 1)); choose(chosenC + 1); }
}));
manageEl.querySelector('.co-line-arrows .up').addEventListener('click', () => {
  if (chosenLine > 0) change(x => { x.lines.splice(chosenLine - 1, 0, ...x.lines.splice(chosenLine, 1)); chosenLine--; });
});
manageEl.querySelector('.co-line-arrows .down').addEventListener('click', () => change(x => {
  if (chosenLine < x.lines.length - 1) { x.lines.splice(chosenLine + 1, 0, ...x.lines.splice(chosenLine, 1)); chosenLine++; }
}));
for (const bar of manageEl.querySelectorAll('.bm-arrows')) bar.addEventListener('mousedown', e => e.preventDefault());

manageEl.querySelector('.cs-setlist').addEventListener('keydown', e => {
  if (e.key !== 'ArrowUp' && e.key !== 'ArrowDown') return;
  e.preventDefault();
  const at = colouring.sets.findIndex(s => s.name === chosen) + (e.key === 'ArrowUp' ? -1 : 1);
  if (at < 0 || at >= colouring.sets.length) return;
  chosen = colouring.sets[at].name;
  choose(0);
  draw();
});
manageEl.querySelector('.co-colourings').addEventListener('keydown', e => {
  if (e.target !== e.currentTarget || e.key !== 'ArrowUp' && e.key !== 'ArrowDown') return;
  e.preventDefault();
  const count = chosenSet()?.colourings.length ?? 0;
  choose(Math.max(0, Math.min(count - 1, chosenC + (e.key === 'ArrowUp' ? -1 : 1))));
  draw();
});
manageEl.querySelector('.fl-lines').addEventListener('keydown', e => {
  if (e.target !== e.currentTarget || e.key !== 'ArrowUp' && e.key !== 'ArrowDown') return;
  e.preventDefault();
  const count = chosenColouring()?.lines.length ?? 0;
  chosenLine = Math.max(0, Math.min(count - 1, chosenLine + (e.key === 'ArrowUp' ? -1 : 1)));
  drawLines();
  drawEditor();
  lockShipped();
});

manageEl.querySelector('.cs-split').addEventListener('mousedown', e => {
  e.preventDefault();
  const left = manageEl.querySelector('.cs-sets'), x0 = e.clientX, w0 = left.getBoundingClientRect().width;
  const width = x => Math.round(Math.max(160, Math.min(manageEl.clientWidth - 320, w0 + x - x0)));
  const move = m => manageEl.style.setProperty('--cs-left', `${width(m.clientX)}px`);
  const up = m => {
    removeEventListener('mousemove', move);
    removeEventListener('mouseup', up);
    toWindow({ kind: 'split', at: width(m.clientX) });
  };
  addEventListener('mousemove', move);
  addEventListener('mouseup', up);
});
// The line between the colourings and the colouring chosen (plan 46 3.8): the colourings' list as high as dragged.
manageEl.querySelector('.co-split').addEventListener('mousedown', e => {
  e.preventDefault();
  const body = manageEl.querySelector('.co-colourings-body'), y0 = e.clientY, h0 = body.getBoundingClientRect().height;
  const height = y => Math.round(Math.max(48, Math.min(manageEl.clientHeight - 200, h0 + y - y0)));
  const move = m => manageEl.style.setProperty('--co-top', `${height(m.clientY)}px`);
  const up = m => {
    removeEventListener('mousemove', move);
    removeEventListener('mouseup', up);
    toWindow({ kind: 'split', top: height(m.clientY) });
  };
  addEventListener('mousemove', move);
  addEventListener('mouseup', up);
});

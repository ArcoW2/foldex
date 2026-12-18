'use strict';
// Manage filters, the page of its pane (docs/plans/executed/32-PLAN-filter-sets.md 3.3 - 3.5, 3.8): docked in a frame of
// its window's page, or floating, laid out as Manage column sets (colsmanage.js). Its window's page sends the kept sets,
// the one temporary filter, the fields there are and, opened by Filter..., the pane it was opened for with its set
// (`filters`). At the left the filters: on top the temporary one, "(temp)" in italic, then the kept sets, each with its
// key and its default marks. At the right the filter chosen: its name (editable; the temporary one's empty: typing a
// name saves it under that name), its lines (And / Or, brackets, Not, what it tests), under them the line chosen with its
// field and only the conditions of that field's kind (filters.js). Every change is written (`save`), and the panes using
// that filter follow at once.

let filterSets = { sets: [], temp: { lines: [] }, rootDefault: null, childDefault: null };
let fields = [];         // [{ id, title, kind (filters.js filterKind), slow }]
let pane = null;         // { id, title, set, before }: the pane it was opened for, its set now and when it opened
let chosen = null;       // the filter chosen: a kept one's name, or TempEntry (the temporary one)
let chosenLine = 0;
let keyNote = '';        // why a key was refused
let focusName = false;   // New: the cursor into the name once drawn

const TempEntry = ':temp';
const manageEl = document.getElementById('manage');
const keptNamed = name => filterSets.sets.find(s => s.name.toLowerCase() === String(name ?? '').toLowerCase());
const fieldOf = id => fields.find(f => f.id === id) ?? { id, title: id.split('.').pop(), kind: 'text', slow: slowField(id) };
const titleOf = id => fieldOf(id).title;
const kindOf = id => fieldOf(id).kind;
const clone = x => JSON.parse(JSON.stringify(x));
const saveFilters = (next, tempNamed = null, renamed = null) => toWindow({ kind: 'save', filters: next, tempNamed, renamed });

paneHandlers.filters = m => {
  filterSets = m.filters ?? filterSets;
  filterSets.temp ??= { lines: [] };
  fields = m.fields ?? fields;
  if (m.pane !== undefined) {
    pane = m.pane;
    // Opened for a pane: the filter it uses chosen (a kept one by its name), else the temporary one.
    if (m.pane && m.paneFirst) chosen = pane.set?.name && keptNamed(pane.set.name) ? keptNamed(pane.set.name).name : TempEntry;
  }
  if (m.split) manageEl.style.setProperty('--cs-left', `${m.split}px`);
  if (chosen !== TempEntry && !keptNamed(chosen)) chosen = TempEntry;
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

// The filter the right part shows: the temporary one, or a kept one.
const chosenSet = () => chosen === TempEntry ? filterSets.temp : keptNamed(chosen);

// A change of the filter chosen, written: the temporary one's lines, or the kept one's; the panes using it follow.
function change(edit) {
  const set = clone(chosenSet() ?? { lines: [] });
  edit(set);
  chosenLine = Math.max(0, Math.min(chosenLine, set.lines.length - 1));
  if (chosen === TempEntry) return saveFilters({ ...filterSets, temp: { lines: set.lines } });
  saveFilters({ ...filterSets, sets: filterSets.sets.map(s => s.name === chosen ? { ...s, lines: set.lines } : s) });
}
const changeLine = edit => change(set => { if (set.lines[chosenLine]) edit(set.lines[chosenLine]); });

function draw() {
  drawSets();
  drawLines();
  drawEditor();
  drawBottom();
}

// ---------- The filters ----------

function drawSets() {
  const list = manageEl.querySelector('.cs-setlist');
  const temp = filterSets.temp?.lines ?? [];
  // The temporary filter: always on top, "(temp)" in italic, until it is saved under a name.
  const tempRow = el('div', { className: 'cs-row cs-setrow fl-temprow' + (chosen === TempEntry ? ' selected' : ''),
    title: 'The temporary filter: give it a name at the right to save it' },
    el('span', { className: 'cs-name', textContent: '(temp)' }),
    el('span', { className: 'fl-marks', textContent: temp.length ? `${temp.length} line${temp.length > 1 ? 's' : ''}` : 'empty' }));
  tempRow.addEventListener('click', () => { chosen = TempEntry; chosenLine = 0; keyNote = ''; draw(); });
  const rows = [tempRow];
  filterSets.sets.forEach((s, k) => {
    const marks = [s.name === filterSets.rootDefault ? 'root default' : '', s.name === filterSets.childDefault ? 'child default' : ''].filter(Boolean);
    // Shown in the list (pane.js shownBox): off, the set is left out of the Filters drop-down and menus only.
    const shown = shownBox(!s.hidden, on => saveFilters({ ...filterSets,
      sets: filterSets.sets.map(x => { if (x.name !== s.name) return x; const { hidden, ...rest } = x; return on ? rest : { ...rest, hidden: true }; }) }));
    const row = el('div', { className: 'cs-row cs-setrow' + (s.name === chosen ? ' selected' : '') + (s.hidden ? ' cs-hidden' : '') },
      shown, el('span', { className: 'cs-name', textContent: s.name }),
      s.key ? el('span', { className: 'fl-key', textContent: s.key }) : null,
      marks.length ? el('span', { className: 'fl-marks', textContent: marks.join(', ') }) : null);
    row.dataset.i = k;
    row.addEventListener('click', e => { chosen = s.name; chosenLine = 0; keyNote = ''; draw(); editBeside(e, '.cs-setname .fl-name'); });
    rows.push(row);
  });
  list.replaceChildren(...rows);
  const at = filterSets.sets.findIndex(s => s.name === chosen);
  manageEl.querySelector('.cs-sets .up').disabled = at <= 0;
  manageEl.querySelector('.cs-sets .down').disabled = at < 0 || at >= filterSets.sets.length - 1;
  const set = chosen !== TempEntry && keptNamed(chosen);
  const others = name => filterSets.sets.filter(s => s.name.toLowerCase() !== name.toLowerCase());
  manageEl.querySelector('.cs-setbuttons').replaceChildren(
    // New: the temporary filter empty, chosen, the cursor in its name (empty: it stays the temporary one).
    button('New', async () => {
      if (temp.length && !await askYes('The temporary filter has lines that are not saved. Start a new one in its place?')) return;
      chosen = TempEntry;
      chosenLine = 0;
      focusName = true;
      saveFilters({ ...filterSets, temp: { lines: [] } });
    }, true, 'A new filter: the temporary one, empty; give it a name to save it'),
    button('Duplicate...', async () => {
      const name = (await askText('Name of the copy', `${set.name} (2)`))?.trim();
      if (!name || keptNamed(name)) return;
      chosen = name;
      saveFilters({ ...filterSets, sets: [...filterSets.sets, { name, lines: clone(set.lines) }] });
    }, !!set),
    button('Delete...', async () => {
      if (!await askYes(`Delete the filter set ${set.name}? Panes filtered by it keep its lines.`)) return;
      chosen = TempEntry;
      saveFilters({ ...filterSets, ...renamedDefaults(set.name, null), sets: others(set.name) });
    }, !!set));
  // A kept set: its key, the defaults.
  const extra = manageEl.querySelector('.fl-setextra');
  if (!set) {
    extra.replaceChildren();
    return void leftLeast();
  }
  extra.replaceChildren(
    el('div', { className: 'fl-row' }, el('span', { className: 'cs-caption', textContent: 'Key' }), keyField(set), keyNote ? el('span', { className: 'fl-note', textContent: keyNote }) : null),
    el('div', { className: 'fl-row' }, check('Default for root pane', filterSets.rootDefault === set.name,
      on => saveFilters({ ...filterSets, rootDefault: on ? set.name : null }), 'A new pane without a parent (New pane, a preset\'s tree) starts filtered by this set')),
    el('div', { className: 'fl-row' }, check('Default for child/tab pane', filterSets.childDefault === set.name,
      on => saveFilters({ ...filterSets, childDefault: on ? set.name : null }), 'A new child pane or tab starts filtered by this set')));
  leftLeast();
}
const renamedDefaults = (from, to) => ({ rootDefault: filterSets.rootDefault === from ? to : filterSets.rootDefault,
  childDefault: filterSets.childDefault === from ? to : filterSets.childDefault });

// The name of the filter chosen, at the top of the right part. The temporary filter's is empty ("(temp)" in italic):
// a name typed (Enter, or leaving the box) saves it under that name, the temporary one empty again, the panes using it
// using the name now. A kept set's: a name typed renames it; empty, or one another set has: as it was.
function nameField() {
  const set = chosenSet(), temp = chosen === TempEntry;
  const box = el('input', { className: 'fl-name' + (temp ? ' fl-tempname' : ''), value: temp ? '' : set?.name ?? '', spellcheck: false,
    placeholder: '(temp)', title: temp ? 'Type a name and press Enter to save this filter under it' : 'The name of this filter set' });
  let done = false;
  const commit = async () => {
    if (done) return;
    done = true;
    const name = box.value.trim();
    if (temp) {
      if (!name) return;
      if (keptNamed(name) && !await askYes(`Replace the filter set ${name}?`)) { done = false; return box.select(); }
      chosen = name;
      saveFilters({ ...filterSets, temp: { lines: [] },
        sets: [...filterSets.sets.filter(s => s.name.toLowerCase() !== name.toLowerCase()), { name, lines: clone(filterSets.temp.lines) }] }, name);
      return;
    }
    if (!name || name === set.name || keptNamed(name)) { box.value = set.name; done = false; return; }
    chosen = name;
    saveFilters({ ...filterSets, ...renamedDefaults(set.name, name), sets: filterSets.sets.map(s => s === set ? { ...s, name } : s) }, null, [set.name, name]);
  };
  box.addEventListener('keydown', e => {
    if (e.key === 'Enter') { e.preventDefault(); commit(); }
    else if (e.key === 'Escape') { e.preventDefault(); box.value = temp ? '' : set?.name ?? ''; box.blur(); }
  });
  box.addEventListener('blur', commit);
  return box;
}

// A set's key: focused, it takes the next key pressed (keys.js strokeOf); Backspace or Del takes the key away. The window
// refuses a key that keys.json or a bookmark has (keyRefused).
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
  const sets = [...filterSets.sets];
  sets.splice(to, 0, ...sets.splice(from, 1));
  saveFilters({ ...filterSets, sets });
}

// ---------- The lines of the set chosen ----------

function drawLines() {
  const set = chosenSet(), list = manageEl.querySelector('.fl-lines');
  const label = manageEl.querySelector('.cs-setname');
  const name = nameField();
  label.replaceChildren(el('span', { className: 'cs-caption', textContent: 'Name' }), name);
  if (focusName) { focusName = false; requestAnimationFrame(() => name.focus()); }
  const lines = set?.lines ?? [];
  drawLineRows(list, lines, chosenLine, k => { chosenLine = k; drawLines(); drawEditor(); });
  const problem = set ? filterProblem(set) : null, p = manageEl.querySelector('.fl-problem');
  p.hidden = !problem;
  p.textContent = problem ? `${problem} Until it is right, the set filters nothing.` : '';
  manageEl.querySelector('.cs-set .up').disabled = !set || chosenLine <= 0;
  manageEl.querySelector('.cs-set .down').disabled = !set || chosenLine >= lines.length - 1;
  manageEl.querySelector('.fl-linebuttons').replaceChildren(
    button('Add', () => change(s => { s.lines.splice(Math.min(chosenLine + 1, s.lines.length), 0, newFilterLine()); chosenLine = Math.min(chosenLine + 1, s.lines.length - 1); }),
      !!set, 'A new line after the one chosen, joined with And'),
    button('Remove', () => change(s => { s.lines.splice(chosenLine, 1); }), !!lines.length, 'The line chosen out of the set'));
}

// ---------- The line chosen ----------

function drawEditor() {
  const set = chosenSet(), line = set?.lines?.[chosenLine], box = manageEl.querySelector('.fl-editor');
  drawLineEditor(box, line, set ? 'No lines: every item shows. Add makes one.' : '', chosenLine);
}

// ---------- The buttons at the bottom ----------

// Opened for a pane: the filter chosen used there, none there, or what it had when Manage filters opened for it (its
// filter without a name became the temporary one: that back too).
function drawBottom() {
  const set = chosenSet(), temp = chosen === TempEntry;
  const uses = pane && (temp ? !!pane.set?.temp : pane.set?.name === set?.name);
  manageEl.querySelector('.fl-bottom').replaceChildren(
    ...(pane ? [
      button(`Use in ${pane.title}`, () => toWindow({ kind: 'apply', id: pane.id, set: temp ? { temp: true, lines: clone(set.lines) } : { name: set.name, lines: clone(set.lines) } }),
        !!set?.lines?.length && !uses, `The pane ${pane.title} filtered by this filter`),
      button('None', () => toWindow({ kind: 'apply', id: pane.id, set: null }), !!pane.set?.lines?.length, `The pane ${pane.title} not filtered`),
      button('Cancel', () => {
        const before = pane.before;
        if (before && !before.name && !before.temp) {
          saveFilters({ ...filterSets, temp: { lines: clone(before.lines) } });
          toWindow({ kind: 'apply', id: pane.id, set: { temp: true, lines: clone(before.lines), ...(before.off ? { off: true } : {}) } });
        } else toWindow({ kind: 'apply', id: pane.id, set: before ? clone(before) : null });
      }, true, `What the pane ${pane.title} had when Manage filters opened for it, back`),
    ] : []),
    button('Close', () => toWindow({ kind: 'close' })));
}
// ---------- The arrows, the keys, the line between the parts ----------

manageEl.querySelector('.cs-sets .up').addEventListener('click', () => {
  const at = filterSets.sets.findIndex(s => s.name === chosen);
  if (at > 0) moveSet(at, at - 1);
});
manageEl.querySelector('.cs-sets .down').addEventListener('click', () => {
  const at = filterSets.sets.findIndex(s => s.name === chosen);
  if (at >= 0 && at < filterSets.sets.length - 1) moveSet(at, at + 1);
});
manageEl.querySelector('.cs-set .up').addEventListener('click', () => {
  if (chosenLine > 0) change(s => { s.lines.splice(chosenLine - 1, 0, ...s.lines.splice(chosenLine, 1)); chosenLine--; });
});
manageEl.querySelector('.cs-set .down').addEventListener('click', () => change(s => {
  if (chosenLine < s.lines.length - 1) { s.lines.splice(chosenLine + 1, 0, ...s.lines.splice(chosenLine, 1)); chosenLine++; }
}));
for (const bar of manageEl.querySelectorAll('.bm-arrows')) bar.addEventListener('mousedown', e => e.preventDefault());

manageEl.querySelector('.cs-setlist').addEventListener('keydown', e => {
  if (e.key !== 'ArrowUp' && e.key !== 'ArrowDown') return;
  e.preventDefault();
  const names = [TempEntry, ...filterSets.sets.map(s => s.name)];
  const at = names.indexOf(chosen) + (e.key === 'ArrowUp' ? -1 : 1);
  if (at < 0 || at >= names.length) return;
  chosen = names[at];
  chosenLine = 0;
  draw();
});
manageEl.querySelector('.fl-lines').addEventListener('keydown', e => {
  if (e.target !== e.currentTarget || e.key !== 'ArrowUp' && e.key !== 'ArrowDown') return;
  e.preventDefault();
  const count = chosenSet()?.lines.length ?? 0;
  chosenLine = Math.max(0, Math.min(count - 1, chosenLine + (e.key === 'ArrowUp' ? -1 : 1)));
  drawLines();
  drawEditor();
});

// The left part never narrower than its texts need: the defaults' checks, the key, the buttons, each on one line at its
// own width (app.css .fl-check); kept as its least width, so a width kept from before cannot squeeze them either.
function leftLeast() {
  const left = manageEl.querySelector('.cs-sets');
  const need = Math.ceil(Math.max(0, ...[...left.querySelectorAll('.fl-setextra > .fl-row, .cs-setbuttons')].map(x => {
    const was = x.style.width;
    x.style.width = 'max-content';
    const w = x.getBoundingClientRect().width;
    x.style.width = was;
    return w;
  })));
  left.style.minWidth = need ? `${need}px` : '';
  return need;
}

manageEl.querySelector('.cs-split').addEventListener('mousedown', e => {
  e.preventDefault();
  const left = manageEl.querySelector('.cs-sets'), x0 = e.clientX, w0 = left.getBoundingClientRect().width;
  const least = Math.max(160, leftLeast());
  const width = x => Math.round(Math.max(least, Math.min(manageEl.clientWidth - 320, w0 + x - x0)));
  const move = m => manageEl.style.setProperty('--cs-left', `${width(m.clientX)}px`);
  const up = m => {
    removeEventListener('mousemove', move);
    removeEventListener('mouseup', up);
    toWindow({ kind: 'split', at: width(m.clientX) });
  };
  addEventListener('mousemove', move);
  addEventListener('mouseup', up);
});

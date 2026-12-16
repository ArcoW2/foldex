'use strict';
// Manage column sets, the page of its pane (docs/plans/executed/14-PLAN-floating-panes.md 3.0, 3.7; docs/plans/executed/28-PLAN-column-sets-window.md
// 3.1 - 3.3): docked in a frame of its window's page, or floating. Its window's page sends the sets with the columns
// there are (`sets`); a change made here goes back whole (`saveMine`, `order`, `folders`), and the sets come again. A
// name and a question are asked of the window's page (`ask`), which answers (`answer`). Opened from a pane's header
// (Columns...), the list starts with that pane's own columns (`pane`), changed there (`paneColumns`).
//
// Two parts side by side, a line between them to drag (stacked, the sets first, where they do not fit): at the left the
// sets as a list (a grip per row, arrows, New, Duplicate, Delete, Reset); at the right the set chosen: its
// name (typed to rename it), its columns, each on two lines (title, shown, width, sort; Fit, minimum, maximum), arrows, Remove, Add a column, and the
// folders that use it. A column's Show when (docs/plans/executed/50-PLAN-source-control-column.md 3.4): Always, or Filter, which draws a
// group box under the column (choicegroup.js) with the filter's lines and the line editor (filterlines.js), as Manage
// colouring has them; the box of the column chosen edits, the others show their lines.

let columnSets = { sets: [], mine: [], folders: [] };
let columnTitles = {};   // id -> { title, width }: Foldex's own columns and Windows' properties
let ownColumns = [], propList = [];
let managed = null;      // the set chosen by its name; PaneEntry: the pane's own columns
let paneCols = null;     // { id, title, columns, sort }: the pane the window was opened from (Columns...)
let chosenColumn = 0;    // the column chosen in the right part (its index)
let paneShown = null;    // { set, columns: id -> width }: how that pane shows its columns now (set: a folder's, null: its own)
let fields = [];         // [{ id, title, kind (filters.js filterKind), slow }]: what a Show when line can test
let filterKept = [];     // the kept filter sets, [{ name, lines }]: Lines from filter...
let boxHeights = {};     // `<set>|<column>` -> px: a Show when box's height, kept with this pane
let chosenLine = 0;      // the line chosen in the chosen column's Show when
const keptLines = new Map();   // `<set>|<column>` -> lines: a filter set back to Always, while this window is open
let refocus = false;     // a Show when changed by keyboard: its combo box focused again once drawn

const PaneEntry = ':pane';
const manageEl = document.getElementById('manage');
// Column groups (docs/plans/executed/55-PLAN-tree-column.md 3.2, 3.5): an entry { id: 'group1', kind: 'group', ... }, its
// columns after it with `in` its id (as columns.js keeps them).
const isGroupEntry = c => c?.kind === 'group';
const GroupSpaceDefault = 0.3;   // em, as columns.js BetweenSpaceDefault
const columnInfo = id => id.startsWith('group') && Number.isInteger(Number(id.slice(5))) && id.length > 5 ? { title: 'Column group', width: 24 }
  : columnTitles[id] ?? { title: id.split('.').pop().replace(/([a-z])([A-Z])/g, '$1 $2'), width: 10 };
const groupName = (columns, g) => g.label || `Column group ${columns.filter(isGroupEntry).indexOf(g) + 1}`;

// The columns put right after a change (plan 55 3.1, 3.2): each group's columns right after it, in their order; Tree
// at the start (first, or first in the first column when that is its group), shown.
function normalGroups(columns) {
  const groups = new Set(columns.filter(isGroupEntry).map(g => g.id));
  // What comes before it stays: out of a group it is its lead (docs/plans/executed/59-PLAN-column-lead.md).
  for (const c of columns) if (c.in && (!groups.has(c.in) || isGroupEntry(c))) delete c.in;
  const out = [];
  for (const c of columns) {
    if (c.in) continue;
    out.push(c);
    if (isGroupEntry(c)) out.push(...columns.filter(m => m.in === c.id));
  }
  const tree = out.find(c => c.id === 'tree');
  if (tree) {
    delete tree.hidden;
    const holder = tree.in ? out.find(c => c.id === tree.in) : tree;
    const block = out.filter(c => c === holder || c.in === holder.id);
    if (out[0] !== holder) { for (const c of block) out.splice(out.indexOf(c), 1); out.unshift(...block); }
    if (tree.in && out[1] !== tree) { out.splice(out.indexOf(tree), 1); out.splice(1, 0, tree); }
  }
  columns.splice(0, columns.length, ...out);
  return columns;
}
// The width the pane shows a column at now, when the right part shows what that pane shows (its own, or its folder's set).
const shownWidth = id => paneShown && (managed === PaneEntry ? !paneShown.set : !!paneShown.set && managed === paneShown.set)
  ? paneShown.columns[id] ?? null : null;
const copyColumns = c => JSON.parse(JSON.stringify({ columns: c.columns, sort: Array.isArray(c.sort) ? c.sort : c.sort?.id ? [c.sort] : [] }));
const setNamed = name => columnSets.sets.find(s => s.name.toLowerCase() === name.toLowerCase());
const saveMine = mine => toWindow({ kind: 'saveMine', mine });
const saveFolders = folders => toWindow({ kind: 'folders', folders });
const FitModes = [['never', 'never'], ['manual', 'manual'], ['enlarge', 'auto-enlarge'], ['shrink', 'auto-shrink'], ['both', 'auto-both']];
const fitOf = col => FitModes.some(([m]) => m === col.fit) ? col.fit : col.id === 'name' ? 'manual' : 'never';
const firstDescOf = col => col?.first === 'desc';   // as columns.js: its first sort direction
const EmTip = 'em: the width of the pane font\'s letter M; the column grows and shrinks with the font size';
const fieldOf = id => fields.find(f => f.id === id) ?? { id, title: id.split('.').pop(), kind: 'text', slow: slowField(id) };
const titleOf = id => fieldOf(id).title;
const boxKey = id => `${managed === PaneEntry ? PaneEntry : managed}|${id}`.toLowerCase();

// The chosen column's Show when lines changed (filterlines.js calls these): the set written as any change of it is.
function change(edit) {
  changeChosen(s => {
    const c = s.columns[chosenColumn];
    const x = { lines: c.showWhen ?? [] };
    edit(x);
    chosenLine = Math.max(0, Math.min(chosenLine, x.lines.length - 1));
    if (x.lines.length) c.showWhen = x.lines; else delete c.showWhen;
  });
}
const changeLine = edit => change(x => { if (x.lines[chosenLine]) edit(x.lines[chosenLine]); });

paneHandlers.sets = m => {
  columnSets = m.columnSets ?? columnSets;
  columnTitles = m.titles ?? {};
  ownColumns = m.own ?? [];
  propList = m.props ?? [];
  paneCols = m.pane ?? null;
  paneShown = m.shown ?? null;
  fields = m.fields ?? fields;
  filterKept = m.filters ?? filterKept;
  boxHeights = m.boxHeights ?? {};
  if (m.pane && m.paneFirst) managed = PaneEntry;
  if (m.choose) managed = m.choose;
  if (managed === PaneEntry && !paneCols || managed !== PaneEntry && (managed === null || !setNamed(managed))) managed = columnSets.sets[0]?.name ?? null;
  if (m.split) manageEl.style.setProperty('--cs-left', `${m.split}px`);
  drawManage();
};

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

// The set changed here: written as yours (a shipped one changed becomes yours; Reset brings it back).
function changeSet(name, change) {
  const set = copyColumns(setNamed(name));
  change(set);
  keepChosen(set);
  saveMine([...columnSets.mine.filter(m => m.name.toLowerCase() !== name.toLowerCase()), { name, ...set }]);
}

// What the right part shows changed: the set chosen, or the pane's own columns (sent to that pane).
function changeChosen(change) {
  if (managed !== PaneEntry) return changeSet(managed, change);
  const c = copyColumns(paneCols);
  change(c);
  keepChosen(c);
  Object.assign(paneCols, c);
  toWindow({ kind: 'paneColumns', id: paneCols.id, columns: c });
  drawManage();
}

// After a change the groups put right (normalGroups), the column chosen still the one it was.
function keepChosen(set) {
  const chosen = set.columns[chosenColumn];
  normalGroups(set.columns);
  if (chosen) chosenColumn = set.columns.indexOf(chosen);
}

// button (text, run, enabled, title): filterlines.js's.

// A row of a list dragged by its handle: it goes before the row whose middle is below the mouse when let go. While
// dragged, a line shows where (`groupAt(to, x)`: the column group it would go into there, the mouse's x deciding at the
// end of a group; the line then indented as its columns are); near the list's top or bottom edge the list scrolls.
// `moved(from, to, group)`; `changes(to, group)`: let go at its own place, whether that still changes something.
function dragRow(e, list, k, moved, groupAt = () => null, still = () => {}, ontoSet = null, changes = () => false, allowed = () => true) {
  e.preventDefault();
  const rows = [...list.children].filter(r => r.dataset.movable);
  const row = rows.find(r => +r.dataset.i === k);
  row.classList.add('dragging');
  const line = Object.assign(document.createElement('div'), { className: 'drop-line', hidden: true });
  list.append(line);
  let to = k, y = e.clientY, x = e.clientX, group = null;
  const place = () => {
    const at = rows.findIndex(r => { const b = r.getBoundingClientRect(); return y < b.top + b.height / 2; });
    to = at < 0 ? +rows[rows.length - 1].dataset.i + 1 : +rows[at].dataset.i;
    const ref = at < 0 ? rows[rows.length - 1] : rows[at];
    line.style.top = `${(at < 0 ? ref.offsetTop + ref.offsetHeight : ref.offsetTop) - 1}px`;
    group = groupAt(to, x);
    line.style.left = group ? '22px' : '0';
    line.hidden = !allowed(to) || (to === k || to === k + 1) && !changes(to, group);   // where it is already (and in the same group)
  };
  const scroll = setInterval(() => {
    const b = list.getBoundingClientRect();
    const by = y < b.top + 24 ? -12 : y > b.bottom - 24 ? 12 : 0;
    if (by) { list.scrollTop += by; place(); }
  }, 40);
  // A column dragged onto another set at the left (`ontoSet`): that set lit, no line; let go there, copied into it.
  let onto = null;
  const over = m => {
    const target = ontoSet && document.elementFromPoint(m.clientX, m.clientY)?.closest('.cs-setrow');
    const name = target?.dataset.name;
    onto = name && name !== (managed ?? '') ? target : null;
    for (const r of manageEl.querySelectorAll('.cs-setrow')) r.classList.toggle('cs-drop', r === onto);
    return !!onto;
  };
  let dragged = false;   // moved at all (a few px): else a click
  const move = m => {
    (y = m.clientY, x = m.clientX);
    if (Math.abs(m.clientY - e.clientY) > 4 || Math.abs(m.clientX - e.clientX) > 4) dragged = true;
    if (!dragged) return;
    if (over(m)) line.hidden = true; else place();
  };
  const up = m => {
    removeEventListener('mousemove', move);
    removeEventListener('mouseup', up);
    clearInterval(scroll);
    line.remove();
    row.classList.remove('dragging');
    if (!dragged) return still();
    if (over(m)) {
      onto.classList.remove('cs-drop');
      return ontoSet(onto.dataset.name);
    }
    (y = m.clientY, x = m.clientX);
    place();
    if (!allowed(to)) still();
    else if (to !== k && to !== k + 1) moved(k, to > k ? to - 1 : to, group);
    else if (changes(to, group)) moved(k, k, group);   // where it was, but into or out of a group
    else still();   // let go where it was: a click
  };
  addEventListener('mousemove', move);
  addEventListener('mouseup', up);
}
const moveIn = (list, from, to) => list.splice(to, 0, ...list.splice(from, 1));

function drawManage() {
  drawSets();
  drawChosen();
}

// ---------- The sets (3.2) ----------

function drawSets() {
  const list = manageEl.querySelector('.cs-setlist');
  const rows = [];
  if (paneCols) {
    const row = Object.assign(document.createElement('div'), { className: 'cs-row cs-setrow' + (managed === PaneEntry ? ' selected' : '') });
    row.dataset.name = PaneEntry;
    row.append(Object.assign(document.createElement('span'), { className: 'cs-name', textContent: `This pane's columns (${paneCols.title})` }));
    row.addEventListener('click', () => { managed = PaneEntry; chosenColumn = 0; drawManage(); });
    rows.push(row);
  }
  columnSets.sets.forEach((s, k) => {
    const row = Object.assign(document.createElement('div'), { className: 'cs-row cs-setrow' + (s.name === managed ? ' selected' : '') });
    row.dataset.i = k;
    row.dataset.name = s.name;
    row.dataset.movable = '1';
    const handle = Object.assign(document.createElement('span'), { className: 'bm-handle', title: 'Drag to move the set' });
    handle.addEventListener('mousedown', e => dragRow(e, list, k, moveSet));
    row.append(handle, Object.assign(document.createElement('span'), { className: 'cs-name',
      textContent: s.name + (s.shipped && s.mine ? ' (changed)' : s.shipped ? '' : ' (yours)') }));
    row.addEventListener('click', e => {
      if (e.target.closest('.bm-handle')) return;
      managed = s.name;
      chosenColumn = 0;
      drawManage();
    });
    rows.push(row);
  });
  list.replaceChildren(...rows);
  const at = columnSets.sets.findIndex(s => s.name === managed);
  manageEl.querySelector('.cs-sets .up').disabled = at <= 0;
  manageEl.querySelector('.cs-sets .down').disabled = at < 0 || at >= columnSets.sets.length - 1;
  const set = managed !== PaneEntry && managed && setNamed(managed);
  const others = name => columnSets.mine.filter(m => m.name.toLowerCase() !== name.toLowerCase());
  manageEl.querySelector('.cs-setbuttons').replaceChildren(
    button('New...', async () => {
      const name = await askText('Name of the new column set', '');
      if (!name) return;
      managed = name;
      saveMine([...others(name), { name, columns: [{ id: 'icon', width: columnInfo('icon').width }, { id: 'name', width: columnInfo('name').width }], sort: [] }]);
    }),
    button('Duplicate...', async () => {
      const name = await askText('Name of the copy', `${set.name} (2)`);
      if (name) { managed = name; saveMine([...others(name), { name, ...copyColumns(set) }]); }
    }, !!set),
    // A whole set of another profile copied in as a set of this one: the profile chosen (its password asked when it
    // has one), then its set, then the name here.
    fromProfileButton('column', async (p, anchor) => {
      const data = await askWindowPage({ what: 'profileData', profile: p.number });
      if (!data?.sets?.length) return;
      openMenu(anchor.left, anchor.bottom, data.sets.map(o => ({ label: o.name, run: async () => {
        const name = await askText(`Name of the copy of ${o.name} (profile ${p.name})`, setNamed(o.name) ? `${o.name} (2)` : o.name);
        if (name) { managed = name; saveMine([...others(name), { name, ...copyColumns(o) }]); }
      } })));
    }),
    button('Delete...', async () => {
      if (!await askYes(`Delete the column set ${set.name}?`)) return;
      saveMine([...others(set.name), ...(set.shipped ? [{ name: set.name, deleted: true }] : [])]);
      managed = null;
    }, !!set),
    button('Reset', () => saveMine(others(set.name)), !!set && set.shipped && set.mine, 'The set back as shipped'));
}

// The sets in another order (a grip, the arrows): kept, and used in every list of sets.
function moveSet(from, to) {
  const names = columnSets.sets.map(s => s.name);
  moveIn(names, from, to);
  columnSets.sets = names.map(setNamed);
  drawSets();
  toWindow({ kind: 'order', order: names });
}

// The set's name, at the top of the right part (as Manage colouring has it): a name typed renames it (a shipped one:
// yours under the new name, the shipped one gone), the folders using it keep it by its new name; empty, or one another
// set has: as it was.
function nameField(set) {
  const box = el('input', { className: 'fl-name', value: set.name, spellcheck: false, title: 'The name of this column set' });
  let done = false;
  const commit = () => {
    if (done) return;
    done = true;
    const name = box.value.trim();
    if (!name || name === set.name || setNamed(name) && setNamed(name) !== set) { box.value = set.name; done = false; return; }
    const mine = columnSets.mine.filter(m => m.name.toLowerCase() !== set.name.toLowerCase() && m.name.toLowerCase() !== name.toLowerCase());
    mine.push({ name, ...copyColumns(set) });
    if (set.shipped) mine.push({ name: set.name, deleted: true });
    managed = name;
    saveMine(mine);
    saveFolders(columnSets.folders.map(f => f.set === set.name ? { ...f, set: name } : f));
  };
  box.addEventListener('keydown', e => {
    if (e.key === 'Enter') { e.preventDefault(); commit(); }
    else if (e.key === 'Escape') { e.preventDefault(); box.value = set.name; box.blur(); }
  });
  box.addEventListener('blur', commit);
  return box;
}

// ---------- The set chosen (3.3) ----------

function drawChosen() {
  const pane = managed === PaneEntry;
  const set = pane ? paneCols : managed && setNamed(managed);
  const label = manageEl.querySelector('.cs-setname'), list = manageEl.querySelector('.cs-columns');
  if (!set) {
    label.textContent = 'No set chosen';
    list.replaceChildren();
    manageEl.querySelector('.cs-columnbuttons').replaceChildren();
    manageEl.querySelector('.setfolders').replaceChildren();
    return;
  }
  if (pane) label.textContent = `Columns of this pane (${paneCols.title})`;
  else label.replaceChildren(el('span', { className: 'cs-caption', textContent: 'Name' }), nameField(set),
    el('span', { className: 'cs-caption', textContent: set.shipped && set.mine ? '(changed)' : set.shipped ? '' : '(yours)' }));
  chosenColumn = Math.min(chosenColumn, set.columns.length - 1);
  const sort = Array.isArray(set.sort) ? set.sort : [];
  // Names that count: the groups' and the columns' not in a group (plan 55: a column's name in a group counts nowhere).
  const clashes = shownNameClashes(set.columns.filter(c => !c.in || !set.columns.some(g => g.id === c.in)), id => columnInfo(id).title);
  list.replaceChildren(...set.columns.map((col, k) => columnRow(set, sort, col, k, list, clashes)));
  // The titles as wide as the longest, so every name-as-shown box starts at the same place (plan 53 3.2).
  const measure = document.createElement('canvas').getContext('2d');
  measure.font = getComputedStyle(list).font;
  list.style.setProperty('--cs-title-w', `${Math.ceil(Math.max(0, ...set.columns.map(c => measure.measureText(columnInfo(c.id).title).width))) + 4}px`);
  manageEl.querySelector('.cs-set .up').disabled = chosenColumn <= 0;
  manageEl.querySelector('.cs-set .down').disabled = chosenColumn >= set.columns.length - 1;
  // Remove the column chosen (not the name); a column added, from Foldex's own and Windows' properties.
  const chosen = set.columns[chosenColumn];
  // The columns to add chosen in a window of its own (dialogpage.js pickColumnHere): found by typing, or in the list;
  // one or more, added at the end in the list's order, the last one chosen here.
  const choices = [...ownColumns.map(c => ({ id: c.id, title: c.title })), ...propList.map(p => ({ id: p.name, title: `${p.title} (${p.name})` }))]
    .filter(({ id }) => id !== 'tree' && !set.columns.some(c => c.id === id));
  const add = button('Add a column...', async () => {
    const ids = await askWindowPage({ what: 'column', columns: choices });
    if (ids?.length) changeChosen(s => {
      for (const id of ids) if (!s.columns.some(c => c.id === id)) s.columns.push({ id, width: columnInfo(id).width });
      chosenColumn = s.columns.length - 1;
    });
  }, choices.length > 0, 'Columns added to the set: Foldex\'s own or Windows\' properties (Ctrl+click or Shift+click chooses more than one)');
  // Copy from: another set chosen in a menu, then its columns to copy (the same window as Add a column...).
  const others = [...(paneCols && managed !== PaneEntry ? [{ name: PaneEntry, columns: paneCols.columns, shown: `This pane's columns (${paneCols.title})` }] : []),
    ...columnSets.sets.filter(o => managed === PaneEntry || o.name !== managed)];
  const copyFrom = button('Copy from...', () => {
    const r = copyFrom.getBoundingClientRect();
    openMenu(r.left, r.bottom, others.map(o => ({ label: o.shown ?? o.name, run: () => copyColumnsFrom(o) })));
  }, others.length > 0, 'Columns of another set copied into this one, with their settings: a set chosen, then its columns');
  manageEl.querySelector('.cs-columnbuttons').replaceChildren(
    // A group removed: its columns stay where it was, in no group.
    button('Remove', () => changeChosen(s => s.columns.splice(chosenColumn, 1)), !!chosen && chosen.id !== 'name' && chosen.id !== 'tree',
      'The column chosen out of the set (the name column and Tree stay); a column group: its columns stay, in no group'), add, copyFrom,
    button('Add a column group', () => changeChosen(s => {
      let n = 1;
      while (s.columns.some(c => c.id === `group${n}`)) n++;
      // After the column chosen, or after its group with that group's columns.
      const at = s.columns[chosenColumn];
      const holder = at?.in ? s.columns.find(c => c.id === at.in) : at;
      const last = holder ? Math.max(s.columns.indexOf(holder), ...s.columns.map((c, i) => c.in === holder.id ? i : -1)) : s.columns.length - 1;
      s.columns.splice(last + 1, 0, { id: `group${n}`, kind: 'group', width: 24 });
      chosenColumn = last + 1;
    }), true, 'A column group after the column chosen: columns put in it are drawn one after the other in one cell, each at its own width within the width of the group'));
  // The folders that use it.
  const folders = manageEl.querySelector('.setfolders');
  if (pane) return folders.replaceChildren();
  const using = columnSets.folders.filter(f => f.set.toLowerCase() === set.name.toLowerCase());
  folders.replaceChildren(using.length ? 'Used by:' : 'No folder uses it.', ...using.map(f => {
    const row = document.createElement('div');
    row.append(`${f.path}${f.subfolders ? ' and its subfolders' : ''} `,
      button('Remove', () => saveFolders(columnSets.folders.filter(x => x !== f))));
    return row;
  }));
}

// Copy from (another set, `from`): its columns chosen (not Tree: every set has its own) copied into the set chosen here
// with their settings, at its end; one it has already gets the settings copied in its place. A column group comes with
// its columns (an id of its own when this set has that id); a column alone comes without its group and, when it is
// here already, stays in the group it is in here.
async function copyColumnsFrom(from) {
  const source = from.columns.filter(c => c.id !== 'tree');
  const name = c => isGroupEntry(c) ? `${groupName(from.columns, c)} (column group)` : c.label ? `${c.label} (${columnInfo(c.id).title})` : columnInfo(c.id).title;
  const ids = await askWindowPage({ what: 'column', title: `Copy from ${from.shown ?? from.name}`, columns: source.map(c => ({ id: c.id, title: name(c) })) });
  if (!ids?.length) return;
  changeChosen(s => copyColumnsInto(s, source, ids));
}

// A column dragged onto another set at the left (or the pane's own columns): copied into it as Copy from does, its
// settings replacing those of the same column there.
function copyIntoSet(name, columns, ids) {
  const source = columns.filter(c => c.id !== 'tree');
  const keep = chosenColumn;
  if (name !== PaneEntry) {
    changeSet(name, s => copyColumnsInto(s, source, ids));
    chosenColumn = keep;   // the column chosen here stays chosen (changeSet followed the other set's)
    return;
  }
  const c = copyColumnsInto(copyColumns(paneCols), source, ids);
  normalGroups(c.columns);
  paneCols.columns = c.columns;
  toWindow({ kind: 'paneColumns', id: paneCols.id, columns: c });
  chosenColumn = keep;
}

// The columns `ids` of `source` copied into the set `s` (3.5's Copy from): see copyColumnsFrom.
function copyColumnsInto(s, source, ids) {
  const GroupKeys = ['in', 'between', 'betweenSpace', 'betweenText', 'betweenColour'];
  {
    let last = null;
    for (const id of ids) {
      const c = source.find(x => x.id === id);
      if (!c) continue;
      const block = isGroupEntry(c) ? [c, ...source.filter(x => x.in === c.id)] : [c];
      let group = c.id;
      if (isGroupEntry(c) && s.columns.some(x => x.id === c.id)) {
        let n = 1;
        while (s.columns.some(x => x.id === `group${n}`) || source.some(x => x.id === `group${n}`)) n++;
        group = `group${n}`;
      }
      for (const b of block) {
        const copy = JSON.parse(JSON.stringify(b));
        if (b === c && isGroupEntry(c)) copy.id = group;
        else if (isGroupEntry(c)) copy.in = group;
        else for (const key of GroupKeys) delete copy[key];
        const at = isGroupEntry(copy) ? -1 : s.columns.findIndex(x => x.id === copy.id);
        if (at >= 0) {
          if (!isGroupEntry(c)) for (const key of GroupKeys) if (s.columns[at][key] !== undefined) copy[key] = s.columns[at][key];
          s.columns.splice(at, 1, copy);
        } else s.columns.push(copy);
        last = copy;
      }
    }
    if (last) chosenColumn = s.columns.indexOf(last);
  }
  return s;
}

// A column on two lines: the grip, its title, Shown, its width and its sort cell; its Fit, minimum, maximum and Give way.
function columnRow(set, sort, col, k, list, clashes = new Map()) {
  // A column group's line, a column in a group (under it, indented), and Tree, which stays at the start, shown (plan 55).
  const group = isGroupEntry(col), tree = col.id === 'tree';
  const member = !!col.in && set.columns.some(c => c.id === col.in);
  const firstInGroup = member && set.columns.find(c => c.in === col.in) === col;
  const row = Object.assign(document.createElement('div'), { className: 'cs-row cs-colrow' + (k === chosenColumn ? ' selected' : '')
    + (member ? ' cs-member' : '') + (group ? ' cs-grouprow' : '') });
  row.dataset.i = k;
  row.dataset.movable = '1';
  // The column chosen: a click on its row or its grip. `redraw`: false while a drag may follow (rows drawn anew would
  // end it), true after.
  const needsRedraw = () => !!col.showWhen || set.columns.some(c => c.showWhen);
  const choose = (redraw = true) => {
    if (k === chosenColumn) return;
    if (needsRedraw() && !redraw) return;
    chosenColumn = k;
    chosenLine = 0;
    // A Show when box edits only for the column chosen: drawn again when one is involved.
    if (needsRedraw()) return drawChosen();
    for (const r of list.children) r.classList.toggle('selected', +r.dataset.i === k);
    manageEl.querySelector('.cs-set .up').disabled = k <= 0;
    manageEl.querySelector('.cs-set .down').disabled = k >= set.columns.length - 1;
    manageEl.querySelector('.cs-columnbuttons button').disabled = col.id === 'name' || col.id === 'tree';
  };
  row.addEventListener('mousedown', e => {
    if (e.target.closest('input, select, button, .bm-handle, .cg-split')) return;
    choose();
  });
  // A grip on each of its two lines: either drags the column.
  const grip = () => {
    const handle = Object.assign(document.createElement('span'), { className: 'bm-handle', title: tree
      ? 'Tree stays at the start: drag it before everything (in no group) or right under the first column group (its first column)'
      : 'Drag to move the column; dropped right after a column group or among its columns, it goes into that group' });
    // Tree (plan 55 3.1): only at the start, first of all or first in the first column group (the set's first column
    // other than Tree, when that is a group).
    const firstGroup = () => { const g = set.columns.find(c => c.id !== 'tree' && !c.in); return isGroupEntry(g) ? g : null; };
    const treeSpot = to => to === 0 || !!firstGroup() && to === set.columns.indexOf(firstGroup()) + 1;
    handle.addEventListener('mousedown', e => {
      // A click on the grip chooses the column too (the keyboard to the list); with a Show when to draw, once let go.
      list.focus({ preventScroll: true });
      choose(false);
      dragRow(e, list, k, (from, to, into) => changeChosen(s => {
      moveIn(s.columns, from, to);
      chosenColumn = to;
      // Its group from where it was dropped (plan 55 3.5; groupAt below). A group itself is in none.
      const c = s.columns[to];
      if (isGroupEntry(c) || (into ?? null) === (c.in ?? null)) return;
      if (into) {
        c.in = into;
        if (!c.between) { c.between = 'space'; c.betweenSpace = GroupSpaceDefault; }
      } else delete c.in;   // what came before it in the group its lead now (plan 59)
    }), (to, x) => {
      // The group it would go into there: right after a group's line or one of its columns. Among its columns, that
      // group; at its end (after its last column, or an empty group's line) the mouse decides: right of the grips, in
      // it; at the left, after the group, in none. A group itself, and Tree, go into none.
      if (tree) return to > 0 && treeSpot(to) ? firstGroup().id : null;
      if (isGroupEntry(col)) return null;
      const above = set.columns[to - 1 === k ? k - 1 : to - 1], below = set.columns[to === k ? k + 1 : to];
      const group = isGroupEntry(above) ? above.id : above?.in ?? null;
      if (!group || below?.in === group) return group;
      return x >= list.getBoundingClientRect().left + 20 ? group : null;   // the indent of a group's columns: 22 px
    }, () => choose(true), name => copyIntoSet(name, set.columns, [col.id]),
      // Let go at its own place: a change when that puts it into a group or out of one.
      (to, group) => !isGroupEntry(col) && (tree || to === k || to === k + 1) && (group ?? null) !== (col.in ?? null),
      to => !tree || treeSpot(to));
    });
    return handle;
  };
  // One grip for all the column's lines, at its left (the lines and its boxes in `body`).
  const body = Object.assign(document.createElement('div'), { className: 'cs-body' });
  row.append(grip(), body);
  const number = (value, change, title, empty = false, caption = '') => {
    const box = Object.assign(document.createElement('input'), { type: 'number', min: 1, step: 0.5, value: value ?? '', title,
      placeholder: empty ? 'none' : '' });
    box.addEventListener('change', () => changeChosen(s => change(s.columns[k], box.value === '' ? null : Number(box.value))));
    const unit = Object.assign(document.createElement('span'), { className: 'cs-unit', textContent: 'em', title: EmTip });
    const wrap = Object.assign(document.createElement('span'), { className: 'cs-size' });   // kept together when lines wrap
    if (caption) wrap.append(Object.assign(document.createElement('span'), { className: 'cs-caption', textContent: caption }));
    wrap.append(box, unit);
    return wrap;
  };
  const box = Object.assign(document.createElement('input'), { type: 'checkbox', className: 'cs-shown', checked: !col.hidden, disabled: col.id === 'name' || tree,
    title: col.id === 'name' ? 'Shown: the name column always is' : tree ? 'Shown: a tree always is (a list leaves it out)'
      : group ? 'Shown; off: the group and its columns not shown' : 'Shown; off: kept in the set, not shown (Select columns... in a pane shows it)' });
  box.addEventListener('change', () => changeChosen(s => { if (box.checked) delete s.columns[k].hidden; else s.columns[k].hidden = true; }));
  // How wide the pane it was opened from shows it now (an auto column fitted), when that pane shows these columns.
  const now = shownWidth(col.id);
  // The sort cell: none, the column's first direction, the other one, none again; its place in the sort when more than
  // one column sorts.
  const at = sort.findIndex(s => s.id === col.id), firstDesc = firstDescOf(col);
  const dirName = desc => desc ? 'descending' : 'ascending';
  const sortCell = button(at < 0 ? '-' : `${sort[at].desc ? 'v' : '^'}${sort.length > 1 ? at + 1 : ''}`, () => changeChosen(s => {
    const i = s.sort.findIndex(x => x.id === col.id);
    if (i < 0) s.sort.push({ id: col.id, desc: firstDesc });
    else if (s.sort[i].desc === firstDesc) s.sort[i].desc = !firstDesc;
    else s.sort.splice(i, 1);
  }), true, at < 0 ? `Not sorted by; a click: ${dirName(firstDesc)}`
    : sort[at].desc === firstDesc ? `${sort[at].desc ? 'Descending' : 'Ascending'}; a click: ${dirName(!firstDesc)}`
    : `${sort[at].desc ? 'Descending' : 'Ascending'}; a click: not sorted by`);
  sortCell.className = 'cs-sort';
  const first = Object.assign(document.createElement('div'), { className: 'cs-line' });
  // The name as shown (docs/plans/executed/53-PLAN-column-shown-names.md 3.2): its own title to start with; emptied, that again; the
  // same name as another column's marked, not refused.
  const own = columnInfo(col.id).title;
  const label = Object.assign(document.createElement('input'), { type: 'text', className: 'cs-showname', value: col.label || own, spellcheck: false,
    title: 'Shown as: the name in the header; empty: its own title' });
  const others = clashes.get(col.id);
  if (others) { label.classList.add('cs-dup'); label.title = `Also the name of ${others.join(', ')}. ${label.title}`; }
  label.addEventListener('keydown', e => { if (e.key === 'Enter') label.blur(); });
  label.addEventListener('change', () => changeChosen(s => {
    const v = label.value.trim();
    if (!v || v === own) delete s.columns[k].label; else s.columns[k].label = v;
  }));
  first.append(box, Object.assign(document.createElement('span'), { className: 'cs-title', textContent: own, title: col.id }),
    member ? Object.assign(document.createElement('span'), { className: 'cs-showname cs-ingroup', textContent: 'in a group: the name of the group counts' }) : label);
  // Into or out of a column group (plan 55 3.5): at the end of the group chosen; out, right after its group.
  const groups = set.columns.filter(isGroupEntry);
  if (!group && !tree && groups.length) {
    const into = select([['', 'No group'], ...groups.map(g => [g.id, groupName(set.columns, g)])], member ? col.in : '', v => changeChosen(s => {
      const c = s.columns[k], from = c.in;
      s.columns.splice(k, 1);
      if (v) {
        c.in = v;
        if (!c.between) { c.between = 'space'; c.betweenSpace = GroupSpaceDefault; }
        const after = Math.max(s.columns.findIndex(x => x.id === v), ...s.columns.map((x, i) => x.in === v ? i : -1));
        s.columns.splice(after + 1, 0, c);
      } else {
        delete c.in;   // what came before it in the group its lead now (plan 59)
        const after = Math.max(s.columns.findIndex(x => x.id === from), ...s.columns.map((x, i) => x.in === from ? i : -1));
        s.columns.splice(after + 1, 0, c);
      }
      chosenColumn = s.columns.indexOf(c);
    }), 'The column group it is drawn in: one after the other in the group\'s cell, after the column before it there');
    into.classList.add('cs-into');
    first.append(into);
  }
  if (now != null && !col.hidden) first.append(Object.assign(document.createElement('span'), { className: 'cs-now',
    textContent: `shown ${Math.round(now * 10) / 10} em`, title: `How wide the pane shows it now (${EmTip})` }));
  const fit = document.createElement('select');
  fit.title = 'How the column fits its values: never: only with Ctrl+Shift+R (every column); manual: with Ctrl+R too; auto: as soon as the values change, and with either key';
  fit.append(...FitModes.map(([value, text]) => new Option(text, value)));
  fit.value = fitOf(col);
  fit.addEventListener('change', () => changeChosen(s => { s.columns[k].fit = fit.value; }));
  // Give way (columns.js giveWayWidths): a weight; the higher, the less it narrows when the columns are too wide for the pane.
  const giveWay = Object.assign(document.createElement('span'), { className: 'cs-size' });
  const wayBox = Object.assign(document.createElement('input'), { type: 'number', min: 1, step: 1, value: col.giveWay ?? '',
    placeholder: col.id === 'name' ? 'last' : 'none',
    title: 'Give way: a weight. When the columns are too wide for the pane, those with a weight narrow together, the higher '
      + 'the weight the less (1 narrows ten times as much as 10), each down to its minimum; wider again as the pane grows. '
      + 'Empty: it does not give way (the name column: it gives way last, after those with a weight)' });
  wayBox.addEventListener('change', () => changeChosen(s => {
    const v = Number(wayBox.value);
    if (Number.isInteger(v) && v >= 1) s.columns[k].giveWay = v; else delete s.columns[k].giveWay;
  }));
  giveWay.append(Object.assign(document.createElement('span'), { className: 'cs-caption', textContent: 'give way' }), wayBox);
  // First (columns.js sortAfterClick): the direction a first click on its title sorts it.
  const firstWrap = Object.assign(document.createElement('span'), { className: 'cs-size' });
  const firstBox = document.createElement('select');
  firstBox.title = 'First: the direction a first click on the column title sorts by it; a second click the other way';
  firstBox.append(new Option('^ ascending', 'asc'), new Option('v descending', 'desc'));
  firstBox.value = firstDesc ? 'desc' : 'asc';
  firstBox.addEventListener('change', () => changeChosen(s => { if (firstBox.value === 'desc') s.columns[k].first = 'desc'; else delete s.columns[k].first; }));
  firstWrap.append(Object.assign(document.createElement('span'), { className: 'cs-caption', textContent: 'first' }), firstBox);
  const second = Object.assign(document.createElement('div'), { className: 'cs-line cs-fitline' });
  second.append(Object.assign(document.createElement('span'), { className: 'cs-caption', textContent: 'Fit' }), fit,
    number(col.width ?? columnInfo(col.id).width, (c, v) => { c.width = v ?? columnInfo(col.id).width; },
      `Width asked for; an auto column fits from it (${EmTip})`, false, 'width'),
    number(col.min, (c, v) => { if (v) c.min = v; else delete c.min; }, `Minimum width (${EmTip})`, false, 'min'),
    number(col.max, (c, v) => { if (v) c.max = v; else delete c.max; }, `Maximum width, empty: none (${EmTip})`, true, 'max'), giveWay,
    ...(group || tree ? [] : [firstWrap, sortCell]));   // a group and Tree have no value to sort by
  body.append(first, second);
  // What comes before a column (plan 55 3.4; plan 59): in a group after another column, Between: Space (a width) or Text,
  // and its colour; with nothing to its left (in no group, first in its group, a group), Before: None, Space or Text,
  // its lead, plain or as this column. In a box headed by the choice, as plan 51's. Tree has none.
  const lead = !member || firstInGroup || group;
  if (!tree) {
    const kind = select([...(lead ? [['none', 'None']] : []), ['space', 'Space'], ['text', 'Text']],
      col.between === 'text' ? 'text' : col.between || !lead ? 'space' : 'none', v => changeChosen(s => {
        const c = s.columns[k];
        if (v === 'none') { for (const key of ['between', 'betweenSpace', 'betweenText', 'betweenColour']) delete c[key]; return; }
        c.between = v;
        if (v === 'text') { c.betweenText ??= ' - '; delete c.betweenSpace; } else { c.betweenSpace ??= GroupSpaceDefault; delete c.betweenText; }
      }), lead ? 'What comes before this column\'s value, at the start of its cell (the value never covers it): none, a space of a width, or a text'
        : 'What comes between this column and the one before it in the group: a space of a width, or a text');
    const value = col.between === 'text'
      ? Object.assign(document.createElement('input'), { type: 'text', className: 'cs-betweentext', value: col.betweenText ?? '', spellcheck: false,
          title: 'The text between, as typed: spaces count (" - ", ": ")' })
      : Object.assign(document.createElement('input'), { type: 'number', min: 0, max: 5, step: 0.1, value: col.betweenSpace ?? GroupSpaceDefault,
          title: `The space between (${EmTip})` });
    value.addEventListener('change', () => changeChosen(s => {
      const c = s.columns[k];
      if (col.between === 'text') c.betweenText = value.value;
      else c.betweenSpace = Math.max(0, Math.min(5, Number(value.value) || 0));
    }));
    const colours = lead ? [['plain', 'Plain'], ['right', group ? 'As its first column' : 'As this column']]
      : [['plain', 'Plain'], ['left', 'As left part'], ['right', 'As right part']];
    const colour = select(colours, colours.some(([v]) => v === col.betweenColour) ? col.betweenColour : 'plain', v => changeChosen(s => {
      if (v === 'plain') delete s.columns[k].betweenColour; else s.columns[k].betweenColour = v;
    }), lead ? 'How the part before is coloured: plain (as the row), or as this column' : 'How the part between is coloured: plain (as the row), as the column before it, or as this column');
    const fields = Object.assign(document.createElement('div'), { className: 'cs-line' });
    fields.append(value, ...(col.between === 'text' ? [] : [Object.assign(document.createElement('span'), { className: 'cs-unit', textContent: 'em', title: EmTip })]),
      Object.assign(document.createElement('span'), { className: 'cs-caption', textContent: 'colour' }), colour);
    // None: on the second line, as Show when's Always; else a box with its fields.
    if (lead && !col.between) second.append(choiceGroup('Before', kind, null));
    else body.append(choiceGroup(lead ? 'Before' : 'Between', kind, [fields]));
  }
  if (tree) return row;   // no Show when: a tree always shows it
  // Show when: Always on the second line; Filter, a box under the column headed by the same choice.
  const when = select([['always', 'Always'], ['filter', 'Filter']], col.showWhen ? 'filter' : 'always', v => {
    refocus = document.activeElement === when;
    const key = boxKey(col.id);
    changeChosen(s => {
      const c = s.columns[k];
      if (v === 'filter') c.showWhen = keptLines.get(key) ?? [newFilterLine()];
      else { if (c.showWhen) keptLines.set(key, c.showWhen); delete c.showWhen; }
      chosenColumn = k;
      chosenLine = 0;
    });
  }, 'Always: shown wherever the pane is (Shown on); Filter: shown only where at least one item of the pane passes the filter');
  when.classList.add('cs-showwhen');
  if (!col.showWhen) second.append(choiceGroup('Show when', when, null));
  else {
    const key = boxKey(col.id);
    body.append(choiceGroup('Show when', when, k === chosenColumn ? showWhenEditor(col) : showWhenLines(col),
      { height: boxHeights[key] ?? null, resized: at => { boxHeights[key] = at; toWindow({ kind: 'boxHeight', key, at }); } }));
  }
  return row;
}

// The chosen column's Show when, to edit: its lines with the arrows, Add, Remove, Lines from filter..., the problem, the
// line editor (as Manage colouring's, colouringpane.js).
function showWhenEditor(col) {
  const lines = col.showWhen;
  chosenLine = Math.max(0, Math.min(chosenLine, lines.length - 1));
  const list = el('div', { className: 'cs-list fl-lines', tabIndex: 0 });
  drawLineRows(list, lines, chosenLine, k => { chosenLine = k; drawChosen(); });
  const up = button('^', () => change(x => { if (chosenLine > 0) { moveIn(x.lines, chosenLine, chosenLine - 1); chosenLine--; } }), chosenLine > 0, 'Move the line chosen up');
  const down = button('v', () => change(x => { if (chosenLine < x.lines.length - 1) { moveIn(x.lines, chosenLine, chosenLine + 1); chosenLine++; } }),
    chosenLine < lines.length - 1, 'Move the line chosen down');
  const arrows = el('div', { className: 'bm-arrows' }, up, down);
  const fromFilter = select([['', 'Lines from filter...'], ...filterKept.map(f => [f.name, f.name])], '', v => {
    const kept = filterKept.find(f => f.name === v);
    if (kept) change(x => { x.lines = JSON.parse(JSON.stringify(kept.lines)); chosenLine = 0; });
  }, 'A copy of a kept filter set\'s lines in place of these (not a link to it)');
  const buttons = el('div', { className: 'ask-buttons fl-linebuttons' },
    button('Add', () => change(x => { x.lines.splice(chosenLine + 1, 0, newFilterLine()); chosenLine++; }), true, 'A new line after the one chosen, joined with And'),
    button('Remove', () => change(x => { x.lines.splice(chosenLine, 1); }), true, 'The line chosen out of the filter; the last one gone: Always'),
    ...(filterKept.length ? [fromFilter] : []));
  const problem = filterProblem({ lines });
  const slow = lines.some(l => fieldOf(l.field).slow);
  const note = el('div', { className: 'fl-problem', hidden: !problem && !slow,
    textContent: problem ? `${problem} Until it is right, the column is always shown.`
      : slow ? 'A line with a slow field: the column may come in after the rows are drawn.' : '' });
  const editor = el('div', { className: 'fl-editor' });
  drawLineEditor(editor, lines[chosenLine], '', chosenLine);
  return [el('div', { className: 'bm-body' }, arrows, list), buttons, note, editor];
}

// Another column's Show when: its lines in short; a click chooses that column to edit them.
const showWhenLines = col => col.showWhen.map((line, k) =>
  el('div', { className: 'fl-text cg-line', textContent: (k ? (line.join === 'or' ? 'Or ' : 'And ') : '') + filterLineText(line, titleOf) }));

// ---------- The arrows, the keys, the line between the parts ----------

manageEl.querySelector('.cs-sets .up').addEventListener('click', () => {
  const at = columnSets.sets.findIndex(s => s.name === managed);
  if (at > 0) moveSet(at, at - 1);
});
manageEl.querySelector('.cs-sets .down').addEventListener('click', () => {
  const at = columnSets.sets.findIndex(s => s.name === managed);
  if (at >= 0 && at < columnSets.sets.length - 1) moveSet(at, at + 1);
});
manageEl.querySelector('.cs-set .up').addEventListener('click', () => {
  if (chosenColumn > 0) changeChosen(s => { moveIn(s.columns, chosenColumn, chosenColumn - 1); chosenColumn--; });
});
manageEl.querySelector('.cs-set .down').addEventListener('click', () => changeChosen(s => {
  if (chosenColumn < s.columns.length - 1) { moveIn(s.columns, chosenColumn, chosenColumn + 1); chosenColumn++; }
}));
for (const bar of manageEl.querySelectorAll('.bm-arrows')) bar.addEventListener('mousedown', e => e.preventDefault());

// Up and Down in the sets' list choose the set above or below; in the columns' list, the column.
manageEl.querySelector('.cs-setlist').addEventListener('keydown', e => {
  if (e.key !== 'ArrowUp' && e.key !== 'ArrowDown') return;
  e.preventDefault();
  const names = [...(paneCols ? [PaneEntry] : []), ...columnSets.sets.map(s => s.name)];
  const at = names.indexOf(managed) + (e.key === 'ArrowUp' ? -1 : 1);
  if (at < 0 || at >= names.length) return;
  managed = names[at];
  chosenColumn = 0;
  drawManage();
});
manageEl.querySelector('.cs-columns').addEventListener('keydown', e => {
  if (e.target !== e.currentTarget || e.key !== 'ArrowUp' && e.key !== 'ArrowDown') return;
  e.preventDefault();
  const count = manageEl.querySelectorAll('.cs-colrow').length;
  chosenColumn = Math.max(0, Math.min(count - 1, chosenColumn + (e.key === 'ArrowUp' ? -1 : 1)));
  drawChosen();
});

// The line between the parts dragged: the sets' part wider or narrower; where it is, kept with the pane.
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

manageEl.querySelector('.close').addEventListener('click', () => toWindow({ kind: 'close' }));

// A Show when changed by keyboard: its combo box focused again once the set came back drawn.
new MutationObserver(() => {
  if (!refocus) return;
  const when = manageEl.querySelector('.cs-colrow.selected .cs-showwhen');
  if (when) { refocus = false; when.focus(); }
}).observe(manageEl.querySelector('.cs-columns'), { childList: true });

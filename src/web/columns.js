'use strict';
// Columns (docs/plans/executed/11-PLAN-columns.md): Foldex's own columns and Windows' properties, the header above a list
// (sorting, moving, resizing, its menu), the generic columns of a pane, a set per folder (foldercolumns.json), the
// column sets (columnsets.json, Manage sets) and fitting the columns to their content.

// ---------- The catalogue (3.1) ----------

// Width in em of the pane font; kind for alignment, formatting and sorting.
const OwnColumns = [
  // A tree's structure, a row's indent, lines and expander (docs/plans/executed/55-PLAN-tree-column.md 3.1): no value, no title, no
  // sort; always shown, at the start; only a tree pane draws it.
  { id: 'tree', title: 'Tree', kind: 'tree', width: 3 },
  // The item's icon and nothing else (docs/plans/executed/54-PLAN-icon-column.md 3.1): no value, no title in the header, no sort.
  { id: 'icon', title: 'Icon', kind: 'icon', width: 2 },
  { id: 'name', title: 'Name', kind: 'text', width: 22 },
  { id: 'size', title: 'Size', kind: 'size', width: 7 },
  { id: 'type', title: 'Type', kind: 'text', width: 12 },
  { id: 'modified', title: 'Date modified', kind: 'date', width: 12 },
  { id: 'created', title: 'Date created', kind: 'date', width: 12 },
  { id: 'accessed', title: 'Date accessed', kind: 'date', width: 12 },
  { id: 'attributes', title: 'Attributes', kind: 'text', width: 6 },
  { id: 'ext', title: 'Extension', kind: 'text', width: 6 },
  { id: 'target', title: 'Link target', kind: 'text', width: 16 },
  { id: 'path', title: 'Folder', kind: 'text', width: 18 },
  { id: 'total', title: 'Total size', kind: 'size', width: 7 },
  { id: 'free', title: 'Free space', kind: 'size', width: 7 },
  // Its title says what it holds, beside the folder's Source control system (a field of a filter only): its value.
  { id: 'scm', title: 'Source control value', kind: 'scm', width: 3 },
  { id: 'gps', title: 'GPS', kind: 'gps', width: 4 },
];
// Not a column, a line on a card (thumbs.js ThumbInfoChoices): the GPS location in one.
const InfoOnly = [{ id: 'gpsLocation', title: 'GPS location', kind: 'text', width: 16 }];

// Windows' properties a value of Foldex's own is made of; a property column: itself.
const GpsProps = ['System.GPS.LatitudeDecimal', 'System.GPS.LongitudeDecimal', 'System.GPS.LatitudeRef', 'System.GPS.LongitudeRef'];
const propsFor = id => id.includes('.') ? [id] : id === 'gps' ? GpsProps.slice(0, 1) : id === 'gpsLocation' ? GpsProps : [];

// An item's GPS location, "52.02587 N, 4.35292 E" (Windows' decimal degrees and their N/S, E/W); '' without one.
function gpsText(x) {
  const p = x.props ?? {}, lat = p['System.GPS.LatitudeDecimal']?.[1], lon = p['System.GPS.LongitudeDecimal']?.[1];
  if (!hasGps(x)) return '';
  const part = (v, ref, plus, minus) => `${Math.abs(v).toFixed(5)} ${ref || (v < 0 ? minus : plus)}`;
  return `${part(lat, p['System.GPS.LatitudeRef']?.[0], 'N', 'S')}, ${part(lon, p['System.GPS.LongitudeRef']?.[0], 'E', 'W')}`;
}

// Whether an item has properties of `names` it does not have and that were not asked for it yet; those are marked as
// asked (each name once per item, so a column or card line added later still gets its values).
function propsToAsk(x, names) {
  const asked = x.propsAsked ??= new Set();
  const missing = names.filter(n => !(x.props && n in x.props) && !asked.has(n));
  for (const n of missing) asked.add(n);
  return missing.length > 0;
}
const RightAligned = new Set(['size', 'number', 'date']);
const NameMinEm = 8;   // the name column gives way down to this when fitting (3.4)

// ---------- No DOM: the tests run these under Jint ----------

// The set a folder uses (3.2): its own choice, else the nearest folder above it that chose one with its subfolders.
// `folders`: [{ path, set, subfolders }]. Null: the pane's generic columns.
function setFor(folders, path) {
  if (!path) return null;
  const p = path.replace(/\\+$/, '').toLowerCase();
  let best = null;
  for (const f of folders) {
    const q = f.path.replace(/\\+$/, '').toLowerCase();
    const fits = p === q || (f.subfolders && p.startsWith(q + '\\'));
    if (fits && (!best || q.length > best.path.replace(/\\+$/, '').length)) best = f;
  }
  return best;
}

// Fitting (plan 28 3.6): the new width of each column (em), from its width now and what its values need (`needs`, em).
// `which`: 'fit' (Ctrl+R) the columns whose Fit is manual or auto, or the name column when every one is never; 'all'
// (Ctrl+Shift+R) every column; 'auto' (after a listing, values read, the pane resized) the auto ones as their Fit says:
// enlarge only wider, shrink only narrower. Each within its minimum and maximum. Too wide for the pane, Give way
// narrows them as they are drawn (giveWayWidths), not here.
function fittedWidths(columns, needs, which) {
  const auto = c => ['enlarge', 'shrink', 'both'].includes(fitOf(c));
  let fitted = columns.map(c => which === 'all' || (which === 'fit' ? fitOf(c) !== 'never' : auto(c)));
  if (which === 'fit' && !fitted.some(Boolean)) fitted = columns.map(c => c.id === 'name');
  const widths = columns.map((c, k) => {
    if (!fitted[k]) return c.width;
    const mode = which === 'auto' ? fitOf(c) : 'both';
    return withinLimits(c, mode === 'enlarge' ? Math.max(c.width, needs[k]) : mode === 'shrink' ? Math.min(c.width, needs[k]) : needs[k]);
  });
  return widths.map((w, k) => fitted[k] ? Math.ceil(w * 10) / 10 : w);
}

// Give way (plan 28 3.6): the columns as drawn (em) when their widths (`widths`, em) are too wide for the room (em). A
// column's Give way is a weight: the columns with one narrow together, each by a share of what is too much in
// proportion to 1 / its weight (the higher the weight, the less it narrows), and stops at its minimum (its min, else
// DragMinEm), what it would have given going to the others. Then the name column, when it has no weight, down to
// NameMinEm (or its min when more); a column without a weight keeps its width; what still does not fit scrolls. Only as
// drawn: its own width stays, so it is whole again when the room grows. `except`: a column being dragged, kept as it is.
function giveWayWidths(columns, widths, room, except = null) {
  const shown = [...widths];
  let over = shown.reduce((a, w) => a + w, 0) - room;
  const floor = k => holdsName(columns[k]) && giveWayOf(columns[k]) === null ? Math.max(columns[k].min ?? 0, NameMinEm)
    : Math.max(columns[k].min ?? 0, DragMinEm);
  const weighted = columns.map((c, k) => k).filter(k => giveWayOf(columns[k]) !== null && columns[k].id !== except);
  for (let pass = 0; over > 1e-6 && pass < columns.length; pass++) {
    const left = weighted.filter(k => shown[k] > floor(k) + 1e-6);
    if (!left.length) break;
    const total = left.reduce((a, k) => a + 1 / giveWayOf(columns[k]), 0);
    let cutNow = 0;
    for (const k of left) {
      const cut = Math.min(over * (1 / giveWayOf(columns[k])) / total, shown[k] - floor(k));
      shown[k] -= cut;
      cutNow += cut;
    }
    over -= cutNow;
  }
  const name = columns.findIndex(c => holdsName(c) && giveWayOf(c) === null && c.id !== except);
  if (over > 1e-6 && name >= 0) shown[name] -= Math.min(over, Math.max(0, shown[name] - floor(name)));
  return shown.map(w => Math.round(w * 100) / 100);
}

// The name column, or a column group holding it (plan 55 3.3): what gives way last, down to NameMinEm.
const holdsName = c => c.id === 'name' || !!c.parts?.some(p => p.id === 'name');

// A list's or a tree's shown columns as drawn (em): their widths, Give way applied to its pane's width now; a column
// group (plan 55 3.2) one column here.
function shownWidths(view) {
  const cols = viewSlots(view);
  const widths = cols.map(c => c.width ?? columnInfo(c.id).width);
  const room = (view.body.clientWidth - 2) / view.fontPx();
  return room > 0 ? giveWayWidths(cols, widths, room, view.resizing) : widths;
}

// ---------- Column groups (docs/plans/executed/55-PLAN-tree-column.md 3.2 - 3.4) ----------

// A column group: an entry of a set's columns, { id: 'group1', kind: 'group', width, fit, min, max, giveWay, label,
// hidden, showWhen }, its columns after it in the same list, each with `in` its id (one level). A column in a group,
// not the first, has what comes before it: `between` 'space' (`betweenSpace`, em) or 'text' (`betweenText`), coloured
// `betweenColour` 'plain', 'left' or 'right'.
const isColumnGroup = c => c?.kind === 'group';
const isGroupId = id => typeof id === 'string' && id.startsWith('group') && id.length > 5 && Number.isInteger(Number(id.slice(5)));
const BetweenSpaceDefault = 0.3;   // em: a choice, not measured
// What comes before a column, in a group or not (docs/plans/executed/59-PLAN-column-lead.md): in a group after another
// column the part between them; with nothing to its left (a column in no group, a group's first column, a group) its
// lead, at the start of its cell, which the value never covers.
const BetweenKeys = ['between', 'betweenSpace', 'betweenText', 'betweenColour'];
const betweenOf = c => Object.fromEntries(BetweenKeys.filter(k => c?.[k] !== undefined).map(k => [k, c[k]]));
// Its width, px (`measure`: a canvas context in the rows' font); 0 without one.
const betweenPx = (c, measure, fontPx) => !c?.between ? 0 : c.between === 'text' ? measure.measureText(c.betweenText ?? '').width
  : (c.betweenSpace ?? BetweenSpaceDefault) * fontPx;
// A canvas context in the font of a view's rows, for measuring.
function rowsMeasure(view) {
  const measure = document.createElement('canvas').getContext('2d');
  const style = getComputedStyle(view.body);
  measure.font = `${style.fontSize} ${style.fontFamily}`;
  return measure;
}
// A column drawn by a view (render's slot), a column with a lead drawn as a group of that one column: its lead the
// group's, so groupCell draws it and the value its own part after it.
const withLeadAsGroup = c => c.parts || !c.between ? c
  : { ...betweenOf(c), width: c.width, lone: true, parts: [Object.fromEntries(Object.entries(c).filter(([k]) => !BetweenKeys.includes(k)))] };
const freeGroupId = list => { let n = 1; while (list.some(c => c.id === `group${n}`)) n++; return `group${n}`; };

// What a pane draws, in order: its shown columns not in a group, and its shown groups, each { ...group, parts: its
// shown columns }; a group with none shown is left out. `inTree`: false for a list, which leaves Tree out.
function shownSlots(cols, inTree = true) {
  const groups = new Set(cols.columns.filter(isColumnGroup).map(g => g.id));
  const shown = shownColumns(cols).filter(c => inTree || c.id !== 'tree');
  const open = new Map(), slots = [];
  for (const c of shown) {
    if (isColumnGroup(c)) { const g = { ...c, parts: [] }; open.set(c.id, g); slots.push(g); }
    else if (!c.in || !groups.has(c.in)) slots.push(c);
  }
  for (const c of shown) if (!isColumnGroup(c) && c.in && open.has(c.in)) open.get(c.in).parts.push(c);
  return slots.filter(g => !isColumnGroup(g) || g.parts.length);
}
const viewSlots = view => shownSlots(view.cols, !!view.treeLead);

// A tree's part of a row (plan 55 3.1), px: the indent of its depth (8 + 14 a level), the expander (12), a gap (6).
const treePartPx = depth => 8 + depth * 14 + 12 + 6;

// How a group's columns share its width (px) in a view (plan 55 3.3): each before the last at its own width, Give way
// applied when they do not fit beside the deepest Tree part, the between parts and the last column's minimum; Tree as
// wide as each row needs, the last one the rest. { widths: px (null: Tree, the last), betweens: px }.
function groupLayout(view, group, px, fontPx) {
  const measure = rowsMeasure(view);
  const parts = group.parts, last = parts.length - 1;
  // Before each column its between part (the first column's lead too, plan 59), and the group's own lead before all.
  const betweens = parts.map(p => betweenPx(p, measure, fontPx));
  const lead = betweenPx(group, measure, fontPx);
  px -= lead + (group.lone ? 8 : 0);   // a column of its own keeps its cell's left padding (app.css .lead-cell)
  const treePx = parts.some(p => p.id === 'tree') && view.flat ? treePartPx(Math.max(0, ...view.flat.map(n => n.depth ?? 0))) : 0;
  const middle = parts.map((p, j) => j).filter(j => j < last && parts[j].id !== 'tree');
  const lastFloor = parts[last].id === 'name' ? Math.max(parts[last].min ?? 0, NameMinEm) : Math.max(parts[last].min ?? 0, DragMinEm);
  const room = (px - treePx - betweens.reduce((a, b) => a + b, 0)) / fontPx - lastFloor;
  const given = giveWayWidths(middle.map(j => parts[j]), middle.map(j => parts[j].width ?? columnInfo(parts[j].id).width), Math.max(0, room));
  const widths = parts.map(() => null);
  middle.forEach((j, i) => { widths[j] = given[i] * fontPx; });
  return { widths, betweens, lead };
}

// A group's cell in a row: its columns one after the other, each filled by the view (`fill(cell, column)`) and
// coloured as its column; the between parts as their columns say.
function groupCell(group, k, x, sorted, layout, fill, colours) {
  const cell = document.createElement('span');
  cell.className = 'cell group-cell' + (group.lone ? ' lead-cell' : '');
  cell.style.width = `${group.width}px`;
  // A between part, or a lead (plan 59: nothing to its left, so "as the left part" is plain), coloured as it says.
  const betweenPart = (c, px, left, right) => {
    const between = document.createElement('span');
    between.className = 'cell between';
    if (c.between === 'text') between.textContent = c.betweenText ?? '';
    else between.style.width = `${px}px`;
    const by = c.betweenColour === 'left' ? left : c.betweenColour === 'right' ? right : null;
    if (by) colourPlace(between, colours, by);
    return between;
  };
  // A between part coloured as the column next to it is one shape with it: no corners where they meet (join-next on
  // the left one, join-prev on the right one), so a softened background goes round both.
  let before = null, joinNext = false;
  // The group's lead: "as this column" is as its first column.
  if (group.between) {
    before = betweenPart(group, layout.lead, null, group.parts[0].id);
    joinNext = group.betweenColour === 'right';
    cell.append(before);
  }
  group.parts.forEach((p, j) => {
    if (p.between) {
      const between = betweenPart(p, layout.betweens[j], j > 0 ? group.parts[j - 1].id : null, p.id);
      if (p.betweenColour === 'left' && j > 0) { before.classList.add('join-next'); between.classList.add('join-prev'); }
      cell.append(between);
      before = between;
      joinNext = p.betweenColour === 'right';
    }
    const part = columnCell({ ...p, kind: columnInfo(p.id).kind }, 1, x, sorted);
    if (joinNext) { before.classList.add('join-next'); part.classList.add('join-prev'); }
    joinNext = false;
    before = part;
    part.classList.add('part');
    if (j === group.parts.length - 1) part.classList.add('last-part');
    part.style.width = layout.widths[j] == null ? '' : `${layout.widths[j]}px`;
    fill(part, p, 1);
    colourPlace(part, colours, p.id);
    cell.append(part);
  });
  return cell;
}

// Tree at the start (plan 55 3.1): shown, and the first column, or the first in the first column when that is a group.
// Sets and panes of before the Tree column (3.6): a group first holding Tree, Icon and, when it followed Icon, Name,
// with Name's width, Fit, minimum, maximum, Give way and name as shown, so a tree looks as it did. In place.
function withTreeGroup(cols) {
  const list = cols?.columns;
  if (!Array.isArray(list)) return cols;
  const tree = list.find(c => c.id === 'tree');
  // A group without a name of its own holding Name (made before groups took Name's name): named Name.
  for (const g of list.filter(isColumnGroup)) if (!g.label && list.some(c => c.id === 'name' && c.in === g.id)) g.label = columnInfo('name').title;
  if (tree) {
    delete tree.hidden;
    const first = list[0];
    if (first !== tree && !(isColumnGroup(first) && tree.in === first.id && list.find(c => c.in === first.id) === tree)) {
      list.splice(list.indexOf(tree), 1);
      if (isColumnGroup(first)) { tree.in = first.id; list.splice(1, 0, tree); }
      else { delete tree.in; list.unshift(tree); }
    }
    return cols;
  }
  const iconAt = list.findIndex(c => c.id === 'icon');
  const icon = list[iconAt], name = iconAt >= 0 && list[iconAt + 1]?.id === 'name' && !list[iconAt + 1].in ? list[iconAt + 1] : null;
  const id = freeGroupId(list);
  const group = { id, kind: 'group', width: name?.width ?? columnInfo('name').width, fit: name ? fitOf(name) : 'manual' };
  for (const k of ['min', 'max', 'giveWay']) if (name?.[k] != null) group[k] = name[k];
  // Its name as shown is Name's (a column's name in a group counts nowhere).
  if (name) { group.label = name.label ?? columnInfo('name').title; delete name.label; }
  const parts = [{ id: 'tree', width: columnInfo('tree').width, in: id }];
  if (icon && !icon.in) parts.push(Object.assign(icon, { in: id, between: 'space', betweenSpace: 0 }));
  if (name) parts.push(Object.assign(name, { in: id, between: 'space', betweenSpace: 0 }));
  list.splice(0, list.length, group, ...parts, ...list.filter(c => !parts.includes(c)));
  return cols;
}

// A column or group (`col`, with its columns) moved before `before` (null: to the end) in a set's columns, Tree kept at
// the start (plan 55 3.1, 6.x). Tree alone at the start stays so: nothing goes before it. Tree in the first group: that
// group moved elsewhere, or another put first, Tree leaves it and joins what is first then: the first column of that
// group, or with that column a new group (its width, Fit, minimum, maximum, Give way and name as shown); the column after
// Tree there gets what came between Tree and the column after it before. A group left empty goes. In place.
function placeColumn(list, col, before) {
  const tree = list.find(c => c.id === 'tree');
  const group = tree?.in ? list.find(c => c.id === tree.in) : null;
  const block = list.filter(c => c !== tree && (c === col || isColumnGroup(col) && c.in === col.id));
  const atFront = !!group && (before === group || before === tree);
  if (!group || (col !== group && !atFront)) {
    if (tree && before === tree) before = list[list.indexOf(tree) + 1] ?? null;
    if (block.includes(before)) return list;
    for (const c of block) list.splice(list.indexOf(c), 1);
    list.splice(before ? list.indexOf(before) : list.length, 0, ...block);
    return list;
  }
  const after = list.find(c => c.in === group.id && c !== tree);
  const between = Object.fromEntries(BetweenKeys.filter(k => after?.[k] !== undefined).map(k => [k, after[k]]));
  for (const c of [tree, ...block]) list.splice(list.indexOf(c), 1);
  delete tree.in;
  if (col !== group && !list.some(c => c.in === group.id)) list.splice(list.indexOf(group), 1);
  list.splice(atFront ? 0 : before && list.includes(before) ? list.indexOf(before) : list.length, 0, ...block);
  if (col === group && !list.some(c => c.in === group.id)) list.splice(list.indexOf(group), 1);
  // Tree joins what is first now.
  let first = list[0];
  if (!first) { list.push(tree); return list; }
  if (!isColumnGroup(first)) {
    const made = { id: freeGroupId(list), kind: 'group', width: first.width ?? columnInfo(first.id).width, fit: fitOf(first) };
    for (const k of ['min', 'max', 'giveWay']) if (first[k] != null) made[k] = first[k];
    made.label = first.label ?? columnInfo(first.id).title;
    delete first.label;
    first.in = made.id;
    list.unshift(made);
    first = made;
  }
  const second = list.find(c => c.in === first.id);
  list.splice(1, 0, Object.assign(tree, { in: first.id }));
  if (second) {
    for (const k of BetweenKeys) delete second[k];
    Object.assign(second, Object.keys(between).length ? between : { between: 'space', betweenSpace: BetweenSpaceDefault });
  }
  return list;
}

// Text in natural order (file2 before file10), case not counting.
function naturalCompare(a, b) {
  if (typeof collator !== 'undefined') return collator.compare(a, b);
  const parts = s => String(s).toLowerCase().match(/\d+|\D+/g) ?? [];
  const x = parts(a), y = parts(b);
  for (let i = 0; i < Math.min(x.length, y.length); i++) {
    const n = /^\d/.test(x[i]) && /^\d/.test(y[i]);
    const c = n ? Number(x[i]) - Number(y[i]) : x[i] < y[i] ? -1 : x[i] > y[i] ? 1 : 0;
    if (c) return c;
  }
  return x.length - y.length;
}

// Folder sizes (docs/plans/executed/37-PLAN-folder-sizes.md): what the host told, by path (sizeKey): { size, files, folders }, or
// 'counting' while it is counted.
const folderSizes = new Map();
const sizeKey = p => (p.length > 3 ? p.replace(/\\+$/, '') : p).toLowerCase();
// An entry keeps its key once worked out (`sizeK`): a sort on size asks for it in every comparison.
// An archive shown as a folder (docs/plans/executed/45-PLAN-archives-as-folders.md 3.3) keeps its file's size.
const folderSizeOf = x => x.folder && !x.archive && !x.up && x.id ? folderSizes.get(x.sizeK ??= sizeKey(x.id)) : undefined;

// The value of an item's column to sort by: a number (sizes, dates, numbers, a property's raw value), a text, or null.
function sortValue(x, id, kind) {
  if (id === 'icon') return null;
  if (id === 'size' && x.folder && !x.archive) return folderSizeOf(x)?.size ?? null;
  if (id.includes('.')) {
    const v = x.props?.[id];
    return v ? (v[1] ?? v[0]) : null;
  }
  if (id === 'scm') return x.scm ? scmWordsOf(x.scm).join(', ') : null;
  if (id === 'gps') return hasGps(x) ? 'GPS' : null;
  const v = x[id];
  return v === undefined || v === '' ? null : v;
}

// Sorting by several columns (plan 28 3.4): folders first (unless `foldersFirst` is false: mixed with the files); then
// by each column of the sort in turn (`sort`: [{ id, desc }]), empty values last; equal in all of them, by name.
// `archives`: where archives shown as folders go when folders come first (archivesSortIn).
function sortComparer(sort, foldersFirst = true, archives = 'folders') {
  return (a, b) => {
    if (foldersFirst) {
      const r = groupRank(a, archives) - groupRank(b, archives);
      if (r) return r;
    }
    for (const { id, desc } of sort) {
      const sign = desc ? -1 : 1;
      if (id === 'name') {
        const c = naturalCompare(a.name, b.name);
        if (c) return sign * c;
        continue;
      }
      const x = sortValue(a, id), y = sortValue(b, id);
      if (x === null && y !== null) return 1;
      if (y === null && x !== null) return -1;
      if (x !== null && y !== null) {
        const c = typeof x === 'number' && typeof y === 'number' ? x - y : naturalCompare(String(x), String(y));
        if (c) return sign * c;
      }
    }
    return naturalCompare(a.name, b.name);
  };
}

// Whether a pane sorts its folders before its files: its own choice in the header's menu (`grouping`, whatever the
// sort), else the setting for its sort: one for a sort on name (no sort, or the name its first column:
// foldersFirstByName), one for a sort on any other column (foldersFirst).
const groupingKey = sort => !sort?.length || sort[0].id === 'name' ? 'foldersFirstByName' : 'foldersFirst';
const foldersFirstIn = (id, sort) => (layout.pane(id)?.grouping ?? settings[groupingKey(sort)]) !== 'mixed';

// Where archives shown as folders sort when folders come first (docs/plans/executed/46-PLAN-colouring-sets.md 3.10): among the
// folders ('folders'), a group of their own after them ('after'), or among the files ('files'); the pane's own choice in
// the header's menu (`archivesSort`), else the setting archivesSort. Within their place they sort as any item.
const ArchivesSorts = { folders: 'Among folders', after: 'After folders', files: 'Among files' };
const archivesSortIn = id => [layout.pane(id)?.archivesSort, settings.archivesSort].find(v => v in ArchivesSorts) ?? 'folders';
// An item's group when folders come first: folders 0, archives where `archives` puts them, files 2.
const groupRank = (x, archives) => !x.folder ? 2 : !x.archive ? 0 : archives === 'after' ? 1 : archives === 'files' ? 2 : 0;

// Sorting by one column (3.1).
const columnComparer = (id, kind, desc) => sortComparer([{ id, desc }]);

// The ways a column fits (plan 28 3.6), and the default of a column that has none: the name fitted when asked, the
// others never.
const FitModes = ['never', 'manual', 'enlarge', 'shrink', 'both'];
const fitOf = col => FitModes.includes(col.fit) ? col.fit : col.id === 'name' ? 'manual' : 'never';

// A set's or a pane's columns as plan 28 keeps them (3.9): { columns: [{ id, width, hidden, fit, min, max, giveWay, first }], sort:
// [{ id, desc }] }. Written before: a sort { id, desc } is a list of one, "fit": true (every column fitted after every
// listing) makes every column fit both ways. A pane's own also `from`: the set they were taken from (its header's
// Column sets), so that one is checked there.
function normalColumns(c) {
  const sort = Array.isArray(c?.sort) ? c.sort : c?.sort?.id ? [c.sort] : [];
  const columns = (c?.columns ?? []).map(col => {
    const n = { ...col };
    if (!FitModes.includes(n.fit) && c.fit === true) n.fit = 'both';
    return n;
  });
  return { columns, sort: sort.filter(s => s?.id).map(s => ({ id: s.id, desc: !!s.desc })), ...(c?.from ? { from: c.from } : {}) };
}

// A column's width in em kept inside its minimum and maximum (plan 28 3.6): for fitting only; a drag goes past them,
// down to DragMinEm.
const DragMinEm = 2;
const withinLimits = (col, em) => Math.min(col.max ?? Infinity, Math.max(col.min ?? DragMinEm, em));

// Its Give way weight (giveWayWidths): a whole number, 1 or more; null: none.
const giveWayOf = col => Number.isInteger(col.giveWay) && col.giveWay >= 1 ? col.giveWay : null;

// ---------- Sets and the pane's columns ----------

let columnSets = { sets: [], mine: [], folders: [] };
let propList = null;   // Windows' properties for columns (the host's propList), asked once
const propInfo = new Map();

function setColumnSets(m) {
  const before = new Map(columnSets.sets.map(s => [s.name.toLowerCase(), JSON.stringify(copyColumns(s))]));
  columnSets = gitToScm(m);   // the column Git status saved by its old id (plan 50 3.5)
  if (m.problems?.length) status(m.problems.join(' '), true);
  for (const v of views.values()) if (v instanceof ListView && !isPaged(v) && v.location) v.chooseColumns(true);
  // A pane whose columns came from a set for it only (`from`; a tree's always): that set changed, the pane follows; the
  // sort chosen in the pane stays unless the set's own sort changed.
  for (const v of views.values()) {
    if (isPaged(v) || !v.cols?.from || v.cols.set) continue;
    const set = setNamed(v.cols.from), was = before.get(v.cols.from.toLowerCase());
    const now = set && JSON.stringify(copyColumns(set));
    if (!set || !was || was === now) continue;
    const sort = JSON.stringify(JSON.parse(was).sort) === JSON.stringify(JSON.parse(now).sort) ? v.cols.sort : null;
    for (const k of Object.keys(v.cols)) delete v.cols[k];
    Object.assign(v.cols, copyColumns(set), { from: set.name });
    if (sort) v.cols.sort = sort;
    v.columnsChanged();
    v.sortEntries();
    v.autoFit?.();
  }
  paneOfKind('columnsets')?.render();
}

function columnInfo(id) {
  if (isGroupId(id)) return { id, title: 'Column group', kind: 'group', width: 24 };
  return OwnColumns.find(c => c.id === id) ?? InfoOnly.find(c => c.id === id) ?? propInfo.get(id)
    ?? { id, title: id.split('.').pop().replace(/([a-z])([A-Z])/g, '$1 $2'), kind: 'text', width: 10 };
}

const copyColumns = c => JSON.parse(JSON.stringify(normalColumns(c)));
const setNamed = name => columnSets.sets.find(s => s.name.toLowerCase() === name.toLowerCase());

// A new pane's columns: the Generic set's.
function genericColumns() {
  const generic = setNamed('Generic');
  return generic ? copyColumns(generic) : withTreeGroup({ columns: OwnColumns.slice(1, 6).map(c => ({ id: c.id, width: c.width })), sort: [] });
}

// A new pane's columns: the set the setting names (newRootColumns, newChildColumns); that set gone, Generic's. A new
// scrap's: newScrapColumns (newScrap).
function newPaneColumns(root) {
  const set = setNamed(String(settings[root ? 'newRootColumns' : 'newChildColumns'] ?? ''));
  return set ? copyColumns(set) : genericColumns();
}

// The set chosen for a folder (Manage sets' folders), copied; null without one.
function folderColumns(path) {
  const choice = setFor(columnSets.folders, path);
  const set = choice && setNamed(choice.set);
  return set ? copyColumns(set) : null;
}

// What a new pane shows (newRootShow, newChildShow): a tree of folders, or a list of folders, files or both.
function newPaneShow(root) {
  const show = settings[root ? 'newRootShow' : 'newChildShow'] ?? (root ? 'tree' : 'both');
  return show === 'tree' ? { kind: 'tree', content: 'folders' } : { kind: 'list', content: ['folders', 'files'].includes(show) ? show : 'both' };
}

// A pane's columns read for the old id `git` (plan 50 3.5), for the Icon column (plan 54 3.2) and the Tree column (plan
// 55 3.6), once each.
const scmRead = new WeakSet();

// Columns of before the Icon column (plan 54 3.2): it put first, shown, so the pane looks as it did; in place.
function withIconColumn(cols) {
  if (Array.isArray(cols?.columns) && !cols.columns.some(c => c.id === 'icon'))
    cols.columns.unshift({ id: 'icon', width: OwnColumns[0].width });
  return cols;
}

// The pane's own (generic) columns, kept on the pane, so they go with the layout into the project; as plan 28 keeps
// them (one written before is made so once).
function paneColumns(id) {
  const pane = layout.pane(id);
  if (pane.columns && !scmRead.has(pane.columns)) { scmRead.add(pane.columns); gitToScm(pane.columns); withTreeGroup(withIconColumn(pane.columns)); }
  if (!pane.columns || !Array.isArray(pane.columns.sort) || 'fit' in pane.columns) pane.columns = normalColumns(pane.columns ?? genericColumns());
  return pane.columns;
}

// The columns a pane shows: those not hidden (plan 28 3.7), and of those with a Show when filter the ones it lets
// through here (docs/plans/executed/50-PLAN-source-control-column.md 3.4).
const shownColumns = cols => cols.columns.filter(c => !c.hidden && !notHere.get(cols)?.has(c.id));
// Whether the source control letters of the items are needed: its column in the set and not hidden (shown, or its Show
// when waiting for them), or sorted by.
const wantsScm = cols => cols.columns.some(c => c.id === 'scm' && !c.hidden) || cols.sort.some(s => s.id === 'scm')
  || cols.columns.some(c => !c.hidden && (c.showWhen ?? []).some(l => l.field === 'scm' || l.field === 'scmSystem'));

// ---------- Show when (plan 50 3.4) ----------

// Per pane's columns, the ids of those whose Show when filter no item of the pane passes: left out where they are.
const notHere = new WeakMap();
// What was decided for a place and a column (`<folder or pane>|<column>`), for while a slow field's values are being
// read (Windows' properties, the letters): the column as it was decided before, not left out and brought in again.
const showWhenKnown = new Map();

// Whether the pane's columns left out changed: `items` the items it shows. A column with a Show when filter is shown
// while at least one item passes; a filter with no lines, or with a problem, lets it through.
function showWhenChanged(view, items) {
  const cols = view.cols;
  if (!cols) return false;
  const before = notHere.get(cols), now = new Set();
  for (const c of cols.columns) {
    if (c.hidden || !c.showWhen?.length || filterProblem({ lines: c.showWhen })) continue;   // a problem: shown, as a filter that cannot test
    const test = filterTestOf({ lines: c.showWhen }, id => filterKind(id, columnInfo(id).kind));
    let pass = false, wait = false;
    for (const x of items) {
      if (x.up) continue;
      const r = test(x);
      if (r === true) { pass = true; break; }
      if (r === 'wait') wait = true;
    }
    const key = `${view.location ?? view.id}|${c.id}`.toLowerCase();
    if (pass || !wait) showWhenKnown.set(key, pass);
    if (!(pass || (wait && showWhenKnown.get(key) === true))) now.add(c.id);
  }
  notHere.set(cols, now);
  return (before?.size ?? 0) !== now.size || [...now].some(id => !before.has(id));
}

function askPropList() {
  if (propList) return Promise.resolve(propList);
  return new Promise(done => {
    propListWaiters.push(done);
    if (propListWaiters.length === 1) post({ op: 'propList' });
  });
}
const propListWaiters = [];

function propListCame(list) {
  propList = list;
  for (const p of list) propInfo.set(p.name, { id: p.name, title: p.title, kind: p.kind, width: p.kind === 'date' ? 12 : 10 });
  for (const done of propListWaiters.splice(0)) done(list);
  for (const v of views.values()) if (v instanceof ListView && !isPaged(v)) v.drawHeader();
}

// ---------- Values shown ----------

// A size as a column shows it (setting sizeFormat): the number of bytes, or short (1.9 MB). Sorted by the bytes either
// way (sortValue). 'fit': the bytes, and fitting (Ctrl+R) measures those; a cell too narrow for them shows the short
// one (shortenSizes), as shown only.
const shownSize = n => settings?.sizeFormat === 'bytes' || settings?.sizeFormat === 'fit' ? n.toLocaleString() : formatSize(n);

// The number of bytes a cell of a column shows, or null (none, or no size column).
function sizeNumber(c, x) {
  if (c.id === 'size' && x.folder && !x.archive) {
    const s = folderSizeOf(x);
    return s && s !== 'counting' ? s.size : null;
  }
  return columnInfo(c.id)?.kind === 'size' && typeof x[c.id] === 'number' ? x[c.id] : null;
}

// Sizes in bytes too wide for their cells shown short (setting sizeFormat 'fit'): the cells drawn, read at once, then
// changed.
function shortenSizes(rows) {
  const over = [...rows.querySelectorAll('.cell[data-short]')].filter(c => c.scrollWidth > c.clientWidth);
  for (const c of over) (c.querySelector(':scope > .value') ?? c).textContent = c.dataset.short;
}

// A size cell's tooltip: the bytes, then in KB, MB, GB and TB as far as the size reaches.
function sizeLines(n) {
  const lines = [`${n.toLocaleString()} bytes`];
  ['KB', 'MB', 'GB', 'TB'].forEach((unit, k) => {
    const v = n / 1024 ** (k + 1);
    if (v >= 1) lines.push(`${v.toLocaleString(undefined, { maximumFractionDigits: 2 })} ${unit}`);
  });
  return lines.join('\n');
}

// A column's value as its cell shows it; every date (Foldex's own and Windows' properties) as the setting dateFormat
// says (dates.js).
function columnText(x, id) {
  if (id.includes('.')) {
    const p = x.props?.[id];
    return p?.[2] === true && p[1] != null ? shownDate(p[1]) : p?.[0] ?? '';   // a date (ShellProps.Values)
  }
  const c = columnInfo(id);
  if (id === 'icon') return '';
  if (id === 'scm') return x.scm ?? '';
  if (id === 'gps') return hasGps(x) ? 'GPS' : '';
  if (id === 'gpsLocation') return gpsText(x);
  if (id === 'size' && x.folder && !x.archive) {
    const s = folderSizeOf(x);
    return s === 'counting' ? '...' : s ? shownSize(s.size) : '';
  }
  const v = x[id];
  if (v == null || v === '') return '';
  if (c.kind === 'size') return shownSize(v);
  if (c.kind === 'date') return shownDate(v);
  return String(v);
}

// ---------- Asking the host: source control letters per folder, property values per item ----------

const columnReplies = new Map();
let columnReq = 0;

// `send`: how it goes to the host (a drop onto a scrap: with the dropped files).
function askHost(message, send = post) {
  return new Promise(done => {
    columnReplies.set(++columnReq, done);
    send({ ...message, req: columnReq });
  });
}

function columnReply(m) {
  const done = columnReplies.get(m.req);
  columnReplies.delete(m.req);
  done?.(m);
}

// ---------- A row's cells ----------

// A row's cell of a column (plan 28 3.3): the first holds what marks the item before its value (the view adds it); the
// name's cell is in the text's own colour wherever it is.
function columnCell(c, k, x, sorted) {
  const cell = document.createElement('span');
  cell.className = 'cell' + (k === 0 ? ' first' : '') + (c.id === 'icon' ? ' icon-cell' : '') + (c.id === 'name' ? ' has-name' : RightAligned.has(c.kind) ? ' right' : '')
    + (c.id === 'scm' && x.scm ? ` scm-${x.scm[0]}` : '') + (sorted.has(c.id) ? ' sorted' : '');
  cell.style.width = `${c.width}px`;
  const title = c.id === 'scm' ? scmHint(x) : sizeTitle(c, x);
  if (title) cell.title = title;
  markShort(cell, c, x);
  return cell;
}

// A size cell given its short text for shortenSizes (setting sizeFormat 'fit').
function markShort(cell, c, x) {
  const n = settings?.sizeFormat === 'fit' ? sizeNumber(c, x) : null;
  if (n != null) cell.dataset.short = formatSize(n);
  else delete cell.dataset.short;
}

// A Source control cell's hint (plan 50 3.1): the system and the words, "SVN: Modified, locked".
function scmHint(x) {
  if (!x.scm) return '';
  const words = scmWordsOf(x.scm).map((w, k) => k ? w.toLowerCase() : w).join(', ');
  const system = x.scmSystem ?? factsOf(x)?.scm;
  return system ? `${ScmSystems[system] ?? system}: ${words}` : words;
}

// A size cell's tooltip: its bytes and the larger units; a folder's with what it holds (plan 37).
function sizeTitle(c, x) {
  const s = c.id === 'size' && folderSizeOf(x);
  if (s === 'counting') return 'Being counted';
  if (s) return `${sizeLines(s.size)}\n${s.files} ${s.files === 1 ? 'file' : 'files'}, ${s.folders} ${s.folders === 1 ? 'folder' : 'folders'}`;
  if (c.kind === 'size' && typeof x[c.id] === 'number' && (!x.folder || x.archive)) return sizeLines(x[c.id]);
  return '';
}

// The Size cells of the rows drawn, their text and tooltip anew (sizes came): the rows stay, so their icons do not
// blink as when every row is made again. Size as the first column, or as icons or thumbnails: drawn again whole.
function sizeCellsAgain(v) {
  const cols = viewSlots(v), k = cols.findIndex(c => c.id === 'size');   // in a group: drawn again whole
  if (k <= 0 || v.iconsView?.() || v.thumbsView?.()) return v.render();
  const items = v instanceof TreeView ? v.flat : v.entries;
  for (const row of v.rows.children) {
    const x = items[+row.dataset.index], cell = row.querySelectorAll(':scope > .cell')[k];
    if (!x || !cell) continue;
    cell.textContent = columnText(x, 'size');
    cell.title = sizeTitle(cols[k], x);
    markShort(cell, cols[k], x);
  }
  shortenSizes(v.rows);
  markCalculating(v);
}

// ---------- Folder sizes (plan 37) ----------

// The host told sizes known (null: let go), trees of them gone (F5, a folder deleted, changes lost) and folders it would
// not count (`skipped`): kept here and the views of this page drawn again (sorted again when by size).
function folderSizesCame(m) {
  for (const g of m.gone ?? []) {
    const k = sizeKey(g), under = k.endsWith('\\') ? k : k + '\\';
    for (const key of [...folderSizes.keys()]) if (key === k || key.startsWith(under)) folderSizes.delete(key);
    for (const key of [...sizesAsked]) if (key === k || key.startsWith(under)) sizesAsked.delete(key);
  }
  for (const [p, s] of Object.entries(m.sizes ?? {})) {
    if (s) folderSizes.set(sizeKey(p), s);
    else {
      folderSizes.delete(sizeKey(p));
      sizesAsked.delete(sizeKey(p));
    }
  }
  for (const p of m.skipped ?? []) if (folderSizes.get(sizeKey(p)) === 'counting') folderSizes.delete(sizeKey(p));
  sizesShown();
  // An Info pane showing a folder whose size came: shown again, with it.
  const came = new Set(Object.keys(m.sizes ?? {}).map(sizeKey));
  for (const v of views.values()) if (v instanceof InfoView && v.path && came.has(sizeKey(v.path))) v.refresh();
}

// The folders a tree asked about (it asks for the rows it draws, once each).
const sizesAsked = new Set();

let sizesDrawing = false;
function sizesShown() {
  if (sizesDrawing) return;
  sizesDrawing = true;
  requestAnimationFrame(() => {
    sizesDrawing = false;
    for (const v of views.values()) {
      if (isPaged(v) || !(v instanceof ListView || v instanceof TreeView)) continue;
      // Only a pane that shows sizes (its Size column, or sorted on it) drawn again: a tree without it flickered with
      // every size that came.
      const sorted = !!v.cols?.sort.some(s => s.id === 'size');
      const shows = v.thumbsView?.() ? thumbInfo().includes('size') : !!v.cols && shownColumns(v.cols).some(c => c.id === 'size');
      if (!sorted && !shows) {
        if (v instanceof ListView && v.id === activePane) v.tellSelection();
        continue;
      }
      if (v instanceof ListView && sorted) {
        v.entries.sort(v.comparer());
        v.render();
      } else sizeCellsAgain(v);
      if (v instanceof ListView && v.id === activePane) v.tellSelection();
    }
  });
}

// What the host knows of these folders (a list read, a tree's rows drawn); the ones it waits to count marked so.
async function askFolderSizes(ids) {
  const folders = ids.filter(isDiskPath);
  if (!folders.length) return;
  const m = await askHost({ op: 'folderSizes', folders });
  // The answer by key once (not searched through per folder: a folder holding tens of thousands of folders took minutes).
  const counting = new Set((m.counting ?? []).map(sizeKey));
  const sizes = new Map(Object.entries(m.sizes ?? {}).map(([p, s]) => [sizeKey(p), s]));
  for (const id of folders) {
    const k = sizeKey(id), s = sizes.get(k);
    if (s) folderSizes.set(k, s);
    else if (counting.has(k)) folderSizes.set(k, 'counting');
    else folderSizes.delete(k);   // not known (any more): a size kept here from before is not right
  }
  sizesShown();
}

// Folders counted by the host, in this order (Ctrl+D; `auto`: the setting, for the ones without a size yet).
function countFolderSizes(ids, auto = false) {
  const folders = [...new Set(ids.filter(isDiskPath))].filter(id => {
    const s = folderSizes.get(sizeKey(id));
    return !s || (!auto && s === 'counting');
  });
  if (!folders.length) return;
  for (const id of folders) folderSizes.set(sizeKey(id), 'counting');
  post({ op: 'sizeFolders', folders, auto });
  sizesShown();
}

// A column's value in its cell; in the first, a part of its own after the item's marks.
function columnValue(cell, k, text) {
  if (k > 0) cell.textContent = text;
  else cell.append(Object.assign(document.createElement('span'), { className: 'value', textContent: text }));
}

const linkMark = () => Object.assign(document.createElement('span'), { className: 'link', textContent: 'link' });

// An archive shown as a folder (docs/plans/executed/45-PLAN-archives-as-folders.md 3.3): a small box with a zip after its name,
// in every view, so it is not taken for a folder on disk.
const ArchiveMarkWidth = 16;
function archiveMark() {
  const mark = Object.assign(document.createElement('span'), { className: 'archive-mark', title: 'Archive shown as a folder' });
  mark.innerHTML = '<svg viewBox="0 0 16 16"><path d="M2 3h12v11H2zm1.5 1.5v8h9v-8zM7 4.5h2v1H7zm0 2h2v1H7zm0 2h2v1H7zm-.5 2h3v2h-3z"/></svg>';
  return mark;
}

// ---------- Fitting (plan 28 3.6) ----------

// A list's or a tree's shown columns fitted (fittedWidths): what each needs measured on `items`, the first column with
// what marks an item before its value (`marks(x, measure)`, px: a tree's indent and expander; the icon is a column of
// its own, plan 54). True when a width changed.
function fitViewColumns(view, items, marks, which) {
  const measure = document.createElement('canvas').getContext('2d');
  const style = getComputedStyle(view.body);
  measure.font = `${style.fontSize} ${style.fontFamily}`;
  // A cell's padding (app.css .row .cell: 8px each side), and 2px for where the canvas measures a text a little narrower
  // than the cell lays it out.
  const fontPx = view.fontPx(), pad = 16 + 2;
  const cols = viewSlots(view);
  const lead = col => betweenPx(col, measure, fontPx);   // a lead counts (plan 59)
  // What one item needs in a column, px: Tree its indent and expander, Icon the icon with a little room either side
  // (app.css .icon-cell), any other its text; in a group without the cell's padding (app.css .part), the last one
  // with its right padding.
  const valuePx = (col, x) => col.id === 'tree' ? treePartPx(x.depth ?? 0) : col.id === 'icon' ? iconSize + 8
    : measure.measureText(col.id === 'name' ? shownName(x) : columnText(x, col.id)).width
      + (col.id === 'name' ? (x.link ? measure.measureText(' link').width : 0) + (x.archive ? ArchiveMarkWidth : 0) : 0);
  const needs = cols.map(col => {
    if (isColumnGroup(col)) {
      // A group (plan 55 3.7): its whole cell in every row, the deepest Tree part included.
      const parts = col.parts, last = parts.length - 1;
      const between = lead(col) + parts.reduce((a, p) => a + lead(p), 0);
      const fixed = parts.reduce((a, p, j) => a + (j < last && p.id !== 'tree' ? (p.width ?? columnInfo(p.id).width) * fontPx : 0), 0);
      let widest = measure.measureText(shownColumnName(col, id => columnInfo(id).title)).width + 16;
      for (const x of items)
        widest = Math.max(widest, fixed + between + (parts.some(p => p.id === 'tree') ? treePartPx(x.depth ?? 0) : 0) + valuePx(parts[last], x) + 8);
      return (widest + 2) / fontPx;
    }
    if (col.id === 'icon' || col.id === 'tree') return Math.max(0, ...items.map(x => valuePx(col, x))) / fontPx;
    let widest = measure.measureText(shownColumnName(col, id => columnInfo(id).title)).width + 16;
    for (const x of items) widest = Math.max(widest, valuePx(col, x));
    return (widest + lead(col) + pad) / fontPx;
  });
  const now = cols.map(c => ({ ...c, width: c.width ?? columnInfo(c.id).width }));
  const widths = fittedWidths(now, needs, which);
  let changed = false;
  cols.forEach((col, k) => {
    if (widths[k] === now[k].width) return;
    // A group's width is its entry's (the slot is a copy of it).
    (isColumnGroup(col) ? view.cols.columns.find(c => c.id === col.id) : col).width = widths[k];
    changed = true;
  });
  return changed;
}

const hasAutoFit = cols => shownSlots(cols).some(c => ['enlarge', 'shrink', 'both'].includes(fitOf(c)));

// ---------- The header (3.4) ----------

// A list's header: the shown columns' titles at their widths, each sorted one with its arrow, and its place in the
// sort when more than one column sorts (plan 28 3.4); a click sorts, Ctrl+click opens the Sort window, dragging a title
// moves its column, dragging the edge after it resizes it; its menu by a right-click.
// The titles of the columns whose values are still coming dimmed, their tooltip saying so: Size while a folder of the
// pane is counted, Source control (and its system) while an item's letters are not in, a property (GPS too) while a
// row drawn waits for its value. `view.drawnItems`: the items of the rows drawn (render).
function markCalculating(view) {
  const inner = view.colhead?.querySelector('.colhead-inner');
  if (!inner) return;
  const all = (view instanceof TreeView ? view.flat : view.entries) ?? [], drawn = view.drawnItems ?? [];
  const real = x => !x.up && !x.qa && !x.bm && isDiskPath(x.id);
  const busy = id => {
    if (id === 'size') return all.some(x => folderSizeOf(x) === 'counting');
    if (id === 'scm' || id === 'scmSystem') return wantsScm(view.cols) && all.some(x => x.scm === undefined && real(x));
    const prop = id === 'gps' || id === 'gpsLocation' ? 'System.GPS.LatitudeDecimal' : id.includes('.') ? id : null;
    return !!prop && drawn.some(x => x.propsAsked?.has(prop) && !(x.props && prop in x.props));
  };
  for (const cell of inner.children) {
    const on = (cell.dataset.ids ?? '').split(' ').some(busy);
    if (cell.classList.contains('calculating') === on) continue;
    cell.classList.toggle('calculating', on);
    cell.title = on ? `${cell.dataset.base}\nStill being calculated` : cell.dataset.base;
  }
}

function drawColumnHeader(view) {
  const head = view.colhead;
  const inner = document.createElement('div');
  inner.className = 'colhead-inner';
  const fontPx = view.fontPx(), sort = view.cols.sort;
  const headMeasure = rowsMeasure(view);
  let before = null;   // the column shown before this one: its edge is also grabbed at this one's left
  const drawn = shownWidths(view);   // Give way applied
  view.drawnWidths = drawn.join();
  for (const [k, col] of viewSlots(view).entries()) {
    const info = columnInfo(col.id);
    const cell = document.createElement('div');
    cell.className = 'colcell' + (RightAligned.has(info.kind) ? ' right' : '');
    cell.style.width = `${drawn[k] * fontPx}px`;
    // Its lead (plan 59), and a group's first column's: the title after it, as the values are.
    const leadPx = betweenPx(col, headMeasure, fontPx) + (isColumnGroup(col) ? betweenPx(col.parts[0], headMeasure, fontPx) : 0);
    if (leadPx) cell.style.setProperty('--lead', `${leadPx}px`);
    // The title in a part of its own (it gives way, with ...), the sort's arrow and place after it, never over it. The
    // Icon and Tree columns have none (their tooltip says what they are; plan 54 3.1, plan 55 3.1).
    // The name as shown (plan 53 3.3): the column's label, else its title; its tooltip the title and id too.
    const shown = shownColumnName(col, id => columnInfo(id).title);
    const title = Object.assign(document.createElement('span'), { className: 'coltitle', textContent: col.id === 'icon' || col.id === 'tree' ? '' : shown });
    cell.append(title);
    cell.title = (shown !== info.title ? `${shown}: ` : '') + info.title + (info.id.includes('.') || shown !== info.title ? ` (${info.id})` : '');
    // A group (plan 55 3.7): its own name as shown only (its columns' names count nowhere), none when it holds only
    // Tree and Icon; its tooltip names its columns.
    if (isColumnGroup(col)) {
      if (!col.label && col.parts.every(p => p.id === 'tree' || p.id === 'icon')) title.textContent = '';
      cell.title = `${shown}: column group of ${col.parts.map(p => columnInfo(p.id).title).join(', ')}`;
    }
    cell.dataset.ids = isColumnGroup(col) ? col.parts.map(p => p.id).join(' ') : col.id;   // for markCalculating
    cell.dataset.base = cell.title;
    const sortId = isColumnGroup(col) ? col.parts.find(p => sort.some(s => s.id === p.id))?.id : col.id;
    const at = sort.findIndex(s => s.id === sortId);
    if (at >= 0) {
      cell.classList.add(sort[at].desc ? 'desc' : 'asc');
      if (sort.length > 1) cell.dataset.place = at + 1;
    }
    cell.addEventListener('mousedown', e => {
      if (e.button !== 0) return;
      // By its id now: the view's columns may have been taken again (a layout from the window) since this was drawn.
      const id = e.target.classList.contains('colgrip') ? e.target.dataset.of : col.id;
      const now = view.cols.columns.find(c => c.id === id);
      if (!now) return;
      if (e.target.classList.contains('colgrip')) resizeColumn(view, now, e);
      // A group's title sorts by its first column with a value.
      else moveColumn(view, now, e, isColumnGroup(col) ? col.parts.find(p => p.id !== 'tree' && p.id !== 'icon')?.id : col.id);
    });
    // The edge between two titles is grabbed on both sides of the line: at this one's right (its own width) and at
    // the next one's left (this one's).
    const grip = Object.assign(document.createElement('span'), { className: 'colgrip' });
    grip.dataset.of = col.id;
    cell.append(grip);
    if (before) {
      const left = Object.assign(document.createElement('span'), { className: 'colgrip before' });
      left.dataset.of = before.id;
      cell.append(left);
    }
    before = col;
    inner.append(cell);
  }
  // An edge under the mouse (or being dragged) lit as one bar: its line, a pixel left of it (the left grip) and a pixel
  // right of it (the right grip).
  const light = (id, on) => {
    for (const g of inner.querySelectorAll('.colgrip')) {
      if (g.dataset.of !== id) continue;
      g.classList.toggle('lit', on);
      if (!g.classList.contains('before')) g.parentElement.classList.toggle('edge-lit', on);   // its line itself
    }
  };
  for (const g of inner.querySelectorAll('.colgrip')) {
    g.addEventListener('mouseenter', () => light(g.dataset.of, true));
    g.addEventListener('mouseleave', () => { if (view.resizing !== g.dataset.of) light(g.dataset.of, false); });
  }
  if (view.resizing) light(view.resizing, true);
  head.replaceChildren(inner);
  markCalculating(view);
  inner.style.transform = `translateX(${-view.body.scrollLeft}px)`;
}

// A click on a title (plan 28 3.4): the sort after it, or null when the Sort window opens instead (a sort of several
// columns without this one). A sort of one column (or none): by this one alone, first in its first direction
// (`firstDesc`: the column's "first": "desc"), again the other way; of several with this one in it: only this one turned.
function sortAfterClick(sort, id, firstDesc = false) {
  const at = sort.findIndex(s => s.id === id);
  if (sort.length > 1) return at < 0 ? null : sort.map((s, k) => k === at ? { ...s, desc: !s.desc } : s);
  return [{ id, desc: at === 0 ? !sort[0].desc : firstDesc }];
}

// A column's first direction when sorted by it (a click on its title, Manage sets' sort cell): "first": "desc", else ascending.
const firstDescOf = col => col?.first === 'desc';

// A pane's sort changed: the header drawn again, the list sorted that way.
function sortChanged(view, sort) {
  view.cols.sort = sort;
  view.columnsChanged();
  view.sortEntries();
}

function moveColumn(view, col, e, sortId = col.id) {
  const startX = e.clientX;
  let moved = false;
  const cells = [...view.colhead.querySelectorAll('.colcell')], shown = viewSlots(view);
  const mine = cells[shown.findIndex(s => s.id === col.id)];
  const move = m => {
    if (!moved && Math.abs(m.clientX - startX) < 5) return;
    moved = true;
    mine.classList.add('dragging');
  };
  const up = m => {
    removeEventListener('mousemove', move);
    removeEventListener('mouseup', up);
    mine.classList.remove('dragging');
    if (!moved) {
      if (!sortId || sortId === 'icon' || sortId === 'tree') return;   // not sorted by (plan 54 3.1, plan 55 3.1)
      const by = view.cols.columns.find(c => c.id === sortId) ?? col;
      if (e.ctrlKey) return openSortWindow(view, sortId);
      const sort = sortAfterClick(view.cols.sort, sortId, firstDescOf(by));
      return sort ? sortChanged(view, sort) : openSortWindow(view, sortId);
    }
    // The place: before the first title whose middle is right of the mouse; any column anywhere, the name too (plan
    // 28 3.3), a group with its columns, Tree kept at the start (placeColumn). Hidden columns keep their place among
    // the others. Tree alone never moves.
    if (col.id === 'tree') return;
    const to = cells.findIndex(c => { const r = c.getBoundingClientRect(); return m.clientX < r.left + r.width / 2; });
    const before = to < 0 ? null : view.cols.columns.find(c => c.id === shown[to].id);
    if (before === col) return;
    placeColumn(view.cols.columns, col, before);
    view.columnsChanged();
  };
  addEventListener('mousemove', move);
  addEventListener('mouseup', up);
}

// Its edge dragged: the column's width, as narrow or wide as dragged (its minimum and maximum are for fitting), down to
// DragMinEm.
function resizeColumn(view, col, e) {
  e.preventDefault();
  e.stopPropagation();
  const fontPx = view.fontPx();
  // From its width as drawn (it may have given way); while dragged it gives way no more (shownWidths).
  const k = viewSlots(view).findIndex(c => c.id === col.id);
  const start = e.clientX, from = (shownWidths(view)[k] ?? col.width ?? columnInfo(col.id).width) * fontPx;
  view.resizing = col.id;   // its edge stays lit while dragged (drawColumnHeader)
  const move = m => {
    col.width = Math.max(DragMinEm, Math.round((from + m.clientX - start) / fontPx * 10) / 10);
    view.drawHeader();
    view.render();
  };
  const up = () => {
    removeEventListener('mousemove', move);
    removeEventListener('mouseup', up);
    view.resizing = null;
    view.columnsChanged();
  };
  addEventListener('mousemove', move);
  addEventListener('mouseup', up);
}

// The header's right-click menu (plan 28 3.8), as xplorer2's: the columns, the fits, the sets.
function columnHeaderMenu(view) {
  const cols = view.cols;
  const choice = setFor(columnSets.folders, view.location);
  const folderUsable = !!view.location && /^[A-Za-z]:\\|^\\\\/.test(view.location);
  const own = choice && choice.path.toLowerCase() === view.location.toLowerCase() ? choice : null;   // not one from above
  const useSet = (set, subfolders) => {
    const folders = columnSets.folders.filter(f => f.path.toLowerCase() !== view.location.toLowerCase());
    folders.push({ path: view.location, set: set.name, subfolders });
    post({ op: 'folderColumnsSave', folders });
  };
  // Folders first or mixed with the files, for this pane: as the settings (the one for its sort now), or its own
  // choice whatever the sort.
  const pane = layout.pane(view.id), mixed = { first: 'Folders first', mixed: 'Mixed with files' };
  const placeFolders = v => {
    if (v) pane.grouping = v;
    else delete pane.grouping;
    tellLayout();
    view.sortEntries();
  };
  const now = settings[groupingKey(cols.sort)] === 'mixed' ? 'mixed' : 'first';
  // Where archives shown as folders go (plan 46 3.10), the same way: as the setting, or the pane's own.
  const placeArchives = v => {
    if (v) pane.archivesSort = v;
    else delete pane.archivesSort;
    tellLayout();
    view.sortEntries();
  };
  const archivesNow = ArchivesSorts[settings.archivesSort] ? settings.archivesSort : 'folders';
  return [
    { label: 'Grouping folders', items: [
      { label: `As settings (${mixed[now]})`, checked: !pane.grouping, run: () => placeFolders(null) },
      '-',
      { label: mixed.first, checked: pane.grouping === 'first', run: () => placeFolders('first') },
      { label: mixed.mixed, checked: pane.grouping === 'mixed', run: () => placeFolders('mixed') } ] },
    { label: 'Archives', items: [
      { label: `As settings (${ArchivesSorts[archivesNow]})`, checked: !pane.archivesSort, run: () => placeArchives(null) },
      '-',
      ...Object.entries(ArchivesSorts).map(([v, label]) =>
        ({ label, checked: pane.archivesSort === v, run: () => placeArchives(v) })) ] },
    '-',
    { label: 'Select columns...', run: () => selectColumns(view) },
    { label: 'Fit columns', key: 'Ctrl+R', run: () => view.fitColumns('fit') },
    { label: 'Fit all columns', key: 'Ctrl+Shift+R', run: () => view.fitColumns('all') },
    '-',
    // Each set for this pane only, for this folder, or for it and its subfolders. Checked: the set the pane's columns
    // came from (`from`: chosen here), else the folder's set it shows; in its submenu, how.
    { label: 'Column sets', items: [
      ...columnSets.sets.map(s => ({ label: s.name, checked: (cols.from ?? cols.set) === s.name, items: [
        { label: 'This pane only', checked: !cols.set && cols.from === s.name, run: () => {
          Object.assign(cols, copyColumns(s), { from: s.name });
          view.columnsChanged();
          view.sortEntries();
        } },
        { label: 'This folder', enabled: folderUsable, checked: own?.set === s.name && !own.subfolders, run: () => useSet(s, false) },
        { label: 'This folder and subfolders', enabled: folderUsable, checked: own?.set === s.name && !!own.subfolders,
          run: () => useSet(s, true) } ] })),
      '-',
      { label: 'Back to generic', enabled: !!choice, title: 'This folder without a set of its own', run: () =>
        post({ op: 'folderColumnsSave', folders: columnSets.folders.filter(f => f !== choice) }) },
      '-',
      { label: 'Save as new set...', run: async () => {
        const name = await askText('Name of the new column set', '');
        if (!name) return;
        saveMine([...columnSets.mine.filter(m => m.name.toLowerCase() !== name.toLowerCase()), { name, ...copyColumns(cols) }]);
      } },
      { label: cols.set ? `Update set ${cols.set}` : 'Update set', enabled: !!cols.set, run: () =>
        saveMine([...columnSets.mine.filter(m => m.name.toLowerCase() !== cols.set.toLowerCase()), { name: cols.set, ...copyColumns(cols) }]) },
      { label: 'Manage sets...', run: () => openManageSets(view.id) } ] },
  ];
}

// A set saved: without a pane's `from` (where its columns came from).
function saveMine(mine) {
  post({ op: 'columnSetsSave', mine: mine.map(({ from, ...m }) => m) });
}

// ---------- Select columns (plan 28 3.7) and the Sort window (3.5) ----------

// Select columns: the columns not shown and the shown ones, arrows between; the set's filter. A modal floating window
// (dialogpage.js selectColumnsHere); each move shows or hides columns in this pane at once (not in the set).
async function selectColumns(view) {
  const list = await askPropList();
  const cols = view.cols, set = cols.set ? setNamed(cols.set) : null;
  // A column its Show when leaves out here (plan 50 3.4) is among the shown ones, marked, so it is not added again.
  const titled = id => ({ id, title: columnInfo(id).title + (notHere.get(cols)?.has(id) ? ' (not here)' : '') });
  const shown = () => cols.columns.filter(c => !c.hidden && !isColumnGroup(c)).map(c => c.id);   // a group is no column to pick (plan 55)
  await dialogWindow('Select columns', { what: 'selectColumns', setName: set?.name ?? null,
    setIds: set ? set.columns.map(c => c.id) : null, shown: shown().map(titled),
    all: [...OwnColumns.map(c => titled(c.id)), ...list.map(p => ({ id: p.name, title: p.title }))] }, m => {
    for (const id of m.show ?? []) {
      const col = cols.columns.find(c => c.id === id);
      if (col) delete col.hidden;
      else cols.columns.push({ id, width: columnInfo(id).width });
    }
    for (const id of m.hide ?? []) {
      const col = cols.columns.find(c => c.id === id);
      if (col && id !== 'name' && id !== 'tree') col.hidden = true;
    }
    if (m.move) moveShownColumns(cols, m.move.ids, m.move.by);
    view.columnsChanged();
    view.sortEntries();
    return shown();
  });
}

// The shown columns `ids` one place up (by -1) or down (by 1) among the shown ones (a hidden column between is passed
// over), together: none moves when the first of them is at that end already.
function moveShownColumns(cols, ids, by) {
  const list = cols.columns, picked = new Set(ids);
  const shownAt = list.map((c, i) => c.hidden ? -1 : i).filter(i => i >= 0);
  const order = shownAt.filter(i => picked.has(list[i].id));
  if (!order.length) return;
  if (by < 0 ? order[0] === shownAt[0] : order.at(-1) === shownAt.at(-1)) return;
  for (const i of by < 0 ? order : order.reverse()) {
    const k = shownAt.indexOf(i), j = shownAt[k + by];
    [list[i], list[j]] = [list[j], list[i]];   // shown places swapped: the next picked one moves past the one moved here
  }
}

// The Sort window: the pane's sort in order, `from` (the title Ctrl+clicked, or clicked outside a sort of several
// columns) added at its end when it is not in it. A modal floating window (dialogpage.js sortHere); each change sorts
// the pane at once.
async function openSortWindow(view, from) {
  if (!view.cols.sort.some(s => s.id === from)) sortChanged(view, [...view.cols.sort, { id: from, desc: false }]);
  const set = view.cols.set ? setNamed(view.cols.set) : null;
  // The names as shown (plan 53 3.3), the own title after one that differs.
  const titles = Object.fromEntries(view.cols.columns.filter(c => c.id !== 'icon' && c.id !== 'tree' && !isColumnGroup(c))
    .map(c => [c.id, c.label && c.label !== columnInfo(c.id).title ? `${c.label} (${columnInfo(c.id).title})` : columnInfo(c.id).title]));
  titles.name ??= columnInfo('name').title;
  await dialogWindow('Sort', { what: 'sort', sort: view.cols.sort, titles, setSort: set ? normalColumns(set).sort : null },
    m => sortChanged(view, m.sort));
}

// ---------- Manage sets (3.3) ----------

// Its screen is its page's (columnsets.html, colsmanage.js): a pane there is one of (app.js openOnePane), docked in a
// frame or floating, both as any pane of a page can be. This page sends it the sets with the columns there are, and
// does for it what needs this page: saving what it changed, a name or a Yes asked, closing it. `paneId` (Manage
// sets... in a pane's header, plan 28 3.8): that pane's own columns first in its list; chosen, what it shows (its own
// columns or its folder's set), with the widths it shows them at.
let managedPane = null, managedPaneFirst = false;
function openManageSets(paneId = null) {
  managedPane = paneId;
  managedPaneFirst = !!paneId;
  askPropList().then(() => paneOfKind('columnsets')?.render());
  openOnePane('columnsets');
  paneOfKind('columnsets')?.render();
}

// What the Manage page is sent (ColumnSetsView, app.js): the sets, every column's title and width, the pane whose own
// columns it shows too, where the line between its parts is (kept with its pane, `split`).
function columnSetsForPage(viewId = null) {
  const titles = {};
  for (const c of [...OwnColumns, ...InfoOnly, ...propInfo.values()]) titles[c.id] = { title: c.title, width: c.width };
  const pane = managedPane && layout.pane(managedPane) ? {
    id: managedPane, title: views.get(managedPane)?.el.querySelector('.title')?.textContent || layout.pane(managedPane).kind,
    ...normalColumns(layout.pane(managedPane).columns ?? genericColumns()) } : null;
  // How that pane shows its columns now (an auto column fitted): its page tells it (sync), else its own view; first
  // chosen, the folder's set it shows, or else its own columns.
  const v = managedPane ? views.get(managedPane) : null;
  const shown = v ? isPaged(v) ? v.widths ?? null : v.cols ? columnWidthsOf(v.cols) : null : null;
  const first = managedPaneFirst;
  managedPaneFirst = false;
  return { kind: 'sets', columnSets, titles, own: OwnColumns.map(c => ({ id: c.id, title: c.title })),
    props: (propList ?? []).map(p => ({ name: p.name, title: p.title })), pane, paneFirst: first && !shown?.set,
    choose: first && shown?.set ? shown.set : null, shown, split: viewId ? layout.pane(viewId)?.split ?? null : null,
    // Show when (docs/plans/executed/50-PLAN-source-control-column.md 3.4): the fields its lines can test (not Contents: it reads every
    // file), the kept filter sets (Lines from filter...), the heights of its boxes.
    fields: filterFields().filter(f => f.id !== 'contents'), filters: filterSets.sets.map(s => ({ name: s.name, lines: s.lines })),
    boxHeights: viewId ? layout.pane(viewId)?.boxHeights ?? {} : {} };
}

// A view's columns as wide as it shows them: { set (a folder's set shown, else null), columns: id -> width }.
const columnWidthsOf = cols => ({ set: cols.set ?? null, columns: Object.fromEntries(cols.columns.map(c => [c.id, c.width])) });

// A view's columns fitted (fitColumns): the Manage page, when it was opened from that pane, shows the widths now.
let columnsFitted = view => { if (managedPane === view.id) paneOfKind('columnsets')?.render(); };

// What the Manage page asks of this page.
async function columnSetsPageAsks(view, m) {
  switch (m.kind) {
    case 'saveMine': return saveMine(m.mine);
    case 'order': return post({ op: 'columnSetsSave', order: m.order });
    case 'folders': return post({ op: 'folderColumnsSave', folders: m.folders });
    case 'paneColumns': return views.get(m.id)?.setOwnColumns(m.columns);
    case 'split':
      layout.pane(view.id).split = m.at;
      return tellLayout();
    // A Show when box's height (plan 50 3.4): kept with this pane, as where its line between the parts is.
    case 'boxHeight':
      layout.pane(view.id).boxHeights = { ...layout.pane(view.id).boxHeights, [m.key]: m.at };
      return tellLayout();
    case 'close': return closePane(view.id);
    case 'ask': {
      const value = m.what === 'yes' ? await askYes(m.title)
        : m.what === 'column' ? await dialogWindow(m.title ?? 'Add a column', { what: 'pickColumn', columns: m.columns })
        : m.what === 'profileData' ? await profileData(m.profile, 'columnsets')
        : await askText(m.title, m.value ?? '');
      return view.send({ kind: 'answer', key: `answer:${m.req}`, req: m.req, value });
    }
  }
}

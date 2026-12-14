'use strict';
// Filter sets (docs/plans/executed/32-PLAN-filter-sets.md): a set of lines, each testing one field of an item (any
// column, by its kind's conditions) for folders, files or both; lines joined by and / or, grouped by brackets, a line
// an exception (not). The rules without a page: the tests run this file under Jint; app.js applies a set to a pane,
// filterspane.js edits one.
//
// A set: { name (when kept), temp (the temporary filter: true), lines: [line], off (switched off in its pane) }.
// A line: { join: 'and' | 'or' (the first line's is not used), open, close (brackets before and after it, counts),
//   not, folders, files (checks), field (a column's id), cond, orEmpty, inside (a folder that passes passes with what it
//   holds, as deep as it goes: an item passes the line when a folder it is in passes; only for the fields a folder
//   above an item is known by from the item's path, InsideFields) }.
// A cond by the field's kind (filterKind):
//   text:  { op: 'wild' | 'regex' | 'contains' | 'starts' | 'is' | 'has' | 'none', text }
//   size, number: { op: 'range' | 'is' | 'has' | 'none', from, to, value }
//          (numbers; a size in bytes; from or to null: no limit at that end)
//   date:  { op: 'range' | 'on' | 'has' | 'none', from, to, day }
//          (from, to: { abs: 'YYYY-MM-DD' or 'YYYY-MM-DDTHH:MM' } or { rel: n, unit: 'minutes' ... 'years', ahead }: n
//          units ago, or from now when ahead; null: no limit at that end. day: { abs: 'YYYY-MM-DD' } or { rel: n days,
//          ahead }; 0 days: today)
//   bool:  { op: 'true' | 'false' | 'has' | 'none' }
//   attrs: { op: 'attrs', attrs: { R: 'has' | 'not', ... } }   (a letter of the Attributes column: R H S A C E L O)
//   list:  { op: 'in' | 'has' | 'none', values: [...] }       (Source control: its words; Source control system)
//   holds: { op: 'wild', text }                               (Folder holds, Parent folder holds, A folder above holds)
//   flag:  { op: 'has' | 'none' }                             (GPS)

// The attributes as the Attributes column writes them (ShellListing.Attributes), with their names. Z is Foldex's own:
// an archive file (a zip, 7z, ...), by its type, shown as a folder or not (docs/plans/executed/46-PLAN-colouring-sets.md 3.4);
// A is Windows' archive bit.
const FilterAttributes = [['R', 'Read-only'], ['H', 'Hidden'], ['S', 'System'], ['A', 'Archive bit'], ['C', 'Compressed'],
  ['E', 'Encrypted'], ['L', 'Symbolic link'], ['J', 'Junction'], ['W', 'Cloud file'], ['X', 'Other reparse point'], ['K', 'Hard link'],
  ['O', 'Offline'], ['Z', 'Archive file']];
// The attributes not in the listing but read per file after it, as a Windows property (docs/plans/executed/46-PLAN-colouring-sets.md
// 3.13): K, a file with more than one name, from Foldex.HardLinks (ShellProps.HardLinks). Slow: only asked for a line
// that tests it.
const SlowAttributes = { K: 'Foldex.HardLinks' };
// The fields a line needs read: its own, and those of the slow attributes it tests.
const filterLineFields = line => [line.field, ...(line.field === 'attributes' && line.cond?.op === 'attrs'
  ? Object.entries(line.cond.attrs ?? {}).filter(([a, w]) => SlowAttributes[a] && (w === 'has' || w === 'not')).map(([a]) => SlowAttributes[a]) : [])];
const FilterUnits = { minutes: 60e3, hours: 3600e3, days: 86400e3, weeks: 7 * 86400e3 };
// Fields read per item after the listing (Windows' properties, the source control letters, GPS, a file's contents): slow in a large
// folder; Contents slower than any (docs/plans/executed/20-PLAN-extended-search.md 3.2).
const slowField = id => id.includes('.') || id === 'scm' || id === 'gps' || id === 'gpsLocation' || id === 'contents';
// Their mark in a list of fields or columns: a tortoise, on the 16-unit grid of the ribbon's icons, stroked in the text
// colour (app.css .fl-slow).
const TortoiseSvg = '<svg viewBox="0 0 16 16" fill="none" stroke="currentColor" stroke-width="1.3" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">' +
  '<path d="M2 10.5a5.5 4.6 0 0 1 11 0zM5.5 6.3l2 2 2-2M7.5 8.3v2.2M4 10.5v2M11 10.5v2M2 10.5l-1.2 1"/><circle cx="14" cy="8.7" r="1.3"/></svg>';
// Fields only a drive has.
const DriveFields = new Set(['total', 'free']);
// The fields a line "with what they hold" (inside) may test: the ones the folders above an item have in its path.
const InsideFields = new Set(['name', 'fullPath']);
const isFilePath = id => /^[A-Za-z]:\\|^\\\\/.test(id ?? '');
const filterInside = line => !!line.inside && line.folders !== false && InsideFields.has(line.field);
// The fields of a filter that are no column: Contents (plan 20 3.2), the full path, and the facts of an item's folder
// (docs/plans/executed/50-PLAN-source-control-column.md 3.6): the source control system it is in, and what it, its parent or a
// folder above it holds.
const FilterOnlyFields = [{ id: 'contents', title: 'Contents', kind: 'contents' }, { id: 'fullPath', title: 'Full path', kind: 'text' },
  { id: 'scmSystem', title: 'Source control system', kind: 'list' }, { id: 'folderHolds', title: 'Folder holds', kind: 'holds' },
  { id: 'parentHolds', title: 'Parent folder holds', kind: 'holds' }, { id: 'aboveHolds', title: 'A folder above holds', kind: 'holds' }];
const HoldsFields = new Set(['folderHolds', 'parentHolds', 'aboveHolds']);
// The source control states as words (the column shows their letters; filters and colourings test the words; plan 50
// 3.1), and the systems.
const ScmWords = { M: 'Modified', A: 'Added', D: 'Deleted', R: 'Renamed', C: 'Conflict', U: 'Untracked', I: 'Ignored', X: 'External', L: 'Locked' };
const ScmSystems = { git: 'Git', svn: 'SVN' };
// Words a column is found by besides its title and id, where columns are looked for by typing (Add a column...,
// Select columns): the Source control column by the systems and its old name, Git status.
const columnFindWords = id => id === 'scm' ? 'git svn subversion status' : '';
// A column's name as shown (docs/plans/executed/53-PLAN-column-shown-names.md): its own label, else its own title (`titleOf(id)`).
const shownColumnName = (col, titleOf) => col?.label || titleOf(col.id);
// Per column of a set whose name as shown another one has too (case not counting): the own titles of the others.
function shownNameClashes(columns, titleOf) {
  const byName = new Map();
  for (const c of columns) {
    const key = shownColumnName(c, titleOf).toLowerCase();
    byName.set(key, [...(byName.get(key) ?? []), c]);
  }
  return new Map(columns.map(c => [c.id, byName.get(shownColumnName(c, titleOf).toLowerCase()).filter(o => o !== c).map(o => titleOf(o.id))])
    .filter(([, others]) => others.length));
}
const scmWordsOf = letters => [...String(letters ?? '')].map(l => ScmWords[l] ?? l);
// A Holds line's key in a folder's facts: its field and its wildcards ("aboveHolds:*.sln").
const holdsKey = line => `${line.field}:${line.cond?.text ?? ''}`;
// The Holds keys a set's lines test.
const filterHoldsKeys = set => (set?.lines ?? []).filter(l => HoldsFields.has(l.field)).map(holdsKey);
// The facts of an item's folder (plan 50 3.2, 3.6): { scm, holds } as the host gives them with the listing (the page:
// folderFactsFor, by the item's folder) or on the item (the host's filter engine); undefined while not known.
const factsOf = x => x.facts ?? (typeof folderFactsFor === 'function' ? folderFactsFor(x) : undefined);

// The column Git status became Source control (plan 50 3.5): `git` read as `scm` in what was saved with it, in place:
// a column's or a sort's id, a line's field, a colouring's columns.
function gitToScm(o) {
  if (Array.isArray(o)) { o.forEach((v, k) => { if (v === 'git') o[k] = 'scm'; else gitToScm(v); }); return o; }
  if (!o || typeof o !== 'object') return o;
  for (const [k, v] of Object.entries(o)) {
    if ((k === 'id' || k === 'field') && v === 'git') o[k] = 'scm';
    else if (v && typeof v === 'object') gitToScm(v);
  }
  return o;
}
const filterFieldTitle = id => FilterOnlyFields.find(f => f.id === id)?.title ?? columnInfo(id).title ?? id;

// The folders an item is in, as items for a line's test ({ folder, name, id }), nearest first; not the drive or the
// share itself (a name of its own it has not).
function filterAncestors(id) {
  const m = /^([A-Za-z]:\\|\\\\[^\\]+\\[^\\]+\\)(.*)$/.exec(id ?? '');
  if (!m) return [];
  const parts = m[2].split('\\').filter(Boolean);
  parts.pop();
  return parts.map((name, k) => ({ folder: true, name, id: m[1] + parts.slice(0, k + 1).join('\\') })).reverse();
}

// The kind of a field for its conditions, from its column's kind (columns.js columnInfo; Windows' properties: text,
// number, date, bool).
function filterKind(id, columnKind) {
  if (id === 'contents') return 'contents';
  if (id === 'attributes') return 'attrs';
  if (id === 'scm' || id === 'scmSystem') return 'list';
  if (HoldsFields.has(id)) return 'holds';
  if (id === 'gps') return 'flag';
  if (columnKind === 'size') return 'size';
  if (['number', 'date', 'bool'].includes(columnKind)) return columnKind;
  return 'text';
}

// A new line: And, files and folders, the name matching wildcards (none yet).
const newFilterLine = (join = 'and') => ({ join, open: 0, close: 0, not: false, folders: true, files: true, field: 'name',
  cond: { op: 'wild', text: '' }, orEmpty: false });
// The set of a filter of before plan 32 (wildcards for files, every folder shown): "Folders" Or "Files, Name matches"
// them.
const filterOfPattern = pattern => ({ lines: [{ ...newFilterLine(), files: false, cond: { op: 'has' } },
  { ...newFilterLine('or'), folders: false, cond: { op: 'wild', text: pattern } }] });

// Wildcards (`*.cs;*.md`) as one test of a name; empty: none (null). As in Windows, one ending in `.*` matches a name
// without a dot too (`king_*.*`: KING_568).
function wildTest(text) {
  const parts = (text ?? '').split(/[;,]/).map(p => p.trim()).filter(Boolean);
  if (!parts.length) return null;
  const re = p => p.replace(/[.+^${}()|[\]\\]/g, '\\$&').replace(/\*/g, '.*').replace(/\?/g, '.');
  const res = parts.map(p => new RegExp('^' + (p.endsWith('.*') ? re(p.slice(0, -2)) + '(?:\\..*)?' : re(p)) + '$', 'i'));
  return name => res.some(re => re.test(name));
}

// A day as the ms of its start: an absolute one ('YYYY-MM-DD'), or relative to today (n days ago, or from now when
// ahead; 0: today); null: none.
function filterDay(d, now) {
  if (!d) return null;
  if (d.rel != null) {
    const t = new Date(now);
    t.setHours(0, 0, 0, 0);
    t.setDate(t.getDate() + (Number(d.rel) || 0) * (d.ahead ? 1 : -1));
    return t.getTime();
  }
  return filterDate({ abs: (d.abs ?? '').slice(0, 10) }, false, now);
}

// A date of a range as ms: an absolute one (a day without a time: its start for `from`, its end for `to`) or one
// relative to now: n units ago, or from now (ahead); null: no limit.
function filterDate(d, end, now) {
  if (!d) return null;
  if (d.rel != null) {
    const n = (Number(d.rel) || 0) * (d.ahead ? -1 : 1);
    if (d.unit === 'months' || d.unit === 'years') {
      const t = new Date(now);
      if (d.unit === 'months') t.setMonth(t.getMonth() - n); else t.setFullYear(t.getFullYear() - n);
      return t.getTime();
    }
    return now - n * (FilterUnits[d.unit] ?? FilterUnits.days);
  }
  if (!d.abs) return null;
  const m = /^(\d{4})-(\d{2})-(\d{2})(?:T(\d{2}):(\d{2}))?$/.exec(d.abs);
  if (!m) return null;
  const [, y, mo, da, h, mi] = m;
  if (h != null) return new Date(+y, mo - 1, +da, +h, +mi, end ? 59 : 0, end ? 999 : 0).getTime();
  return end ? new Date(+y, mo - 1, +da, 23, 59, 59, 999).getTime() : new Date(+y, mo - 1, +da).getTime();
}

// A GPS location (the filter field, the GPS column, the thumbnails' mark): a latitude and a longitude, as numbers; both
// 0 (a camera writing an empty location) is none.
function hasGps(x) {
  const lat = x.props?.['System.GPS.LatitudeDecimal']?.[1], lon = x.props?.['System.GPS.LongitudeDecimal']?.[1];
  return Number.isFinite(lat) && Number.isFinite(lon) && (Math.abs(lat) > 1e-7 || Math.abs(lon) > 1e-7);
}

// Whether a filter takes an item as a folder: an archive shown as a folder (`archive`) is a file to it (plan 46 3.4).
const asFolder = x => !!x.folder && !x.archive;

// An item's value of a field for a filter: { applies: false } (the field is not an item's of this sort: a drive's for
// a file, one a folder has no value for), { wait: true } (a value not read yet), or { value } (null: none). `kind`: the
// field's filter kind.
function filterValue(x, id, kind) {
  let v;
  const folder = asFolder(x);
  // Windows' properties are read for files (app.js askProps): a folder has none of them.
  if (folder && (id.includes('.') || id === 'gps' || id === 'gpsLocation') && !(x.props && id in x.props)) return { applies: false };
  if (id.includes('.')) {
    if (!x.props || !(id in x.props)) return { wait: true };
    const p = x.props[id];
    v = p == null ? null : kind === 'text' ? p[0] : kind === 'bool' ? (p[1] != null ? !!p[1] : p[0] ?? null) : p[1] ?? null;
  } else if (id === 'scm') {
    if (x.scm === undefined) return { wait: true };
    v = x.scm ? scmWordsOf(x.scm) : null;
  } else if (id === 'scmSystem') {
    // The item's own system (a working copy's top in a folder in none), else its folder's.
    // Known once the item's letters came (its system with them, null outside a working copy) or its folder's facts did.
    const facts = factsOf(x), system = x.scmSystem ?? facts?.scm;
    if (!system && !facts && x.scm === undefined) return { wait: true };
    v = system ? ScmSystems[system] ?? system : null;
  } else if (id === 'gps' || id === 'gpsLocation') {
    if (!x.props || !('System.GPS.LatitudeDecimal' in x.props)) return { wait: true };
    v = hasGps(x) ? true : null;
  } else if (id === 'fullPath') v = isFilePath(x.id) ? x.id : null;   // the item's full path, as one text
  else v = x[id];
  if (v === undefined || v === '') v = null;
  if (DriveFields.has(id) && v == null) return { applies: false };
  if (folder && v == null && id !== 'name' && id !== 'scm' && id !== 'scmSystem' && id !== 'attributes') return { applies: false };
  return { value: v };
}

// One line's test of an item: true, false, null (left out: its field is not the item's) or 'wait' (a value not read
// yet). `kindOf(field)`: the field's filter kind. Throws on a regex that is no regex (the set's check says so first).
function filterLine(line, x, kindOf, now) {
  // With what they hold: the item itself as the line says, or a folder it is in that passes (Not: neither).
  if (filterInside(line)) {
    const plain = { ...line, inside: false, not: false };
    const self = filterLine(plain, x, kindOf, now);
    if (self === 'wait') return 'wait';
    const pass = self === true || filterAncestors(x.id).some(up => filterLine(plain, up, kindOf, now) === true);
    return line.not ? !pass : pass;
  }
  // An archive shown as a folder is a file to a filter (docs/plans/executed/46-PLAN-colouring-sets.md 3.4).
  if (asFolder(x) ? !line.folders : !line.files) return line.not ? true : false;
  const kind = kindOf(line.field), c = line.cond ?? {};
  // Contents (plan 20 3.2): whether the file holds the text, as the host found it (x.contents, by the condition's key);
  // a folder has none: the line left out.
  if (line.field === 'contents') {
    if (x.folder) return null;
    const v = x.contents?.[filterContentsKey(c)];
    if (v === undefined) return 'wait';
    return line.not ? !v : v;
  }
  // What the item's folder, its parent or a folder above holds (plan 50 3.6): from the folder's facts.
  if (HoldsFields.has(line.field)) {
    const v = factsOf(x)?.holds?.[holdsKey(line)];
    if (v === undefined) return 'wait';
    return line.not ? !v : v;
  }
  const got = filterValue(x, line.field, kind);
  if (got.wait) return 'wait';
  if (got.applies === false) return null;
  let v = got.value;
  // A slow attribute tested: its letter added from its value, read after the listing (a folder has none).
  for (const id of filterLineFields(line).slice(1)) {
    if (x.folder) continue;
    const p = x.props?.[id];
    if (p === undefined) return 'wait';
    if (Number(p?.[1]) > 1) v = String(v ?? '') + Object.keys(SlowAttributes).find(a => SlowAttributes[a] === id);
  }
  let pass;
  if (c.op === 'has') pass = v != null;
  else if (c.op === 'none') pass = v == null;
  else if (v == null) pass = !!line.orEmpty;
  else pass = filterCond(kind, c, v, now);
  return line.not ? !pass : pass;
}

// A condition on a value there is.
function filterCond(kind, c, v, now) {
  switch (kind) {
    case 'text': {
      const s = String(v), t = c.text ?? '';
      if (c.op === 'wild') return wildTest(t)?.(s) ?? true;
      if (c.op === 'regex') return t ? new RegExp(t, 'i').test(s) : true;
      if (c.op === 'contains') return s.toLowerCase().includes(t.toLowerCase());
      if (c.op === 'starts') return s.toLowerCase().startsWith(t.toLowerCase());
      if (c.op === 'is') return s.toLowerCase() === t.toLowerCase();
      return true;
    }
    case 'size': case 'number': {
      const n = Number(v);
      if (c.op === 'is') return c.value != null && c.value !== '' && n === Number(c.value);
      return (c.from == null || c.from === '' || n >= Number(c.from)) && (c.to == null || c.to === '' || n <= Number(c.to));
    }
    case 'date': {
      if (c.op === 'on') {   // on a day: from its start to its end
        const day = filterDay(c.day, now);
        return day != null && v >= day && v < new Date(new Date(day).setDate(new Date(day).getDate() + 1)).getTime();
      }
      const from = filterDate(c.from, false, now), to = filterDate(c.to, true, now);
      return (from == null || v >= from) && (to == null || v <= to);
    }
    case 'bool': return c.op === 'true' ? v === true || /^(yes|true|1|ja|oui|si|-1)$/i.test(String(v)) : !(v === true || /^(yes|true|1|ja|oui|si|-1)$/i.test(String(v)));
    case 'attrs': {
      const letters = String(v);
      return Object.entries(c.attrs ?? {}).every(([a, want]) => want === 'has' ? letters.includes(a) : want === 'not' ? !letters.includes(a) : true);
    }
    // An item with two words (Modified, Locked) passes when either is one of the values.
    case 'list': return !(c.values ?? []).length || (Array.isArray(v) ? v : [v]).some(x => (c.values ?? []).some(w => String(w).toLowerCase() === String(x).toLowerCase()));
    default: return true;
  }
}

// What is wrong with a set, or null: brackets that do not match, a regex that is no regex.
function filterProblem(set) {
  let depth = 0;
  for (const [k, line] of (set?.lines ?? []).entries()) {
    depth += line.open || 0;
    depth -= line.close || 0;
    if (depth < 0) return `Line ${k + 1} closes a bracket that was not opened.`;
    if (line.cond?.op === 'regex' && line.cond.text) {
      try { new RegExp(line.cond.text); } catch (e) { return `Line ${k + 1}: ${e.message}`; }
    }
  }
  return depth ? `${depth} bracket${depth > 1 ? 's are' : ' is'} not closed.` : null;
}

// Lines' values worked out as a set does: Not already in them, And before Or, brackets first. `both(a, b, op)`
// combines two.
function filterEval(lines, values, both) {
  const tokens = [];
  lines.forEach((line, k) => {
    if (k) tokens.push(line.join === 'or' ? 'or' : 'and');
    for (let i = 0; i < (line.open || 0); i++) tokens.push('(');
    tokens.push({ v: values[k] });
    for (let i = 0; i < (line.close || 0); i++) tokens.push(')');
  });
  let at = 0;
  const primary = () => {
    const t = tokens[at++];
    if (t === '(') { const v = orExpr(); at++; return v; }
    return t?.v ?? null;
  };
  const andExpr = () => { let v = primary(); while (tokens[at] === 'and') { at++; v = both(v, primary(), 'and'); } return v; };
  const orExpr = () => { let v = andExpr(); while (tokens[at] === 'or') { at++; v = both(v, andExpr(), 'or'); } return v; };
  return orExpr();
}

// Whether anything under a folder can pass a set, from the folder's path alone (a tree's look under its folders,
// plan 36 3.7: a folder nothing under can pass is not looked through). False only when no item under it can: a line
// whose value the path does not give counts as either.
function filterCanHold(set, folder) {
  const lines = set?.lines ?? [];
  if (!lines.length || set.off || filterProblem(set)) return true;
  const under = (folder.endsWith('\\') ? folder : folder + '\\').toLowerCase();
  const values = lines.map(line => filterUnderLine(line, folder, under));
  const both = (a, b, op) => op === 'and' ? (a === false || b === false ? false : a === true && b === true ? true : 'u')
    : (a === true || b === true ? true : a === false && b === false ? false : 'u');
  return filterEval(lines, values, both) !== false;
}

// What a line gives every item under a folder (`under`: its path with a backslash, in lower case): true, false, or 'u'
// (not known from the path).
function filterUnderLine(line, folder, under) {
  if (!line.folders && !line.files) return !!line.not;
  // With what they hold: the folder, or one it is in, passes: so does everything under it.
  if (filterInside(line)) {
    const plain = { ...line, inside: false, not: false };
    const name = folder.replace(/\\+$/, '').split('\\').pop();
    if ([{ folder: true, name, id: folder }, ...filterAncestors(folder + '\\x')].some(up => filterLine(plain, up, () => 'text', 0) === true))
      return !line.not;
  }
  let v = 'u';
  if (line.field === 'fullPath') {
    const c = line.cond ?? {}, t = String(c.text ?? '').toLowerCase();
    if (c.op === 'has') v = true;
    else if (c.op === 'none') v = false;
    else if (c.op === 'contains') v = t ? pathContainsUnder(t, under) : true;
    else if (c.op === 'starts') v = under.startsWith(t) ? true : t.startsWith(under) ? 'u' : false;
    else if (c.op === 'is') v = t.startsWith(under) && t.length > under.length ? 'u' : false;
    else if (c.op === 'wild') v = pathWildUnder(t, under);
  }
  if (v === true && !(line.folders && line.files)) v = 'u';   // the other kind does not pass it
  return v === 'u' ? v : line.not ? !v : v;
}

// A text in every path under a folder (true), in none (false), or in some (u). Only a drive's colon fixes where a text
// is: it is the second character of a path, and in no name.
function pathContainsUnder(t, under) {
  if (under.includes(t)) return true;
  const colon = t.indexOf(':');
  if (colon < 0) return 'u';
  const start = 1 - colon;
  if (t.lastIndexOf(':') !== colon || start < 0 || under[1] !== ':') return false;
  if (start + t.length <= under.length) return false;   // all of it in the folder's path, and not there
  return t.startsWith(under.slice(start)) ? 'u' : false;
}

// Wildcards (wildTest) against every path under a folder: a part's start before its first wildcard must fit the
// folder's path; `<start>*` with the folder's path starting so: every path.
function pathWildUnder(t, under) {
  const parts = t.split(/[;,]/).map(p => p.trim()).filter(Boolean);
  if (!parts.length) return true;
  const each = parts.map(p => {
    const w = p.search(/[*?]/), lit = w < 0 ? p : p.slice(0, w);
    if (w < 0) return p.startsWith(under) && p.length > under.length ? 'u' : false;
    if (!lit.startsWith(under) && !under.startsWith(lit)) return false;
    return p === lit + '*' && under.startsWith(lit) ? true : 'u';
  });
  return each.includes(true) ? true : each.every(v => v === false) ? false : 'u';
}

// A set as a test of items: x => true (shown), false (not), or 'wait' (a value not read yet: not shown until it is).
// No lines, switched off, or a problem: every item. Worked out as usual: Not on its line, And before Or, brackets
// first; a line left out for an item (null) as if it were not there.
function filterTestOf(set, kindOf, now = Date.now()) {
  const lines = set?.lines ?? [];
  if (!lines.length || set.off || filterProblem(set)) return () => true;
  return x => {
    const values = lines.map(line => filterLine(line, x, kindOf, now));
    if (values.includes('wait')) return 'wait';
    // A value: true, false or null (left out); and / or with a left-out side give the other side.
    const both = (a, b, op) => a === null ? b : b === null ? a : op === 'and' ? a && b : a || b;
    const v = filterEval(lines, values, both);
    return v === null ? true : v;
  };
}

// The regular expression a text is searched with in a file (Find's Containing text and a Contents line; plan 20 3.1),
// built here as LexPen's page builds its FolderSearch's, so the host (.NET) and the preview's find bar (JavaScript)
// agree on what matches; null: no text. `mode`: "normal" (a filter's wildcards: * any run, ? one character, ; between
// alternatives; within one line), "verbatim" (every character itself) or "regex". `word`: whole words only.
function filterTextPattern(text, mode = 'normal', word = false) {
  if (!text) return null;
  const escape = s => s.replace(/[.*+?^${}()|[\]\\]/g, '\\$&');
  let body;
  if (mode === 'regex') body = text;
  else if (mode === 'verbatim') body = escape(text);
  else {
    const parts = text.split(';').filter(p => p !== '');
    if (!parts.length) return null;
    body = parts.map(p => escape(p).replace(/\\\*/g, '[^\\r\\n]*').replace(/\\\?/g, '[^\\r\\n]')).join('|');
  }
  return word ? `\\b(?:${body})\\b` : `(?:${body})`;
}

// A Contents line's condition as the key of its answer on an item (x.contents), and the lines the host reads files
// for: their key, expression (contains: verbatim; matches wildcards: normal; matches a regex), encoding ('' automatic)
// and whether all files or the known ones (plan 20 3.2).
const filterContentsKey = c => JSON.stringify([c.op ?? 'contains', c.text ?? '', c.encoding ?? '', !!c.allFiles]);
function filterContentsLines(set) {
  return (set?.lines ?? []).filter(l => l.field === 'contents' && l.cond?.text).map(l => ({
    key: filterContentsKey(l.cond),
    pattern: filterTextPattern(l.cond.text, l.cond.op === 'regex' ? 'regex' : l.cond.op === 'wild' ? 'normal' : 'verbatim'),
    encoding: l.cond.encoding ?? '', allFiles: !!l.cond.allFiles,
  }));
}

// A set's id and the key its results are kept under in the host's folder cache (docs/plans/executed/36-PLAN-filter-results-in-cache.md
// 3.1, 3.8): the id follows the lines (lines changed: another id; the same lines again: the same id); the key is the
// id, with today's date for a set relative by the date, and null for one relative by the clock (minutes, hours), whose
// results are not kept.
function filterKey(set, now = Date.now()) {
  const lines = set?.lines ?? [];
  const text = JSON.stringify(lines);
  let a = 0x811c9dc5, b = 0x9e3779b9 ^ text.length;
  for (let i = 0; i < text.length; i++) {
    const c = text.charCodeAt(i);
    a = Math.imul(a ^ c, 16777619) >>> 0;
    b = Math.imul(b ^ c, 2246822519) >>> 0;
  }
  const filter = a.toString(16).padStart(8, '0') + b.toString(16).padStart(8, '0');
  const relative = lines.flatMap(filterRelative);
  if (relative.includes('clock')) return { filter, key: null };
  if (!relative.includes('date')) return { filter, key: filter };
  const d = new Date(now), two = n => String(n).padStart(2, '0');
  return { filter, key: `${filter}@${d.getFullYear()}-${two(d.getMonth() + 1)}-${two(d.getDate())}` };
}

// How a line depends on now: 'clock' (minutes or hours ago or from now), 'date' (a day, days and longer), or not.
function filterRelative(line) {
  const c = line.cond ?? {}, out = [];
  const one = d => { if (d && typeof d === 'object' && d.rel != null) out.push(['minutes', 'hours'].includes(d.unit) ? 'clock' : 'date'); };
  if (c.op === 'on') one(c.day);
  if (c.op === 'range') { one(c.from); one(c.to); }
  return out;
}

// A line as it reads in short: "Files, Name matches *.tmp", for the editor's list and the head.
function filterLineText(line, titleOf) {
  const who = line.folders && line.files ? '' : line.folders ? 'Folders, ' : line.files ? 'Files, ' : 'Nothing, ';
  const c = line.cond ?? {}, f = titleOf(line.field);
  const date = d => !d ? '' : d.rel != null ? `${d.rel} ${d.unit ?? 'days'} ${d.ahead ? 'from now' : 'ago'}` : (d.abs ?? '').replace('T', ' ');
  if (HoldsFields.has(line.field)) return `${line.not ? 'Not ' : ''}${who}${f} ${c.text || '*'}`;
  if (line.field === 'contents')
    return `${line.not ? 'Not ' : ''}${who}${f} ${c.op === 'regex' ? `matches /${c.text ?? ''}/` : c.op === 'wild' ? `matches ${c.text ?? ''}` : `contains ${c.text ?? ''}`}`
      + `${c.encoding ? `, ${c.encoding}` : ''}${c.allFiles ? ', all files' : ''}`;
  const what = c.op === 'has' ? `${f} has a value` : c.op === 'none' ? `${f} has no value`
    : c.op === 'wild' ? `${f} matches ${c.text || '*'}` : c.op === 'regex' ? `${f} matches /${c.text ?? ''}/`
    : c.op === 'contains' ? `${f} contains ${c.text ?? ''}` : c.op === 'starts' ? `${f} starts with ${c.text ?? ''}` : c.op === 'is' && c.value == null ? `${f} is ${c.text ?? ''}`
    : c.op === 'true' ? `${f} is yes` : c.op === 'false' ? `${f} is no`
    : c.op === 'in' ? `${f} is ${(c.values ?? []).join(' or ') || 'any'}`
    : c.op === 'attrs' ? `${f}: ${Object.entries(c.attrs ?? {}).filter(([, w]) => w !== 'either').map(([a, w]) => (w === 'not' ? 'not ' : '') + (FilterAttributes.find(x => x[0] === a)?.[1] ?? a)).join(', ') || 'any'}`
    : c.op === 'on' ? `${f} is ${!c.day ? '?' : c.day.rel != null ? (+c.day.rel === 0 ? 'today' : `${c.day.rel} days ${c.day.ahead ? 'from now' : 'ago'}`) : c.day.abs}`
    : c.op === 'is' && c.value != null ? `${f} is ${c.value}`
    : c.op === 'range' ? [f, c.from != null && c.from !== '' ? `from ${typeof c.from === 'object' ? date(c.from) : c.from}` : '',
      c.to != null && c.to !== '' ? `to ${typeof c.to === 'object' ? date(c.to) : c.to}` : ''].filter(Boolean).join(' ')
    : f;
  return `${line.not ? 'Not ' : ''}${who}${what}${line.orEmpty && !['has', 'none'].includes(c.op) ? ', or empty' : ''}`
    + `${filterInside(line) ? ', with what they hold' : ''}`;
}

// What a pane's head shows of its set: the kept name, "temp" for the temporary filter, or the name's wildcards of a
// one-line set, else "Filter".
function filterHeadText(set) {
  if (!set?.lines?.length) return '';
  if (set.name) return set.name;
  if (set.temp) return 'temp';
  const [line] = set.lines;
  return set.lines.length === 1 && line.field === 'name' && line.cond?.op === 'wild' && !line.not ? line.cond.text || 'Filter' : 'Filter';
}

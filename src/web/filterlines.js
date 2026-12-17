'use strict';
// The lines of a filter and the line chosen, as Manage filters edits them (docs/plans/executed/32-PLAN-filter-sets.md
// 3.3), shared by Manage filters (filterspane.js) and Manage colouring (colouringpane.js; docs/plans/executed/46-PLAN-colouring-sets.md
// 3.8, where a colouring's filter is edited with the same code). The page that loads it has: `fields` (the fields there
// are), `fieldOf(id)` and `titleOf(id)`, `change(edit)` (edit gets an object with the lines to change, then it is
// written) and `changeLine(edit)` (the same for the line chosen).

const el = (tag, props = {}, ...children) => {
  const e = Object.assign(document.createElement(tag), props);
  e.append(...children.filter(c => c != null));
  return e;
};
const button = (text, run, enabled = true, title = '') => {
  const b = el('button', { textContent: text, disabled: !enabled, title });
  b.addEventListener('click', run);
  return b;
};
// Copy from profile... (Manage sets, Manage colouring): the other profiles in a menu (a profile with a password marked:
// it is asked when chosen); `chosen(profile, the button's rectangle)` goes on with the one chosen. The page has
// `askWindowPage` (its window's page answers { what: 'profileData' } with the other profiles).
function fromProfileButton(kind, chosen) {
  const b = button('Copy from profile...', async () => {
    const r = b.getBoundingClientRect();
    const profiles = await askWindowPage({ what: 'profileData' }) ?? [];
    openMenu(r.left, r.bottom, profiles.length
      ? profiles.map(p => ({ label: p.name + (p.locked ? ' (password)' : ''), run: () => chosen(p, r) }))
      : [{ label: 'No other profile', enabled: false }]);
  }, true, `A ${kind} set of another profile copied in as a set of this one (a profile with a password asks it first)`);
  return b;
}
const select = (options, value, change, title = '') => {
  const s = el('select', { title });
  s.append(...options.map(([v, t]) => new Option(t, v)));
  s.value = value;
  s.addEventListener('change', () => change(s.value));
  return s;
};
const check = (text, checked, change, title = '') => {
  const box = el('input', { type: 'checkbox', checked });
  box.addEventListener('change', () => change(box.checked));
  return el('label', { className: 'fl-check', title }, box, ' ' + text);
};

const Brackets = n => [[0, ''], [1, '('], [2, '(('], [3, '(((']].map(([v, t]) => [String(v), n === 'close' ? t.replace(/\(/g, ')') : t || ' ']);

// The lines in `list`: And / Or, brackets, Not and what each tests; `choose(k)`: a click on line k.
function drawLineRows(list, lines, chosenLine, choose) {
  // The brackets: a line is indented one step per bracket open before it (the lines after an opening bracket, up to
  // and with the one that closes it; nested, deeper). While they do not match, the field where one is missing has a red
  // outline: more closing than opening, the first opening field that can take one more; more opening than closing, the
  // last closing field that can.
  const depth = [], opened = lines.reduce((n, l) => n + (l.open || 0), 0), closed = lines.reduce((n, l) => n + (l.close || 0), 0);
  lines.reduce((d, l, k) => { depth[k] = Math.max(0, d); return d + (l.open || 0) - (l.close || 0); }, 0);
  const wantOpen = closed > opened ? lines.findIndex(l => (l.open || 0) < 3) : -1;
  const wantClose = opened > closed ? lines.findLastIndex(l => (l.close || 0) < 3) : -1;
  list.replaceChildren(...lines.map((line, k) => {
    const row = el('div', { className: 'cs-row fl-linerow' + (k === chosenLine ? ' selected' : '') });
    row.addEventListener('mousedown', e => {
      if (e.target.closest('select, input, button') || k === chosenLine) return;
      choose(k);
    });
    // The first line has no And / Or: a space as wide, so every line's fields start at the same place.
    const join = k ? select([['and', 'And'], ['or', 'Or']], line.join === 'or' ? 'or' : 'and', v => change(s => { s.lines[k].join = v; }), 'How this line joins the ones before')
      : el('span');
    join.className = 'fl-join';
    const open = select(Brackets('open'), String(line.open || 0), v => change(s => { s.lines[k].open = +v; }), 'Brackets opened before this line');
    const close = select(Brackets('close'), String(line.close || 0), v => change(s => { s.lines[k].close = +v; }), 'Brackets closed after this line');
    open.className = close.className = 'fl-bracket';
    if (k === wantOpen) { open.classList.add('fl-wrong'); open.title = `${closed - opened} more closing than opening: an opening bracket is missing here or above`; }
    if (k === wantClose) { close.classList.add('fl-wrong'); close.title = `${opened - closed} more opening than closing: a closing bracket is missing here or below`; }
    const indent = el('span', { className: 'fl-indent' });
    indent.style.width = `${depth[k] * 1.6}em`;
    // Not: a toggle of its own in a column of its own (as And / Or and the brackets), not a check that reads as part of
    // the line's text.
    const not = el('button', { className: 'fl-not' + (line.not ? ' on' : ''), textContent: 'Not', type: 'button',
      title: line.not ? 'An exception: an item passes when it does not pass this line. A click: no exception'
        : 'A click makes it an exception: an item passes when it does not pass this line' });
    not.setAttribute('aria-pressed', String(!!line.not));
    not.addEventListener('click', () => change(s => { s.lines[k].not = !s.lines[k].not; }));
    // Its Not is the toggle before it: not again in the text (the hint has the whole line).
    const text = el('span', { className: 'fl-text', textContent: filterLineText({ ...line, not: false }, titleOf), title: filterLineText(line, titleOf) });
    if (fieldOf(line.field).slow) text.prepend(tortoise());
    row.append(join, indent, open, not, text, close);
    return row;
  }));
}

// A tortoise: a field read per item after the listing, slow in a large folder (plan 32 3.1).
function tortoise(title = 'Read per item: slow in a large folder') {
  const span = el('span', { className: 'fl-slow', title });
  span.innerHTML = TortoiseSvg;
  return span;
}

// The line chosen in `box`, its field and only the conditions of that field's kind; none: `empty` as a note.
// `at`: the line's place, for the head that says whose fields these are (docs/plans/executed/46-PLAN-colouring-sets.md 3.8).
function drawLineEditor(box, line, empty, at = 0) {
  box.classList.toggle('fl-framed', !!line);
  if (!line) return box.replaceChildren(empty ? el('div', { className: 'fl-note', textContent: empty }) : '');
  const f = fieldOf(line.field), kind = f.kind, c = line.cond ?? {};
  const rows = [
    el('div', { className: 'fl-edhead', textContent: `Line ${at + 1}: ${filterLineText(line, titleOf)}` }),
    el('div', { className: 'fl-row' },
      check('Folders', line.folders !== false, on => changeLine(l => { l.folders = on; }), 'The line is for folders'),
      check('Files', line.files !== false, on => changeLine(l => { l.files = on; }), 'The line is for files')),
    el('div', { className: 'fl-row' }, el('span', { className: 'cs-caption', textContent: 'Field' }), fieldPicker(line)),
  ];
  if (line.field === 'contents')   // plan 20 3.2: slower than any other field
    rows.push(el('div', { className: 'fl-row fl-warn' }, tortoise(), ' Every file it is tested on is opened and read: it can be very slow, '
      + 'in a large folder, on a share, and most of all with All files.'));
  else if (f.slow) rows.push(el('div', { className: 'fl-row fl-warn' }, tortoise(), ' Read per item after the folder is listed: slow in a large folder.'));
  // What the field's value must be, together in a box under the field: its condition, and "or <field> is empty" (an
  // item that could have the field but has no value for it passes too).
  // The condition and what it needs under it, in a tree (docs/plans/51-PLAN-choice-trees.md 3.5).
  const [head, ...needs] = conditionRows(kind, c, line);
  const cond = el('div', { className: 'fl-cond' }, choiceTree(head, needs));
  if (!['has', 'none'].includes(c.op) && kind !== 'holds') cond.append(el('div', { className: 'fl-row' }, el('span', { className: 'cs-caption' }),
    check(`or ${f.title} is empty`, !!line.orEmpty, on => changeLine(l => { l.orEmpty = on; }),
      `An item that could have ${f.title} but has no value for it passes too`)));
  rows.push(cond);
  // A folder that passes with what it holds: for the fields the folders above an item are known by (filters.js).
  if (InsideFields.has(line.field))
    rows.push(el('div', { className: 'fl-row' }, check('Folders that pass, with what they hold', !!line.inside, on => changeLine(l => {
      if (on) { l.inside = true; l.folders = true; } else delete l.inside;
    }), 'Every folder and file in a folder that passes passes this line too, as deep as it goes (with Not: none of them)')));
  // Relative by the clock: its results are not kept in the folder cache (plan 36 3.8), so every use is slow again.
  if (filterRelative(line).includes('clock'))
    rows.push(el('div', { className: 'fl-row fl-warn', textContent: 'Minutes or hours from now are not kept: every time this filter is used again '
      + '(a folder opened again, the filter switched on again, a search run again) it is tested again, as slow as the first time; '
      + 'extra slow with a slow field. Days and longer are kept until the date changes.' }));
  box.replaceChildren(...rows);
}

// The field: a box to type in, its list under it (the slow ones with a tortoise in front, the names aligned).
function fieldPicker(line) {
  const wrap = el('span', { className: 'fl-picker' });
  const input = el('input', { value: titleOf(line.field), spellcheck: false, title: 'Type to find a column' });
  const list = el('div', { className: 'fl-fieldlist', hidden: true });
  let at = 0, shown = [];
  const fill = () => {
    const words = input.value.toLowerCase().split(/\s+/).filter(Boolean);
    const all = input.dataset.typed ? fields.filter(x => words.every(w => `${x.title} ${x.id} ${columnFindWords(x.id)}`.toLowerCase().includes(w))) : fields;
    shown = all.slice(0, 300);
    at = Math.max(0, shown.findIndex(x => x.id === line.field));
    list.replaceChildren(...shown.map((x, k) => {
      const row = el('div', { className: 'fl-fieldrow' + (k === at ? ' hot' : ''), title: x.id },
        x.slow ? tortoise(x.id === 'contents' ? 'Every file is opened and read: it can be very slow' : undefined) : el('span', { className: 'fl-slow' }), el('span', { textContent: x.title }));
      row.addEventListener('mousedown', e => { e.preventDefault(); pick(x); });
      return row;
    }));
    list.hidden = false;
    list.children[at]?.scrollIntoView({ block: 'nearest' });
  };
  const pick = x => {
    list.hidden = true;
    if (x.id === line.field) return;
    const kind = x.kind;
    changeLine(l => { l.field = x.id; l.cond = defaultCond(kind); if (kind === 'flag') l.orEmpty = false; });
  };
  input.addEventListener('focus', () => { input.select(); delete input.dataset.typed; fill(); });
  input.addEventListener('input', () => { input.dataset.typed = '1'; fill(); });
  input.addEventListener('blur', () => { list.hidden = true; input.value = titleOf(line.field); });
  input.addEventListener('keydown', e => {
    if (e.key === 'ArrowDown' || e.key === 'ArrowUp') {
      e.preventDefault();
      at = Math.max(0, Math.min(shown.length - 1, at + (e.key === 'ArrowDown' ? 1 : -1)));
      [...list.children].forEach((r, k) => r.classList.toggle('hot', k === at));
      list.children[at]?.scrollIntoView({ block: 'nearest' });
    } else if (e.key === 'Enter') { e.preventDefault(); if (shown[at]) pick(shown[at]); }
    else if (e.key === 'Escape') { e.preventDefault(); input.blur(); }
  });
  wrap.append(input, list);
  return wrap;
}

// A field's first condition when it is chosen.
const defaultCond = kind => ({ text: { op: 'wild', text: '' }, size: { op: 'range', from: null, to: null }, number: { op: 'range', from: null, to: null },
  date: { op: 'on', day: { rel: 0 } }, bool: { op: 'true' }, attrs: { op: 'attrs', attrs: {} },
  list: { op: 'in', values: [] }, flag: { op: 'has' }, holds: { op: 'wild', text: '' }, contents: { op: 'contains', text: '', encoding: '', allFiles: false } })[kind] ?? { op: 'has' };

const HasNone = [['has', 'has a value'], ['none', 'has no value']];
// The values a list field can be one of (filters.js): Source control's words, the systems.
const listValues = field => Object.values(field === 'scmSystem' ? ScmSystems : ScmWords);
const SizeUnits = [['1', 'bytes'], ['1024', 'KB'], ['1048576', 'MB'], ['1073741824', 'GB']];
const DateUnits = [['minutes', 'minutes'], ['hours', 'hours'], ['days', 'days'], ['weeks', 'weeks'], ['months', 'months'], ['years', 'years']];
const setCond = edit => changeLine(l => { l.cond = { ...(l.cond ?? {}) }; edit(l.cond); });

// The rows of a kind's conditions; only those of the field chosen.
function conditionRows(kind, c, line) {
  const op = ops => el('div', { className: 'fl-row' }, el('span', { className: 'cs-caption', textContent: 'Condition' }),
    select(ops, c.op, v => setCond(x => { x.op = v; })));
  const text = (value, change, placeholder) => {
    const box = el('input', { value: value ?? '', spellcheck: false, placeholder });
    box.addEventListener('change', () => change(box.value));
    return box;
  };
  switch (kind) {
    case 'text': {
      const rows = [op([['wild', 'matches wildcards'], ['regex', 'matches a regex'], ['contains', 'contains'], ['starts', 'starts with'], ['is', 'is'], ...HasNone])];
      if (!['has', 'none'].includes(c.op)) rows.push(el('div', { className: 'fl-row' }, el('span', { className: 'cs-caption', textContent: 'Text' }),
        text(c.text, v => setCond(x => { x.text = v; }), c.op === 'wild' ? '*.cs;*.md' : c.op === 'regex' ? '^report.*\\.pdf$' : '')));
      return rows;
    }
    case 'size': case 'number': {
      const rows = [op([['is', 'is'], ['range', 'in a range'], ...HasNone])];
      if (c.op === 'is') rows.push(el('div', { className: 'fl-row' }, el('span', { className: 'cs-caption', textContent: 'Value' }),
        number(kind, c.value, v => setCond(x => { x.value = v; }), 'Empty: no value given yet')));
      if (c.op === 'range') rows.push(el('div', { className: 'fl-row' }, el('span', { className: 'cs-caption', textContent: 'From' }),
        number(kind, c.from, v => setCond(x => { x.from = v; })), el('span', { className: 'cs-caption', textContent: 'to' }),
        number(kind, c.to, v => setCond(x => { x.to = v; }))));
      return rows;
    }
    case 'date': {
      const rows = [op([['on', 'is on a day'], ['range', 'in a range'], ...HasNone])];
      if (c.op === 'on') rows.push(el('div', { className: 'fl-row' }, el('span', { className: 'cs-caption', textContent: 'Day' }), dayBox(c.day, v => setCond(x => { x.day = v; }))));
      if (c.op === 'range') rows.push(el('div', { className: 'fl-row' }, el('span', { className: 'cs-caption', textContent: 'From' }), dateBox(c.from, v => setCond(x => { x.from = v; }))),
        el('div', { className: 'fl-row' }, el('span', { className: 'cs-caption', textContent: 'To' }), dateBox(c.to, v => setCond(x => { x.to = v; }))));
      return rows;
    }
    case 'bool': return [op([['true', 'is yes'], ['false', 'is no'], ...HasNone])];
    case 'flag': return [op(HasNone)];
    case 'attrs': {
      // A grid of boxes, each empty (either), + (has) or - (not); a click goes empty, +, -, Shift+click back
      // (docs/plans/executed/46-PLAN-colouring-sets.md 3.12). Every cell as wide as the others, so the boxes line up.
      const row = el('div', { className: 'fl-attrs' });
      const Ways = ['either', 'has', 'not'], Marks = { either: '', has: '+', not: '-' };
      const hint = name => `${name}\n+ : must have it\n- : must not have it\nempty: either (not tested)\nClick: next; Shift+click: back`;
      for (const [a, name] of FilterAttributes) {
        const now = Ways.includes(c.attrs?.[a]) ? c.attrs[a] : 'either';
        const box = el('button', { type: 'button', className: 'fl-attrbox ' + now, textContent: Marks[now] });
        // A slow attribute (filters.js SlowAttributes): the tortoise of a slow field after its name.
        const slow = SlowAttributes[a] ? tortoise('Read per file after the folder is listed: slow in a large folder') : null;
        const cell = el('label', { className: 'fl-attr', title: hint(name) + (slow ? '\nRead per file after the listing: slow in a large folder' : '') },
          box, el('span', { textContent: name }), slow);
        box.addEventListener('click', e => {
          const next = Ways[(Ways.indexOf(now) + (e.shiftKey ? 2 : 1)) % 3];
          setCond(x => {
            const attrs = { ...(x.attrs ?? {}) };
            if (next === 'either') delete attrs[a]; else attrs[a] = next;
            x.attrs = attrs;
          });
        });
        row.append(cell);
      }
      return [row];
    }
    case 'list': {
      const rows = [op([['in', 'is one of'], ...HasNone])];
      if (c.op === 'in') rows.push(el('div', { className: 'fl-row' }, ...listValues(line.field).map(v => check(v, (c.values ?? []).includes(v),
        on => setCond(x => { x.values = on ? [...(x.values ?? []), v] : (x.values ?? []).filter(w => w !== v); })))));
      return rows;
    }
    // What the item's folder, its parent or a folder above holds (docs/plans/executed/50-PLAN-source-control-column.md 3.6): names
    // there matching wildcards.
    case 'holds':
      return [el('div', { className: 'fl-row' }, el('span', { className: 'cs-caption', textContent: 'Names' }),
        text(c.text, v => setCond(x => { x.op = 'wild'; x.text = v; }), '*.csproj;*.sln'))];
    // A file's contents (docs/plans/executed/20-PLAN-extended-search.md 3.2): it holds a text, read in an encoding, of the known
    // files (the ones Foldex reads as text) or of all files.
    case 'contents': {
      const encoding = select(ContentsEncodings, c.encoding ?? '', v => setCond(x => { x.encoding = v; }));
      return [
        op([['contains', 'contains'], ['wild', 'matches wildcards'], ['regex', 'matches a regex']]),
        el('div', { className: 'fl-row' }, el('span', { className: 'cs-caption', textContent: 'Text' }),
          text(c.text, v => setCond(x => { x.text = v; }), c.op === 'wild' ? 'TODO;FIXME' : c.op === 'regex' ? '^\\s*#region' : '')),
        el('div', { className: 'fl-row' }, el('span', { className: 'cs-caption', textContent: 'Encoding' }), encoding),
        el('div', { className: 'fl-row' }, el('span', { className: 'cs-caption' }),
          check('All files (Word, PDF and other files too: slower)', !!c.allFiles, on => setCond(x => { x.allFiles = on; }),
            'Off: only the files Foldex reads as text')),
      ];
    }
  }
  return [];
}

// The encodings a Contents line can read in; '' found by itself (a BOM, else UTF-8 when valid, else Latin-1).
const ContentsEncodings = [['', 'Automatic'], ['utf-8', 'UTF-8'], ['utf-16', 'UTF-16 LE'], ['utf-16BE', 'UTF-16 BE'],
  ['windows-1252', 'Windows-1252'], ['iso-8859-1', 'Latin-1']];

// A number of a range, empty: no limit; a size with its unit (kept in bytes).
function number(kind, value, change, empty = 'Empty: no limit at this end of the range') {
  const wrap = el('span', { className: 'cs-size' });
  const box = el('input', { type: 'number', min: 0, step: 'any', placeholder: empty.startsWith('Empty: no limit') ? 'no limit' : '', title: empty });
  if (kind !== 'size') {
    box.value = value ?? '';
    box.addEventListener('change', () => change(box.value === '' ? null : Number(box.value)));
    wrap.append(box);
    return wrap;
  }
  const n = Number(value), unit = value == null || value === '' ? '1048576' : [...SizeUnits].reverse().find(([u]) => n % Number(u) === 0)?.[0] ?? '1';
  box.value = value == null || value === '' ? '' : n / Number(unit);
  const units = select(SizeUnits, unit, () => send());
  const send = () => change(box.value === '' ? null : Math.round(Number(box.value) * Number(units.value)));
  box.addEventListener('change', send);
  wrap.append(box, units);
  return wrap;
}

// A date of a range: no limit at that end, a day, a day and a time, or relative to now: n units ago, or n units from
// now (in the future).
function dateBox(value, change) {
  const mode = !value ? 'none' : value.rel != null ? (value.ahead ? 'ahead' : 'ago') : value.abs?.includes('T') ? 'time' : 'day';
  const wrap = el('span', { className: 'fl-date' });
  const modes = select([['none', 'no limit'], ['day', 'a day'], ['time', 'a day and time'], ['ago', 'some time ago'], ['ahead', 'some time from now']], mode,
    v => change(v === 'none' ? null : v === 'ago' || v === 'ahead' ? { rel: value?.rel ?? 7, unit: value?.unit ?? 'days', ...(v === 'ahead' ? { ahead: true } : {}) }
      : { abs: today(v === 'time') }), 'No limit: the range has no end on this side; ago and from now: counted from the moment the filter is used');
  wrap.append(modes);
  if (mode === 'day' || mode === 'time') {
    const box = el('input', { type: mode === 'day' ? 'date' : 'datetime-local', value: value.abs });
    box.addEventListener('change', () => box.value && change({ abs: box.value }));
    wrap.append(box);
  } else if (mode === 'ago' || mode === 'ahead') {
    const rel = (n, u) => ({ rel: Number(n) || 0, unit: u, ...(mode === 'ahead' ? { ahead: true } : {}) });
    const n = el('input', { type: 'number', min: 0, step: 1, value: value.rel });
    const unit = select(DateUnits, value.unit ?? 'days', u => change(rel(n.value, u)));
    n.addEventListener('change', () => change(rel(n.value, unit.value)));
    wrap.append(n, unit, mode === 'ahead' ? ' from now' : ' ago');
  }
  return wrap;
}
// The day of "is on a day": today, a day, or n days ago or from now.
function dayBox(value, change) {
  const mode = !value || value.rel != null && +value.rel === 0 ? 'today' : value.rel != null ? (value.ahead ? 'ahead' : 'ago') : 'day';
  const wrap = el('span', { className: 'fl-date' });
  wrap.append(select([['today', 'today'], ['day', 'a day'], ['ago', 'some days ago'], ['ahead', 'some days from now']], mode,
    v => change(v === 'today' ? { rel: 0 } : v === 'day' ? { abs: today(false) } : { rel: value?.rel || 1, ...(v === 'ahead' ? { ahead: true } : {}) })));
  if (mode === 'day') {
    const box = el('input', { type: 'date', value: value.abs });
    box.addEventListener('change', () => box.value && change({ abs: box.value }));
    wrap.append(box);
  } else if (mode === 'ago' || mode === 'ahead') {
    const n = el('input', { type: 'number', min: 1, step: 1, value: value.rel });
    n.addEventListener('change', () => change({ rel: Math.max(1, Number(n.value) || 1), ...(mode === 'ahead' ? { ahead: true } : {}) }));
    wrap.append(n, mode === 'ahead' ? ' days from now' : ' days ago');
  }
  return wrap;
}const today = time => {
  const d = new Date(), p = x => String(x).padStart(2, '0');
  return `${d.getFullYear()}-${p(d.getMonth() + 1)}-${p(d.getDate())}${time ? `T${p(d.getHours())}:${p(d.getMinutes())}` : ''}`;
};


'use strict';
// Merge (docs/plans/executed/44-PLAN-merge-files.md): the contents of the selected files (a folder: the files directly in it)
// one after another into a new file. The window (a modal floating window of its own, plan 14 3.7, mergeHere) lists
// them in the pane's order, reorderable there, with the destination, and for text a line break where one is missing
// and a header line before each file in the rename tokens. The host looks at each file (text or not, its encoding)
// and merges (Shell/FileMerge.cs); the headers are made here, where the items are, and asked for by the window.

let mergeChannel = null;   // the open Merge window, told which file the merge is at

// The header of each file, its tokens expanded (renamer.js expandTokens), the counter counting in the merge's order.
function mergeHeaders(items, template, syntax) {
  return items.map((x, i) => expandTokens(template, x, i, { syntax, counter: { start: 1, step: 1, digits: 1 } }));
}

// The list moved: the row at `at` by `by` places (as far as it can go); the new order and where the row is now.
function mergeMove(order, at, by) {
  const to = Math.max(0, Math.min(order.length - 1, at + by));
  const next = [...order];
  next.splice(to, 0, ...next.splice(at, 1));
  return { order: next, at: to };
}

// The destination's problem, or null: a full path to a file, not one of the files merged.
function mergeDestProblem(dest, ids) {
  if (!/^[A-Za-z]:\\|^\\\\[^\\]+\\[^\\]+/.test(dest) || /[\\/]$/.test(dest)) return 'not a full path to a file';
  const name = dest.split('\\').pop();
  if (/[\/:*?"<>|]/.test(dest.slice(2)) || /[. ]$/.test(name)) return 'not a name Windows takes';
  if (ids.some(id => id.toLowerCase() === dest.toLowerCase())) return 'one of the files merged';
  return null;
}

// ---------- In the window's page ----------

async function openMerge(view) {
  const ids = selectedIds();
  const items = view instanceof ListView ? view.entries.filter(x => ids.some(id => same(id, x.id))).map(x => ({ id: x.id, folder: !!x.folder }))
    : ids.map(id => ({ id, folder: true }));
  if (!items.length) return;
  status('Looking at the files to merge...');
  const r = await askHost({ op: 'mergeList', items, hidden: showsHidden(view.id) });
  status('');
  // A folder's files sorted as the pane sorts (a tree: by name).
  const by = view instanceof ListView ? view.comparer() : (a, b) => naturalCompare(a.name, b.name);
  const files = (r.groups ?? []).flatMap((g, k) => items[k].folder ? [...g.files].sort(by) : g.files);
  if (!files.length) return status('Nothing to merge: the folders selected hold no files', true);

  const here = inScrap() ? null : currentFolder();
  const dest = `${(here ?? folderOf(files[0].id)).replace(/\\+$/, '')}\\merged.txt`;
  const syntax = settings.renameTokens === 'bracket' ? 'bracket' : 'dollar';
  const entry = id => files.find(f => same(f.id, id));
  const item = x => {
    const r = renameItem(x);
    return { ...r, value: (column, format) => { try { return r.value(column, format); } catch { return ''; } } };
  };
  const got = await dialogWindow(`Merge ${files.length} files`, { what: 'merge', files, dest, syntax }, async m => {
    const order = (m.order ?? []).map(entry).filter(Boolean);
    if (m.headers !== undefined) return { headers: mergeHeaders(order.map(item), m.headers, syntax) };
    if (m.tokens) {
      const first = order[0] && item(order[0]);
      const token = (label, t) => ({ label, token: t, sample: first ? mergeHeaders([first], t, syntax)[0] : '' });
      return { tokens: renameTokens(syntax).map(([label, t]) => Array.isArray(t) ? { label, items: t.map(([l, x]) => token(l, x)) } : token(label, t)) };
    }
    return null;
  }, true, ch => { mergeChannel = ch; });
  mergeChannel = null;
  if (!got) return view.body?.focus();
  status(`Merged into ${got.dest}`);
  // Moved there by Windows (a folder that needs administrator permission): its file operation reads the lists again.
  if (!got.moved) reloadLists({ kind: 'merge', finished: true, created: got.dest });
  view.body?.focus();
}

// Which file the merge is at (the host's mergeProgress): to the window.
function mergeProgressCame(m) {
  mergeChannel?.send({ kind: 'mergeProgress', key: 'mergeProgress', at: m.at, of: m.of, name: m.name });
}

// ---------- The window itself (dialogpage.js) ----------

// `a` from openMerge. Its answer: { dest, moved } once merged, or null for Cancel.
function mergeHere(a) {
  const el = (tag, props = {}, ...kids) => {
    const e = Object.assign(document.createElement(tag), props);
    e.append(...kids);
    return e;
  };
  const check = (label, on = false) => {
    const box = el('input', { type: 'checkbox', checked: on });
    return [box, el('label', {}, box, ` ${label}`)];
  };
  const sizeText = n => n == null ? '' : n < 1024 ? `${n} bytes` : `${Math.ceil(n / 1024).toLocaleString()} KB`;
  const button = (text, title) => el('button', { type: 'button', textContent: text, title });

  let order = [...a.files], at = 0, running = false;
  const dialog = el('dialog', { className: 'find merge-files' });
  const form = el('form', { method: 'dialog' });
  const count = el('span', { className: 'rn-count' });
  const list = el('div', { className: 'rn-list mg-list', tabIndex: 0 });
  const up = button('Move up', 'Ctrl+Up'), down = button('Move down', 'Ctrl+Down'), remove = button('Remove', 'Del: out of the merge, not off the disk');
  const dest = el('input', { value: a.dest, spellcheck: false, className: 'mg-dest' });
  const browse = button('Browse...');
  const destNote = el('span', { className: 'mg-note' });
  const [lineBreak, lineBreakLabel] = check('Add a line break where a file does not end with one');
  const [header, headerLabel] = check('Header before each file');
  const template = el('input', { value: a.syntax === 'bracket' ? '[N].[E]' : '$N', spellcheck: false, className: 'rn-template', disabled: true });
  const tokens = el('select', { className: 'rn-tokens', title: 'Pick a token to put in at the cursor', disabled: true });
  const textNote = el('div', { className: 'find-row mg-note' });
  const progress = el('div', { className: 'find-row mg-progress', hidden: true });
  const ok = el('button', { value: 'ok', textContent: 'Merge' });
  const cancel = el('button', { value: 'cancel', textContent: 'Cancel', formNoValidate: true });

  const row = (label, ...kids) => el('div', { className: 'find-row' }, el('span', { className: 'find-label', textContent: label }), ...kids);
  const textRows = el('div', {}, el('div', { className: 'find-row find-checks' }, lineBreakLabel),
    row('', headerLabel), row('Header', template, tokens), textNote);
  form.append(el('div', { className: 'find-row' }, count), list,
    el('div', { className: 'find-row' }, up, down, remove),
    row('Merge into', dest, browse), el('div', { className: 'find-row' }, el('span', { className: 'find-label' }), destNote),
    textRows, progress,
    el('div', { className: 'ask-buttons' }, el('span', { className: 'find-gap' }), ok, cancel));
  dialog.append(el('div', { className: 'find-title', textContent: 'Merge' }), form);
  document.body.append(dialog);

  const ids = () => order.map(f => f.id);
  const textAll = () => order.length > 0 && order.every(f => !f.error && f.kind !== 'binary');
  let headerFits = true;

  // The list drawn again, the row at `at` chosen and in view.
  const draw = () => {
    at = Math.max(0, Math.min(at, order.length - 1));
    list.replaceChildren(el('div', { className: 'rn-head mg-row' }, el('span', { textContent: 'Name' }), el('span', { textContent: 'Folder' }), el('span', { textContent: 'Size' })),
      ...order.map((f, k) => {
        const r = el('div', { className: 'rn-row mg-row' + (k === at ? ' chosen' : '') + (f.error ? ' wrong' : f.kind === 'binary' ? ' binary' : ''),
          draggable: true, title: f.error ? `Cannot be read: ${f.error}` : f.kind === 'binary' ? 'Not text' : '' },
          el('span', { textContent: f.name }), el('span', { textContent: folderOf(f.id) }), el('span', { textContent: f.error ? 'cannot be read' : sizeText(f.size) }));
        r.dataset.at = k;
        return r;
      }));
    list.querySelector('.chosen')?.scrollIntoView({ block: 'nearest' });
  };

  // What can be done now: Merge only with files, none unreadable, a good destination, a header that fits.
  const refresh = () => {
    const unreadable = order.filter(f => f.error);
    count.textContent = `${order.length} files, in this order` + (unreadable.length ? `; ${unreadable.length} cannot be read: remove them` : '');
    const problem = mergeDestProblem(dest.value.trim(), ids());
    destNote.textContent = problem ? `The destination is ${problem}` : '';
    dest.classList.toggle('wrong', !!problem);
    const text = textAll();
    for (const x of [lineBreak, header]) x.disabled = !text || running;
    template.disabled = tokens.disabled = !text || !header.checked || running;
    const binary = order.find(f => f.kind === 'binary');
    textNote.textContent = !text && binary ? `${binary.name} is not text: every file is merged as it is, byte for byte`
      : text && header.checked && !headerFits ? 'The header has characters the merged file\'s encoding (ANSI) cannot hold: they become ?' : '';
    template.classList.toggle('wrong', text && header.checked && !headerFits);
    up.disabled = down.disabled = remove.disabled = !order.length || running;
    ok.disabled = running || !order.length || unreadable.length > 0 || !!problem;
  };

  // The headers for the order now (null: none), and whether they fit the merged file's encoding; the tokens' examples
  // for the first file. Only the last one asked is shown.
  let asked = 0;
  const headersNow = async () => textAll() && header.checked ? (await askWindow({ headers: template.value, order: ids() })).headers ?? [] : null;
  const update = async () => {
    const n = ++asked;
    refresh();
    const t = await askWindow({ tokens: true, order: ids() });
    if (n !== asked) return;
    const option = x => el('option', { value: x.token, textContent: `${x.label}   ${x.token}   ${x.sample}` });
    tokens.replaceChildren(el('option', { value: '', textContent: 'Tokens...' }), ...(t?.tokens ?? []).map(x => x.items
      ? el('optgroup', { label: x.label }, ...x.items.map(option)) : option(x)));
    const headers = await headersNow();
    const fits = headers ? !!(await askHost({ op: 'mergeTarget', files: order, headers })).fits : true;
    if (n !== asked) return;
    headerFits = fits;
    refresh();
  };
  let timer = 0;
  const later = () => { clearTimeout(timer); timer = setTimeout(update, 80); };
  form.addEventListener('input', later);
  form.addEventListener('change', later);

  const move = by => {
    if (running || !order.length) return;
    ({ order, at } = mergeMove(order, at, by));
    draw();
    later();
  };
  const take = () => {
    if (running || !order.length) return;
    order.splice(at, 1);
    draw();
    later();
  };
  up.addEventListener('click', () => { move(-1); list.focus(); });
  down.addEventListener('click', () => { move(1); list.focus(); });
  remove.addEventListener('click', () => { take(); list.focus(); });
  list.addEventListener('mousedown', e => {
    const r = e.target.closest('.mg-row[data-at]');
    if (!r) return;
    at = Number(r.dataset.at);
    draw();
  });
  list.addEventListener('keydown', e => {
    const key = e.key;
    if (e.ctrlKey && (key === 'ArrowUp' || key === 'ArrowDown')) move(key === 'ArrowUp' ? -1 : 1);
    else if (key === 'ArrowUp' || key === 'ArrowDown') { at += key === 'ArrowUp' ? -1 : 1; draw(); }
    else if (key === 'Home' || key === 'End') { at = key === 'Home' ? 0 : order.length - 1; draw(); }
    else if (key === 'Delete') take();
    else if (key === 'Enter') { e.preventDefault(); if (!ok.disabled) form.requestSubmit(ok); return; }
    else return;
    e.preventDefault();
  });
  // Dragged to another place: before the row it is dropped on (after the last: at the end).
  let dragged = null;
  list.addEventListener('dragstart', e => {
    const r = e.target.closest('.mg-row[data-at]');
    if (!r || running) return e.preventDefault();
    dragged = Number(r.dataset.at);
    e.dataTransfer.effectAllowed = 'move';
  });
  list.addEventListener('dragover', e => { if (dragged !== null) e.preventDefault(); });
  list.addEventListener('drop', e => {
    e.preventDefault();
    if (dragged === null) return;
    const r = e.target.closest('.mg-row[data-at]');
    let to = r ? Number(r.dataset.at) : order.length;
    if (to > dragged) to--;
    at = dragged;
    dragged = null;
    move(to - at);
  });
  list.addEventListener('dragend', () => { dragged = null; });

  browse.addEventListener('click', async () => {
    const r = await askHost({ op: 'saveFile', at: dest.value.trim() });
    if (r.file) { dest.value = r.file; later(); }
    dest.focus();
  });

  // The cursor's place in the header kept for the token list.
  let cursor = null;
  template.addEventListener('blur', () => { cursor = [template.selectionStart, template.selectionEnd]; });
  tokens.addEventListener('change', () => {
    const token = tokens.value;
    tokens.value = '';
    if (!token) return;
    const [from, to] = cursor ?? [template.value.length, template.value.length];
    template.value = template.value.slice(0, from) + token + template.value.slice(to);
    template.focus();
    template.setSelectionRange(from + token.length, from + token.length);
    later();
  });

  // Which file the merge is at, from the window's page.
  paneHandlers.mergeProgress = m => { progress.textContent = `Merging ${m.at + 1} of ${m.of}: ${m.name}`; };

  let resolve;
  const finish = value => { dialog.close(); dialog.remove(); resolve(value); };
  const merge = async () => {
    const to = dest.value.trim();
    const there = await askHost({ op: 'bookmarkCheck', location: to, item: true });
    if (there.itemThere && !there.isFile) {
      await askHost({ op: 'choose', text: `${to} is a folder.`, lines: ['Choose another name to merge into.'], buttons: [['ok', 'OK']] });
      return dest.focus();
    }
    if (there.isFile && !await askYes(`${to} exists already. Replace it?`)) return dest.focus();
    const text = textAll();
    const headers = text ? await headersNow() : null;
    running = true;
    progress.hidden = false;
    progress.textContent = 'Merging...';
    for (const x of [dest, browse, template, tokens]) x.disabled = true;
    refresh();
    fitWindow();
    const r = await askHost({ op: 'mergeFiles', files: order, dest: to, lineBreak: text && lineBreak.checked, headers });
    running = false;
    if (r.done) return finish({ dest: to, moved: !!r.moved });
    if (r.cancelled) return finish(null);
    progress.hidden = true;
    for (const x of [dest, browse]) x.disabled = false;
    refresh();
    await askHost({ op: 'choose', text: 'The files could not be merged.', lines: [r.error ?? ''], buttons: [['ok', 'OK']] });
    list.focus();
  };
  form.addEventListener('submit', e => {
    e.preventDefault();
    if (e.submitter === cancel) return running ? post({ op: 'mergeCancel' }) : finish(null);
    if (!ok.disabled) merge();
  });
  // Esc while merging stops the merge (its file deleted), the window closing once the host says so.
  dialog.addEventListener('keydown', e => {
    if (e.key !== 'Escape') return;
    e.preventDefault();
    e.stopPropagation();
    if (running) post({ op: 'mergeCancel' });
    else finish(null);
  });

  draw();
  refresh();
  update();
  dialog.showModal();
  list.focus();
  return new Promise(r => { resolve = r; });
}

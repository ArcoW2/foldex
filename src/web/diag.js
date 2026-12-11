'use strict';
// Investigating problems (docs/plans/47-PLAN-tree-trust-investigation.md), the page's part: the event record (3.2), the
// snapshot (3.3), the self checks (3.4) and the log with every click and key (3.8). Only in a debug build, under the
// setting investigateProblems (3.9): the host says which build it is (its settings' `investigate`). Loaded after
// pagedviews.js in the window's page and in every pane's page: it wraps the functions it records (the tree's, the
// listings', the history's) where they are, so app.js itself carries none of it. A pane's page sends its events to the
// window's page, which keeps the one ring of the window and writes the log.

let investigateBuild = false;   // a debug build (the host's settings say so)
const diagOn = () => investigateBuild && settings.investigateProblems !== false;

const DiagRingSize = 5000;      // events kept; chosen to cover minutes of use, not measured
const DiagWaitMs = 30000;       // a reveal not ended after this: left waiting (3.4)
const DiagExpectMs = 3000;      // a place gone to that is not a step of the history after this: missing (3.4)
const DiagSyncGapMs = 2000;     // a sync taking back what the window set within this: stale (3.4)
const DiagInputMs = 1000;       // a tree going to its top this soon after a click or key: the user's (3.4)
const DiagAutoGapMs = 60000;    // self checks write at most one snapshot per this (3.4)

const diagRing = new Array(DiagRingSize);
let diagNext = 0;
let diagLogging = false;        // the log is on (3.8): every page records clicks and keys
let diagLines = [];
let diagFlushTimer = 0;
let diagInputAt = 0;            // the last click or key in this page
let diagLastAuto = -Infinity;

const diagTime = () => {
  const d = new Date();
  return `${d.toTimeString().slice(0, 8)}.${String(d.getMilliseconds()).padStart(3, '0')}`;
};

// One event: its kind and plain values (strings, numbers, booleans, short arrays). Cheap when off.
function note(kind, data = {}) {
  if (!diagOn()) return;
  const e = { t: diagTime(), from: PanePage ? `page ${PanePage}` : 'window', kind, ...data };
  if (PanePage) toWindow({ kind: 'diag', e });
  else diagKeep(e);
}

// Into the ring; while the log is on, also to the host's log file, in batches.
function diagKeep(e) {
  diagRing[diagNext] = e;
  diagNext = (diagNext + 1) % DiagRingSize;
  if (!diagLogging) return;
  diagLines.push(e);
  diagFlushTimer ||= setTimeout(diagFlush, 300);
}

function diagFlush() {
  clearTimeout(diagFlushTimer);
  diagFlushTimer = 0;
  if (diagLines.length) post({ op: 'diagLines', lines: diagLines });
  diagLines = [];
}

const diagRingNow = () => [...diagRing.slice(diagNext), ...diagRing.slice(0, diagNext)].filter(Boolean);

// A few lines of the stack: what called a function recorded (select, recordStep).
const diagCaller = () => (new Error().stack ?? '').split('\n').slice(3, 6).map(l => l.trim().replace(/^at /, '').replace(/\(.*\/([^/]+)\)$/, '($1)')).join(' < ');

const diagNorm = p => (p ?? '').toLowerCase().replace(/\\+$/, '');

// ---------- The build and the setting, from the host ----------

{
  const helloHere = events.hello;
  events.hello = m => {
    investigateBuild = !!m.settings?.investigate;
    if (PanePage) diagLogging = !!m.diagLogging;
    helloHere(m);
  };
  const settingsHere = events.settings;
  events.settings = m => {
    investigateBuild = !!m.settings?.investigate;
    settingsHere(m);
  };
}

// ---------- Clicks and keys (3.8), and the last input for the self checks ----------

// An element as a short text: its tag, id, classes, and the item it is part of.
function diagElement(el) {
  if (!(el instanceof Element)) return {};
  const cls = [...el.classList].slice(0, 3).join('.');
  const item = el.closest('[data-id]')?.dataset.id ?? el.closest('[data-path]')?.dataset.path ?? null;
  const text = el.closest('button')?.textContent?.trim().slice(0, 40) || null;
  return { el: `${el.tagName.toLowerCase()}${el.id ? `#${el.id}` : ''}${cls ? `.${cls}` : ''}`, item, text };
}

const diagMods = e => [e.ctrlKey && 'Ctrl', e.altKey && 'Alt', e.shiftKey && 'Shift'].filter(Boolean).join('+');

addEventListener('pointerdown', e => {
  diagInputAt = Date.now();
  if (diagLogging) note('click', { button: e.button, mods: diagMods(e), active: activePane, ...diagElement(e.target) });
}, true);

addEventListener('keydown', e => {
  diagInputAt = Date.now();
  if (!diagLogging || ['Control', 'Shift', 'Alt'].includes(e.key)) return;
  // In a password field (an archive's, a share's log-on) only that a key was typed.
  const secret = e.target instanceof HTMLInputElement && e.target.type === 'password';
  note('key', { key: secret ? '(hidden)' : e.key, mods: diagMods(e), active: activePane, ...diagElement(e.target) });
}, true);

// The action a key, a button or F1 ran.
{
  const runHere = runAction;
  runAction = (name, params = [], ctx = {}) => {
    if (diagLogging) note('action', { name, params: params.map(String), from: ctx.from ?? null });
    return runHere(name, params, ctx);
  };
}

// ---------- The event record (3.2): the functions recorded, wrapped ----------

// A method of a class wrapped: `before` gets the object and the arguments, its result is returned as it was.
function diagWrap(Class, name, before, after) {
  const here = Class.prototype[name];
  Class.prototype[name] = function (...args) {
    if (diagOn()) before?.(this, args);
    const out = here.apply(this, args);
    if (diagOn() && after) after(this, args, out);
    return out;
  };
}

const diagFocusOf = v => v.focusNode?.id ?? null;

// The tree.
diagWrap(TreeView, 'reveal', (v, [path, quiet]) => note('tree.reveal', { pane: v.id, path, quiet: !!quiet, seq: (v.revealSeq ?? 0) + 1, focus: diagFocusOf(v) }),
  (v, [path], out) => {
    const seq = v.revealSeq;
    const timer = setTimeout(() => {
      if (v.revealSeq === seq) diagFailed('tree reveal not ended', { pane: v.id, path, seq, waitedMs: DiagWaitMs });
    }, DiagWaitMs);
    Promise.resolve(out).then(() => {
      clearTimeout(timer);
      note('tree.revealDone', { pane: v.id, path, seq, current: v.revealSeq === seq, focus: diagFocusOf(v) });
    });
  });
diagWrap(TreeView, 'select', (v, [id, quiet, at]) => {
  const n = at ?? v.place(id);
  note('tree.select', { pane: v.id, id, quiet: !!quiet, found: !!n, focus: diagFocusOf(v), by: diagCaller() });
  // A root tree's focus to one of its tops from deeper down, with no click or key just before: not the user's (3.4).
  if (n && !v.folder && !n.parent && !n.up && v.focusNode?.parent && Date.now() - diagInputAt > DiagInputMs)
    diagFailed('tree went to its top', { pane: v.id, to: n.id, from: v.focusNode.id, by: diagCaller() }, diagInputAt);
});
diagWrap(TreeView, 'loadNode', (v, [n]) => note('tree.loadNode', { pane: v.id, id: n.id, loaded: !!n.children, loading: !!n.loading }),
  (v, [n], out) => Promise.resolve(out).then(() => note('tree.loadNodeDone', { pane: v.id, id: n.id, children: n.children?.length ?? null, error: n.error ?? null })));
diagWrap(TreeView, 'reread', (v, [n, fresh]) => note('tree.reread', { pane: v.id, id: n ? n.id : v.root, waitsFirstRead: !!(n ? n.loading : v.rootLoading), fresh: !!fresh }));
diagWrap(TreeView, 'init', v => note('tree.init', { pane: v.id, child: !!v.folder, top: v.topFolder?.() ?? null, focus: layout.state(v.id)?.focus ?? null }));
diagWrap(TreeView, 'setTop', (v, [folder, focus]) => note('tree.setTop', { pane: v.id, folder: folder ?? null, focus: focus ?? null, by: diagCaller() }));
diagWrap(TreeView, 'load', (v, [location]) => note('tree.load', { pane: v.id, location, waiting: !!v.rootDone }));

// A list.
diagWrap(ListView, 'load', (v, [location, elevated, fresh]) => note('list.load', { pane: v.id, location, elevated: !!elevated, fresh: !!fresh }));
diagWrap(ListView, 'reveal', (v, [path]) => note('list.reveal', { pane: v.id, path, from: v.location ?? null }));

// The listings: asked, answered, an answer no longer wanted.
{
  const listHere = list;
  list = (channel, location, ...rest) => {
    const had = listeners.get(channel);
    note('list', { channel, location, req: lastReq + 1, replaces: had ? had.req : null });
    return listHere(channel, location, ...rest);
  };
  const listedHere = events.listed;
  events.listed = m => {
    const l = listeners.get(m.channel);
    note('listed', { channel: m.channel, req: m.req, location: m.location, entries: m.entries?.length ?? 0, error: m.error ?? null,
      wanted: !!l && l.req === m.req, waiting: l ? l.req : null });
    return listedHere(m);
  };
}

// File operations (plan 48 3.6): what is sent to the host to copy, cut, paste, drag or drop (with the selection this
// page has of the active pane: a paged pane's as its last sync told it), how each ended, and what a list selected after.
{
  const FileOpsSent = new Set(['clipboard', 'paste', 'dragOut', 'drop', 'scrapPaste', 'fileOp']);
  const postHere = post;
  post = msg => {
    if (diagOn() && FileOpsSent.has(msg?.op)) {
      const v = activeView?.();
      note('fileop.send', { op: msg.op, opKind: msg.kind ?? null, ids: msg.ids?.length ?? null, first: (msg.ids ?? []).slice(0, 20), target: msg.target ?? null,
        active: activePane, selected: v?.selected?.size ?? null, focus: v && layout.pane(v.id) ? layout.state(v.id).focus ?? null : null });
    }
    return postHere(msg);
  };
  const fileOpHere = events.fileOp;
  events.fileOp = m => {
    if (m.op?.finished) note('fileop.done', { opKind: m.op.kind, items: m.op.items ?? null, ids: m.op.ids?.length ?? null, made: m.op.made?.length ?? null,
      firstMade: (m.op.made ?? []).slice(0, 20), error: m.op.error ?? null, aborted: !!m.op.aborted });
    return fileOpHere(m);
  };
  // A drag over a page (plan 48 3.6): its enter and leave, and over it whether the page took it (its handler called
  // preventDefault: a drop allowed) and what it said; noted when that or the element changes, at most every 250 ms.
  let over = null;
  addEventListener('dragenter', e => note('fileop.dragenter', { types: [...(e.dataTransfer?.types ?? [])], ...diagElement(e.target) }), true);
  addEventListener('dragleave', e => { if (!e.relatedTarget) note('fileop.dragleave', diagElement(e.target)); }, true);
  addEventListener('dragover', e => {
    if (!diagOn()) return;
    const now = { taken: e.defaultPrevented, effect: e.dataTransfer?.dropEffect ?? null, el: diagElement(e.target).el };
    if (over && over.taken === now.taken && over.effect === now.effect && over.el === now.el && Date.now() - over.at < 250) return;
    over = { ...now, at: Date.now() };
    note('fileop.dragover', { ...now, files: e.dataTransfer?.files?.length ?? null, types: [...(e.dataTransfer?.types ?? [])] });
  });
  // A drop on any page (its files and types, where), before the page's own handler; and what the host said of it.
  addEventListener('drop', e => note('fileop.drop', { files: e.dataTransfer?.files?.length ?? null, types: [...(e.dataTransfer?.types ?? [])],
    active: activePane, ...diagElement(e.target) }), true);
  for (const name of ['clipboardDone', 'dragDone', 'dropped']) {
    const here = events[name];
    events[name] = m => {
      note(`fileop.${name}`, { error: m.error ?? null, effect: m.effect ?? null, count: m.count ?? null, target: m.target ?? null });
      return here?.(m);
    };
  }
}
diagWrap(ListView, 'reread', (v, [op]) => note('list.reread', { pane: v.id, location: v.location ?? null, op: op?.kind ?? null, made: op?.made?.length ?? null }),
  null);

// The history (window's page: it keeps the layout's histories).
if (!PanePage) {
  const recordHere = Layout.prototype.record;
  Layout.prototype.record = function (id) {
    const watched = diagOn() && this.pane(id) && this.pane(id).kind !== 'preview';   // a preview has no history
    const before = watched ? this.history(id).steps.length : 0;
    const out = recordHere.call(this, id);
    if (watched) {
      const s = this.state(id), h = this.history(id);
      note('history.record', { pane: id, location: s.location ?? null, focus: s.focus ?? null, added: out, at: h.at, steps: h.steps.length, before });
    }
    return out;
  };
  diagWrap(Layout, 'go', (l, [id, step]) => note('history.go', { pane: id, step, historyPane: l.historyPane(id), at: l.history(l.historyPane(id)).at }));
  // What the window sets of a pane's focus, for the check on a sync that takes it back.
  const diagSet = new Map();
  diagWrap(Layout, 'focus', (l, [id, item]) => {
    const before = l.state(id).focus ?? null;
    diagSet.set(id, { before, after: item ? item.id : null, at: Date.now() });
    note('layout.focus', { pane: id, from: before, to: item ? item.id : null });
  });
  const recordStepHere = recordStep;
  recordStep = () => {
    note('history.recordStep', { by: diagCaller() });
    return recordStepHere();
  };

  // A place gone to by the user (a drive, a typed path, a path bar, a bookmark, a folder executed): a step of the history
  // pane's history once things rest (3.4).
  const diagExpectStep = (paneId, path, by) => {
    if (!diagOn() || !path || !layout.pane(paneId)) return;
    const hp = layout.historyPane(paneId), kind = layout.pane(hp)?.kind;
    if (kind !== 'tree' && kind !== 'list') return;
    setTimeout(() => {
      if (!layout.pane(hp)) return;
      const steps = layout.history(hp).steps;
      const place = s => diagNorm(kind === 'tree' ? s.focus : s.location);
      if (!steps.some(s => place(s) === diagNorm(path)))
        diagFailed('history step missing', { pane: hp, path, by, last: steps.slice(-5).map(place) });
    }, DiagExpectMs);
  };
  const goToHere = goTo;
  goTo = (paneId, path) => {
    note('goTo', { pane: paneId, path, opener: layout.pane(paneId) && !layout.ownWay(paneId) ? layout.pane(paneId).source : paneId, by: diagCaller() });
    diagExpectStep(paneId, path, 'goTo');
    return goToHere(paneId, path);
  };
  const executeHere = execute;
  execute = (paneId, item) => {
    note('execute', { pane: paneId, id: item?.id ?? null, folder: !!item?.folder });
    if (item?.folder && !item.up) diagExpectStep(paneId, item.id, 'execute');
    return executeHere(paneId, item);
  };

  // A paged pane's sync: what it brought against what the window had (3.2), and whether it took back a focus the window
  // set just before (3.4).
  const pagedReceiveHere = pagedReceive;
  pagedReceive = (v, m) => {
    if (!diagOn() || m.kind !== 'sync' || !layout.pane(v.id)) {
      if (m.kind === 'diag') return diagKeep(m.e);
      if (m.kind === 'diagFail') return diagFailHere(m.what, m.data, m.inputAt);
      return pagedReceiveHere(v, m);
    }
    const s0 = layout.state(v.id), before = { focus: s0.focus ?? null, location: s0.location ?? null };
    const out = pagedReceiveHere(v, m);
    const s1 = layout.state(v.id), after = { focus: s1.focus ?? null, location: s1.location ?? null };
    if (before.focus !== after.focus || before.location !== after.location) {
      note('paged.sync', { pane: v.id, focusFrom: before.focus, focusTo: after.focus, locationFrom: before.location, locationTo: after.location });
      const set = diagSet.get(v.id);
      if (set && Date.now() - set.at < DiagSyncGapMs && before.focus === set.after && after.focus === set.before && set.before !== set.after)
        diagFailed('sync took back the focus the window set', { pane: v.id, set: set.after, back: after.focus });
    }
    return out;
  };
}

// ---------- The self checks (3.4) ----------

// A check failed: noted; the window's page writes a snapshot (at most one per DiagAutoGapMs) unless a click or key came
// just before (`inputAt`: then it was the user's doing, as far as can be told).
function diagFailed(what, data = {}, inputAt = 0) {
  if (!diagOn()) return;
  if (PanePage) return toWindow({ kind: 'diagFail', what, data, inputAt });
  diagFailHere(what, data, inputAt);
}

function diagFailHere(what, data, inputAt) {
  if (inputAt && Date.now() - Math.max(inputAt, diagInputAt) < DiagInputMs && what === 'tree went to its top') {
    note('check.byUser', { what, ...data });
    return;
  }
  note('check.failed', { what, ...data });
  diagSnapshot(`check: ${what}`, true);
}

// ---------- The snapshot (3.3) ----------

// A pane's state for a snapshot, in the page that shows it.
function diagStateOf(v) {
  const state = layout.pane(v.id) ? layout.state(v.id) : null;
  const common = { id: v.id, kind: layout.pane(v.id)?.kind ?? null, state: state && { location: state.location ?? null, focus: state.focus ?? null, selection: state.selection?.length ?? 0 } };
  const own = [...listeners].filter(([ch]) => ch.includes(v.id)).map(([channel, l]) => ({ channel, req: l.req, ageMs: Math.round(performance.now() - l.sent), got: l.got, total: l.total }));
  if (v instanceof TreeView) {
    const nodes = [...v.places.values()].flat().slice(0, 5000).map(n => ({ id: n.id, depth: n.depth, expanded: !!n.expanded, loaded: !!n.children,
      loading: !!n.loading, children: n.children?.length ?? null, error: n.error ?? null, top: !n.parent }));
    return { ...common, tree: true, child: !!v.folder, root: v.root ?? null, top: v.topFolder?.() ?? null, focus: diagFocusOf(v), revealSeq: v.revealSeq ?? 0,
      rootLoading: !!v.rootLoading, flat: v.flat.length, nodes, listeners: own,
      folders: [...(v.root ? [v.root] : []), ...v.flat.filter(n => n.expanded && !n.qa && !n.bmGroup).map(n => n.id)].slice(0, 200) };
  }
  return { ...common, location: v.location ?? null, entries: v.entries?.length ?? 0, all: v.all?.length ?? 0, message: v.message ?? null,
    listeners: own, folders: v.location ? [v.location] : [] };
}
TreeView.prototype.diagState = function () { return diagStateOf(this); };
ListView.prototype.diagState = function () { return diagStateOf(this); };

// The window's page: every pane's state (a paged pane's asked of its page), the layout, the ring; the host adds its own,
// the window's picture and the folders as on disk. `auto`: by a self check, throttled.
async function diagSnapshot(reason, auto = false) {
  if (!diagOn() || PanePage) return;
  if (auto && Date.now() - diagLastAuto < DiagAutoGapMs) return note('check.throttled', { reason });
  if (auto) diagLastAuto = Date.now();
  const panes = {};
  for (const [id, v] of views) {
    if (!(v instanceof TreeView || v instanceof ListView)) continue;
    try {
      panes[id] = isPaged(v) ? await Promise.race([v.diagState(), new Promise(done => setTimeout(() => done({ id, error: 'its page did not answer' }), 2000))])
        : diagStateOf(v);
    } catch (e) { panes[id] = { id, error: String(e) }; }
  }
  const folders = Object.values(panes).flatMap(p => p?.folders ?? []);
  note('snapshot', { reason });
  diagFlush();
  post({ op: 'diagSnapshot', reason, folders, page: { reason, at: new Date().toString(), active: activePane, version, layout: layout.toJSON(), panes,
    listeners: [...listeners].map(([channel, l]) => ({ channel, req: l.req, ageMs: Math.round(performance.now() - l.sent), got: l.got, total: l.total })),
    ring: diagRingNow() } });
  if (!auto) status('Writing a snapshot for investigation...');
}

events.diagWritten = m => {
  if (m.error) return status(`The snapshot could not be written: ${m.error}`, true);
  status(`Snapshot for investigation (${m.reason}) written to ${m.folder}`, m.reason?.startsWith('check:'));
};
// A self check of the host failed (a folder shown from the cache that the disk has otherwise).
events.diagCheck = m => {
  note('check.failed', { what: m.what, from: 'host' });
  diagSnapshot(`check: ${m.what}`, true);
};

// ---------- The log (3.8) ----------

function diagSetLogging(on) {
  diagLogging = on;
  if (PanePage) return;
  pageHello.diagLogging = on;   // a pane's page made from now on starts with it
  for (const v of views.values()) if (isPaged(v)) v.channel.send({ kind: 'global', key: 'diagLogging', fn: 'diagSetLogging', args: [on] });
  let mark = $('diag-log');
  if (on && !mark) {
    mark = Object.assign(document.createElement('span'), { id: 'diag-log', textContent: 'LOG', title: 'A log for investigation is being written (Ctrl+Alt+Shift+O stops it)' });
    $('status-area').after(mark);
  }
  if (mark) mark.hidden = !on;
}

events.diagLog = m => {
  if (m.on) {
    diagSetLogging(true);
    note('log.on', { folder: m.folder });
    diagSnapshot('log on');
    status(`Log for investigation on: ${m.folder}`);
  } else {
    diagFlush();
    diagSetLogging(false);
    if (m.folder) status(`Log for investigation off: ${m.folder}`);
  }
};

function diagLogOff() {
  if (!diagLogging) return;
  note('log.off');
  diagSnapshot('log off').then(() => {
    diagFlush();
    post({ op: 'diagLogOff' });
  });
}


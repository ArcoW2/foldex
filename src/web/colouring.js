'use strict';
// Colouring sets (docs/plans/executed/46-PLAN-colouring-sets.md): three levels, the set (kept by name, used per pane), its
// colourings in order (each a look: text colour, background with its corners, bold, italic) and each colouring's filter (lines as a
// filter set has them, tested by filters.js), each for the full line or a selection of columns and the icon. The
// first colouring of the pane's set whose filter an item passes, for a place, that sets a property sets it there. The matching without a page (the tests run it under Jint); the drawing's part
// (colouringOn) puts the look on a row as classes and CSS variables, so app.css mixes the colours with the row's own.

// The sets and the set new panes get (colouring.json, from the host: hello, the event colouring).
let colouringSets = { sets: [], default: null };
// Raised on every change of the sets: an item's look worked out before it is worked out again (3.6).
let colouringVersion = 0;

const colouringNamed = name => colouringSets.sets.find(s => s.name.toLowerCase() === String(name ?? '').toLowerCase());

// The named colours (3.3), by group: Theme, the theme's own (ColouringFile.ThemeColours); Contrast, a value per theme
// that reads on its background (ThemeFile.ContrastNames, in their order: a slot kept before is its place here).
// [id, name, CSS variable].
const ColouringNames = [
  ['Theme', [['text', 'Text', '--fg'], ['dimText', 'Dim text', '--fg-dim'], ['accent', 'Accent', '--accent'], ['warning', 'Warning', '--warning'],
    ['background', 'Background', '--bg'], ['sideBackground', 'Side background', '--bg-side'], ['bar', 'Bar', '--bg-bar'], ['selection', 'Selection', '--select'],
    ['pane1', 'Pane colour 1', '--branch-0'], ['pane2', 'Pane colour 2', '--branch-1'], ['pane3', 'Pane colour 3', '--branch-2']]],
  ['Contrast', ['blue', 'green', 'orange', 'red', 'purple', 'teal', 'gold', 'grey'].map(id => [id, id[0].toUpperCase() + id.slice(1), `--colouring-${id}`])],
];
const colouringNameOf = id => ColouringNames.flatMap(([, names]) => names).find(n => n[0] === id);

// A colour of a colouring as CSS: a named colour (it follows the theme), a slot kept before (its Contrast colour), or a
// colour of its own.
function colouringCss(c) {
  const id = c?.named ?? (c?.slot != null ? ColouringNames[1][1][c.slot]?.[0] : null);
  if (id) return colouringNameOf(id) ? `var(${colouringNameOf(id)[2]})` : null;
  return c?.colour ?? null;
}

// The tests of a set: per colouring switched on, with lines, without a problem (brackets that do not match, a regex
// that is no regex: it colours nothing) and without a Contents line (it reads the file: left out, 3.6).
function colouringTests(set, kindOf, now = Date.now()) {
  return (set?.colourings ?? []).filter(c => !c.off && c.lines?.length && !filterProblem({ lines: c.lines })
    && !c.lines.some(l => l.field === 'contents'))
    .map(c => ({ test: filterTestOf({ lines: c.lines }, kindOf, now), c }));
}

// An item's looks by a set's tests, for the places drawn (3.6): `places` the columns shown and 'icon' (in an icon view
// 'name' and 'icon'). Each place (the item in that column) keeps every property from the first colouring that is for it,
// passes and sets it; the full line keeps the background of the first colouring for All. A colouring is tested only
// while it could still set a property that is empty in a place it is for, so once every place drawn is full no filter
// runs any more. { line, at(place), wait }; null when nothing is coloured. `wait` when a filter waited for a value not
// read yet (Windows' properties, Git): worked out again when it comes.
const ColouringProps = ['text', 'back', 'bold', 'italic'];
const colouringGives = (c, p) => p === 'bold' || p === 'italic' ? typeof c[p] === 'boolean' : !!c[p];
function colouringLook(tests, x, places) {
  const line = {}, at = new Map(places.map(p => [p, {}]));
  // A place's properties that can show there: the icon its background only, the line its background (its text, bold
  // and italic go to every place through the colourings for All).
  const shown = place => place === 'icon' || place === line ? ['back'] : ColouringProps;
  let wait = false, any = false;
  for (const { test, c } of tests) {
    const targets = Array.isArray(c.columns) ? c.columns.filter(p => at.has(p)).map(p => [p, at.get(p)]) : [[line, line], ...at];
    const open = targets.filter(([place, look]) => shown(place).some(p => look[p] === undefined && colouringGives(c, p)));
    if (!open.length) continue;   // nothing it sets is still empty where it is for: not tested
    const r = test(x);
    if (r === 'wait') { wait = true; continue; }
    if (r !== true) continue;
    any = true;
    for (const [place, look] of open)
      for (const p of shown(place)) if (look[p] === undefined && colouringGives(c, p)) look[p] = c[p];
  }
  return { parts: any ? { line, at: place => at.get(place) ?? {} } : null, wait };
}

// A look put on a drawn line, cell, icon or name: classes and the colours with their intensities as CSS variables;
// app.css mixes them with what the row has (3.2). `parts`: which of it (text, back; bold and italic go with text).
function colouringOn(el, look, parts = { text: true, back: true }) {
  if (!look) return;
  if (parts.text && look.text) {
    el.classList.add('c-text');
    el.style.setProperty('--c-text', colouringCss(look.text));
    el.style.setProperty('--c-text-i', `${look.text.intensity ?? 100}%`);
  }
  if (parts.back && look.back) {
    el.classList.add('c-back');
    el.style.setProperty('--c-back', colouringCss(look.back));
    el.style.setProperty('--c-back-i', `${look.back.intensity ?? 100}%`);
    // Its corners softened: 0 to 100 %, of half the row's height (app.css .c-round).
    if (look.back.round > 0) {
      el.classList.add('c-round');
      el.style.setProperty('--c-round', String(look.back.round / 100));
    }
  }
  if (parts.text && look.bold !== undefined) el.classList.add(look.bold ? 'c-bold' : 'c-unbold');
  if (parts.text && look.italic !== undefined) el.classList.add(look.italic ? 'c-italic' : 'c-upright');
}

// The contrast ratio (WCAG) of two computed CSS colours, as getComputedStyle gives them: rgb(), rgba() or
// color(srgb r g b); null when one cannot be read (3.7: a colouring's text on a selected item).
function colouringContrast(a, b) {
  const rgb = s => {
    let m = /^rgba?\(\s*([\d.]+)[,\s]+([\d.]+)[,\s]+([\d.]+)/.exec(s ?? '');
    if (m) return [m[1], m[2], m[3]].map(v => Number(v) / 255);
    m = /^color\(srgb\s+([\d.]+)\s+([\d.]+)\s+([\d.]+)/.exec(s ?? '');
    return m ? [m[1], m[2], m[3]].map(Number) : null;
  };
  const lum = c => {
    const [r, g, bl] = c.map(v => v <= 0.03928 ? v / 12.92 : ((v + 0.055) / 1.055) ** 2.4);
    return 0.2126 * r + 0.7152 * g + 0.0722 * bl;
  };
  const x = rgb(a), y = rgb(b);
  if (!x || !y) return null;
  const [hi, lo] = [lum(x), lum(y)].sort((p, q) => q - p);
  return (hi + 0.05) / (lo + 0.05);
}


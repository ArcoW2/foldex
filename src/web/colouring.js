'use strict';
// Colouring sets (docs/plans/46-PLAN-colouring-sets.md): three levels, the set (kept by name, used per pane), its
// colourings in order (each a look: text colour, background, bold, italic) and each colouring's filter (lines as a
// filter set has them, tested by filters.js). The first colouring of the pane's set whose filter an item passes that
// sets a property sets it. The matching without a page (the tests run it under Jint); the drawing's part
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
    ['background', 'Background', '--bg'], ['sideBackground', 'Side background', '--bg-side'], ['bar', 'Bar', '--bg-bar'], ['selection', 'Selection', '--select']]],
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

// An item's look by a set's tests: { look: { text, back, bold, italic } (each only when a colouring set it), wait }:
// `wait` when a filter waited for a value not read yet (Windows' properties, Git): worked out again when it comes.
function colouringLook(tests, x) {
  const look = {};
  let wait = false;
  for (const { test, c } of tests) {
    if (look.text && look.back && look.bold !== undefined && look.italic !== undefined) break;
    const r = test(x);
    if (r === 'wait') { wait = true; continue; }
    if (r !== true) continue;
    if (!look.text && c.text) look.text = c.text;
    if (!look.back && c.back) look.back = c.back;
    if (look.bold === undefined && typeof c.bold === 'boolean') look.bold = c.bold;
    if (look.italic === undefined && typeof c.italic === 'boolean') look.italic = c.italic;
  }
  return { look, wait };
}

// The look put on a drawn row, tile or thumbnail: classes and the colours with their intensities as CSS variables;
// app.css mixes them with what the row has (3.2). `nameOnly`: the text colour, bold and italic on the name only
// (the setting colouringText).
function colouringOn(el, look, nameOnly) {
  if (!look) return;
  if (look.text) {
    el.classList.add('c-text');
    el.style.setProperty('--c-text', colouringCss(look.text));
    el.style.setProperty('--c-text-i', `${look.text.intensity ?? 100}%`);
  }
  if (look.back) {
    el.classList.add('c-back');
    el.style.setProperty('--c-back', colouringCss(look.back));
    el.style.setProperty('--c-back-i', `${look.back.intensity ?? 100}%`);
  }
  if (look.bold !== undefined) el.classList.add(look.bold ? 'c-bold' : 'c-unbold');
  if (look.italic !== undefined) el.classList.add(look.italic ? 'c-italic' : 'c-upright');
  if (nameOnly) el.classList.add('c-name-only');
}

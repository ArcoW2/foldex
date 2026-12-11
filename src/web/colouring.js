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

// The palette's slots, in the order every theme has them (3.3; ThemeFile.PaletteCount).
const ColouringSlots = ['Blue', 'Green', 'Orange', 'Red', 'Purple', 'Teal', 'Gold', 'Grey'];

// A colour of a colouring as CSS: a slot of the theme's palette (it follows the theme) or a colour of its own.
const colouringCss = c => c?.slot != null ? `var(--colouring-${c.slot})` : c?.colour ?? null;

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

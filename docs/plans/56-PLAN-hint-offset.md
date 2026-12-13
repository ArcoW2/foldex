# Plan 56: Hints drawn by Foldex, at an offset from the mouse pointer

Status: not started; see Status.

- 2026-12-13: draft.

Imostra (`..\Imostra`, `src/web/frame/menu.js`, "hints drawn by the page"; `look.js`; `settingrows.js` group Hints) has
this and is the model; LexPen has no hint offset. Builds on the settings window (`src/web/settingrows.js`) and on
`src/web/menu.js`, which every page of Foldex loads.

## 1. What the plan is about

A hint (an element's `title`) is the browser's own tooltip: it shows right under the mouse pointer, covering what the
pointer is on (the row, the column header, the next button), and its place cannot be set. Imostra lets the user move
its hints away from the pointer; Foldex should have the same.

## 2. The solution, in brief

Foldex draws every hint itself, as Imostra does: each element's `title` is moved to `data-hint` the moment it is set,
so the browser has none to show, and the page shows the hint in a box of its own after the mouse rests, at the
pointer moved by two settings, Hint offset to the right and Hint offset down (-100 to 100 px), kept within the page.
With an offset right or down a small tail points from the box to the pointer (a setting), and a setting switches hints
off. Every page of Foldex gets it through `menu.js`; the pane pages take the settings with the window's look.

## Status

### Built

| Part | What | Reference |
|---|---|---|

### Not yet built

| Part | What | Waits for | Reference |
|---|---|---|---|
| Hints by the page | `title` to `data-hint` (an observer of the page), the hint box after a rest, hidden on a click, a key, the wheel, leaving | -- | 3.1 |
| Offset and tail | `hintOffsetX`, `hintOffsetY` (look.js: `--hint-dx`, `--hint-dy`); within the page; the tail | -- | 3.2 |
| Settings | App, Hints: Show hints, Hint points to the mouse pointer, Hint offset to the right, Hint offset down | -- | 3.3 |
| Code that reads a title | Every place that reads an element's `title` back reads `data-hint` too | -- | 3.4 |
| Tests | The settings rows; by hand per page | -- | 3.5 |

## 3. Details

### 3.1 Hints drawn by the page

As Imostra's `menu.js` (its code is the reference): a `MutationObserver` on the whole page
moves a `title` to `data-hint` when it is set (attribute changes and added elements), so rows and cells drawn anew under
the mouse get theirs too; an `iframe`'s title stays (it names a pane's frame for screen readers, the browser shows
none for it). `mouseover` on an element with `data-hint` starts a timer (500 ms, Imostra's; a choice, not measured);
the hint shows in a `div.page-hint` in the theme's tooltip look; moving within the same element keeps it; leaving,
`mousedown`, `keydown`, the wheel and the window losing the focus hide it. Drawn again with the same hint (a row
redrawn), the hint shown stays. Native tooltips Foldex does not draw stay the browser's: those of WebView2's own
controls (a `select`'s list) and the host's WinForms windows (AskForm, the tray).

### 3.2 Offset and tail

`hintOffsetX` and `hintOffsetY` (px, -100 to 100, default 0: as now, at the pointer) set `--hint-dx` and `--hint-dy`
on the page (look.js), which a pane's page gets with the window's look. The box goes at the pointer plus the offset;
past the page's right or bottom edge, left of or above the pointer instead; never past its left or top edge. With an
offset right or down and `hintTail` on, a tail (an SVG triangle, as a comic's balloon) from the box's nearest side to
3 px short of the pointer, over the box's border so they join.

### 3.3 Settings

Settings, App, a group Hints (as Imostra's): Show hints (`hintsShown`, on), Hint points to the mouse pointer
(`hintTail`, on), Hint offset to the right (`hintOffsetX`, 0), Hint offset down (`hintOffsetY`, 0). In
`defaults/settings.json` with their comments, and the group in the App tab's list.

### 3.4 Code that reads a title

Some code reads a title it set (the Manage sets name box adds to its own title; a cell's title is compared or read
by tests) [not yet checked: every `.title` read in `src/web`]. Those read `dataset.hint ?? title`, or set the text
before the observer moves it; the list of places is made by a search when built.

### 3.5 Tests

- `SettingsTests` (or the settings row test): the group Hints and its rows are there.
- By hand, in the window's page, a pane's page (docked and floating) and a dialog page: a hint after a rest at the
  offset set, within the page at its edges, the tail, Show hints off, a row redrawn under the mouse keeping its hint,
  no browser tooltip anywhere in a page.

## 4. Open questions

None.

## 5. Not used

## 6. As built

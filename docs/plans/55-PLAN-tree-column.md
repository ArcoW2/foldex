# Plan 55: The tree as a column of its own

Status: not started; see Status.

- 2026-12-13: draft.

Builds on the Icon column (`docs/plans/executed/54-PLAN-icon-column.md`: the icon a column of its own; a tree's
indent, lines and expander kept at the start of the first column, `TreeView.treeLead`), the tree in a list's columns
(`docs/plans/executed/18-PLAN-pane-content-and-shape.md` 3.3), the column sets (`docs/plans/executed/28-PLAN-column-sets-window.md`)
and colouring (`docs/plans/executed/46-PLAN-colouring-sets.md` 3.6: the places a colouring is for). LexPen's lists have
no columns of this kind, so there is no model to follow.

## 1. What the plan is about

In a tree pane the tree's structure (each row's indent, its tree lines and its expander) is drawn at the start of the
first column's cell, whichever column that is. Since plan 54 that is the Icon column, so the lines and expanders and
the icon are pressed together in one cell, which looks cluttered, and the first column has to be as wide as the
deepest row plus the icon. The structure cannot be sized, coloured or placed on its own.

## 2. The solution, in brief

The tree's structure becomes a column of Foldex's own, Tree: always the first column of a set and always shown in a
tree pane, with a width, Fit, minimum, maximum and Give way; its cell holds the indent, the tree lines and the
expander, and no other cell does. Its width follows the deepest row shown unless set by hand. A colouring can be for it, as for any column: its background,
and its text colour for the lines and expanders. Only a tree pane draws it; a list pane leaves it out. Every set
without a Tree column gets one first, so a tree pane looks as now (tree, then icon), only split into two columns.

## Status

### Built

| Part | What | Reference |
|---|---|---|

### Not yet built

| Part | What | Waits for | Reference |
|---|---|---|---|
| The Tree column | `tree` in the catalogue, always first and shown; its cell draws the indent, lines and expander; no other cell does | -- | 3.1 |
| Existing sets | Tree added first where a set has none (host and page) | -- | 3.2 |
| Width and fitting | Its width from the deepest row shown (Fit auto by default); the Icon column no longer widened for the tree | -- | 3.3 |
| Colouring | The place `tree`: background, and the text colour for lines and expanders; the sample in Manage colouring | -- | 3.4 |
| List panes | The column left out where there is no tree | -- | 3.5 |
| Tests | Old sets get it first; a set with it keeps it; a tree draws it, a list does not | -- | 3.6 |

## 3. Details

### 3.1 The Tree column

`{ id: 'tree', title: 'Tree', kind: 'tree' }` in `OwnColumns`. Its header is empty, as Icon's; its tooltip "Tree". Its
cell holds what `TreeView.render` now puts at the start of the first column: the padding of the row's depth
(`8 + depth * 14` px), the expander (`twisty`, `+`/`-` or a chevron as `treeExpanders` says) and the tree lines
(`guideElements`), which are now placed against the row's left edge and move to the Tree cell's left edge. A click on
the expander expands or collapses, as now; a click elsewhere in the cell selects the row, as in any cell. Not
sortable (a click on its header does nothing; the Sort window leaves it out), not a field of a filter (it has no
value).

Always first and always shown: a tree cannot be hidden in a tree pane. In Manage sets it is the first line of every
set, with width, Fit, minimum, maximum, Give way and its name as shown, but no grip, its Shown box checked and not
changeable, no Remove, and no Show when; no column can be moved before it (the up arrow and a drop stop below it).
Select columns shows it checked and not changeable; Add a column... does not offer it (every set has it). A set read
with Tree elsewhere or hidden is made so again (3.2).

The first column then holds only its value, as every column does.

### 3.2 Existing sets

As plan 54 3.2 did for Icon: a set (shipped, yours, a pane's own columns in a layout) without `tree` gets it first,
before Icon, Shown, Fit auto; one with it elsewhere gets it moved first and shown, in the host (`ColumnSetsFile.Sets`) and the page (`withIconColumn`'s place, extended), once
when read. So a tree pane shows tree, icon, name as before, in separate columns.

### 3.3 Width and fitting

Fit auto by default: the width the deepest row shown needs (`treeLead`: indent of the deepest depth, the expander, a
small gap), fitted again when rows are expanded or collapsed, with the column's minimum and maximum. Manual: the width
set; a row deeper than it fits is cut at the cell's right edge (its lines and expander hidden beyond it). The Icon
column's width is its own again: `fitViewColumns` no longer widens a first Icon column by the tree's lead
(`columns.js`, the line that adds `treeLead` for `cols[0].id === 'icon'`).

### 3.4 Colouring

A colouring can be for the place `tree` as for any column (plan 46 3.6): its background is the cell's, its text colour
the colour of the tree lines and the expanders (they are drawn in the cell's text colour now: [not yet checked for the
lines, which may take a colour of their own from `treeLinesIntensity`]). Manage colouring lists Tree among the places
and its sample shows a tree cell (an expander and a line) beside the icon.

### 3.5 List panes

A list pane (files and folders of one folder) has no tree: the Tree column is left out of what it draws, of its
fitting and of its header, wherever it stands in the set. Thumbnails, icons and cards (plan 22) are not columns and
stay as they are.

### 3.6 Tests

- `ColumnSetsTests`: a set without `tree` gets it first, before Icon; a set with it keeps its place; the old id
  migrations (Icon, `git`) still hold.
- Jint (`columns.js`): `withIconColumn` (or its successor) puts Tree first in a pane's own columns once.
- In a debug copy: a tree pane draws the expander and lines in the Tree cell, the icon in the Icon cell; Manage sets
  does not let Tree be moved, hidden or removed; a list pane with the same set shows no Tree column; a colouring for Tree colours
  its lines.

## 4. Open questions

None.

## 5. Not used

## 6. As built

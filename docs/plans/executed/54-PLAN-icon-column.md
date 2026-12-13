# Plan 54: The icon as a column of its own

Status: executed; see Status.

- 2026-12-13: draft.
- 2026-12-13: executed.

Builds on the column sets (`docs/plans/executed/28-PLAN-column-sets-window.md` 3.3: what marks an item is drawn at the start
of the first column's cell, before its value), the tree in a list's columns (`docs/plans/executed/18-PLAN-pane-content-and-shape.md`
3.3), fitting (`src/web/columns.js` `fitViewColumns`, which counts the marks for the first column) and colouring (plan
46 3.6: the icon is a place of its own a colouring can be for). LexPen's lists have no columns of this kind, so there
is no model to follow.

## 1. What the plan is about

A row's icon (with a link's mark) is drawn inside whichever column is first. A narrow column put first, such as Source
control at two letters wide, loses its room to the icon: it has to be made wider than its values need, and its value
moves right. The icon cannot be hidden, moved or sized on its own.

## 2. The solution, in brief

The icon becomes a column of Foldex's own, Icon, as any other: in a set, at any place, Shown or not, with a width,
Fit, minimum and maximum, Give way. Its cell holds the icon and a link's mark; no other cell holds them any more. A
tree's structure (its indent, lines and expander) stays at the start of the first column, as now. Every set that has
no Icon column gets one first, so what a pane shows does not change until the user moves or hides it.

## Status

### Built

| Part | What | Reference |
|---|---|---|
| The Icon column | `icon` in the catalogue; its cell draws the icon; no other cell does | 3.1; 6.1 |
| Existing sets | Icon added first where a set has none (host and page) | 3.2; 6.2 |
| A tree's structure | Indent, lines, expander at the start of the first column; a first Icon column as wide as the deepest row needs | 3.3; 6.3 |
| Fitting and widths | Its width from the icon size; fitting counts the icon only in its own column | 3.4; 6.1 |
| Colouring | The place `icon` is the Icon column's cell | 3.5 |
| Tests | Old sets get it first, a set with it keeps it; the column set tests with it | 3.6; 6.4 |

### Not yet built

| Part | What | Waits for | Reference |
|---|---|---|---|

## 3. Details

### 3.1 The Icon column

`{ id: 'icon', title: 'Icon', kind: 'icon' }` in `OwnColumns`, with a default width of the icon and its cell's padding
in em of the pane font [not yet calculated: from the 16 px icon and the cell padding at the default font size]. Its
header is empty (a column of icons needs no title); its tooltip "Icon". Its cell holds the item's icon and, for a link,
its mark, centred in the cell; no value, no text. It cannot be sorted by (a click on its header does nothing; the Sort
window leaves it out). Every other column, the first included, holds only its value.

In Manage sets it is a column as any: the grip, Shown, its width, Fit, minimum, maximum, Give way. Not a field of a
filter (it has no value). Add a column... and Select columns list it.

Hidden or not in the set: rows have no icon. Thumbnails, icons and cards (plan 22) are not columns and stay as they are.

### 3.2 Existing sets

A set (shipped, yours, a pane's own columns) without an `icon` column gets one at the front, shown, when it is read:
by the host for the column sets (`ColumnSetsFile.Sets`), by the page for a pane's own columns (`paneColumns`, as `git`
is read as `scm`). So every pane looks as it did; the user moves or hides the column from then on. The shipped
`columnsets.json` gets it in every set.

### 3.3 A tree's structure

A tree's indent, its lines and its expander say where a row sits in the tree; they stay at the start of the first
column's cell, as plan 28 3.3 has them, so the columns stay in line from row to row. With Icon first (as every set will
have it, 3.2), a tree row is: indent, lines, expander, icon, then the other columns, as now. They stay at the front
whatever column is first; they do not go with the Name column.

### 3.4 Fitting and widths

Fitting (`fitViewColumns`) measures the Icon column as the icon's width; the marks counted for the first column are a
tree's structure only (3.3), no longer the icon. A narrow column first (Source control) fits its letters.

### 3.5 Colouring

The colouring place `icon` (plan 46 3.6: the background of the icon) is the Icon column's cell. A colouring for All
colours it as every other cell. With the Icon column hidden, a colouring for the icon has nothing to colour.

### 3.6 Tests

- In the page (Jint, `columns.js`): a set without `icon` gets it first; with it, not again; the cell of another first
  column has no icon; fitting a first column without the icon's width.
- `ColumnSetsFile`: a set read without `icon` has it first; one with it keeps its place.
- By hand: a list and a tree with Icon first, moved after Name, hidden; Source control first at two letters wide; a
  link's mark; colouring of the icon; Manage sets shows and sizes it.

## 4. Open questions

None.

## 5. Not used

## 6. As built

Built 2026-12-13 on branch `plan01-foundation`.

### 6.1 The column

`{ id: 'icon', title: 'Icon', kind: 'icon', width: 2 }` first in `OwnColumns`: 2 em, a choice (the 16 px icon and 4 px
either side at the default font). Its header cell is empty (tooltip Icon); a click on it sorts nothing; the Sort window
and the filter fields leave it out. Its cell (`.icon-cell`) centres the icon. Differs from 3.1: a link's mark is after
the name in the Name cell, wherever Name is, not in the Icon cell (the mark is the word "link", too wide for an icon's
cell); fitting counts it, and an archive's mark, in the Name column.

### 6.2 Old sets

The host puts `{ id: 'icon', width: 2 }` first in every set read without it (`ColumnSetsFile.Sets`), so the shipped
`columnsets.json` needed no change; the page does the same for a pane's own columns (`withIconColumn`, with
`git` to `scm`). A new set in Manage sets starts with Icon and Name.

### 6.3 A tree

Found in the app: with Icon first in a tree, the indent and expander (at the front, 3.3) pushed the icon out of a 2 em
cell. The first Icon column of a tree is drawn as wide as the deepest row shown needs (`treeLead`: indent, expander,
gap, then the icon), the same for every row, so the columns stay in line; the header follows when a deeper row shows.

### 6.4 Tests

`ColumnsTests.ASetWithoutTheIconColumnGetsItFirst` and the column set tests with Icon first. The full suite: 404 of 404
passed. Seen in a debug copy over CDP (a screenshot): a list with Icon, Source control and Name; a tree with its icons
after the expanders. Not checked by hand by the user.

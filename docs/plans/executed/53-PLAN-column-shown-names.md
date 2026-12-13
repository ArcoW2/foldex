# Plan 53: A column's name as shown, set per column of a set

Status: executed; see Status.

- 2026-12-13: draft.
- 2026-12-13: executed.

Builds on the column sets and Manage sets (`docs/plans/executed/28-PLAN-column-sets-window.md` 3.3: a column's two lines),
the header (`src/web/columns.js` `drawColumnHeader`), fitting (`fitViewColumns`, which measures the title) and the Sort
window. LexPen's column view (its CSV Columns pane) shows a file's own column names and has no name of its own per
column, so there is no model to follow.

## 1. What the plan is about

A column's header shows its own title: Source control, Date modified, a Windows property's long name. In a narrow
column that title is cut; the user wants to name it as it is to be shown, such as `scm` or `src` for Source control,
per column of a set.

## 2. The solution, in brief

Every column of a set gets a name as shown, which starts as the column's own title. In Manage sets it is a text box on
the column's first line, after the title, the boxes of all columns starting at the same place (after the longest
title). The header, fitting and the Sort window use it; where a column is chosen from all columns (Add a column,
Select columns, a filter line's field) its own title stays. Names need not be unique: boxes with the same name in a
set get a warning outline and a hint, nothing is refused. Emptied, a box goes back to the column's own title. Kept in
`columnsets.json` only when it differs from the title.

## Status

### Built

| Part | What | Reference |
|---|---|---|
| The name kept | `label` per column in a set and a pane's own columns; the host keeps it trimmed | 3.1; 6.1 |
| Manage sets | The box after the title, aligned after the longest title; the same name outlined with a hint | 3.2; 6.1 |
| Where it shows | Header, its tooltip, fitting, the Sort window, the status line's "Reading ..." | 3.3; 6.1 |
| Tests | The host keeps and cleans it; the same names found | 3.4; 6.2 |

### Not yet built

| Part | What | Waits for | Reference |
|---|---|---|---|

## 3. Details

### 3.1 The name kept

A column of a set (and of a pane's own columns, plan 11 3.2, a copy of a set's) gets `label`: the name as shown. Not
there: the column's own title (`columnInfo(id).title`). The host (`ColumnSetsFile.Sets`) keeps it as a string, trimmed,
and drops it when empty. The page writes it only when it differs from the own title, so a set does not change when
nothing was named, and a title Foldex changes later (as Git status became Source control) still reaches the columns
that were never named.

A column added to a set starts without one: it shows its own title.

### 3.2 Manage sets

On a column's first line (plan 28 3.3: grip, Shown, title, how wide shown now), a text box after the title, labelled
by its tooltip "Shown as: the name in the header; empty: its own title". The titles take the width of the longest
title of the set (they are laid out in a grid column of that width, not each as wide as its own text), so every box
starts at the same place. The box holds the name as shown: the own title when the column has no `label`. A change is
saved when the box is left or Enter is pressed, as the widths are; emptied, the `label` is taken away and the box shows
the own title again.

**The same name twice.** Columns of the set whose names as shown are the same (case not counting) get an outline in
the theme's warning colour on their boxes and a hint: "Also the name of <other column's own title>". Nothing is
refused: two columns may have the same name.

### 3.3 Where it shows

- The header: the cell's text is the name as shown; its tooltip the name, and the own title and id when they differ
  ("scm: Source control (scm)").
- Fitting (`fitViewColumns`): measures the name as shown, not the own title.
- The Sort window and the header's "Sort by" places: the name as shown, the own title after it in brackets when they
  differ.
- The status line's "Reading <columns> of n items to sort by it": the names as shown.
- Unchanged, the own title: Add a column..., Select columns (it lists every column there is), a filter line's field,
  Manage colouring's columns, the thumbnails' card lines.

### 3.4 Tests

- `ColumnSetsFile`: a `label` read, kept, trimmed; an empty one dropped; written back.
- In the page (Jint, `columns.js`): the header's text and tooltip with and without a label; fitting measures the label.
- Manage sets' same-name check (a function without DOM, tested under Jint): two columns with the same name, case not
  counting, found; a column without a label counts with its own title.
- By hand: the boxes aligned after the longest title; a name typed, the header changes; emptied, the own title back;
  the same name twice outlined, in every theme.

## 4. Open questions

None.

## 5. Not used

## 6. As built

Built 2026-12-13 on branch `plan01-foundation`.

### 6.1 What was built

`shownColumnName(col, titleOf)` and `shownNameClashes(columns, titleOf)` are in `filters.js`, the script without DOM that
both the window's page and Manage sets load (Manage sets has no `columns.js`). The titles in Manage sets take the width
of the longest one, measured with the list's font (`--cs-title-w`); the box saves on leaving it or Enter, and a name
emptied or equal to the own title takes the `label` away. The header's tooltip: "src: Source control (scm)". The Sort
window shows "src (Source control)".

### 6.2 Tests

`ColumnsTests.AColumnsNameAsShownIsKeptAndTheSameNameTwiceFound`; the full suite: 405 of 405 passed. Seen in a debug
copy over CDP (a screenshot of Manage sets): the boxes aligned after the titles, `src` for Source control. Not checked
by hand by the user.

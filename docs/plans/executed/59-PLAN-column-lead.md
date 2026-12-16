# Plan 59: What comes before a column, in a group or not

Status: executed; see Status.

- 2026-12-16: draft.
- 2026-12-16: executed.

Builds on the column groups (`docs/plans/executed/55-PLAN-tree-column.md` 3.2 to 3.4: a column in a group after another
has `between`, a space or a text, coloured plain, as the left part or as the right part) and on Manage columns
(`web/colsmanage.js`). LexPen has no columns of this kind.

## 1. What the plan is about

Only a column in a group, after another column of it, can have something before it. A column in no group, the first
column of a group and a group itself cannot: their value cannot be moved away from the cell's start, nor be preceded by
a text. Manage columns also threw away what came before a column when it left its group.

## 2. The solution, in brief

Every column but Tree, and every group, may have what comes before it: a space of a width or a text, coloured plain or
as the column. With nothing to its left (a column in no group, a group's first column, a group) it is the column's
lead: drawn at the start of its cell, never covered by the value; a right-aligned value stays where it is. The column's
title in the header moves over by the lead, as its values do. Manage columns shows it as Before (None, Space, Text) for a
lead and as Between, as before, in a group after another column; a column leaving its group keeps what came before it,
as its lead.

## Status

### Built

| Part | What | Reference |
|---|---|---|
| Kept | the host keeps `between` for every column but Tree and for groups; a column leaving a group keeps it | 3.1; 6 |
| Drawn | a lead at the start of the cell, the value after it; a group's lead before its columns; a group's first column's too | 3.2; 6 |
| Fit and header | Fit counts the lead; the header's title after it | 3.3; 6 |
| Manage columns | Before (None, Space, Text; Plain or As this column) for a lead, Between as before | 3.4; 6 |

### Not yet built

| Part | What | Waits for | Reference |
|---|---|---|---|

## 3. Details

### 3.1 The keys

The keys are plan 55's: `between` (`space` or `text`), `betweenSpace` (em, 0 to 5), `betweenText` (up to 20
characters), `betweenColour` (`plain`, `left`, `right`). They now belong to every column but Tree and to a group. In a
group after another column they mean what they meant; with nothing to the left, `left` has nothing to take its colour
from and is drawn plain, `right` is as the column (for a group: as its first column). Moving a column into a group
still gives it a space when it has nothing; moving it out leaves its keys alone, so what came between becomes its lead.

### 3.2 Drawing

A column with a lead is drawn as a group of that one column (`withLeadAsGroup`): the group's lead first, at its width
(a space) or as its text, then the column's own part, which takes the rest and is cut with "..." before it reaches the
lead. So a left-aligned value starts after the lead and a right-aligned one stays at the right edge, the lead never
covered. The cell keeps its left padding (`.lead-cell`). A group's lead comes before its first column, and a group's
first column's own lead after that.

### 3.3 Fit and the header

Fit adds the lead to what a column or group needs. The header's title starts after the lead (`--lead`, the left
padding of `.colcell`), so it stays above the values; a right-aligned title stays right.

### 3.4 Manage columns

For a column with nothing to its left, and for a group, the box is Before: None, Space or Text; None sits on the
second line, as Show when's Always. Its colour: Plain, or As this column (a group: As its first column). In a group
after another column the box is Between as plan 55 has it. Tree has none.

### 3.5 Tests

- Host: a group's lead, a lead on a column in no group (its space held to 5 em), a column whose group is not there
  keeping its lead, Tree losing one.
- Page (Jint): a column with a lead made into a group of it, its lead the group's; one without left as it is.
- By hand: a lead of a space and of a text on Size (right-aligned: the value does not move, the text stays clear of it)
  and on Name; a group with a lead; the header's titles over the values; a column moved out of a group keeping it.

## 4. Open questions

None.

## 5. Not used

## 6. As built

- Kept: `ColumnSetsFile` reads the keys for every column but Tree (groups too), and `WithTreeGroup` takes only `in`
  away from a column whose group is not there. `colsmanage.js` likewise (`normalGroups`, dragging out of a group, No
  group).
- Drawn: `columns.js` `BetweenKeys`, `betweenOf`, `betweenPx`, `rowsMeasure`, `withLeadAsGroup`; `groupLayout` takes the
  group's lead (and a lone column's left padding) off the width and gives each column's between part, the first's too;
  `groupCell` draws the group's lead, then each column's part before it. A lead or between part coloured as the column
  next to it is one shape with that column: no softened corners where they meet (`join-next`, `join-prev`). Both renders (tree and list, `app.js`) carry
  the keys into their slots and make a column with a lead a group of it. `app.css` `.lead-cell`.
- Fit and header: `fitViewColumns` counts the leads; `drawColumnHeader` sets `--lead` from the column's or group's lead
  and the group's first column's; `.colcell` pads by it.
- Manage columns: the Before/Between box as 3.4.
- Tests: `ColumnsTests.AColumnsLeadIsKeptAndDrawnAsAGroupOfIt` (host and page, as 3.5). Full suite 417 of 417 passed;
  Release build without errors.
- Not checked by hand yet: the drawing in a pane and in Manage columns (3.5, By hand).

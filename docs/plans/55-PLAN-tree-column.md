# Plan 55: The tree as a column of its own, and virtual columns that hold columns

Status: not started; see Status.

- 2026-12-13: draft.

Builds on the Icon column (`docs/plans/executed/54-PLAN-icon-column.md`: the icon a column of its own; a tree's
indent, lines and expander kept at the start of the first column, `TreeView.treeLead`), the tree in a list's columns
(`docs/plans/executed/18-PLAN-pane-content-and-shape.md` 3.3), the column sets (`docs/plans/executed/28-PLAN-column-sets-window.md`:
width, Fit, minimum, maximum, Give way), a column's name as shown (`docs/plans/executed/53-PLAN-column-shown-names.md`), the
choice group boxes (`docs/plans/51-PLAN-choice-group-boxes.md`) and colouring
(`docs/plans/executed/46-PLAN-colouring-sets.md` 3.6: the places a colouring is for). LexPen's lists have no columns of this
kind, so there is no model to follow.

## 1. What the plan is about

In a tree pane the tree's structure (each row's indent, its tree lines and its expander) is drawn at the start of the
first column's cell, whichever column that is. Since plan 54 that is the Icon column, so the lines and expanders and
the icon are pressed together in one cell, which looks cluttered, and the first column has to be as wide as the
deepest row plus the icon. The structure cannot be sized or coloured on its own.

Making the tree a column of its own alone does not do: the columns after it would start at one place in every row,
so the icons and names would no longer be indented by their depth, and the tree would not read as a tree.

## 2. The solution, in brief

The tree's structure becomes a column of Foldex's own, Tree, always shown in a tree pane and always at the start; its
cell holds the indent, the tree lines and the expander. A set can also hold virtual columns: a placeholder column, with
its own name, width, Fit, minimum, maximum and Give way, that holds other columns. Its columns are drawn one after the
other in its one cell, each with its own width, minimum and maximum, stretched or given way within the virtual
column's width as columns now are within the pane's; Tree in it takes each row's indent, so the columns after it
follow the tree. Between two columns in it comes a space or a text, coloured plain, as the left part or as the right
part; each column keeps its own colouring. A virtual column without columns is not drawn. Every set gets a virtual
column first holding Tree, Icon and Name, so a tree pane looks as now.

## Status

### Built

| Part | What | Reference |
|---|---|---|

### Not yet built

| Part | What | Waits for | Reference |
|---|---|---|---|
| The Tree column | `tree` in the catalogue, always shown and at the start; its cell draws the indent, lines and expander; no other cell does | -- | 3.1 |
| Virtual columns | A set's placeholder column holding columns; one cell, its columns one after the other; invisible when empty | Q2 | 3.2 |
| Widths inside | Each column its own width, minimum, maximum, stretched or given way within the virtual column; Tree the row's indent; the last one cut with an ellipsis | -- | 3.3 |
| Between | A space of a size, or a text; coloured plain, as the left part or as the right part | Q1 | 3.4 |
| Manage sets | Virtual columns as a tree: their columns under them; add, name, move columns in and out | Q3 | 3.5 |
| Existing sets | A virtual column first holding Tree, Icon and Name, so a tree looks as now | -- | 3.6 |
| Header, sorting, fitting | The virtual column's header; sorting by a column in it; Fit of the virtual column | -- | 3.7 |
| Colouring | Per column as now; the place `tree`; the between part; the sample in Manage colouring | -- | 3.8 |
| List panes | Tree left out; the virtual column draws the rest | -- | 3.9 |
| Tests | Old sets get the virtual column; widths inside; drawing and fitting | -- | 3.10 |

## 3. Details

### 3.1 The Tree column

`{ id: 'tree', title: 'Tree', kind: 'tree' }` in `OwnColumns`. Its header is empty, as Icon's; its tooltip "Tree". Its
cell holds what `TreeView.render` now puts at the start of the first column: the padding of the row's depth
(`8 + depth * 14` px), the expander (`twisty`, `+`/`-` or a chevron as `treeExpanders` says) and the tree lines
(`guideElements`), which are now placed against the row's left edge and move to the Tree part's left edge. A click on
the expander expands or collapses, as now; a click elsewhere in it selects the row, as in any cell. Not sortable, not a
field of a filter (it has no value).

Always shown and always at the start: the first column of the set, or the first column in the set's first column when
that is a virtual column. In Manage sets it has no grip, its Shown box checked and not changeable, no Remove and no
Show when; no column can be moved before it. Select columns shows it checked and not changeable; Add a column... does
not offer it. A set read with Tree elsewhere or hidden is made so again (3.6).

Every other column holds only its value.

### 3.2 Virtual columns

A virtual column is a column of a set with no value of its own, `{ id: 'v1', kind: 'virtual', columns: [...] }` (ids
`v1`, `v2`, ... per set), holding columns as the set holds them, each with its own settings. It has what every column
has except a value: a name as shown (plan 53; its header, 3.7), Shown, Show when (hiding it hides all it holds), width,
Fit, minimum, maximum, Give way, and to the other columns of the set it is one column (the pane's width given way among
them as now).

In a row it is one cell: its columns drawn one after the other, with the between part (3.4) before each but the first.
A column in it not shown in a pane (Shown off, its Show when filter not passing there, Tree in a list pane) is left out
with the between part before it. With no columns, or none shown, it is not drawn at all (no cell, no header, no width).

### 3.3 Widths inside a virtual column

Each column in a virtual column keeps its width, Fit, minimum, maximum and Give way, and they work within the virtual
column's width as columns now work within the pane's: the columns take their widths, and when the virtual column is
narrower or wider, Give way shrinks or stretches them between their minimum and maximum. Tree is the exception: in each
row it is as wide as that row's indent and expander, and the columns after it start where it ends, so deeper rows have
their icon and name further right, as now. A row whose columns do not fit cuts only the last column shown, with an
ellipsis (in a tree that is the name, as now); the columns before it are always whole.

### 3.4 Between

What comes between a column in a virtual column and the one before it, set on that column (`between`):

- A space: a width in em of the pane font (default 0.3 em [a choice, not measured: about the gap between the icon and
  the name now]).
- A text: drawn as typed, spaces kept (" - ", ": ").

And how it is coloured (`betweenColour`): Plain (the row's own look, no column colouring), As left part (the colouring
of the column before it: its background, and for a text its text colour) or As right part (of the column itself).
Default: Plain. Not shown for the first column in a virtual column, nor for columns outside one.

### 3.5 Manage sets

The columns of a set as a tree: a virtual column's line with its columns under it, indented, and an expander to fold
them. "Add a virtual column" makes an empty one after the column chosen. A column moves into a virtual column by the
arrows (down from the line above it goes in at the top, as in a tree) and by dragging onto it or among its columns; out
the same way. A virtual column's line has what a column's has (grip, Shown, name, width, Fit, minimum, maximum, Give
way, Show when) and Remove: its columns go back into the set where it stood. A column in a virtual column, not the
first, has Between and Colour between in a group box under it, as plan 51's choice groups.

### 3.6 Existing sets

As plan 54 3.2 did for Icon, once when read, in the host (`ColumnSetsFile.Sets`) and the page (`withIconColumn`'s
place, extended), for every set (shipped, yours, a pane's own columns in a layout) without `tree`:

- A virtual column is put first, shown, named as Name was shown, with Name's width, Fit, minimum, maximum and Give way.
- In it: Tree (Fit auto), Icon (a space of 0 em before nothing: it is the second, between 0 em), and Name (between: a
  space of the default) when Name directly followed Icon; else only Tree and Icon, Name staying where it was.

So a tree pane shows tree, icon and name as now, indented by depth; a list pane shows icon and name as now (Tree left
out). A set with Tree elsewhere or hidden: Tree moved to the start and shown.

### 3.7 Header, sorting and fitting

A virtual column has one header cell: its name as shown when it has one; without one, the shown names of its columns,
each at the start of its part and separated as the between parts are (Tree's and Icon's empty). A click on a column's
name in it sorts by that column; a click on the virtual column's own name sorts by the first sortable column in it. Its
tooltip names its columns. The Sort window, filters and the status line see each column in it as the column it is.

Fit auto of a virtual column measures its whole cell in every row shown (the deepest row's Tree part included), so in
a tree it widens as folders are expanded. `fitViewColumns` no longer widens a first Icon column by the tree's lead
(`columns.js`, the line that adds `treeLead` for `cols[0].id === 'icon'`).

### 3.8 Colouring

Each column in a virtual column is coloured as it is now (plan 46 3.6: the place of each column, and `icon`); the
between part as 3.4 says; the rest of the cell as the row. A colouring can be for the new place `tree`: its background,
and its text colour for the tree lines and the expanders [not yet checked: the lines may take a colour of their own
from `treeLinesIntensity`]. A virtual column is no place of its own. Manage colouring lists Tree among the places, and
its sample shows the first virtual column's parts as the set has them.

### 3.9 List panes

A list pane (files and folders of one folder) has no tree: Tree is left out of what it draws, of its fitting and of its
header; a virtual column holding it draws the rest. Thumbnails, icons and cards (plan 22) are not columns and stay as
they are.

### 3.10 Tests

- `ColumnSetsTests`: a set without `tree` gets a virtual column first with Tree, Icon and Name; one where Name does not
  follow Icon keeps Name where it was; a set with Tree keeps its virtual columns as they are; `kind: 'virtual'`,
  `columns`, `between`, `betweenColour` kept and cleaned by the host (a text of limited length [not yet chosen], a space
  within a range [not yet chosen], no virtual column in a virtual column); the old migrations (Icon, `git`) still hold.
- Jint (`columns.js`): widths inside a virtual column (Give way between minimum and maximum), a hidden column left out
  with its between part, an empty virtual column not drawn.
- In a debug copy: a tree pane with icons and names indented by depth, the lines and expanders in the Tree part; a text
  between two columns; each between colour; a list pane with the same set without Tree; Fit of a virtual column in a
  tree after expanding a deep folder.

## 4. Open questions

1. Between: a choice of Space (with a size) or Text, as 3.4 has it; or one text box only, where spaces are the space
   (no size in em)? Proposed: the choice, since a size in em also works for less than one space.
2. Can a virtual column hold a virtual column? Proposed: no, one level, which keeps Manage sets and the widths simple.
3. Its name in Manage sets and the menus: "virtual column", or "column group"? Proposed: "column group", the word a
   user would look for; "virtual column" stays the plan's word.

## 5. Not used

## 6. As built

# Plan 55: The tree as a column of its own, and column groups that hold columns

Status: executed.

- 2026-12-13: draft.
- 2026-12-13: partly executed: everything but the checks by hand.
- 2026-12-14: executed.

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
cell holds the indent, the tree lines and the expander. A set can also hold column groups: a placeholder column, with
its own name, width, Fit, minimum, maximum and Give way, that holds other columns. Its columns are drawn one after the
other in its one cell, each with its own width, minimum and maximum, stretched or given way within the column
group's width as columns now are within the pane's; Tree in it takes each row's indent, so the columns after it
follow the tree. Between two columns in it comes a space or a text, coloured plain, as the left part or as the right
part; each column keeps its own colouring. A column group without columns is not drawn. Every set gets a column
group first holding Tree, Icon and Name, so a tree pane looks as now.

## Status

### Built

| Part | What | Reference |
|---|---|---|
| The Tree column | `tree` in the catalogue, always shown and at the start; its cell draws the indent, lines and expander; no other cell does | 3.1; 6.1 |
| Column groups | A set's placeholder column holding columns (one level); one cell, its columns one after the other; invisible when empty | 3.2; 6.2 |
| Widths inside | Each column its own width, Give way within the group; Tree the row's indent; the last one the rest, cut with an ellipsis | 3.3; 6.2 |
| Between | Space (a size) or Text; coloured plain, as the left part or as the right part | 3.4; 6.2 |
| Manage sets | Groups as a tree: their columns under them, indented; a Group choice per column; Add a column group; Between in a box | 3.5; 6.3 |
| Existing sets | A group first holding Tree, Icon and Name (host and page) | 3.6; 6.4 |
| Header, sorting, fitting | A group's header (its name, else its columns' names, each a click to sort); Fit of a group | 3.7; 6.2 |
| Colouring | Per column as now; the place `tree` (its lines and expander too); the between part; the sample in Manage colouring | 3.8; 6.5 |
| List panes | Tree left out; the group draws the rest | 3.9; 6.2 |
| Tests | Host and page: old sets get the group; slots of a set; the column set tests with it | 3.10; 6.6 |
| Moving with Tree | The group with Tree moved, or a column put first: Tree joins what is first then | 6.2 |
| Checks by hand | A text between and each between colour (by the user) | 3.10; 6.6 |

### Not yet built

| Part | What | Waits for | Reference |
|---|---|---|---|

## 3. Details

### 3.1 The Tree column

`{ id: 'tree', title: 'Tree', kind: 'tree' }` in `OwnColumns`. Its header is empty, as Icon's; its tooltip "Tree". Its
cell holds what `TreeView.render` now puts at the start of the first column: the padding of the row's depth
(`8 + depth * 14` px), the expander (`twisty`, `+`/`-` or a chevron as `treeExpanders` says) and the tree lines
(`guideElements`), which are now placed against the row's left edge and move to the Tree part's left edge. A click on
the expander expands or collapses, as now; a click elsewhere in it selects the row, as in any cell. Not sortable, not a
field of a filter (it has no value).

Always shown and always at the start: the first column of the set, or the first column in the set's first column when
that is a column group. In Manage sets it has no grip, its Shown box checked and not changeable, no Remove and no
Show when; no column can be moved before it. Select columns shows it checked and not changeable; Add a column... does
not offer it. A set read with Tree elsewhere or hidden is made so again (3.6).

Every other column holds only its value.

### 3.2 Column groups

A column group is a column of a set with no value of its own, `{ id: 'g1', kind: 'group', columns: [...] }` (ids
`g1`, `g2`, ... per set), holding columns as the set holds them, each with its own settings. One level: a column group
holds no column group. It has what every column
has except a value: a name as shown (plan 53; its header, 3.7), Shown, Show when (hiding it hides all it holds), width,
Fit, minimum, maximum, Give way, and to the other columns of the set it is one column (the pane's width given way among
them as now).

In a row it is one cell: its columns drawn one after the other, with the between part (3.4) before each but the first.
A column in it not shown in a pane (Shown off, its Show when filter not passing there, Tree in a list pane) is left out
with the between part before it. With no columns, or none shown, it is not drawn at all (no cell, no header, no width).

### 3.3 Widths inside a column group

Each column in a column group keeps its width, Fit, minimum, maximum and Give way, and they work within the column
group's width as columns now work within the pane's: the columns take their widths, and when the column group is
narrower or wider, Give way shrinks or stretches them between their minimum and maximum. Tree is the exception: in each
row it is as wide as that row's indent and expander, and the columns after it start where it ends, so deeper rows have
their icon and name further right, as now. A row whose columns do not fit cuts only the last column shown, with an
ellipsis (in a tree that is the name, as now); the columns before it are always whole.

### 3.4 Between

What comes between a column in a column group and the one before it, set on that column (`between`), a choice of:

- Space: a width in em of the pane font (default 0.3 em [a choice, not measured: about the gap between the icon and
  the name now]).
- Text: drawn as typed, spaces kept (" - ", ": ").

And how it is coloured (`betweenColour`): Plain (the row's own look, no column colouring), As left part (the colouring
of the column before it: its background, and for a text its text colour) or As right part (of the column itself).
Default: Plain. Not shown for the first column in a column group, nor for columns outside one.

### 3.5 Manage sets

The columns of a set as a tree: a column group's line with its columns under it, indented, and an expander to fold
them. "Add a column group" makes an empty one after the column chosen. A column moves into a column group by the
arrows (down from the line above it goes in at the top, as in a tree) and by dragging onto it or among its columns; out
the same way. A column group's line has what a column's has (grip, Shown, name, width, Fit, minimum, maximum, Give
way, Show when) and Remove: its columns go back into the set where it stood. A column in a column group, not the
first, has Between and Colour between in a group box under it, as plan 51's choice groups.

### 3.6 Existing sets

As plan 54 3.2 did for Icon, once when read, in the host (`ColumnSetsFile.Sets`) and the page (`withIconColumn`'s
place, extended), for every set (shipped, yours, a pane's own columns in a layout) without `tree`:

- A column group is put first, shown, named as Name was shown, with Name's width, Fit, minimum, maximum and Give way.
- In it: Tree (Fit auto), Icon (a space of 0 em before nothing: it is the second, between 0 em), and Name (between: a
  space of the default) when Name directly followed Icon; else only Tree and Icon, Name staying where it was.

So a tree pane shows tree, icon and name as now, indented by depth; a list pane shows icon and name as now (Tree left
out). A set with Tree elsewhere or hidden: Tree moved to the start and shown.

### 3.7 Header, sorting and fitting

A column group has one header cell: its name as shown when it has one; without one, the shown names of its columns,
each at the start of its part and separated as the between parts are (Tree's and Icon's empty). A click on a column's
name in it sorts by that column; a click on the column group's own name sorts by the first sortable column in it. Its
tooltip names its columns. The Sort window, filters and the status line see each column in it as the column it is.

Fit auto of a column group measures its whole cell in every row shown (the deepest row's Tree part included), so in
a tree it widens as folders are expanded. `fitViewColumns` no longer widens a first Icon column by the tree's lead
(`columns.js`, the line that adds `treeLead` for `cols[0].id === 'icon'`).

### 3.8 Colouring

Each column in a column group is coloured as it is now (plan 46 3.6: the place of each column, and `icon`); the
between part as 3.4 says; the rest of the cell as the row. A colouring can be for the new place `tree`: its background,
and its text colour for the tree lines and the expanders [not yet checked: the lines may take a colour of their own
from `treeLinesIntensity`]. A column group is no place of its own. Manage colouring lists Tree among the places, and
its sample shows the first column group's parts as the set has them.

### 3.9 List panes

A list pane (files and folders of one folder) has no tree: Tree is left out of what it draws, of its fitting and of its
header; a column group holding it draws the rest. Thumbnails, icons and cards (plan 22) are not columns and stay as
they are.

### 3.10 Tests

- `ColumnSetsTests`: a set without `tree` gets a column group first with Tree, Icon and Name; one where Name does not
  follow Icon keeps Name where it was; a set with Tree keeps its column groups as they are; `kind: 'group'`,
  `columns`, `between`, `betweenColour` kept and cleaned by the host (a text of limited length [not yet chosen], a space
  within a range [not yet chosen], no column group in a column group); the old migrations (Icon, `git`) still hold.
- Jint (`columns.js`): widths inside a column group (Give way between minimum and maximum), a hidden column left out
  with its between part, an empty column group not drawn.
- In a debug copy: a tree pane with icons and names indented by depth, the lines and expanders in the Tree part; a text
  between two columns; each between colour; a list pane with the same set without Tree; Fit of a column group in a
  tree after expanding a deep folder.

## 4. Open questions

None.

## 5. Not used

## 6. As built

Built 2026-12-13 on branch `plan01-foundation`.

### 6.1 The Tree column

`{ id: 'tree', title: 'Tree', kind: 'tree', width: 3 }` first in `OwnColumns` (columns.js). Its cell (`TreeView.render`,
`fill`): the class `tree-cell`, the depth's padding, the expander; in a group as wide as `treePartPx(depth)` (8 + 14
a level + 12 + 6). The tree lines are put in its cell (still placed against the row, which they reach since Tree is at
its start), so a colouring for Tree colours them (app.css: the lines and the expander in its text colour). Not in the
filter fields, not in the Sort window, not in Add a column...; Select columns cannot hide it; the header shows no
title for it; a drag of the column or group holding it in a pane's header does nothing and no column goes before it.

### 6.2 Column groups, drawing and the header

Kept flat, not nested as 3.2 had it: the group is an entry `{ id: 'groupN', kind: 'group', ... }` and its columns stay
in the set's list with `in: 'groupN'` (and `between`, `betweenSpace` or `betweenText`, `betweenColour`). Every reader of a
set's columns (values to read, Show when, the source control letters, Sort, filters) goes on seeing each column as it
is; only drawing works on slots (`shownSlots`: the shown columns not in a group, and each shown group with its shown
columns; `viewSlots` leaves Tree out of a list). Widths (`shownWidths`), Give way (a group holding Name gives way last
as Name does), the header, moving and resizing work on slots. A group's cell (`groupCell`): its columns as cells
without padding (`.part`), widths from `groupLayout` (the columns before the last at their widths, Give way applied
against the group's width less the deepest Tree part, the between parts and the last column's minimum), the last one
the rest (`.last-part`, cut with "..."), the between parts as spans. Header: the group's name as shown, else its
columns' names each in a `.colpart` span; a click on one sorts by it, elsewhere by the group's first column with a
value. Fit of a group: the widest row of the whole cell. A drag moves the group with its columns.

Moving with Tree at the start (`placeColumn`, asked for after the build): Tree alone at the start stays there; a column
dropped before it goes right after it. Tree in the first group: that group can be dragged elsewhere too, and a column or
group can be dropped first; either way Tree leaves its group (an empty one goes) and joins what is first then: as the
first column of a group, or with a plain column in a new group (that column's width, Fit, minimum, maximum, Give way
and name as shown). The column after Tree there gets the Between that the column after Tree had in the old group.
Tree itself is not dragged in a pane's header.

A column's name as shown counts only outside a group: a group's header shows the group's own name as shown (none when
it holds only Tree and Icon), never its columns' names, and a click on it sorts by its first column with a value.

### 6.3 Manage sets

A column dragged by its grip goes into the group it is dropped in: among a group's columns (or right after its line
when it has columns), that group; at a group's end (after its last column, or right after the line of an empty group)
the mouse decides: more than 20 px into the list (the indent of a group's columns), into the group; further left,
after it, in none; anywhere else, none. The drop line shows which (indented or not), also where the column is now
when the drop changes its group (a column right under a group is dragged a little right to go in, left to go out). Tree
has a grip too, for its two places only: dropped before everything it is the set's first column, in no group; dropped
right under the first column group's line, that group's first column; anywhere else no line and nothing happens. Each column has one grip at its left as high as all its lines. Every column
(not Tree, not a group) also has a Group choice (No group, or a group by its name as shown, else "Column group N"):
chosen, it goes at the end of that group; No group, right after it. The arrows move as before; after every change
`normalGroups` puts each group's columns right after it and Tree at the start. A column in a group has no box for its
name as shown ("in a group: the name of the group counts"), and the same-name outline looks only at the groups and the
columns outside a group. A group's line: Shown, its name, width, Fit, minimum, maximum, Give way, Show when; no
sort. Its columns are indented with a line at their left. A column in a group, not the first, has a box Between (Space
or Text) with the size or the text and colour (Plain, As left part, As right part). Remove on a group leaves its
columns in no group; Tree and Name cannot be removed. Add a column group puts an empty one after the column chosen (or
its group).

Asked for during the build: Copy from... (after Add a column...): a menu of the other sets (and the pane's own columns
when the window was opened from a pane), then the window of Add a column... titled "Copy from <set>" listing that set's
columns (a group as "<name> (column group)"; not Tree); the ones chosen are copied with their settings to the end, one
already in the set has its settings replaced (and stays in its group here), a group comes with its columns under an id
of its own when the set has that id. A click on a column's grip chooses that column and gives the list the keyboard
(with a Show when to draw, once let go, since drawing anew would end a drag). A column (or a group with its columns) dragged onto
another set at the left, or onto the pane's own columns, is copied into it as Copy from copies (the set lit while over
it; the same column there gets the copied settings); checked in a debug copy with CDP mouse events: Attributes dragged
onto Music was added, Size dragged onto Music took Generic's width.

### 6.4 Existing sets

Host (`ColumnSetsFile.WithTreeGroup`, run by `Sets` for every set read or written) and page (`withTreeGroup`, for a
pane's own columns), the same way. Differs from 3.6: Name gets a space of 0 em before it, not the default, since the
Icon column's own width (2 em) already leaves room after the icon; so a tree looks as before. The host also drops `in`
naming a group that is not there, and a group in a group; it keeps a text between of up to 20 characters and a space up
to 5 em (choices, not measured). The group takes Name's name as shown ("Name" when it had none) and Name loses its own (a
column's name in a group counts nowhere); a group without a name holding Name, made by an earlier build, is named
Name when read.

### 6.5 Colouring

The place `tree` in Manage colouring's places (first) and its sample (a small expander before the icon); filters do
not offer Tree as a field. The between part takes the colouring of the column before or after it, or none.

### 6.6 Tests

`ColumnsTests.ColumnGroupsDrawTheirShownColumnsAndTreeStaysAtTheStart` (slots, a hidden column left out, a group with
none shown left out, Tree left out of a list, the page's migration, Tree put back first). The column set tests now
expect the group first. The full suite passes. In a debug copy (scratch data): a tree pane with icons and names
indented by depth under one header Name, its lines and expanders as before; a list pane with icon and name under Name;
Manage sets showing the group with Tree, Icon and Name under it and Between for Icon and Name, one grip per column;
Size dragged (CDP mouse events) among the group's columns went into it, dragged to the end out of it. Checked by hand
by the user: a text between and the between colours. `ColumnsTests.MovingTheGroupWithTreeOrPuttingAColumnFirstKeepsTreeAtTheStart`:
the group with Tree moved to the end, another group put first, a plain column put first, and Tree alone.


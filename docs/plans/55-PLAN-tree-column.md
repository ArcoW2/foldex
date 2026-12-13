# Plan 55: The tree as a column of its own, and columns stuck together

Status: not started; see Status.

- 2026-12-13: draft.

Builds on the Icon column (`docs/plans/executed/54-PLAN-icon-column.md`: the icon a column of its own; a tree's
indent, lines and expander kept at the start of the first column, `TreeView.treeLead`), the tree in a list's columns
(`docs/plans/executed/18-PLAN-pane-content-and-shape.md` 3.3), the column sets (`docs/plans/executed/28-PLAN-column-sets-window.md`),
a column's name as shown (`docs/plans/executed/53-PLAN-column-shown-names.md`), the choice group boxes
(`docs/plans/51-PLAN-choice-group-boxes.md`: options that hold only for one value of another field, in a group box
headed by that field) and colouring (`docs/plans/executed/46-PLAN-colouring-sets.md` 3.6: the places a colouring is for).
LexPen's lists have no columns of this kind, so there is no model to follow.

## 1. What the plan is about

In a tree pane the tree's structure (each row's indent, its tree lines and its expander) is drawn at the start of the
first column's cell, whichever column that is. Since plan 54 that is the Icon column, so the lines and expanders and
the icon are pressed together in one cell, which looks cluttered, and the first column has to be as wide as the
deepest row plus the icon. The structure cannot be sized or coloured on its own.

Making the tree a column of its own alone does not do: the columns after it would start at one place in every row,
so the icons and names would no longer be indented by their depth, and the tree would not read as a tree.

## 2. The solution, in brief

The tree's structure becomes a column of Foldex's own, Tree, always the first column and always shown in a tree pane;
its cell holds the indent, the tree lines and the expander. Any column can also be stuck to the column before it:
stuck columns are drawn one after the other in one cell, each as wide as its value, so in a tree the icon and the
name stuck to Tree follow each row's indent. What comes between two stuck columns is a space of a set size or a text
(such as " - " or ": "). Each stuck part keeps its own colouring; the part between is coloured plain, as the part
left of it or as the part right of it. These options show only when "Stick to prior column" is checked. Every set
gets Tree first, with Icon and Name stuck to it where they follow it, so a tree pane looks as now.

## Status

### Built

| Part | What | Reference |
|---|---|---|

### Not yet built

| Part | What | Waits for | Reference |
|---|---|---|---|
| The Tree column | `tree` in the catalogue, always first and shown; its cell draws the indent, lines and expander; no other cell does | -- | 3.1 |
| Stick to prior column | A column's option; stuck columns drawn in one cell, each part as wide as its value, the between part after its prior | Q1; Q2 | 3.2 |
| Between | A space of a size, or a text; coloured plain, as the left part or as the right part | Q3 | 3.3 |
| Manage sets | Stick to prior column per column (not the first); its options in a group box shown only when checked | -- | 3.4 |
| Existing sets | Tree added first; Icon stuck to Tree and Name to Icon where they follow, so a tree looks as now | -- | 3.5 |
| Width, header, fitting | A group of stuck columns as one column for width, Fit and Give way; its header the parts' shown names | Q1; Q2 | 3.6 |
| Colouring | Per part as now; the place `tree`; the between part; the sample in Manage colouring | -- | 3.7 |
| List panes | Tree left out; a column stuck to a column not shown starts its own group | -- | 3.8 |
| Tests | Old sets get Tree and the sticking; a set with them keeps them; drawing and fitting of a group | -- | 3.9 |

## 3. Details

### 3.1 The Tree column

`{ id: 'tree', title: 'Tree', kind: 'tree' }` in `OwnColumns`. Its header is empty, as Icon's; its tooltip "Tree". Its
cell holds what `TreeView.render` now puts at the start of the first column: the padding of the row's depth
(`8 + depth * 14` px), the expander (`twisty`, `+`/`-` or a chevron as `treeExpanders` says) and the tree lines
(`guideElements`), which are now placed against the row's left edge and move to the Tree cell's left edge. A click on
the expander expands or collapses, as now; a click elsewhere in the cell selects the row, as in any cell. Not
sortable (a click on it in the header does nothing; the Sort window leaves it out), not a field of a filter (it has no
value).

Always first and always shown: a tree cannot be hidden in a tree pane. In Manage sets it is the first line of every
set, with width, Fit, minimum, maximum, Give way and its name as shown, but no grip, its Shown box checked and not
changeable, no Remove, no Show when and no Stick to prior column (there is none before it); no column can be moved
before it (the up arrow and a drop stop below it). Select columns shows it checked and not changeable; Add a column...
does not offer it (every set has it). A set read with Tree elsewhere or hidden is made so again (3.5).

Every other column holds only its value, as every column does.

### 3.2 Stick to prior column

A column's option, `stick` (off by default; not for the first column, so never for Tree). A run of columns each stuck
to the one before forms a group: one cell in the row, in which the parts are drawn one after the other, each as wide
as its value in that row (the Tree part as wide as that row's indent and expander, the Icon part the icon, Name the
name), with the between part (3.3) after each part but the last. So in a tree, Icon and Name stuck to Tree start
where that row's tree part ends: deeper rows have their icon and name further right, as now.

A part not shown in a pane (Shown off, its Show when filter not passing there, Tree in a list pane) is left out with
the between part before it; the part after it then sticks to the part before that, or starts the group when there is
none.

A part longer than the room left in the group is cut at the group's right edge [the last part only, with an ellipsis,
or whichever part reaches the edge: Q1].

### 3.3 Between

What comes between a stuck column and the part before it, set on the stuck column (`between`):

- A space: a width in em of the pane font (default 0.3 em [a choice, not measured: about the gap between the icon and
  the name now]).
- A text: drawn as typed, spaces kept (" - ", ": ").

And how it is coloured (`betweenColour`): Plain (the row's own look, no column colouring), As left part (the colouring
of the part before it: its background, and for a text its text colour) or As right part (of the stuck column itself).
Default: Plain.

### 3.4 Manage sets

On every column line but Tree's: a box "Stick to prior column". Checked, a group box appears under it as plan 51's
choice groups do, headed by that box, with Between (Space or Text, and the size or the text) and Colour between (Plain,
As left part, As right part); unchecked, none of these show. The sets list and the columns keep their order; the lines
of a group may be drawn with a mark that they are joined [not yet decided how: a bracket at the left of the stuck
lines, or an indent].

### 3.5 Existing sets

As plan 54 3.2 did for Icon, once when read, in the host (`ColumnSetsFile.Sets`) and the page (`withIconColumn`'s
place, extended), for every set (shipped, yours, a pane's own columns in a layout):

- Without `tree`: it is put first, shown, Fit auto. With it elsewhere or hidden: moved first and shown.
- Icon directly after Tree and not stuck: stuck to it (a space of 0 em). Name directly after Icon and not stuck: stuck
  to it (a space of the default). Done only when the set gets Tree, so a user's later choice stays.

So a tree pane shows tree, icon and name as now, indented by depth; a list pane shows icon and name as now (Tree left
out, Icon starts the group).

### 3.6 Width, header and fitting

A group is one column to the header and to the width: one header cell, one width, one Fit, minimum, maximum and Give
way [which part's settings these are: Q2]. Fit auto measures the whole group in every row shown (the deepest row's
tree part included), so a tree's group widens as folders are expanded.

The header cell shows the shown names (plan 53) of the parts that have one, each with the between text when that is a
text, else a space; Tree's and Icon's are empty. A click on a part's name in it sorts by that part; its tooltip names
the parts. The Sort window, filters and the status line see each part as the column it is.

`fitViewColumns` no longer widens a first Icon column by the tree's lead (`columns.js`, the line that adds `treeLead`
for `cols[0].id === 'icon'`); the group's fitting replaces it.

### 3.7 Colouring

Each part is coloured as its column is now (plan 46 3.6: the place of each column, and `icon`); the between part as
3.3 says. A colouring can be for the new place `tree`: its background, and its text colour for the tree lines and the
expanders [not yet checked: the lines may take a colour of their own from `treeLinesIntensity`]. Manage colouring
lists Tree among the places, and its sample shows a tree part, the icon and the name stuck as the set has them.

### 3.8 List panes

A list pane (files and folders of one folder) has no tree: Tree is left out of what it draws, of its fitting and of
its header. A column stuck to Tree then starts the group (3.2). Thumbnails, icons and cards (plan 22) are not columns
and stay as they are.

### 3.9 Tests

- `ColumnSetsTests`: a set without `tree` gets it first, Icon stuck to it, Name to Icon; a set with Tree keeps its
  sticking as it is; `stick`, `between` and `betweenColour` kept and cleaned by the host (a text of limited length
  [not yet chosen], a space within a range [not yet chosen]); the old migrations (Icon, `git`) still hold.
- Jint (`columns.js`): the groups of a set (runs of stuck columns), a hidden part left out with its between part, a
  part stuck to a column not shown starting the group.
- In a debug copy: a tree pane with icons and names indented by depth, the lines and expanders in the Tree part; a
  text between two stuck columns; each between colour; a list pane with the same set without Tree; fitting a group in
  a tree after expanding a deep folder.

## 4. Open questions

1. A part longer than the room left in its group: cut only the last part (with an ellipsis), the parts before it
   always whole; or cut whichever part reaches the group's right edge? Proposed: the parts before the last always
   whole, the last cut with an ellipsis (in a tree that is the name, as now).
2. A group's width, Fit, minimum, maximum and Give way: those of its first column (the others' unused while stuck and
   greyed in Manage sets), or each part's width as a fixed slot inside the group? Fixed slots would line the names up
   again, so proposed: the first column's settings for the whole group.
3. Between: a choice of Space (with a size) or Text, as 3.3 has it; or one text box only, where spaces are the space
   (no size in em)? Proposed: the choice, since a size in em also works for less than one space.

## 5. Not used

## 6. As built

# Plan 28: Manage column sets: a clear window, sorting on several columns, Fit per column

Status: executed; see Status and 6 (As built).

- 2026-11-15: draft.
- 2026-11-16: executed.

Builds on plan 11 (columns and column sets, executed) and plan 14 (Manage column sets as a pane page, stage 4). The
number in the file name is the priority; rename to reorder.

## 1. What this is about

Manage column sets (a pane page since plan 14 stage 4) is hard to use. Its buttons are the browser's own, not the
theme's. The sets are a row of buttons, not a list, and cannot be put in another order. What belongs to the set
chosen is not marked as such: no label, no line between the sets and their settings. Each column has Up, Down and
Remove buttons on its own line, which takes room and is not how other Foldex lists (Manage the bookmarks) move
entries. A set sorts on one column only. "Fit by themselves" is one switch for the whole set, and its meaning is not
clear: it fits every column after every listing. There is no way to say per column whether and how it fits, nor how
narrow or wide it may become. A set has no columns kept ready but not shown. Floating, the window opens too narrow
for what it shows.

## 2. The solution, in brief

### 2.1 The column sets window

The window gets two parts side by side, split by a line that can be dragged. At the left, the sets as a list in the
look of Manage the bookmarks: a row per set, a grip per row to drag it to another place, a narrow strip with an arrow
up and an arrow down at the left of the list, and the buttons (New, Rename, Duplicate, Delete, Reset) under it. The
order of the sets is kept and used in every list of sets. At the right, under a label naming the set chosen,
everything of that set: its columns as a list in the same look (strip with arrows, a grip per row, Remove and Add a
column under it), each column on two lines. The first line has its title, whether it is shown, its width and its sort
cell; a set sorts on several columns in order. The second line has its Fit mode (never, manual, auto-enlarge,
auto-shrink, auto-both) with a minimum and an optional maximum width in em, which also hold when the column is
resized by hand. All buttons are the theme's. Floating, the window opens wide enough to show both parts without
scrolling sideways; where they do not fit side by side, the sets' part comes first and the set chosen under it.

### 2.2 Sorting and columns from a pane's header

In a list's header a sorted column shows its arrow, and its number when more than one column sorts. A click on a
title sorts by it or turns it the other way, without undoing a sort of several columns. Ctrl+click on a title opens
the Sort window, the column added at the end of the sort when it is not in it yet (else the sort stays as it is); the
window shows the whole order to drag, turn and remove. The header's right-click menu, as xplorer2's,
holds Select columns..., two lists with arrow buttons between them: the columns not shown at the left (the set's
only, or with its filter off every column there is) and the "Selected" ones at the right; a column of the set comes
with the set's settings for it. The menu also has the fits and the sets. Ctrl+R fits the columns whose Fit says so, Ctrl+Shift+R every column.

## Status

### Built

| Part | What | Reference |
|---|---|---|
| Theme buttons | every button of the page in the theme's look | 3.1; 6 |
| Two parts | sets left, the set chosen right, a draggable line between, a label naming the set; wide enough when floating; stacked (sets first) when narrow | 3.1; 6 |
| The sets' list | rows, grip, arrow strip, buttons under it; the order kept and used in every list of sets | 3.2; 6 |
| The columns' list | two lines per column (shown or not), grip, arrow strip, Remove and Add under it; any column first, Name too | 3.3; 6 |
| Sort on several columns | the sort cells in the editor; the lists sort that way | 3.4; 6 |
| The header's sort | numbers beside the arrows; click, Ctrl+click; the Sort window; the sort columns' background (a setting) | 3.4; 3.5; 6 |
| Column text | every column's text the same colour, the name's too; the sort columns their own | 3.4; 6 |
| Fit per column | never, manual, auto-enlarge, auto-shrink, auto-both; minimum and maximum, also when resizing by hand; Ctrl+R and Ctrl+Shift+R | 3.6; 6 |
| Columns not shown | a set's columns kept but not shown; Select columns... (not shown left, "Selected" right, arrows, the set's filter), in the pane only; More columns goes | 3.7; 6 |
| The header's menu | Select columns..., the fits, the sets, Columns... for a pane's own columns | 3.8; 6 |
| Host | columnsets.json: the sets' order, a sort of several columns, per column shown, Fit and its limits; older files read | 3.9; 6 |

### Not yet built

## 3. Details

### 3.1 The window

- Its page is `columnsets.html` / `colsmanage.js` (plan 14 6.6); docked or floating as now.
- Buttons in the theme's look, as Manage the bookmarks' (the `ask-buttons` look and the `bm-arrows` strip of
  app.css); now they are the browser's because the page's buttons sit outside the classes that style them.
- Two parts side by side: the sets' list at the left, the set chosen at the right. Between them a line that can be
  dragged to give one part more room; where it is, is kept with the pane (as the bookmarks' column widths are). Above
  the right part a label: "Set: <name>" (with "(changed)" or "(yours)" as the list shows it).
- Floating, it opens wide enough for both parts and the columns' two lines without scrolling sideways (the first time;
  after that as its window was).
- Where the two parts do not fit side by side (a narrow docked pane, a floating window made narrow), they are stacked:
  first the whole sets' part (the list and its buttons), under it the whole part of the set chosen (its label, its
  columns and their buttons). The line between them is then not shown; it comes back once both fit side by side.
- LexPen has no window like this one; the list look (rows, grip, arrow strip) is Foldex's own, from Manage the
  bookmarks (plan 26 3.3, plan 27 3.4).

### 3.2 The sets' list

- A row per set: its name, "(changed)" for a shipped set you changed, "(yours)" for one of yours. The chosen row is
  selected, as in the bookmarks' list; Up and Down move the selection; a click selects.
- A grip per row: dragged, the set goes between two other rows. The strip at the left of the list holds an arrow up
  and an arrow down: they move the selected set one place.
- Under the list: New... (an empty set with the Name column, its name asked), Rename..., Duplicate..., Delete...,
  Reset (a changed shipped set back as shipped). Duplicate asks the name of the copy, as now.
- The order is kept (3.9) and is the order of every list of sets: the header's menu and Manage's
  list. It decides nothing else (not which set is offered first when a pane's columns are saved as a set).

### 3.3 The columns' list

- A row per column, two lines:
  - first line: the grip, the title (its id as a tip), Shown (a check: off keeps the column in the set without
    showing it, 3.7), its width, its sort cell (3.4);
  - second line: Fit (3.6), its minimum and its maximum width (the maximum may be empty).
- Widths, minimum and maximum are in em of the pane font, so they follow the font size. That is said where they are
  entered: each box has `em` after it, and its tip says "em: the width of the pane font's letter M; the column grows
  and shrinks with the font size".
- The strip at the left holds an arrow up and an arrow down: they move the selected column one place. The grip drags
  a column to another place. Every column can go anywhere, the Name column too (e.g. the Git status first); the Name
  column cannot be hidden or removed. Dragging a title in a list's header moves a column the same way, Name included.
- What marks the item stays at the left of the row, whichever column is first: in a tree its structure (its indent
  per level, its lines and expanders, plan 18 3.3), then the item's icon and a link's mark; in a list the icon and the
  link's mark. They are drawn at the start of the first column's cell, before that column's value, so the columns
  stay in line from row to row (the indent differs per level; drawn before the cells it would shift every column).
  With the Git status first, a tree's row is: indent, lines, expander, icon, link mark, the Git status, ..., the name;
  a list's: icon, link mark, the Git status, ..., the name. Fitting the first column counts what is drawn before its
  value, as fitting the Name column does now.
- Fitting the columns to the pane still makes the Name column give way first, wherever it is. The code now takes the
  first column as the Name column (app.js: a list's and a tree's rows, fitting; columns.js moveColumn keeps it first):
  each of those goes by the column's id instead, except what marks the item, which stays with the first column.
- Under the list: Remove (the selected column) and Add a column... (Foldex's own columns and Windows' properties, as
  now).

### 3.4 Sorting on several columns

- A sort is a list of columns, each ascending or descending. A list sorts by the first, then by the second where the
  first is equal, and so on; by name last. Folders stay first, empty values last, as now (plan 11 3.4).
- In the editor, the sort cell of a column, clicked: none, then ascending, then descending, then none again. A sorted
  column shows its place in the sort (1, 2, 3, ...) beside its direction. A column turned on becomes the last of the
  sort; one turned off leaves, and the ones after it move up.
- In a list's header, a sorted column shows its arrow; beside it its place in the sort (1, 2, ...), only when more
  than one column sorts. The title keeps clear of them, also when it is right-aligned.
- Every column's text has the same colour, the name's too (Settings, Columns: Columns), so no column is made to look
  more important than another; the columns sorted on have theirs (Sort columns).
- The columns sorted on have a background of their own (Settings, Contents, Columns): Sort columns background, a
  slider from 0 to 50 %, and Sort columns background: own colour (Use this colour; off: the theme's text colour). It lies over what the
  row shows (its stripe, the selection, the focus, the hover), which shows through, blended with it.
- A click on a title:
  - the sort is of one column (or none): sort by this column alone; when it is that column already, the other way
    (as now);
  - the sort is of several columns and this one is in it: only this column turns the other way; the order stays;
  - the sort is of several columns and this one is not in it: the Sort window opens (3.5) with this column added at
    the bottom, so a click does not undo a sort of several columns.
- Ctrl+click on a title opens the Sort window (3.5). A column not in the sort is added at its end, ascending; a column
  already in it leaves the sort as it is.
- The sort is kept as a list in the set and in a pane's own columns (3.9); a sort of one column as written before is
  read as a list of one.

### 3.5 The Sort window

- The whole order of a pane's sort, a line per column in its order: a grip to drag the line to another place, one
  icon button that shows the direction (ascending or descending) and turns it on a click, and a Remove button. The
  column the window was opened from is added at the bottom when it is not in the sort yet.
- When the last line is removed, a line "Name, ascending" takes its place: a list always sorts on something.
- Two buttons under the lines; each changes the pane's sort and closes the window:
  - As the set: the sort of the set the pane uses, as the set has it (the column the window was opened from is not
    added). Only when the pane uses a set; without one the button is not there.
  - Remove all: every line goes, so the sort is "Name, ascending".
- What is changed applies to the pane at once (as Select columns does, 3.7).
- Opened by Ctrl+click on a title, and by a click on a title not in a sort of several columns (3.4); not from the
  right-click, which is the header's menu (3.8). What it can be: a modal floating window (plan 14 3.7); it opens under
  the title it came from.

### 3.6 Fit per column

- Each column has a Fit mode:
  - never: its width changes only when you resize it;
  - manual: fitted to its values when you ask (Ctrl+R);
  - auto-enlarge: made wider as soon as a value shown is wider than the column;
  - auto-shrink: made narrower when every value is narrower than the column;
  - auto-both: both.
- Each column has a minimum width and an optional maximum width. Fitting never goes outside them, and neither does
  resizing it by hand in the header.
- Ctrl+R (Fit columns) fits every column whose Fit is manual or auto-*; when every column is never, it fits the Name
  column. Ctrl+Shift+R (Fit all columns) fits every column, whatever its Fit, each within its minimum and maximum.
- **Give way**, per column: a weight (a whole number, 1 or more), for when the columns are too wide for the pane.
  Those with a weight narrow together, each by a share of what is too much in proportion to 1 / its weight: the
  higher the weight, the less it narrows (1 narrows ten times as much as 10). Each stops at its minimum, and what it
  would have given goes to the others. Then the Name column, when it has no weight, down to 8 em; a column without a
  weight keeps its width; what still does not fit scrolls. Only as drawn (columns.js giveWayWidths): each column keeps
  its own width, so it is whole again as the pane grows. It works for every column with a weight, whatever its Fit, at
  every resize of the pane, after fitting too; a column being dragged does not give way meanwhile.
- What "fitted" measures is as now (plan 11 3.4): the title and the values of the items listed; values of Windows'
  properties count once they are read (they are read for the rows in view), so an auto column can widen as they come.
- Defaults: a new column, and a column of a set or pane written before, is never, the Name column manual. The set's
  "Fit by themselves" (every column fitted after every listing) goes; a set or pane that had it on gets auto-both for
  all its columns.

### 3.7 Columns not shown

- A column of a set can be kept in it but not shown (Shown off, 3.3): it has its width, Fit, limits and place in the
  set, but a pane using the set does not show it.
- The header's right-click menu has Select columns...: a window with two lists side by side. At the left the columns
  not shown in the pane, at the right, under the label "Selected", the columns shown, in their order in the pane.
  Between them an arrow right button (the columns selected at the left are shown) and an arrow left button (the
  columns selected at the right are hidden; not the Name column).
- Above the left list a filter, a check with the set's name ("Columns of set <name>"), on when the window opens: the
  left list then has only the set's columns that are not shown. Turned off, it has every column there is that is not
  shown: Foldex's own and every property Windows has for columns, with a search box (as More columns has now). A pane
  that uses no set has no filter: the left list has every column.
- A column of the set, shown, comes at its place in the set with the set's settings for it (width, Fit, limits); a
  column from outside the set comes at the end with the defaults (3.6). What is changed applies to the pane at once.
- Showing or hiding a column here, in a pane with its own columns or a set chosen for this pane only, changes that
  pane only; the set stays as it is until Update set, so other panes using the set do not change. In a pane showing a
  folder's set (Manage sets' folders), a change of its columns (shown, hidden, moved, widths) is saved into that set at
  once, so every folder with it shows it and it is there after a restart; the sort chosen in the pane stays the
  pane's.
- Select columns replaces More columns (columns.js moreColumns, its dialog page's moreColumnsHere): with its filter
  off it adds any column More columns could, so More columns goes, from the menu and the code.
- What can be: a modal floating window (plan 14 3.7).

### 3.8 The header's right-click menu

- As xplorer2's (its menu has Select columns, Autosize columns, Fit columns, Details from filter, Programmable...,
  Column sets with Add current, Organize and the sets): Select columns... (3.7), Fit columns
  (Ctrl+R), Fit all columns (Ctrl+Shift+R), Column sets (Save as new set..., Update set, Manage sets..., and the sets
  in their order, the one used checked), Columns... (this editor's right part for a pane's own columns, when the pane
  uses no set), and the folder's set as now (Use for this folder, Back to generic).
- Where Foldex differs from xplorer2: Details from filter and Programmable... are not in the menu, as Foldex has
  neither feature (programmable columns are not built, xplorer2-features "Programmable columns"); they come with those
  features, if ever.
- The right-click on a title opens this menu, as anywhere in the header; the Sort window is opened by Ctrl+click
  (3.5).

### 3.9 The host

- `ColumnSetsFile.cs` keeps, besides what it keeps now: the order of the sets (shipped and yours together), a sort of
  several columns ([{ id, desc }, ...]), and per column whether it is shown, its fit mode, minimum and maximum. A file
  written before is read as it was meant: one sort column as a list of one, every column shown, `fit: true` as 3.6
  says, the sets in their old order.
- A pane's own columns (kept with the layout) get the same per column fields and the sort list.

### 3.10 Tests

- Unit: ColumnSetsFile reads an old file (one sort, fit true) into the new form; writes and reads the order, the sort
  list and the per column fields (shown among them). The comparer sorts by two columns (equal first values ordered by
  the second), folders first, empty last. Fitting keeps a column inside its minimum and maximum; auto-enlarge only
  widens, auto-shrink only narrows; Ctrl+R with every column never fits Name only.
- In the test copy: the page's buttons in the theme; the sets' list moved by grip and by the arrows, the order seen in
  the header's menu after; a set chosen and its label; a column moved, removed, added and hidden; two sort columns set
  (1 and 2) and a list in a folder sorted that way, the header showing 1 and 2; a click on a sorted title turning only
  that column; a click on another title opening the Sort window with it at the bottom; Ctrl+click opening the Sort
  window, adding a column not in the sort and leaving the sort as it is for one in it;
  the Sort window's grip, direction button and Remove, the last line removed giving "Name, ascending"; As the set
  (the set's sort back, the window closed; not there for a pane without a set) and Remove all ("Name, ascending", the
  window closed); Select
  columns...: a hidden column of the set moved right (shown with the set's width) and back left, the filter off and a
  Windows property found by the search and shown at the end; a column with auto-enlarge widening when a wider name is listed;
  a minimum holding when the column is dragged narrower; floating at its first width with nothing scrolling sideways;
  made narrow (docked and floating): the sets' part whole above the set chosen, no splitter;
  the splitter dragged and kept after a restart.

## 4. Open questions

None.

## 6. As built

- Host (ColumnSetsFile.cs): a column keeps `width`, `min`, `max`, `hidden` and `fit`; a set's `sort` is a list; your
  file has `order`, the names of all sets in your order (written with `columnSetsSave` and `order`; your sets written
  without one keep it). A set written before is read as 3.9 says. The shipped columnsets.json's header says the form.
- The page (columns.js): `normalColumns` makes a set's or a pane's columns this form (a pane's own columns once, when
  first used); `sortComparer` sorts by a list; `fittedWidths` is the rule of 3.6, `fitViewColumns` measures a list or a
  tree for it; `sortAfterClick` is the rule of a click on a title. A list and a tree draw only the shown columns; the
  first column's cell holds the item's marks (a tree's indent and expander, the icon, a link's mark when the name is
  elsewhere) before its value; the name's cell is wherever the Name column is. The header finds its column by its id
  when used (the view's columns can be taken again from the window's layout after it was drawn).
- Auto Fit runs after a listing, items coming in or changing, values of Windows' properties read, the pane resized, and
  a tree's rows changing (once per frame).
- Keys: Ctrl+R stays `columns.fitName` and Ctrl+Shift+R `columns.fit` (ids kept, so keys.json and ribbon.json written
  before still work); their titles are Fit columns and Fit all columns. The ribbon's button is Fit all columns.
- The Sort window and Select columns are modal floating windows (dialogpage.js `sortHere`, `selectColumnsHere`). The
  Sort window opens where the other modal floating windows open, not under the title clicked: the host's `dialogOpen`
  takes no place `[not yet built]`. More columns is gone (columns.js `moreColumns`, dialogpage.js `moreColumnsHere`).
- The Manage window (columnsets.html, colsmanage.js): a pane opened with Columns... is the first row of the sets'
  list, "This pane's columns", chosen; its changes go to that pane (`setOwnColumns`, run in its page). The line
  between the parts is kept with the Manage pane in the layout (`split`). Stacked below 720 px of width. Floating, it
  first opens 980 x 620.
- Settings: Sort columns background (0 to 50 %, default 6) and Sort columns background: own colour (Settings' new kind 'colour': Use this
  colour on or off, and a colour box), a tint over the cell that the row's own background shows through; the cells are
  as high as the row, so the tint is one block. Columns (otherColumnsIntensity, default 160) and Sort columns
  (sortColumnIntensity, default 200) now cover every column, the name's too; before, the name had the full text colour.
- Tested: `dotnet test` (231 passed; new: the host's new fields and order, old files, sorting on two columns, fitting
  per Fit, a click on a title). In the test copy, through the debugging port (the list's page's own mouse): a click on
  Size sorting ascending and again descending; Ctrl+click on Type opening the Sort window with Size and Type; its
  direction button; Remove all (the sort gone, the window closed); two sorts shown as 1 and 2 in the header; a click on
  a title outside them opening the Sort window with it added; As the set (the set's sort back, the window closed);
  Size dragged before Name, its cell holding the icon; Ctrl+R fitting only the name, Ctrl+Shift+R every column; a
  minimum of 9 em holding when dragged 180 px narrower; auto-enlarge widening the name when a long name came in (6 to
  29.4 em); Select columns: a hidden column of a set shown with the set's width, the filter off and Authors found and
  shown, Size hidden in the pane only, Name not hideable; Manage: floating 966 x 583 with both parts and nothing
  sideways, its buttons in the theme, Generic moved down twice (the window's sets in that order), a column's Fit and
  two sort cells written to the set, Columns... with the pane's own columns, a width changed there reaching the pane,
  the window made 520 px wide by Windows (stacked, sets first, no line, nothing sideways), the line dragged 120 px and
  kept after a restart; screenshots of the header (arrows and numbers clear of right-aligned titles) and of the sort
  columns' background in grey and in a colour of one's own.
- Not checked: a tree with its columns moved (the Name elsewhere) and Columns... for a tree; the Sort window and Select
  columns opened from a floating list; dragging a set by its grip (the arrows were used): `[not yet checked]`.
- Select columns has Up and Down beside its Selected list, in a small border (Alt+Up / Alt+Down there too): the columns
  chosen at the right move together among the shown ones, the pane changing at once (`columns.js moveShownColumns`,
  test `ColumnsTests.ShownColumnsMovedUpAndDownTogether`). Name can be chosen there to be moved; it still cannot be
  hidden.
- A pane showing a folder's set saves a change of its columns into that set (`ListView.columnsChanged`: `saveMine`
  with the set's own sort; not for a set put there for this pane only, `from`); before, such a change lasted only until
  the pane went elsewhere or Foldex was closed. Fitting on load (`autoFit`) is no change and saves nothing. Not checked
  in the app by hand yet.

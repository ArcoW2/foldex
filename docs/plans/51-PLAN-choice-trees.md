# Plan 51: Fields that apply only for a value of another field shown under it as a tree; one way to drag rows

Status: partly executed; see Status.

- 2026-12-13: draft.
- 2026-12-13: partly executed: a group box for Show when, built with plan 50.
- 2026-12-13: partly executed: the drop line in Manage sets, built with plan 55.

Builds on Show when in Manage sets (`docs/plans/executed/50-PLAN-source-control-column.md` 3.4: the combo box Always or
Filter, with the filter's lines under it) and on Before and Between in Manage sets
(`docs/plans/executed/59-PLAN-column-lead.md` 3.4). LexPen has no such tree of fields (its settings' `st-legend` is a row
of layer buttons, not this), so there is no model to follow; the tree's lines are the folder tree's.

## 1. What the plan is about

In several windows some fields apply only while another field has a certain value: a combo box's choice (the search
window's Into, the mode of Multi-rename, the condition of a filter line, Show when, Before and Between), a check (the
search window's Only the start of a file, Merge's header). Each window shows this its own way: rows that appear under
the field, a group box headed by the field, fields greyed out while they do not apply. Nothing shows which fields
belong to which field, and a group box does not say it clearly either.

## 2. The solution, in brief

One rule and one shared piece. Fields that apply only for a value of another field are its children, and so are
labels that show something of its value: on lines of their own they come under it, indented, joined to it by tree
lines as the folder tree draws them; on the field's own line they come after it, without a tree. While they do not apply they are not shown, the tree's lines neither, rather
than greyed. A field that applies whatever another field's value is independent of it: a row of its own, never in a
tree. A field that another field greys out (Fuzzy while Regular expression is on) is no child of it and stays as it
is. Plan 50's Show when and plan 59's Before and Between, now group boxes, become such trees, and every window listed
here follows the rule; what the fields do stays as it is. A second global change: every list whose rows are dragged
into another order shows, while dragging, a line where the row would be dropped (indented where it would go into a
group), scrolls near its edges, and has one grip per row as high as the row; one shared piece for all of them.

## Status

### Built

| Part | What | Reference |
|---|---|---|
| Drop line: Manage sets | The line where a dragged set or column would go, indented into a column group; scrolling near the edges; one grip per column | 3.11; 6.2 |
| Already as the rule | Settings' Date format, Manage colouring's Text and Background, a bookmark's Icon: their fields on the field's line, shown only when they apply | 3.6; 3.7; 3.8 |

### Not yet built

| Part | What | Waits for | Reference |
|---|---|---|---|
| Choice tree | `choicegroup.js` draws the field and its children as a tree, in place of the group box; the splitter for a list kept | -- | 3.1; 6.1 |
| Show when, Before, Between | Manage sets' boxes become trees | Choice tree | 3.2 |
| Search: Additional rules | The set's lines in short as the combo box's children in the tree; the splitter | Choice tree | 3.3 |
| Search: Into | Clear the scrap first after Into, shown only for a scrap | -- | 3.3 |
| Search: Only the start of a file | Its KB after it, shown only while checked | -- | 3.3 |
| Multi-rename: Mode | The mode's rows as its children | Choice tree | 3.4 |
| Filter line: Condition | The condition's rows as its children | Choice tree | 3.5 |
| Merge: Header | The template and its tokens as the check's children, shown only while checked | Choice tree | 3.9 |
| Drop line everywhere | The shared piece; Manage bookmarks, Macros, the Sort window, the bars and ribbon in their change mode, every other list dragged into order | Drop line: Manage sets | 3.11 |
| Tests | Per window by hand; the pages load the script | all above | 3.10 |

## 3. Details

### 3.1 The rule and the choice tree

**The rule.**

- A field whose value decides whether other fields apply (a combo box, a check) has those fields as its children,
  shown only while they apply. Not applying, they are not shown: not greyed, and their tree's lines go with them.
- Children on lines of their own: under the field, indented one step (the folder tree's indent), each line joined to
  the field by the tree's lines (a line down from under the field, a branch to each child, the last one ending it),
  drawn as the folder tree draws them (`--line`: the settings treeLines and treeLinesIntensity, the theme's colour).
- Children on the field's own line (a box after a check, a button after a radio button): after it on that line, no
  tree.
- A label or text that shows something of another field's value (what it holds, a hint, an example) is a child of
  it too, by the same rules: on lines of its own under it in the tree, on its line after it without a tree.
- A field that applies whatever another field's value is independent of it, even with the same topic: a row of its
  own, never a child. Merge's Line break and Header both apply to the text; Line break is no child of Header.
- A field that another field greys out (disables) rather than brings is no child of it, and stays greyed as it is:
  a field that greys a field in its own tree would read oddly. So the search's Fuzzy (greyed while Regular expression
  is on), the search's text options (greyed while Containing text is empty) and Select columns' search box (hidden
  while Columns of set is checked) stay as they are, rows of their own.
- Fields greyed for another reason (no text typed, a file that is not text, an operation running) stay as they are,
  children or not.

**The choice tree** is the shared function of `src/web/choicegroup.js`, loaded by every page that has one: given the
field (with its label as the window has it now), the children it brings for its value now (none, or the rows), and
whether they are a list:

- **No children**: the row, the label and the field, as now.
- **Children**: the row, then the children's rows under it, indented, with the tree's lines; each child's own look as
  the window has its rows (`.fl-row`, `cs-caption`, ...). A child may have children of its own (a filter line's
  condition inside Show when): a tree inside a tree, one more step in.
- **Changing the value**: the children of the new value, or none. The field stays where it is and keeps the focus, so
  a keyboard user goes on where they were (Up and Down through a combo box's choices, Space on a check).
- **A list** (filter lines; only then): the list's rows in the tree take the room the window gives and scroll; under
  them, indented as they are, a splitter (`.splitter.splitter-row`) that makes the room higher or lower. Its height is
  kept per place (a key the page gives: Manage sets per set and column) in the window's own state, as plan 50 has it.
  Without a list no splitter.

No new window: the tree is part of the window it is in. The windows keep what they can be (plan 14 3.7).

### 3.2 Manage sets: Show when, Before and Between

- **Show when** (plan 50 3.4): Always: the row. Filter: the row, then as its children the filter's lines, buttons and
  editor; a list, so the splitter; its height kept per set and column.
- **Before and Between** (plan 59 3.4): None: the row. Space or Text: the row, then as its children the space's width
  or the text, and its colour.

### 3.3 The search window

`find.js`:

- **Into**: New scrap: the row alone. A scrap: Clear the scrap first after Into on its line, shown (it is greyed for
  New scrap now, `syncClear`).
- **Only the start of a file**: its KB box after it on its line, shown only while it is checked (greyed while
  unchecked now). The check itself stays greyed while no text is typed, as now (another reason, 3.1); then its KB
  goes with it.
- **Additional rules**: the combo box None or a kept filter set. A set: the set's lines in short, read-only, as its
  children in the tree (labels that show what the set holds, 3.1); a list, so the splitter, its height kept per window
  (not per set). None: the row alone.
- Fuzzy, the text options: as now (3.1).

### 3.4 Multi-rename: Mode

`renamedialog.js`: the mode's rows (pattern, part, replace, replace all, date, counter; which per mode as `update`
shows them now) are its children. A mode with no rows of its own: the row alone.

### 3.5 A filter line's condition

`filterlines.js` `conditionRows`: the Condition combo box with what the condition needs as its children (Text; Value;
From and To; Day), for every kind; has a value and has no value need nothing: the row alone. It is shared, so Manage
filters, Manage colouring and Show when get it at once; in Show when it is a tree inside a tree (3.1).

### 3.6 Settings: Date format

`settings.js`, kind `dateFormat`: Your own... shows its format box and example on the field's line; the others hide
them. Already as the rule: nothing changes.

### 3.7 Manage colouring: Text and Background

`colouringpane.js` `picker`: the colour's fields (swatch, own colour, intensity, Corners) are on the field's line,
shown only for the choice that has them. Already as the rule: nothing changes.

### 3.8 A bookmark's icon

`bookmarks.js`: Icon is three radio buttons on one line; Custom shows Change icon on that line (`showIcon`). Already
as the rule: nothing changes.

### 3.9 Merge: the header

`merge.js`: the check Header, and as its children the template and its tokens, shown only while it is checked (greyed
while unchecked now). Line break is not a child: it applies whatever the header (3.1). The check and the template stay
greyed while a file is not text or the merge runs, as now (another reason).

### 3.10 Tests

- `WebFilesTests` as it is: `choicegroup.js` parses, and no name it declares at the top clashes with another script of
  a page that loads it.
- By hand, per window of 3.2 to 3.9: a value without children is the row alone; one with children shows them, on its
  line or in the tree; changing it by mouse and by keyboard (focus kept, Up and Down or Space go on); the splitter only
  for a list, its height kept after closing and opening the window; the tree's lines with treeLines dotted, solid and
  none, in every theme; nothing greyed any more because another field's value brings it.

### 3.11 Dragging rows into another order

Everywhere a list's rows are moved by dragging (a grip, or the row itself), the same behaviour, from one shared script
(`src/web/dragrows.js`, loaded by every page with such a list; Manage sets' `dragRow` becomes it):

- **One grip per row**, at its left, as high as the row however many lines it has.
- **While dragging**: the row dragged marked (dashed outline), and a line in the accent colour between the rows where
  it would be dropped (before the row whose middle is below the mouse; after the last one below them); none where it
  is now. Where the drop would put it into a group (a column group, a quick access folder, a bookmark folder), the line
  is indented as the group's rows are.
- **Near the list's top or bottom edge** the list scrolls, so a row can be dragged to a place out of view.
- Escape cancels the drag.

The lists [not yet checked whether more]: Manage sets (sets, columns), Manage bookmarks (its rows and folders),
Macros, the Sort window (its lines), Manage colouring (the colourings of a set), Manage filters (the sets, the lines of
a filter), the bars and the ribbon in their change mode (buttons in a bar; plan 10's and 19's look of where a button
goes stays theirs when it is not a list of rows).

## 4. Open questions

None.

## 5. Not used

## 6. As built

### 6.1 The group box (2026-12-13, with plan 50)

`src/web/choicegroup.js` `choiceGroup(label, field, fields, list)` is built as a group box, not yet the tree of 3.1: a row,
or a `fieldset` whose `legend` holds the label and the field; with `list`, a splitter under it that reports the new
height (`resized`), which the page keeps (Manage sets: per set and column, with its pane). Its look in `app.css`
(`.cg-*`), which every dialog page loads. Focus: Manage sets draws its rows anew after a change, so it focuses the new
combo box itself. Show when and, with plan 59, Before and Between use it.

### 6.2 The drop line in Manage sets (2026-12-13, with plan 55)

`colsmanage.js` `dragRow(e, list, k, moved, indent)`: while dragging a line (`.drop-line`, app.css; the list
`position: relative`) between the rows where the row would go, hidden where it is now, at 22 px when `indent(to)` says
it would go into a column group (the same rule the drop applies); every 40 ms within 24 px of the list's top or bottom
the list scrolls 12 px (choices, not measured). One grip per column as high as its lines (`.cs-colrow > .bm-handle`).
Not yet the shared script of 3.11; no Escape yet. Checked in a debug copy with CDP mouse events: Name dragged above
Icon showed the line indented between Tree and Icon and was dropped there.

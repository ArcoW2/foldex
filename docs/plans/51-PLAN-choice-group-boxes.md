# Plan 51: Fields that apply only for a value of another field go in a group box headed by that field; one way to drag rows

Status: partly executed; see Status.

- 2026-12-13: draft.
- 2026-12-13: partly executed: the choice group and Show when, built with plan 50.
- 2026-12-13: partly executed: the drop line in Manage sets, built with plan 55.

Builds on the look plan 50 gives Show when in Manage sets (`docs/plans/executed/50-PLAN-source-control-column.md` 3.4: the combo box
Always or Filter; Filter draws a group box whose header is that combo box, with a splitter under it). This plan makes
that look one piece of code and gives it to the other windows where a field's value decides whether other fields apply. LexPen
has no such group box (its settings' `st-legend` is a row of layer buttons, not this), so there is no model to follow.

## 1. What the plan is about

In several windows some fields apply only while another field has a certain value: a combo box's choice (the search
window's Additional rules and Into, the mode of Multi-rename, the condition of a filter line, the date format in
Settings, the colours of a colouring), a check (the search window's Only the start of a file, Merge's header) or a
radio button (a bookmark's own icon). Each window shows this its own way: rows that appear under the field, a box
beside it, fields greyed out while they do not apply. Nothing shows which fields belong to which value. Plan 50 sets
the look the user wants for this; every such place should look the same.

## 2. The solution, in brief

One rule and one shared piece, the choice group. Fields that apply only while another field (a combo box, a check, a
radio button) has a certain value go in a group box whose header is that field itself, moved in; the box is there only
while they apply. Otherwise the field is a plain row, as now. Fields that can be edited whatever that field's value
are not in a group. A splitter under the box, to size it, only when the box holds a list; its height is kept in the
window's own state. Plan 50's Show when is built with it, and every window listed here moves to it; what the fields do
stays as it is. A second global change: every list whose rows are dragged into another order shows, while dragging, a
line where the row would be dropped (indented where it would go into a group), scrolls near its edges, and has one
grip per row as high as the row; one shared piece for all of them.

## Status

### Built

| Part | What | Reference |
|---|---|---|
| Choice group | `choicegroup.js`: the row, the group box headed by the field, the splitter for a list, the height kept by the page | 3.1; plan 50 6.3 |
| Show when (plan 50) | Built with the choice group | 3.2; plan 50 6.3 |
| Drop line: Manage sets | The line where a dragged set or column would go, indented into a column group; scrolling near the edges; one grip per column | 3.11; 6.2 |

### Not yet built

| Part | What | Waits for | Reference |
|---|---|---|---|
| Search: Additional rules | A filter set: its lines in the box, a splitter | Choice group | 3.3 |
| Search: Into | A scrap: Clear the scrap first in the box | Choice group | 3.3 |
| Search: Only the start of a file | Checked: its KB in the box | Choice group | 3.3 |
| Multi-rename: Mode | The mode's fields in the box | Choice group | 3.4 |
| Filter line: Condition | The condition's fields (text, value, from and to, day) in the box | Choice group | 3.5 |
| Settings: Date format | Your own: the format and its example in the box | Choice group | 3.6 |
| Colouring: Text, Background | The colour's fields (swatch, own colour, intensity) in the box | Choice group | 3.7 |
| Bookmark: Icon | Custom: Change icon in the box | Choice group | 3.8 |
| Merge: Header | Checked: the template and its tokens in the box | Choice group | 3.9 |
| Drop line everywhere | The shared piece; Manage bookmarks, Macros, the Sort window, the bars and ribbon in their change mode, every other list dragged into order | Drop line: Manage sets | 3.11 |
| Tests | Per window by hand; the pages load the script | all above | 3.10 |

## 3. Details

### 3.1 The rule and the choice group

**The rule.** A field whose value decides whether other fields apply (a combo box, a check, a set of radio buttons)
heads a group box with those fields, shown only while they apply. A field that applies whatever the value is not in
the group, even when it sits near it. A field greyed out today because another field's value makes it not apply is
in such a group instead: it is not shown while it does not apply, rather than shown greyed. Fields greyed for another
reason (no text typed, a file that is not text, an operation running) stay as they are.

**The choice group** is a function in a new shared script, `src/web/choicegroup.js`, loaded by every page that has one:
`index.html`, `view.html` and `dialog.html` (they load `find.js`, `renamedialog.js`, `merge.js`, `bookmarks.js`),
`columnsets.html`, `filters.html` and `colouring.html` (`filterlines.js`), `settings.html`. Given the heading field (with its label as
the window has it now), per value the fields it brings (none, or a function that makes them), and whether those
fields are a list:

- **No fields for the value it has**: a row, the label and the field, the row's look in that window as now.
- **Fields**: an HTML `fieldset` under where the row was, the width of the row. Its `legend` is the label and the same
  field, moved in (not a copy: one field, so its value, its focus and its keyboard use stay one): a combo box, a check
  with its label, or the radio buttons of the choice. Inside, the fields for that value, laid out as the window lays out
  its rows (`.fl-row`, `cs-caption`, ...).
- **Changing the value** in the header: the box gets the new value's fields, or goes and the row comes back. The field
  keeps the focus through the move, so a keyboard user goes on where they were (Up and Down through a combo box's
  choices, Space on a check).
- **A list** (filter lines; only then): under the box a splitter, the width of the box (the look of the panes'
  splitters, `.splitter.splitter-row`, in the dialog pages' own CSS). Dragging it makes the box higher or lower; the
  list inside takes the room and scrolls. Without a kept height the box fits its fields. The height is kept per place
  (a key the page gives: the window, and what the box is for, such as the set and column in Manage sets) in the
  window's own state, as its size is [not yet checked where each of these windows keeps its state; a window that keeps
  none keeps the height for as long as it is open]. Not kept in the data the window edits: it is how the window looks.
  A box without a list has no splitter and fits its fields.
- The box's look: the theme's border colour, the dialog's radius and spacing, the header in the window's text font;
  drawn in `dialog.css` so every dialog page has the same.

No new window: the group box is part of the window it is in. The windows keep what they can be (plan 14 3.7).

### 3.2 Show when (plan 50)

Plan 50 3.4's Show when is the first user: Always: a row; Filter: the box with the filter's lines, buttons and editor, a
list, its height kept per set and column. Plan 50 builds its box with this code rather than its own.

### 3.3 The search window

`find.js`:

- **Additional rules**: the combo box None or a kept filter set (plan 20 3.2), its lines in short under it
  (`.find-rules`). None: a row. A set: the box, its header "Additional rules [set]", inside the set's lines in short
  (read-only: they are edited in Manage filters, as now). A list: the splitter, the height kept per window (not per
  set).
- **Into**: New scrap: a row. A scrap: the box with Clear the scrap first (now greyed for New scrap, `syncClear`).
- **Only the start of a file**: a check; checked: the box with the KB box (now greyed while unchecked). The check
  itself stays greyed while no text is typed, as now (another reason, 3.1).

### 3.4 Multi-rename: Mode

`renamedialog.js`: the mode's rows (pattern, part, replace, replace all, date, counter; which per mode as `update`
shows them now) go into the box, its header "Mode [mode]". A mode with no rows of its own: a row. No list: no
splitter.

### 3.5 A filter line's condition

`filterlines.js` `conditionRows`: the Condition combo box heads a box with what the condition needs (Text; Value; From
and to; Day), for every kind; has a value and has no value need nothing: a row. No list: no splitter. It is
shared, so Manage filters, Manage colouring and plan 50's Show when box get it at once; in plan 50 that is a box inside
a box (the line editor inside the Show when box), drawn the same, without a second splitter.

### 3.6 Settings: Date format

`settings.js`, kind `dateFormat`: System and the formats given: a row; Your own...: the box, its header "Date format
[Your own...]", inside the format box and its example.

### 3.7 Manage colouring: Text and Background

`colouringpane.js` `picker`: none: a row; a named colour: the box with the swatch and the intensity; its own: the box
with the colour, the swatch and the intensity. Two per colouring (Text, Background), so the editor grows by two boxes
when both are set.

### 3.8 A bookmark's icon

`bookmarks.js`, the bookmark dialog: Icon is three radio buttons (plain, the folder's own, custom). Plain and the
folder's own: a row with the icon shown. Custom: the box, its header the three radio buttons, inside the icon and
Change icon (now hidden unless custom, `showIcon`).

### 3.9 Merge: the header

`merge.js`: the check Header; checked: the box with the template and its tokens (now greyed while unchecked). Line
break is not in it: it applies whatever the header. All of them stay greyed while a file is not text or the merge
runs, as now (another reason, 3.1).

### 3.10 Tests

- `WebFilesTests` as it is: `choicegroup.js` parses, and no name it declares at the top clashes with another script of
  a page that loads it.
- By hand, per window of 3.2 to 3.9: a value without fields is a row; one with fields the box headed by the field;
  changing it in the header, by mouse and by keyboard (focus kept, Up and Down or Space go on); the splitter only where
  there is a list, its height kept after closing and opening the window; nothing greyed any more for a value of another
  field; every theme (the border and the header readable).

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

1. **Fields that apply while a field is off or empty.** The rule puts fields in a box shown while a field has a value.
   Some apply the other way round: the search's Fuzzy applies only while Regular expression is off (greyed while on);
   Select columns' search box only while "Columns of set" is off (hidden while on); the search's text options (case,
   whole word, Normal, Verbatim, Regular expression, Known files, All files, Only the start of a file) only while
   Containing text has text (greyed while empty). A box shown while a check is off, or while a text box is not empty,
   reads oddly and would make the window jump as you type. Leave these as they are, or a box for them too?

## 5. Not used

## 6. As built

### 6.1 The choice group (2026-12-13, with plan 50)

`src/web/choicegroup.js` `choiceGroup(label, field, fields, list)`: a row, or a `fieldset` whose `legend` holds the label
and the field; with `list`, a splitter under it that reports the new height (`resized`), which the page keeps (Manage
sets: per set and column, with its pane). Its look in `app.css` (`.cg-*`), which every dialog page loads, not
`dialog.css`. Focus: Manage sets draws its rows anew after a change, so it focuses the new combo box itself.

### 6.2 The drop line in Manage sets (2026-12-13, with plan 55)

`colsmanage.js` `dragRow(e, list, k, moved, indent)`: while dragging a line (`.drop-line`, app.css; the list
`position: relative`) between the rows where the row would go, hidden where it is now, at 22 px when `indent(to)` says
it would go into a column group (the same rule the drop applies); every 40 ms within 24 px of the list's top or bottom
the list scrolls 12 px (choices, not measured). One grip per column as high as its lines (`.cs-colrow > .bm-handle`).
Not yet the shared script of 3.11; no Escape yet. Checked in a debug copy with CDP mouse events: Name dragged above
Icon showed the line indented between Tree and Icon and was dropped there.

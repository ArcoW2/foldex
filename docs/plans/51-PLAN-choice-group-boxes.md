# Plan 51: A choice that brings more fields draws them in a group box headed by the choice

Status: not started; see Status.

- 2026-12-13: draft.

Builds on the look plan 50 gives Show when in Manage sets (`docs/plans/50-PLAN-source-control-column.md` 3.4: the combo box
Always or Filter; Filter draws a group box whose header is that combo box, with a splitter under it). This plan makes
that look one piece of code and gives it to the other windows where a choice in a combo box brings more fields. LexPen
has no such group box (its settings' `st-legend` is a row of layer buttons, not this), so there is no model to follow.

## 1. What the plan is about

In several windows a combo box decides which fields come under it: the search window's Additional rules, the mode of
Multi-rename, the condition of a filter line, the date format in Settings, the colours of a colouring. Each shows the
extra fields its own way: rows that appear under the combo box, a text box beside it, read-only lines below it. Nothing
shows which fields belong to which choice, and a window changes shape in a different way in each place. Plan 50 sets
the look the user wants for this; these windows should look the same.

## 2. The solution, in brief

One shared piece, the choice group: a label and a combo box. While the choice chosen has no fields of its own it is a
plain row, as now. When it has, a group box is drawn under where the row was; its header is the label and the combo box
itself, moved into it, and the fields of that choice are inside it. Where the fields are a list that can grow (filter
lines), a splitter under the box sizes it, and its height is kept in the window's own state. Plan 50's Show when is
built with it, and the windows above move to it; their fields and what they do stay as they are.

## Status

### Built

| Part | What | Reference |
|---|---|---|

### Not yet built

| Part | What | Waits for | Reference |
|---|---|---|---|
| Choice group | `choicegroup.js`: the row, the group box with the combo box as its header, the splitter, the height kept | -- | 3.1 |
| Show when (plan 50) | Built with the choice group | Choice group; plan 50 | 3.2 |
| Search: Additional rules | None: a row; a filter set: its lines in the box, a splitter | Choice group | 3.3 |
| Multi-rename: Mode | The mode's fields in the box | Choice group | 3.4 |
| Filter line: Condition | The condition's fields (text, value, from and to, day) in the box | Choice group | 3.5 |
| Settings: Date format | Your own: the format and its example in the box | Choice group; open question 1 | 3.6 |
| Colouring: Text, Background | The colour's own fields (swatch, own colour, intensity) in the box | Choice group; open question 1 | 3.7 |
| Tests | Per window by hand; the pages load the script | all above | 3.8 |

## 3. Details

### 3.1 The choice group

A function in a new shared script, `src/web/choicegroup.js`, loaded by every page that has one: `index.html`,
`view.html` and `dialog.html` (they load `find.js` and `renamedialog.js`), `columnsets.html`, `filters.html` and
`colouring.html` (`filterlines.js`), `settings.html`. Given the label, the combo box (its options and what a
change does, as the page has it now), and per choice the fields it brings (none, or a function that makes them), and
whether those fields are a growing list:

- **No fields for the choice chosen**: a row, the label and the combo box, the row's look in that window as now.
- **Fields**: an HTML `fieldset` under where the row was, the width of the row. Its `legend` is the label and the same
  combo box, moved in (not a copy: one combo box, so its value, its focus and its keyboard use stay one). Inside, the
  fields of the choice, laid out as the window lays out its rows (`.fl-row`, `cs-caption`, ...).
- **Changing the choice** in the header: the box gets the new choice's fields, or goes and the row comes back. The
  combo box keeps the focus through the move, so a keyboard user goes on where they were (Up and Down through the
  choices go on working while the box comes and goes).
- **A growing list** (filter lines): under the box a splitter, the width of the box (the look of the panes' splitters,
  `.splitter.splitter-row`, in the dialog pages' own CSS). Dragging it makes the box higher or lower; the list inside
  takes the room and scrolls. Without a kept height the box fits its fields. The height is kept per place (a key the
  page gives: the window, and what the box is for, such as the set and column in Manage sets) in the window's own
  state, as its size is [not yet checked where each of these windows keeps its state; a window that keeps none keeps
  the height for as long as it is open]. Not kept in the data the window edits: it is how the window looks.
- The box's look: the theme's border colour, the dialog's radius and spacing, the header in the window's text font;
  drawn in `dialog.css` so every dialog page has the same.

No new window: the group box is part of the window it is in. The windows keep what they can be (plan 14 3.7).

### 3.2 Show when (plan 50)

Plan 50 3.4's Show when is the first user: Always: a row; Filter: the box with the filter's lines, buttons and editor, a
growing list, its height kept per set and column. Plan 50 builds its box with this code rather than its own.

### 3.3 The search window: Additional rules

`find.js`: the combo box None or a kept filter set (plan 20 3.2), its lines in short under it (`.find-rules`). None: a
row. A set: the box, its header "Additional rules [set]", inside the set's lines in short (read-only: they are edited
in Manage filters, as now). A growing list: the splitter, the height kept per window (not per set).

### 3.4 Multi-rename: Mode

`renamedialog.js`: the mode's rows (pattern, part, replace, replace all, date, counter; which per mode as `update`
shows them now) go into the box, its header "Mode [mode]". A mode with no rows of its own: a row. Not a growing list:
no splitter.

### 3.5 A filter line's condition

`filterlines.js` `conditionRows`: the Condition combo box heads a box with what the condition needs (Text; Value; From
and to; Day), for every kind; has a value and has no value need nothing: a row. Not a growing list: no splitter. It is
shared, so Manage filters, Manage colouring and plan 50's Show when box get it at once; in plan 50 that is a box inside
a box (the line editor inside the Show when box), drawn the same, without a second splitter.

### 3.6 Settings: Date format

`settings.js`, kind `dateFormat`: System and the formats given: a row; Your own...: the box, its header "Date format
[Your own...]", inside the format box and its example. Not a growing list. (Open question 1.)

### 3.7 Manage colouring: Text and Background

`colouringpane.js` `picker`: none: a row; a named colour: the box with the swatch and the intensity; its own: the box
with the colour, the swatch and the intensity. Two per colouring (Text, Background), so the editor grows by two boxes
when both are set. Not a growing list. (Open question 1.)

### 3.8 Tests

- `WebFilesTests` as it is: `choicegroup.js` parses, and no name it declares at the top clashes with another script of
  a page that loads it.
- By hand, per window of 3.2 to 3.7: a choice without fields is a row; one with fields the box with the combo box as its
  header; changing it in the header, by mouse and by keyboard (focus kept, Up and Down go on); the splitter where there
  is one, its height kept after closing and opening the window; every theme (the border and the header readable).

## 4. Open questions

1. **The small ones.** Settings' Date format (one text box and an example) and the colouring's colour (a swatch, an
   own colour, an intensity) bring one short line of fields. A group box around one line makes them taller: wanted
   there too, or only where the choice brings more than one row (3.2 to 3.5)?
2. **Checks that bring fields.** Some fields come with a check, not a combo box: the bookmark's own icon (Change icon),
   the search window's Only the start of a file (its KB), Select columns' "Columns of set". The same look (the check in
   the box's header), or left as they are?

## 5. Not used

## 6. As built

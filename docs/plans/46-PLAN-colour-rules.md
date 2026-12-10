# Plan 46: Colour rules

Status: not started; see Status.

- 2026-12-10: draft.

Builds on the filter sets (`docs/plans/executed/32-PLAN-filter-sets.md`: lines on name, extension, size, dates,
attributes and more, kept by name; the engine `src/web/filters.js`) and the themes (`src/defaults/themes`). It is
xplorer2's colour coding (`docs/xplorer2-features.md`, Colour coding by rule, which names hyperfilters as the rules).
LexPen has no colouring of files, so there is no model to follow.

## 1. What this is about

Every item in a tree, list or icon view looks alike apart from its icon. An archive shown as a folder (plan 45) passes
for a folder on disk; hidden, system, read-only or large files, or files of a kind (`*.cs`, `*.log`), cannot be told
apart at a glance. The user wants items coloured by rule: text and background, depending on extension, attributes and
the like.

## 2. The solution, in brief

An ordered list of colour rules, each a filter (a kept filter set, or lines of its own in the same editor) with a text
colour and/or a background colour. The first rule an item passes colours it; text and background may come from
different rules (the first that sets each). Rules are tested on the page with the filter engine, on what the listing
already gives, so colouring never reads a file. Kept in `colours.json` beside the other files, managed in a Manage
colours pane as Manage filters is, switched on and off as a whole from the View tab. Foldex ships a few rules, off
until switched on: archives as folders, hidden, system, compressed or encrypted.

## Status

### Built

| Part | What | Reference |
|---|---|---|

### Not yet built

| Part | What | Waits for | Reference |
|---|---|---|---|
| Rules file | `colours.json`: the ordered rules, read and written whole | -- | 3.1 |
| Testing | Each item drawn tested against the rules on the page, first match per colour | Rules file | 3.2 |
| Drawing | Text and background in trees, lists and icon views; selection and focus stay readable | Testing | 3.3 |
| Manage colours | A pane (docked or floating) to add, order, edit and switch rules | Rules file | 3.4 |
| Switch | View > Colours on and off for the window | Drawing | 3.5 |
| Shipped rules | Archives as folders, hidden, system, compressed, encrypted | Rules file | 3.6 |
| Tests | Automated and by hand | the parts above | 3.7 |

## 3. Details

### 3.1 The rules

A rule: a name, a filter (the id of a kept filter set, or its own lines in the filter set format), a text colour, a
background colour (either may be empty: not set by this rule), and on/off. The list is ordered; the order is the
priority. Kept in `colours.json` in the data folder, defaults in `src/defaults/colours.json` (as `bars.json` and
`keys.json`: the user's file holds the whole list once changed). Per profile, as the other files.

A rule whose filter set was deleted is kept, marked broken in Manage colours, and matches nothing.

### 3.2 Testing

On the page, when an item is drawn: `filterTestOf(set, kindOf)` (`filters.js`) for each rule in order, the result
kept on the entry until it changes (a changed entry from the host, a changed rule). Lines that need what the listing
does not give are left out of colouring: Contents (it reads the file) [not yet checked which other fields are not in
a listing's entry; those that are asked for as column values may be]. An archive shown as a folder is tested as what
it is for the filter's folder/file side: [not yet decided; see Open questions].

### 3.3 Drawing

The name's text in the rule's colour; the row's (tile's) background in its colour, under the row's own states.
Selected and focused rows keep the theme's selection background, so a selection always shows; the text colour stays
unless it is too close to the selection background [not yet checked how to measure that; a contrast ratio per theme
is the candidate]. Other columns: [see Open questions].

### 3.4 Manage colours

A pane, docked or floating (both, as every Manage... pane, `docs/plans/executed/14-PLAN-floating-panes.md` 3.7): the
rules in their order on the left (on/off box, name, a sample in its colours), the chosen rule's editor on the right:
name, filter (a kept set from a list, or Edit lines: the Manage filters editor), text colour, background colour (a
colour picker; empty allowed). Move up/down, add, delete. Changes apply at once to every pane.

### 3.5 Switch

View > Colours: on or off for every pane of the window (a setting, `colourRules`, default on once rules exist).

### 3.6 Shipped rules

Archives as folders (the `archive` flag of plan 45; a filter line for it is new: [not yet built in `filters.js`]),
hidden, system, compressed, encrypted (attribute lines). Colours chosen to read in light and dark themes
[not yet chosen].

### 3.7 Tests

- Rules file: read, written, a missing set marked broken.
- Testing: the first rule wins per colour; text and background from different rules; Contents lines left out.
- Drawing: a matched row has the colour; selected, the selection background shows.
- By hand: Manage colours docked and floating; a change shows at once in a tree and a list; View > Colours.

## 4. Open questions

1. Colours per theme: one colour per rule for every theme, or a light and a dark colour per rule (a colour that reads
   on white often does not on black)?
2. Only the name coloured, or the whole row's text (every column)?
3. An archive shown as a folder: tested by a filter as a file (its extension, size) or as a folder?
4. Should a rule be able to set more than colour (bold, italic), as xplorer2's can?

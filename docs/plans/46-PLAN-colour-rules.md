# Plan 46: Colour rules

Status: not started; see Status.

- 2026-12-10: draft.

Builds on the filter sets (`docs/plans/executed/32-PLAN-filter-sets.md`: lines on name, extension, size, dates,
attributes and more, kept by name; the engine `src/web/filters.js`), the themes (`src/defaults/themes`) and archives
as folders (`docs/plans/executed/45-PLAN-archives-as-folders.md`). It is xplorer2's colour coding
(`docs/xplorer2-features.md`, Colour coding by rule, which names hyperfilters as the rules). LexPen has no colouring
of files, so there is no model to follow.

## 1. What this is about

Every item in a tree, list or icon view looks alike apart from its icon. An archive shown as a folder (plan 45) passes
for a folder on disk; hidden, system, read-only or large files, or files of a kind (`*.cs`, `*.log`), cannot be told
apart at a glance. The user wants items coloured by rule: text and background, depending on extension, attributes and
the like. With archives shown as folders, the user also wants to choose where they sort: among the folders, after
them, or among the files.

## 2. The solution, in brief

An ordered list of colour rules, each a filter with a text colour, a background colour, bold and italic, each optional.
A rule's filter is a text field of names and attributes (`*.sql +readonly`), and/or a filter as the Filter has it (a
kept set, or lines of its own with and, or, brackets): the same engine, which colours instead of hiding. The first rule an item passes that sets a property sets
it. A colour is one for every theme: a colour of the theme's own rule palette (it follows the theme) or a colour of
its own, with an intensity that mixes it with the row's normal text or background. Rules are tested on the page with
the filter engine, on what the listing already gives. A setting says whether the text colour paints the whole row or
the name only. Kept in `colours.json`, managed in a Manage colours pane, switched on and off from the View tab.
An archive is tested as a file and has an attribute of its own, so a filter can take or leave archives; a setting
sorts archives shown as folders among the folders, after them, or among the files.

## Status

### Built

| Part | What | Reference |
|---|---|---|

### Not yet built

| Part | What | Waits for | Reference |
|---|---|---|---|
| Rules file | `colours.json`: the ordered rules, read and written whole | -- | 3.1 |
| Rule palette | Each theme's colours for the picker: like the theme, and contrasting | -- | 3.2 |
| Archive attribute | An archive is a file to a filter, with an attribute of its own | -- | 3.3 |
| Testing | Each item drawn tested against the rules on the page, first match per property | Rules file; Archive attribute | 3.4 |
| Drawing | Colours, bold, italic in trees, lists and icon views; whole row or name; selection stays readable | Testing; Rule palette | 3.5 |
| Manage colours | A pane (docked or floating) to add, order, edit and switch rules; the colour picker | Rules file; Rule palette | 3.6 |
| Switch | View > Colours on and off for the window | Drawing | 3.7 |
| Shipped rules | Archives, hidden, system, compressed, encrypted | Rules file; Archive attribute | 3.8 |
| Archive sort | Archives as folders sorted among the folders, after them, or among the files; a setting and per pane | Archive attribute | 3.9 |
| Tests | Automated and by hand | the parts above | 3.10 |

## 3. Details

### 3.1 The rules

A rule: a name, a filter (below), a text colour, a background colour, bold, italic, and on/off. Each of the four may
be unset: the rule leaves it to a later rule or the theme. Bold and italic are on, off or unset.

The filter of a rule has two parts, each optional, joined with and: an item matches when it passes both (an empty
part passes everything; both empty, the rule matches nothing, so a new rule colours nothing by accident).

- The text field. Names, separated by `;`: wildcards (`*`, `?`, as the Filter's Name matches line, `wildTest`) or an
  extension (`.sql`) [open question 1: whether a bare word is an extension]; an item passes when it matches any of
  them. Attributes, as words with `+` (must have) or `-` (must not have); an attribute not written: never mind. All
  parts are joined with and. `*.sql +readonly`: items ending in `.sql` that are read-only. `+archive` (no names): every
  archive file. `*.log;*.tmp -hidden`: log and tmp items that are not hidden. The words: `readonly`, `hidden`,
  `system`, `compressed`, `encrypted`, `offline`, `link`, `archive` [open question 2: archive file or Windows'
  archive bit], `folder` (`+folder`: only folders, `-folder`: only files); the Attributes column's letters too
  (`+R`). Names and attributes are told apart by the `+` or `-` before a word after a space, so a name may hold
  spaces. A word that is no attribute: the field marked wrong in Manage colours, the rule matches nothing until it is
  fixed.
- The filter as the Filter has it (`docs/plans/executed/32-PLAN-filter-sets.md`): a kept set by its id, or lines of
  its own, edited in the Manage filters editor: any field, and/or, brackets, not.

The text field is turned into lines of the same engine when the rules are read (a Name matches line of the names; an
Attributes line, `has` and `not` per letter; an Or of the folders/files checks for `folder`), joined with and to the
filter's lines, so one engine (`filters.js` filterEval) tests a rule as it filters a pane, only colouring instead of
hiding. The text is kept as typed, not the lines made of it.

A colour: either a slot of the theme's rule palette (3.2), or a colour of its own (`#rrggbb`); with an intensity, 0 to
100%. 100% is the colour itself; lower mixes it with what the row would have without the rule (the theme's text
colour for text, the row's background for the background), down to 0%: no change. One colour serves every theme: a
palette slot follows the theme, a colour of its own stays the same in each.

What the row would have differs per pane and per moment: a pane's background is its own (`--pane-bg`, `app.css`),
made darker or lighter by the settings for a pane of another branch, of the active branch and the focused pane
(`paneBgOther`, `paneBgBranch`, `paneBgFocused`; `look.js` applyPaneBackgrounds), and rows have their own states on
it. So the mix is not computed once on the page: the row gets the rule's colour and intensity as CSS variables and
the mix is a `color-mix` with the row's own background and text (`var(--pane-bg)` and the row states on it), so a
coloured row follows the pane as it becomes focused, joins or leaves the active branch, or a theme or those settings
change, without the rules being tested again.

The list is ordered; the order is the priority. Kept in `colours.json` in the data folder, defaults in
`src/defaults/colours.json` (as `bars.json` and `keys.json`: the user's file holds the whole list once changed). Per
profile, as the other files.

A rule whose filter set was deleted is kept, marked broken in Manage colours, and matches nothing.

### 3.2 The rule palette

Each theme gets a list of colours for the picker, `ruleColours`, beside `branches` in the theme file: some in the
theme's own tone (for a quiet mark), some that stand out against its background (for a loud one). The base themes
(`dark.json`, `light.json`) set the whole list; a theme built on them lists it only when it changes it, as with
`colors`. A rule refers to a slot by its place in the list, so a theme switch recolours every rule that uses the
palette, and each theme can pick slots that read on its own background.

How many slots, and which colours per theme: [not yet chosen]. Every theme has the same number of slots, so a slot
means the same kind of colour in each.

### 3.3 Archives to a filter

An archive is tested by a filter as a file: a line for files applies to it, a line for folders does not; its
extension and size are a file's. It also has an attribute of its own, so a filter line can take only archives or
everything but archives: a letter in the Attributes column and in the filter's attribute list. Not `A`: that is
Windows' archive bit, already in the list (`filters.js` FilterAttributes). `Z`, named Archive file.

An archive is an archive file whether or not archives are shown as folders (`archivesAsFolders`): the attribute is
set by its type (`Archives.Types`). [not yet checked whether the listing marks an archive when `archivesAsFolders` is
off; `Archives.Is` and `Archives.Mark` in `ShellListing.ListFolder`.]

This changes every filter, not only colouring: the filter bar and searches test an archive as a file too.

### 3.4 Testing

On the page, when an item is drawn: `filterTestOf(set, kindOf)` (`filters.js`) for each rule in order, the result
kept on the entry until it changes (a changed entry from the host, a changed rule). Each property (text colour,
background, bold, italic) is set by the first rule that matches and sets it. Lines that need what the listing does not
give are left out of colouring: Contents (it reads the file) [not yet checked which other fields are not in a
listing's entry; those that are asked for as column values may be].

### 3.5 Drawing

A setting, `colourRulesText`: the text colour paints the whole row (every column) or the name only; default the whole
row, because a background colour can make the theme's text unreadable where a rule's text colour reads. In an icon
view and a tree there is only the name. Bold and italic go with the text colour: the whole row or the name.

The background covers the row (the tile in an icon view), under the row's own states. Selected and focused rows keep
the theme's selection background, so a selection always shows; the text colour stays unless it is too close to the
selection background [not yet checked how to measure that; a contrast ratio per theme is the candidate].

### 3.6 Manage colours

A pane, docked or floating (both, as every Manage... pane, `docs/plans/executed/14-PLAN-floating-panes.md` 3.7): the
rules in their order on the left (on/off box, name, a sample in its colours and font), the chosen rule's editor on
the right: name, the filter's text field (names and attributes, 3.1), its filter (none, a kept set from a list, or
Edit lines: the Manage filters editor), text colour, background colour, bold, italic. Move up/down, add, delete. Changes apply at once to every pane.

The colour picker: the theme's rule palette as swatches, a colour of its own (a picker), none (unset), and the
intensity (a slider, 0 to 100%), with a sample row showing the result on the current theme.

### 3.7 Switch

View > Colours: on or off for every pane of the window (a setting, `colourRules`, default on once rules exist).

### 3.8 Shipped rules

Archives (the attribute of 3.3), hidden, system, compressed, encrypted (attribute lines). Off until switched on.
Colours from the rule palette, so they read in every theme; which slots: [not yet chosen].

### 3.9 Archive sort

A setting, `archivesSort`, with archives shown as folders: among the folders (as now), after the folders (a group of
their own between folders and files), or among the files. Among the files an archive still opens as a folder; only
its place in the sort changes. With folders mixed with the files (`foldersFirst`, `foldersFirstByName`: mixed), the
setting changes nothing: everything sorts together. In `sortComparer` (`columns.js`) beside the folders-first test.

Within their place archives sort as any other item, on the pane's sort columns; the setting only says where they
belong. As Grouping folders: the setting is the default, and a pane can choose its own in its column header's menu
(a field on the pane beside `grouping`, kept with the layout; `foldersFirstIn` in `columns.js` is the model).

### 3.10 Tests

- Rules file: read, written, a missing set marked broken.
- The text field: names with wildcards and extensions, any of them; `+` and `-` per attribute word and letter; names
  and attributes joined with and; with the filter's lines joined with and; both empty matches nothing; an unknown
  word marked wrong.
- Colours: a palette slot resolves per theme; an intensity mixes with the row's text and background; 0% changes
  nothing.
- By hand: a coloured row at a low intensity in a pane of another branch, of the active branch and the focused pane,
  with each of `paneBgOther`, `paneBgBranch`, `paneBgFocused` set darker and lighter: the mix follows each.
- Archive attribute: a line for files matches an archive, one for folders does not; `Z` takes only archives, Not `Z`
  leaves them out; with `archivesAsFolders` off and on.
- Testing: the first rule wins per property; text, background, bold and italic from different rules; Contents lines
  left out.
- Drawing: a matched row has the colour, whole row and name only; selected, the selection background shows.
- Archive sort: each of the three, with folders first and mixed, sorted on name and on another column.
- By hand: Manage colours docked and floating; a change shows at once in a tree and a list; a theme switch recolours
  palette colours; View > Colours.

## 4. Open questions

1. The text field: is a bare word (`sql`, no dot, no wildcard) an extension (`*.sql`), or a whole name (so `Makefile`
   matches the file Makefile)? Candidate: an extension, as "or just extensions" asks; a whole name without a dot then
   needs a wildcard (`Makefile*`).
2. `+archive`: the archive file of 3.3 (a zip, 7z, ...), as in "`+archive` with an empty filter field would mean all
   archive files", or Windows' archive bit (`A` in the Attributes column)? Candidate: `archive` the archive file,
   Windows' bit by its letter (`+A`) or `archivebit`.

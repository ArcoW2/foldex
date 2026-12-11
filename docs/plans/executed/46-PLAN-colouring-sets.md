# Plan 46: Colouring sets

Status: executed; see Status and 6. As built.

- 2026-12-10: draft.
- 2026-12-11: partly executed: the archive attribute, the archive sort.
- 2026-12-11: partly executed: the colouring file, the palette, a set per pane, testing, drawing, Manage colouring, the shipped set.
- 2026-12-11: partly executed: the attribute picker.
- 2026-12-11: partly executed: the colouring window, named colours, the shipped set, columns per colouring, values asked for colouring, link kinds.
- 2026-12-12: partly executed: shipped sets beside yours, hard links, selection contrast.
- 2026-12-12: executed.

Builds on the filter sets (`docs/plans/executed/32-PLAN-filter-sets.md`: lines on name, extension, size, dates,
attributes and more, kept by name, used per pane; the engine `src/web/filters.js`; the window Manage filters,
`src/web/filterspane.js`), the themes (`src/defaults/themes`) and archives as folders
(`docs/plans/executed/45-PLAN-archives-as-folders.md`). It is xplorer2's colour coding (`docs/xplorer2-features.md`,
Colour coding by rule, which names hyperfilters as the rules). LexPen has no colouring of files, so there is no model
to follow; Manage filters is the model for the window.

## 1. What this is about

Every item in a tree, list or icon view looks alike apart from its icon. An archive shown as a folder (plan 45) passes
for a folder on disk; hidden, system, read-only or large files, or files of a kind (`*.cs`, `*.log`), cannot be told
apart at a glance. The user wants items coloured by filter: text and background, bold and italic, depending on
extension, attributes and the like. Colouring can grow large, so the colourings come in sets: kept by name, each pane
using one, colourings copied from one set to another. With archives shown as folders, the user also wants to choose where they
sort: among the folders, after them, or among the files.

## 2. The solution, in brief

Three levels, where a filter set has two (the set, its filter of lines): a colouring set, kept by name; its
colourings in order, each a look (text colour, background colour, each with an intensity, bold, italic, each
optional) and the columns it is for (all by default); and each colouring's filter, lines as a filter set has them (and, or, brackets, not). The first colouring
of the set whose filter an item passes that sets a property for a column sets it there, so one item can have other
colours in other columns. Each pane uses a set or none, as it uses a filter. A window Manage colouring, laid out as Manage filters: the sets
at the left, the set chosen at the right, its colourings, the colouring chosen with its look and its filter's lines;
colourings copied to another set. Colours from the theme's named colours (its own colours, and contrasting ones with
values per theme that read on its background) or of their own; mixed with the row's own colours. A filter can test
the Git status and Windows' properties: a pane whose set needs them reads them as if it showed their column. An archive is
tested as a file with an attribute of its own; a setting and each pane say where archives sort. A filter line on
attributes is a grid of the attributes, each with a box that is +, - or empty; links get attributes per kind, a hard
link only when a filter or colouring asks for it.

## Status

### Built

| Part | What | Reference |
|---|---|---|
| Archive attribute | An archive is a file to a filter, with an attribute of its own | 3.4; 6.1 |
| Archive sort | Archives as folders sorted among the folders, after them, or among the files; a setting and per pane | 3.10; 6.2 |
| Colouring file | `colouring.json`: the sets, each its ordered colourings, read and written whole | 3.1; 6.3 |
| Colouring palette | Eight colours per base theme for the picker, by place (the first form of the named colours) | 3.3; 6.3 |
| Set per pane | A pane uses a set or none; a default for new panes; a key per set | 3.5; 6.4 |
| Testing | Each item drawn tested against its pane's set on the page, first match per property | 3.6; 6.4 |
| Drawing | Colours, bold, italic in trees, lists, icons and thumbnails; whole row or name | 3.7; 6.4 |
| Manage colouring | The window (docked or floating): sets, colourings, a colouring's look and filter; copying colourings | 3.8; 6.5 |
| Shipped set | Standard: the user's own set, named colours; shipped sets beside the user's, read-only | 3.9; 6.3; 6.8; 6.12 |
| Attribute picker | A line on attributes as an aligned grid of boxes (+ must have, - must not, empty either), in Manage filters and Manage colouring | 3.12; 6.6 |
| Colouring window | A splitter between the colourings and the colouring chosen; the line editor framed as the line chosen's | 3.8; 6.7 |
| Named colours | The theme's own colours and the Contrast colours by name, values per theme that read on its background | 3.3; 6.8 |
| Columns per colouring | All (the full line) or a selection of columns and the icon; the look per place; the setting `colouringText` gone | 3.1; 3.6; 3.7; 3.8; 6.9 |
| Values asked for colouring | The Git status and Windows' properties a pane's set tests, read as if their column were shown | 3.6; 6.9 |
| Link kinds | A reparse point's kind by its tag: symbolic link, junction, cloud file, other; each its own letter | 3.13; 6.10 |
| Checks by hand | Manage colouring, the drawing, the colours per theme | 3.11; 6.15 |
| Selection contrast | A colouring's text colour dropped on a selected item where it reads below 3:1 on the selection background | 3.7; 6.14 |
| Hard links | K, a file with more than one name, read only for a line that tests it, as a Windows property is; a column Hard links | 3.13; 6.13 |

### Not yet built

## 3. Details

### 3.1 The three levels

A filter set has two levels: the set, and its filter of lines (each line one test: a field and its condition, joined
by and / or, brackets, not). Colouring has three:

1. The colouring set: a name, an optional key (as a filter set's), and its colourings in order; the order is the
   priority.
2. A colouring: a name, on/off, and its look: a text colour, a background colour, bold, italic. Each may be unset:
   the colouring leaves it to a later colouring or the theme. Bold and italic are on, off or unset. A colour is one of
   the theme's named colours (3.3) or a colour of its own (`#rrggbb`), with an intensity (3.2). And the
   columns the look is for: a list of column ids (`columns.js`) and Icon (the item's icon or thumbnail), empty
   meaning every column and the icon. A column the pane does not show gets nothing; in an icon view only the name and
   the icon are shown, so there a colouring counts only when its list is empty or holds Name or Icon.
3. The colouring's filter: lines in the filter set format (`filters.js`), edited as in Manage filters. `*.sql` that
   are read-only: Name matches `*.sql`, And Attributes R has. No lines: the colouring matches nothing, so a new one
   colours nothing by accident.

In code and docs the three are named so: set, colouring, filter (its lines); "rule" is not used for any of them.

Kept in `colouring.json` in the data folder, the shipped sets in `src/defaults/colouring.json` (3.9): the shipped
sets always there beside the user's own, the user's file holding only the user's sets and the default. Per profile,
as the other files. Each pane names the
set it uses (3.5); a pane whose set was deleted uses none.

### 3.2 Intensity and the row's colours

100% is the colour itself; lower mixes it with what the row would have without the colouring (its text colour for the
text, its background for the background), down to 0%: no change. One colour serves every theme: a named colour
follows the theme, a colour of its own stays the same in each.

What the row would have differs per pane and per moment: a pane's background is its own (`--pane-bg`, `app.css`),
made darker or lighter by the settings for a pane of another branch, of the active branch and the focused pane
(`paneBgOther`, `paneBgBranch`, `paneBgFocused`; `look.js` applyPaneBackgrounds), and rows have their own states on
it. So the mix is not computed once on the page: the row gets the colouring's colour and intensity as CSS variables and
the mix is a `color-mix` with the row's own background and text (`var(--pane-bg)` and the row states on it), so a
coloured row follows the pane as it becomes focused, joins or leaves the active branch, or a theme or those settings
change, without the filters being tested again.

### 3.3 The named colours

The picker offers colours by name, in two groups:

- Theme: the theme's own colours (Text, Dim text, Accent, Warning, Background, Side background, Bar, Selection, and
  Pane colour 1 to 3, its first pane colours), the same variables the rest of the app uses, so a colouring in them
  always fits the theme.
- Contrast: colours that stand out against the theme's background (blue, green, orange, red, purple, teal, gold,
  grey), for a loud one.

Every theme has every name, each with a value chosen for that theme's background: a text colour reads on it, a
background colour keeps the theme's text readable. A colouring stores the name, so a theme switch recolours it and
Gold is a light gold in a dark theme and a dark gold in a light one. The base themes (`dark.json`, `light.json`) set
the whole list in `colouringColours`; a theme built on them lists only the names whose value it changes, as with
`colors`, and does so where its own background makes the base's value read badly. The Theme group needs no values: it
is the theme's colours. A quieter shade of any of them is its intensity (3.2): a lower one mixes it with the row's own
colour.

Checked by a test, not by eye only: each Contrast colour as text against the theme's background meets a contrast ratio
of at least 4.5:1 (WCAG's ratio for normal text) in every theme; a theme that fails is listed.

A colouring stored with a slot number (the eight-slot palette) reads as the Contrast colour of that place.

### 3.4 Archives to a filter

An archive is tested by a filter as a file: a line for files applies to it, a line for folders does not; its
extension and size are a file's. It also has an attribute of its own, so a filter line can take only archives or
everything but archives: a letter in the Attributes column and in the filter's attribute list. Not `A`: that is
Windows' archive bit, already in the list (`filters.js` FilterAttributes). `Z`, named Archive file.

An archive is an archive file whether or not archives are shown as folders (`archivesAsFolders`): the attribute is
set by its type (`Archives.Types`). The listing marks an archive as a folder (`archive`, `Archives.Mark`) only while
archives are shown as folders and a reader opens it (`Archives.Is`), so `Z` is set apart from that, by the type
alone.

This changes every filter, not only colouring: the filter bar and searches test an archive as a file too.

### 3.5 A set per pane

As a filter set: each pane uses one colouring set or none, a field on the pane kept with the layout (so with the
project), chosen from View > Colouring (a list of the sets, None, Manage colouring...) and the pane's menu; a set's
key sets it in the active pane. A setting names the set new panes get (`colouringDefault`), as the filter's defaults.
A new tab copies its pane's set with the rest (plan 48 3.4).

### 3.6 Testing

On the page, when an item is drawn: `filterTestOf(lines, kindOf)` (`filters.js`) for each colouring of the pane's set in
order (its filter's lines), the result kept on the entry until it changes (a changed entry from the host, a changed set, another set for
the pane). Each property (text colour, background, bold, italic) is set per column, by the first colouring whose filter matches,
that is for that column and that sets the property. A place (the item in one column, its icon, the full line) that
has a property keeps it: later colourings do not overwrite it. So a colouring is tested only while it could still
set a property that is empty in a place it is for and that is drawn (the columns the pane shows, the icon; in an icon
view the name and the icon); once every drawn place is full, no further filter runs for that item. The looks are kept
with the item for the places drawn; other columns shown are worked out again.
Lines that need what the listing does not give are left out of colouring: Contents (it reads the file). Fields read
per item after the listing (Windows' properties, the Git status, GPS) are asked for a pane whose set tests them, as
if the pane showed their column: the Git status of the folder once, the properties of the items in view. Until the
value is there such a line waits (the look is not kept). So a colouring can mark the Git status: untracked gold,
modified teal, each in the columns it is for.

### 3.7 Drawing

Each cell gets the look worked out for its column (3.6): the text colour, the background, bold and italic of the
colourings for that column; the other cells stay as they are. A colouring for every column (an empty list) colours
the whole row, the room between the cells too. Icon: the background behind the icon (in a list and a tree the icon at
the start of the first cell, in an icon view the icon or the thumbnail); a text colour, bold or italic does nothing
there. In an icon view the name's look is Name's.

The backgrounds lie under the row's own states. The stripes of odd rows (`rowLines` stripes) and the sort columns'
tint lie over a colouring's background as over the pane's, so coloured odd and even rows still differ and a coloured
sorted cell keeps its tint. Selected and focused rows keep
the theme's selection background, so a selection always shows; the text colour stays unless it reads below a contrast ratio of 3:1 (WCAG's for large text
and interface parts) on the selection background: then that cell or name shows the theme's text; bold and italic
stay. Measured on the colours drawn (the mixes resolved), when the items are drawn.

### 3.8 Manage colouring

A window, docked or floating (both, as every Manage... window, `docs/plans/executed/14-PLAN-floating-panes.md` 3.7),
laid out as Manage filters (`filterspane.js`):

- At the left the sets: each with its key and whether it is the default; add, copy, delete, as the filter sets.
- At the right the set chosen: its name (editable), its colourings in order (on/off box, name, a sample in its
  colours and font); move up and down, add, delete.
- Below the colourings the colouring chosen: its name; its columns: All (the full line) or Selection, and with
  Selection the columns and Icon to tick; its look (text colour, background colour, each with the picker
  and intensity; bold, italic: on, off, unset); its filter's lines (And / Or, brackets, Not, what each tests) and under them the
  line chosen with its field and conditions: the Manage filters editor, the same code.

Copying colourings: one or more chosen (Ctrl and Shift clicks), Copy to set... puts copies of them, each with its
filter, at the end of the set picked, in their order; dragging them onto a set at the left does the same. A filter
set's filter can be taken as a colouring's (Lines from filter...: a copy of its lines, not a link to it).

The colourings list and the colouring chosen below it have a splitter between them (dragged as the one between the
sets and the set, kept with the window's other sizes). The line editor under the filter's lines is framed as the
chosen line's: a box round it headed "Line n: <what it tests>", and the chosen line in the list marked with the same
edge, so the fields under the list are seen to belong to that line. The editor is shared (`filterlines.js`), so
Manage filters gets the same frame.

The colour picker: the theme's named colours as swatches in their groups, a colour of its own (a picker), none (unset), and the
intensity (a slider, 0 to 100%), with a sample row showing the result on the current theme.

Every change is written and the panes using that set follow at once, as with Manage filters. Opened for a pane (from
its menu or View), the set it uses is chosen, with Use in pane / None in pane at the bottom, as Manage filters has.

### 3.9 Shipped set

The shipped sets stand beside the user's own: listed first in Manage colouring, marked shipped, new with every
version, read-only (Duplicate... makes one of the user's own to change; Copy to and dragging colourings out of it
work, into it not). A set of the user's with a shipped set's name is the user's, and the shipped one is not shown.
The default for new panes may be a shipped set; without a file of the user's it is the shipped default.

One set, Standard, the user's own set as made in Manage colouring: archive files (the attribute of 3.4) gold at 70 %
and bold; hidden (the attribute, or a name starting with a dot) grey and italic; system red at 80 %; code
(`*.cs;*.pas;*.dfm;*.yml`) teal; a project's main files (`*.sln;*.slnx;*.proj;*.dproj;*.dpr`) teal and bold;
compressed blue; encrypted green. First in it, for the Git column only, the Git status's colours as the column had
them of its own: modified, added and renamed Pane colour 2, untracked Pane colour 3, deleted and conflict Pane
colour 1; the Git column has no colours of its own besides. Colours by name (3.3), so they read in every theme.
Standard is the default for new panes.

### 3.10 Archive sort

A setting, `archivesSort`, with archives shown as folders: among the folders (as now), after the folders (a group of
their own between folders and files), or among the files. Among the files an archive still opens as a folder; only
its place in the sort changes. With folders mixed with the files (`foldersFirst`, `foldersFirstByName`: mixed), the
setting changes nothing: everything sorts together. In `sortComparer` (`columns.js`) beside the folders-first test.

Within their place archives sort as any other item, on the pane's sort columns; the setting only says where they
belong. As Grouping folders: the setting is the default, and a pane can choose its own in its column header's menu
(a field on the pane beside `grouping`, kept with the layout; `foldersFirstIn` in `columns.js` is the model).

### 3.11 Tests

- Colouring file: read, written; a pane whose set is gone uses none.
- Set per pane: a pane's set kept with the layout; the default for a new pane; a new tab copies it; a key sets it.
- Colourings: a filter without lines matches nothing; the first colouring wins per property; text, background, bold
  and italic from different colourings; Contents lines left out; a colouring switched off is skipped.
- Columns: a colouring for Size only colours the Size cell, its background too; two colourings for different columns
  give one item two colours; an empty list colours every column and the row; Icon colours behind the icon; in an
  icon view only a list with Name or Icon (or empty) counts.
- Values asked: a set with a Git line reads the Git status without the Git column; a property line reads the
  property for the rows in view.
- Copying colourings: copies at the end of the other set, in their order; the source unchanged; lines from a filter set are
  a copy.
- Colours: every theme has every name; each Contrast colour meets 4.5:1 against the theme's background; a slot number reads as its Contrast name; a name resolves per theme; an intensity mixes with the row's text and background; 0% changes
  nothing.
- Archive attribute: a line for files matches an archive, one for folders does not; `Z` takes only archives, Not `Z`
  leaves them out; with `archivesAsFolders` off and on.
- Drawing: a matched row has the colour, whole row and name only; selected, the selection background shows.
- Attribute picker: a click cycles empty, +, -; the condition stored as before; a kept filter shows its boxes.
- Link kinds: a symbolic link, a junction, a cloud placeholder each get their own letter; a plain file none.
- Archive sort: each of the three, with folders first and mixed, sorted on name and on another column.
- By hand: Manage colouring docked and floating; a change shows at once in a tree and a list using the set; two panes
  with different sets; a theme switch recolours named colours; a coloured row at a low intensity in a pane of
  another branch, of the active branch and the focused pane, with each of `paneBgOther`, `paneBgBranch`,
  `paneBgFocused` set darker and lighter: the mix follows each.

### 3.12 The attribute picker

A line on Attributes shows every attribute of `FilterAttributes` as a box with the attribute's name beside it. The
box is empty (either: the attribute is not tested), `+` (the item must have it) or `-` (it must not); a click goes
empty, `+`, `-`, empty; Shift+click goes the other way. A hint on each box says the three. Every cell has the same
width (the longest name's), set in a CSS grid, so the boxes line up in columns: as many as fit the editor's width, up
to three. The stored condition does not change (`attrs: { R: 'has' | 'not' }`), so kept filters and colourings read
as before. It is the shared line editor (`filterlines.js`), so Manage filters and Manage colouring both get it.

### 3.13 Link kinds

`L` is set now for any reparse point (`ShellListing.Attributes`). That includes the placeholders of cloud folders
(OneDrive, Synology Drive and the like keep files as reparse points), so a filter on Link takes those too. The kind is
in the reparse tag, which the listing can read for an item that has the reparse attribute only (one call per such item,
not per file): a symbolic link, a junction (a mount point), a cloud placeholder, or another tag. Each kind a letter of
its own in the Attributes column and the picker: L symbolic link, J junction, W cloud file, X another reparse point.
Only L and J are links: they get the link mark and their target, and a search does not go into them. A shortcut (`.lnk`, `.url`) is an ordinary file with an extension,
no link: a filter takes it by its name. A hard link is a file with more than one name, a kind of its own: telling it
needs the file opened, one call per file, so it is not part of the listing; it is asked, as a Windows property is
(3.6), only for a pane whose filter or colouring set tests it. In the attribute picker it is K, Hard link, with the
tortoise of a slow field; the number of names is also a column and a field of its own, Hard links.

## 4. Open questions

None.

## 5. Not used

## 6. As built

### 6.1 The archive attribute

`Archives.IsArchiveType` (the type alone); `ShellListing.OwnColumns` appends `Z` to the attribute letters of a file of
such a type, so every listing, the folder cache and the background filter test (`FilterEntry`) have it.
`FilterAttributes` (`filters.js`) lists `Z` as Archive file, and `A` is named Archive bit there now, so the two are
told apart in the filter editor. `asFolder` (`filters.js`): an item marked `archive` is a file to a line's folders /
files checks and to the fields a folder has no value for.

Tests: `FiltersTests.AnArchiveIsAFileWithAnAttributeOfItsOwn`.

### 6.2 The archive sort

`groupRank`, `archivesSortIn`, `ArchivesSorts` (`columns.js`); `sortComparer` takes where archives go; `nameComparer`
(`app.js`) groups by the same rank. The pane's own choice: Archives in the column header's menu, beside Grouping
folders (`pane.archivesSort`, kept with the layout); the setting `archivesSort` in Settings, Contents, Columns; a
change of the setting sorts every pane again. A pane's value that is not one of the three falls back to the setting.

Tests: `ColumnsTests.ArchivesAmongTheFoldersAfterThemOrAmongTheFiles`; the suite (383) passes. Not checked in the app
by hand yet.

### 6.3 The colouring file, the palette, the shipped set

`ColouringFile` (`src/ColouringFile.cs`): Load (yours, else `src/defaults/colouring.json`), Clean, Save; `AppHost`
SaveColouring broadcasts the event `colouring`; `MainForm` op `colouringSave`, and `colouring` in hello. The palette:
`colouringPalette` in `dark.json` and `light.json`, read by `ThemeFile` as the branches are (inherited from the base, a
wrong list reported), the CSS variables `--colouring-0` to `--colouring-7`, also in app.css's first blocks for before a
theme is applied; `ThemeFile.Names` leaves them out of the theme colour names.

### 6.4 A set per pane, testing, drawing

`colouring.js`: the sets on the page (`colouringSets`, `colouringVersion`), `colouringTests` (a colouring switched off,
without lines, with a problem or a Contents line left out), `colouringLook`, `colouringOn` (classes `c-text`, `c-back`,
`c-bold` / `c-unbold`, `c-italic` / `c-upright`, `c-name-only`, and the variables `--c-text`, `--c-text-i`, `--c-back`,
`--c-back-i`). `app.js`: `pane.colouring` (a set's name), `setPaneColouring`, `defaultColouringFor` (with the filter's
default, for a new root and a new child), `colouringLookOf` (the tests per pane and version, the look per entry in a
WeakMap), `colourRow` in the tree's, the list's, the icons' and the thumbnails' drawing, `colouringCame` (hello, the
event; every pane's page too: `PageEvents`). `Layout.copyPane` leaves a tab without a set when its pane has none.
`app.css`: the background mixed with `--pane-bg` before hover and the selection; the text mixed with each cell's own
colour (`--column-text`, `--sort-column-text`), every cell or the name's (`has-name`). Choosing: View > Colouring
(`colouring.list`, a ribbon group of its own on the View tab), the pane menu's Colouring, a set's key
(`colouring.apply`, keys.js); Tools > Manage > Colouring. The setting `colouringText` (Settings, Contents, Columns).

### 6.5 Manage colouring

`colouring.html`, `colouringpane.js`; `ColouringView`, `openManageColouring`, `colouringForPage`, `colouringPageAsks`
(`app.js`); one of its kind (`OnePanes`), docked or floating. The lines and the line chosen are Manage filters' own
code, moved out of `filterspane.js` into `filterlines.js` unchanged (`drawLineRows`, `drawLineEditor`, the field
picker and the conditions), which both pages load; each page has its own `change` and `changeLine`. Colourings chosen
with Ctrl and Shift clicks; Copy to (a set picked in a list) or dragged onto a set at the left. Lines from filter...: a
copy of a kept filter set's lines. The fields for a line are Manage filters' without Contents.

Tests: `ColouringTests` (the file cleaned, yours over the shipped one, the shipped set, the palette in every theme,
the first colouring per property, a waiting filter), `PanesTests.ANewTabHasItsPanesColouringSet`,
`WebFilesTests.NoTopLevelNameIsDeclaredTwiceOnAPage` for filters.html and colouring.html; the suite (392) passes. Not
checked in the app by hand yet.

### 6.6 The attribute picker

`filterlines.js` (the `attrs` case of the line editor): a button per attribute showing nothing, `+` or `-` (classes
`either`, `has`, `not`), a click to the next, Shift+click back, the hint on the whole cell. Either removes the
attribute from `attrs` instead of storing `either`; a stored `either` still reads as empty. `app.css` `.fl-attrs`: a
grid of columns 10em wide, as many as fit up to three; `+` in the accent colour, `-` in the warning colour. Tests: the
suite; not checked in the app by hand yet.

### 6.7 The colouring window

`colouring.html` `.co-split` between the colourings' buttons and the colouring chosen; dragged, the colourings' list
higher or lower (`--co-top`), kept on the pane as `splitTop` (`app.js`, the page's `split` message with `top`). The
colouring chosen (`.co-colouring`) takes the rest and scrolls. `drawLineEditor` (`filterlines.js`) takes the line's
place and heads the editor "Line n: <what it tests>" (`filterLineText`), framed with an accent edge as the chosen line
in the list has; both pages pass it, so Manage filters has the frame too.

### 6.8 Named colours, the shipped set

A colour is `{ named }` (`colouring.js` ColouringNames: Theme, the variables `--fg`, `--fg-dim`, `--accent`,
`--warning`, `--bg`, `--bg-side`, `--bg-bar`, `--select`; Contrast, `--colouring-<name>`), `{ colour }`, or a `{ slot }`
kept before, read as the Contrast name of its place (`ColouringFile.Clean` writes it as named). The theme file's
`colouringColours` is an object of the names a theme changes (`ThemeFile.ContrastNames`); a theme takes the rest from
its bases, app.css's values when none sets it. Light's Contrast colours are darker than before. The picker: a list in
two groups, none, its own. The shipped `colouring.json` is the user's set of 2026-12-11, its slots written as names,
Standard the default for new panes.

Tests: `ColouringTests.EveryThemeHasTheContrastColoursAndTheyRead` (4.5:1 for every theme; a theme's own names over
its base's; a wrong name or colour reported), `TheShippedSetIsStandardWithNamedColours`, `TheFileIsCleaned` (a slot
read as its name, a name not known left out); the suite (392) passes. Not checked in the app by hand yet.

### 6.9 Columns per colouring, values asked

A colouring's `columns`: absent for All, else the ids ticked (`ColouringFile.Clean` keeps a list of names).
`colouringLook` (`colouring.js`) takes the places drawn (`places`: 'icon' and the columns shown; an icon view
`TilePlaces`, 'icon' and 'name') and fills each place's properties in the set's order, a colouring's filter tested only
while it could still fill an empty property of a place it is for (the icon and the line only their background), so a
full item tests no more filters; `{ parts: { line, at(place) }, wait }`, kept per entry with the places as part of the
key. `colourRow` (`app.js`) puts the line's background on the row, tile or thumbnail; `colourPlace` each
cell's, the name's (icons and thumbnails) and the icon's look, a background only where it is not the line's. `app.css`:
a place's own background gives way on a selected or hovered item; the stripe (`--c-stripe` on an odd row with
stripes) and the sort tint (`--c-sort` on a sorted cell) are laid over a colouring's background as gradients. The setting `colouringText` is gone (settings.json,
settingrows.js); a colouring for the name only is a Selection with Name. Manage colouring: Columns, All (the full line)
or Selection, the icon and Foldex's columns as boxes in the attribute picker's grid, Windows' property columns added
from a list; the sample has an icon, the name and the size, each coloured when the colouring is for it.

`colouringFields` (`app.js`): the fields of a pane's set (colourings switched on); a list and a tree read the Git
status when it holds `git` (`askColumnValues`) and the Windows properties it holds for the rows in view, as for a
column; a set chosen for a pane or changed asks them.

Tests: `ColouringTests.AColouringForColumnsColoursOnlyThose`, `ACellThatHasItsColourIsDoneAndSoIsTheItem` (the
filters of colourings that can fill nothing are not run), `TheFileIsCleaned` (columns kept, without doubles or what
is no name); the suite (395) passes. Not checked in the app by hand yet.

### 6.10 Link kinds

`Reparse` (`src/Shell/Reparse.cs`): `FindFirstFileW` on an item with the reparse attribute, its tag from the find
data (`dwReserved0`): symbolic link L, mount point (junction) J, a cloud tag (`0x9000001A` with any of its sub-kinds)
W, any other X. `ShellListing.OwnColumns` puts the letter in the attributes in L's old place and sets `link` (the
link mark, the target, the search not going in) only for L and J, so a cloud file is no longer shown as a link.
`FilterAttributes` (`filters.js`) lists the four. A kept filter or colouring on L now takes symbolic links only.

Tests: `LinksTests.AReparsePointsKindIsItsOwnLetter` (a junction J and a link; a symbolic link L where one can be
made; plain items none), `FiltersTests.AnArchiveIsAFileWithAnAttributeOfItsOwn` (the letters); the suite (394) passes.
Not checked in the app by hand yet (a Synology Drive or OneDrive folder: W, no link mark).

### 6.11 The Git colours in the shipped set

The Git column's own colours (`app.css` `.cell.git-M` and the others) are gone; the shipped Standard set starts with
three colourings for the column Git with the same colours, Pane colour 1 to 3 (`pane1` to `pane3`, the variables
`--branch-0` to `--branch-2`, new in the Theme group, `ColouringFile.ThemeColours`). A pane without a colouring set
shows the Git column without colours; a colouring.json of your own keeps what it has. Tests: the suite (395) passes.

### 6.12 Shipped sets beside yours

`ColouringFile.Load`: the shipped file's sets marked `shipped`, first, without the ones whose name a set of yours has,
then yours; the default from your file (it may name a shipped set, `Clean` with the shipped names), else the shipped
one's. `Save` writes the sets not marked shipped and the default, and returns what Load gives. Manage colouring
(`colouringpane.js`): a shipped set marked "shipped", its note, Delete and its key not offered, the arrows not moving
it or yours above it, `lockShipped` disabling every control of the set part but Copy to; `changeSet` does nothing for
it; Duplicate... makes a set of yours. Tests: `ColouringTests.TheShippedSetsStandBesideYours`; the suite (395) passes.
Not checked in the app by hand yet.

### 6.13 Hard links

`ShellProps.HardLinks` (`Foldex.HardLinks`): Foldex's own property, in the list of property columns (Hard links, a
number) and read in `ShellProps.Values` by `Reparse.Names` (`CreateFileW` without access, `GetFileInformationByHandle`,
its number of links; none for a folder). `filters.js`: `K` in `FilterAttributes`, `SlowAttributes` (K from that
property), `filterLineFields` (a line's field and the properties its slow attributes need), used wherever a filter's
or a colouring set's fields are asked (`paneFilterFields`, `colouringFields`, the host's filter and search asks);
`filterLine` waits for the value and adds K for a file with more than one name. The picker shows the tortoise after a
slow attribute's name (`filterlines.js`). Tests: `LinksTests.AHardLinkedFileHasTwoNames`,
`ColouringTests.AHardLinkIsASlowAttribute`; the suite (397) passes. Not checked in the app by hand yet.

### 6.14 Selection contrast

`keepSelectionReadable` (`app.js`), after each drawing of a tree, a list, icons and thumbnails: for every element with
a colouring's text colour in a selected item in view, the computed colour against the item's computed background
(`colouringContrast`, `colouring.js`: rgb(), rgba(), color(srgb)); below 3:1 its `c-text` taken off. A selection
that changes colour without a drawing (the pane losing the focus) is not measured again until the next drawing.
Tests: `ColouringTests.TheContrastOfComputedColours`; the suite (398) passes. Not checked in the app by hand yet.

### 6.15 Checks by hand

The user checked the colours per theme and Manage colouring in the app and agreed with both (2026-12-12). A Git
colouring showed the Git column's own colours over its own; those moved into the shipped set (6.11). Folders holding
ignored files showed Ignored, and the Git status was not read again after a change in the folder; both repaired
(plan 11 6.1).

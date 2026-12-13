# Plan 50: A Source control column (Git and SVN, a letter per state), and columns shown only when a filter passes

Status: executed; see Status.

- 2026-12-13: draft.
- 2026-12-13: partly executed: everything but the checks by hand.
- 2026-12-13: executed.

Builds on the Git status column (`docs/plans/executed/11-PLAN-columns.md` 3.1, `src/Shell/GitStatus.cs`, the column `git`
in `src/web/columns.js`), its colours in the shipped colouring set (`docs/plans/executed/46-PLAN-colouring-sets.md` 3.9,
6.11), the column sets and their Manage sets window (`docs/plans/executed/28-PLAN-column-sets-window.md`, columns kept in a
set but not shown: 3.7), the filter lines and their editor (`docs/plans/executed/32-PLAN-filter-sets.md` 3.1, 3.2,
`src/web/filterlines.js`, shared with Manage colouring) and the scrap's column set (the setting `newScrapColumns`).

## 1. What the plan is about

The Git status column shows a word (Modified, Untracked, ...) and only for Git. Wanted: a Source control column that
shows a letter per state of a file or folder, for Git and for SVN at least, with a hint, coloured by its value as any
column can be. A pane shows it only where it means something: when what the pane shows is under source control.
That rule is one case of a general wish: a column of a set shown only when a filter passes for what the pane shows,
such as the folder holding a file of a given name, or a folder above it holding one.

## 2. The solution, in brief

The Git status column becomes the Source control column (`scm`): a letter per state, at most two (the state, and L
when SVN has the file locked), the words and the system (Git or SVN) in its hint. The host finds the working copy a
folder is in by looking upward for `.git` or `.svn`, then asks `git status` or `svn status` and turns both into the same
letters, with the folder roll-up the Git column already has. Every column of a column set keeps its Shown check and
gets a Show when beside it: Always (the default) or Filter: filter lines, written and worked out as a filter's (any
field, And, Or, Not, brackets), edited in Manage sets in a group box under the column whose header is the Show when
choice itself, with a splitter under it to size it. A shown column with a filter is shown while at least one of the
pane's items passes, a scrap's and a search result's included. New filter fields make the folder conditions: Source
control system (the system of the working copy an item lies in), and Folder holds, Parent folder holds and A folder above holds (an
item named ... in the item's folder, the folder above it, or any folder above it), joined with Or where more than one
is wanted. The shipped sets move to the new column, shown when an item is in source control. The old id `git` is read
as `scm` wherever it is saved.

## Status

### Built

| Part | What | Reference |
|---|---|---|
| Letters | A letter per state, at most two; the words and the system in the hint | 3.1; 6.1 |
| Find the system | `.git` or `.svn` upward from the folder; nearest wins | 3.2; 6.1 |
| SVN status | `svn status --xml` into the same letters and folder roll-up; externals and locks | 3.3; 6.1 |
| Show when | Per column of a set: Always or Filter; shown while any item of the pane passes | 3.4; 6.2 |
| Show when in Manage sets | The choice in the column's row; Filter: the group box with the lines, its splitter | 3.4; 6.3 |
| New filter fields | Source control system (Git, SVN); Folder holds, Parent folder holds, A folder above holds | 3.6; 6.2 |
| Id `scm` | The column renamed; `git` read as `scm` in sets, sorts, filters, colourings, panes | 3.5; 6.4 |
| Two words in a filter | `in` true when any of the item's words is in the list | 3.6 |
| Shipped sets | The colourings and the column set on the new column, Show when in source control | 3.7; 6.4 |
| Tests | Git, SVN, nesting, Holds, Show when, the new fields, two words, old id read | 3.8; 6.5 |
| Help page | `src/defaults/help/source-control.md`: the letters and what to do about them (plan 52) | 6.6 |
| Checks by hand | A real Git and SVN folder, the hint, the shipped colours per theme, no shift at the first draw, a scrap, Manage sets' Show when box and splitter | 3.8; 6.5 |

### Not yet built

| Part | What | Waits for | Reference |
|---|---|---|---|

## 3. Details

### 3.1 The letters

One set of letters for every system, so a colouring or a filter works the same in a Git and an SVN folder:

| Letter | Word | Git (porcelain XY) | SVN (`svn status --xml`) |
|---|---|---|---|
| M | Modified | M in X or Y; T (type change) | `item` modified or replaced; `props` modified |
| A | Added | A | added |
| D | Deleted | D | deleted; missing |
| R | Renamed | R, C | -- (SVN has no rename; a move shows as A and D) |
| C | Conflict | U in X or Y; AA; DD | conflicted (`item` or `props`); `tree-conflicted`; obstructed |
| U | Untracked | ?? | unversioned |
| I | Ignored | !! | ignored |
| X | External | -- | external (a folder from another repository, `svn:externals`) |
| L | Locked | -- | `wc-locked`, or a `lock` element (locked in this working copy) |

The first letter is the state; a tracked item without changes has none. The second, only L, is the lock, after the
state: `ML` is modified and locked, `L` alone locked and unchanged. Two letters at most, as the Attributes column
already shows several letters in one cell. The conflict is `C`, not `!` as in `GitStatus.Code` today: the column
shows letters only. Git has no locks (Git LFS locks are a server's matter, not in `git status`), so a Git item has
one letter at most.

A folder's state letter is the roll-up `GitStatus.FolderStatus` already makes (conflict; else A when every change under
it is an added file, M otherwise; else U; I only when the folder itself is ignored), the same for SVN; X is the
external folder's own state and wins over the roll-up of what is under it. A lock is a file's only: a folder never
shows L for what is under it.

The hint (the cell's tooltip): the system and the words, `Git: Modified`, `SVN: Modified, locked`, `SVN: External`.
The sort is by the words, as now.

### 3.2 Which system a folder is in

The host looks upward from the folder for a `.git` (a folder, or a file: a worktree or submodule) or a `.svn` folder.
The nearest wins, so a Git repository inside an SVN working copy is Git, and the other way round. Nothing found: the
folder is not under source control, and no process is started. Today `git rev-parse` is started for every folder
when the column is shown; the upward look replaces it, which also keeps `git` from starting for folders outside a
repository. The look is made with the listing and its answer (the system, or none) goes with the listing to the page
and into the folder cache, so Show when (3.4) has it at the first draw.

The answer to the page becomes `{ system: "git" | "svn", status: { name: letters } }`, or `status: null` outside a
working copy or when the tool is not installed (`Win32Exception`, as now). A share is checked first, as now
(`NetworkGuard.Reachable`).

### 3.3 SVN

`svn status --xml --no-ignore --depth infinity` in the folder (not `-q`: untracked items are wanted; not `-u`: that
asks the server, which is slow and may be away, so locks held by others are not known, only those of this working
copy). The XML gives per entry its path, `wc-status` with `item`, `props`, `tree-conflicted`, `wc-locked` and a `lock`
element; it is parsed rather than the fixed text columns, which shift between SVN versions. Paths are relative to the
folder, so the code that cuts a path to the item of this folder is shared with Git. `svn` must be on PATH: the
command-line client (TortoiseSVN's optional command-line tools, or another client). Without it the folder counts as
not under source control (3.4).

The cost: `svn status` reads the whole working copy under the folder; on a large one at its top that is slow
([not yet measured]). It runs off the UI thread, as `git status` does, and the column's cells are empty until it
answers; whether the column is shown does not wait for it (3.4).
The folder watcher's refresh asks again, as for Git. Whether `svn status` writes in the folder watched (as git's index
did, hence `GIT_OPTIONAL_LOCKS=0`), which would make it ask itself again: [not yet checked]; SVN 1.7+ keeps its
database in `.svn\wc.db` at the top of the working copy.

### 3.4 Show when

Every column of a column set keeps its Shown check (plan 28 3.3, 3.7: the quick switch, unchanged) and gets a Show
when beside it. Shown off: never shown, whatever Show when says; so Show when has no Never. Shown on: Show when decides:
Always (the default: shown, as now) or Filter (shown when the filter lets it, below).

**What it is.** Filter lines, as a filter's (plan 32 3.1, 3.2): any field Foldex has (its own columns, Windows'
properties, the filter-only fields such as Full path, and those of 3.6), each line for folders, files or both, with
And, Or, Not and brackets, worked out as a filter is (`filters.js`). Filter with no lines yet: shown, as Always. They
are written in place, in the column set, as a colouring's lines are in its set (plan 46), not a kept filter named by
it.

**When the column shows.** While at least one of the pane's items passes the lines. The items:

- A list: the items it shows (after the pane's own filter); its folder itself is not one of them.
- A search result list or a flat view: the items found.
- A scrap: its items (the scrap's columns are the set the setting `newScrapColumns` names, Generic when it names none,
  so the user chooses the scrap's set and with it what it shows when).
- A tree: the items read so far (its top items and those of every expanded folder); expanding a folder can bring the
  column in.

An empty folder has no items, so a column with lines is not shown there.

**Examples.**

| Show the column when | Lines |
|---|---|
| The pane shows anything in source control | `Source control has a value` |
| The folder holds a project file | `Files, Name matches *.csproj;*.dproj` |
| A folder above holds a `.sln` | `A folder above holds *.sln` |
| The folder or one above holds a `.sln` | `Folder holds *.sln` Or `A folder above holds *.sln` |
| The folder holds a project file, also in a scrap | `Folder holds *.csproj;*.dproj` |
| Any item has a value in this column (Date taken) | `Date taken has a value` |
| Pictures are shown | `Files, Extension matches jpg;jpeg;heic` |

**Slow fields.** A field read per item after the listing (plan 32 3.1: the tortoise) is read for Show when as a
colouring reads it (plan 46 3.6): the letters for every item, once per folder; Windows' properties for the rows in view
only, so a column testing a property can come in while scrolling. Contents is not offered (it reads every file).

**Decided at the first draw where it can be.** A column that comes in after the rows are drawn shifts the columns
right of it, so Show when is decided before the first draw wherever its fields allow, and the column is then there from
the start, its cells empty until their values come. By the fields the lines test:

| Fields | Known | The column |
|---|---|---|
| In the listing (Name, Extension, Size, the dates, Attributes, Full path, ...) | with the listing | decided at the first draw |
| Source control system, Folder holds, Parent folder holds, A folder above holds | with the listing: the host adds them to its answer (3.2), kept per folder | decided at the first draw |
| Source control (the letters), Windows' properties | after `git status` / `svn status`, or per row in view | decided when read; then kept |

The second row costs, per folder of the pane: for Folder holds, nothing in a list (its listing has the names), one
look in the folder for a scrap's or a search's items; for Parent folder holds one look; for Source control system and Above
holds one look per folder up to the drive or share; each on the listing's own thread, before the listing is answered; kept per folder in the folder cache
(plan 24) with the listing, so a folder read from the cache has it at once [not yet measured: the time of the look on a
local disk and on a share]. On a share that is not reachable the listing waits as it does now (`NetworkGuard`).

So the shipped Source control set tests Source control system (3.7), not the letters: it is in its place at the first
draw in a working copy, its letters filling in as `git status` or `svn status` answers.

For lines with a slow field (the third row) the column is left out until a value lets an item pass, then comes in,
once. What was decided is kept per folder with the listing in the folder cache, so the next visit draws it at once; a
change in the folder decides it again. The line editor marks such lines with the tortoise (plan 32 3.1) and says under
them that the column may come in after the rows are drawn.

Leaving a folder for one where the lines do not pass takes the column out at the new folder's first draw, so the
shift then is part of the new listing being drawn, not a second step. A pane whose set sorts on a column not shown
keeps the sort; the values are all empty, so the sort falls through to the next.

**Where it is set: Manage sets.** In the columns' list (plan 28 3.3) each column's row gets, on its second line after
Fit, minimum and maximum, a combo box Show when: Always, Filter.

- **Always** (the default): nothing more; the row is as now.
- **Filter**: under the row's two lines a group box is drawn, the width of the row. Its header is the Show when
  label with the combo box itself, set to Filter (it moves there from the second line, so there is one Show when per
  column). Inside the box all of the filter, as Manage colouring has it for a colouring (`colouringpane.js`, `.fl-*`,
  `filterlines.js`): the lines (`drawLineRows`) with the arrows up and down at their left, the buttons Add, Remove and
  Lines from filter... (a copy of a kept filter's lines), the line editor of the line chosen (`drawLineEditor`), and the
  problem text when the brackets do not match. A new Filter starts with one line, Name, as a new filter line does.
- **The splitter.** Under the group box a splitter, the width of the box: dragging it makes the box higher or lower;
  the lines' list takes the room, scrolling when there are more lines than fit. The height is kept per set and column
  in Manage sets' own window state (as its size is), not in the column set: it is how the window looks, not what the
  set does. A box without a kept height fits its lines and the line editor.
- **Back to Always** in the header's combo box: the group box and its splitter go, the lines are taken out of the set.
  While Manage sets stays open, Filter again brings back the lines the column had.

The columns' list scrolls as a whole when group boxes make it higher than its place. A row's selection, its grip and the
arrows that move a column (plan 28 3.3) work on the row with its group box: they move together.

In `columnsets.json` a column's `"showWhen": [lines]`, each line as in `filters.json`; absent: Always. A pane's own
generic columns (plan 11 3.2) are a copy of a set's, so they carry it too. Select columns (plan 28 3.7) lists a column
whose filter does not pass among the shown ones, marked "(not here)", so it is not added a second time.

The combo box, the group box and the splitter are the choice group of plan 51 (`choicegroup.js`), shared with the
other windows where a choice brings fields.

What can be: Manage sets stays a modal floating window (plan 14 3.7); the group box is part of it, not a window.

### 3.5 The id

The column's id becomes `scm`, its title Source control, its kind `scm`. The id `git` is read as `scm` where it can be
saved: the column sets (`columnsets.json`), a pane's own columns and sort (projects, pane memory), filter lines
(`filters.json`), colouring lines and colouring columns (`colouring.json`), and macros where they name a column [not yet
checked whether any macro API takes a column id]. They are written back as `scm` on their next save. The item field
`x.git` becomes `x.scm` (its letters) and `x.scmSystem`; the message `op: 'git'` becomes `op: 'scm'`; `GitStatus`
becomes `SourceControl` with Git and SVN as two readers.

### 3.6 Filters: the words and new fields

Filters, colourings and Show when test the words, as now: the field Source control's values are the words of 3.1
(Locked and External among them). An item can have two words (`Modified`, `Locked`), so the list kind's `in` holds when
any of the item's words is in the line's list: `in Locked` finds every locked file, changed or not; `in Modified`
finds a modified file whether locked or not.

Filter-only fields (as Full path and Contents are: in filters, colourings and Show when, not columns):

- **Source control system** (a list: Git, SVN): the system of the working copy the item lies in (3.2), for every item
  in one, changed or not; no value outside one. `Source control system has a value` is "in source control". From the
  upward look made with the listing (3.2): no `git` or `svn` started for it.
- **Folder holds**: the item's own folder holds a file or folder whose name matches.
- **Parent folder holds**: the folder above the item's folder holds one.
- **A folder above holds**: any folder above the item's folder, up to the drive or share, holds one.

The three Holds fields take wildcards (`;` between them) as their condition, matched against the names of the files
and folders there, hidden ones included (`.git`, `.svn` are hidden). Not, Or and brackets join them as any line: "this
folder or any above it" is `Folder holds` Or `A folder above holds`, which costs no more than one field doing both would (the
same looks, each kept per folder), so there is no such field. Every item of a folder gets the same answer, so in a
filter they keep or drop a folder's items together (all files of folders holding a `.csproj`). They are looked up by
the host with the listing, for the patterns the pane's Show when, filter and colouring use, and kept with the listing
in the folder cache (3.4); a change in a folder looked at (the watcher) looks again.

### 3.7 Shipped sets

- `src/defaults/colouring.json`: the three Git colourings become Source control colourings on `scm`, the same words
  and colours (pane1 to pane3). Names: "Source control modified, added, renamed", "... untracked", "... deleted,
  conflict".
- `src/defaults/columnsets.json`: the set Git becomes Source control, with
  `{ "id": "scm", "width": 3 }` (room for two letters) and Show when `Source control system has a value`; the header
  title cut to the width as any header is, its tooltip the full title. The comment's list of ids gets `scm` in place of `git`, and the comment
  describes `showWhen`.

### 3.8 Tests

- `SourceControl` on a temporary Git repository (as the Git tests now, `ColumnsTests.cs`): every letter of 3.1, the
  folder roll-up, conflict as `C`.
- The same on a temporary SVN working copy (`svnadmin create`, `svn checkout file:///...`), with an external and a
  locked file (`svn lock`): `ML`, `L`, `X`; skipped when `svn` or `svnadmin` is not on PATH, with the reason in the test
  output.
- Nesting: a Git repository inside an SVN working copy and the reverse; the nearest wins.
- Outside a working copy: no process started (no `git` or `svn`), status null.
- Show when, in the page (Jint, as `setFor` now): every example of 3.4 with a pane where it passes and one where it does
  not; a list moving between them; a tree with one expanded folder where it passes; a scrap with items from a folder
  where it passes and from one where it does not; no lines: always shown; an empty folder.
- No shift: a list going into a working copy with the shipped set has the column at its first draw, before the letters
  come; a folder read from the folder cache the same; lines with a slow field bring the column in once, and at the
  next visit at the first draw.
- The new fields: Source control system in a Git, an SVN and a plain folder; Folder holds, Parent folder holds and Above
  holds each with the name in the folder, its parent, a folder higher up, and nowhere; a hidden `.git`; two joined with
  Or; Folder holds for a scrap's items from two folders.
- Filters: `in` with two words on an item.
- Reading `git` as `scm`: a column set, a filter line and a colouring line with `git` load and work.
- By hand: a real SVN working copy and a real Git repository, the hint, the colours of the shipped set in each theme;
  Manage sets: Always and Filter in the combo box, the group box with its header, the lines and their buttons, the
  splitter and the height kept, back to Always, Shown off over a filter.

## 4. Open questions

None.

## 5. Not used

## 6. As built

Built 2026-12-13 on branch `plan01-foundation`.

### 6.1 The host

`src/Shell/SourceControl.cs` replaces `GitStatus.cs`: `Find` (the upward look), `Of` ({ system, status }), `Facts` (the
system and the Holds keys asked), `Holds` / `AboveHolds`. Git as before (conflict now `C`); SVN by `svn status --xml
--no-ignore --depth infinity`, parsed as XML. Differs from 3.1: only a `lock` element makes L; `wc-locked` is SVN's own
working-copy lock (an interrupted operation), not a user's lock, so it is left out. An external deeper under a folder
does not count in that folder's roll-up (it is a working copy of its own). Messages: `scm` (was `git`), `folderFacts`
(new), `list` takes `holds` and its answers carry `facts`; `FilterEngine.Needs` has `Scm` and `Facts`, and keeps what it
read per folder for as long as it is used (a search's rules no longer read a folder's status per item).

### 6.2 Show when and the folder's facts in the page

Differs from 3.4 and 3.6, where the facts and the decisions were to be kept in the folder cache: they are kept in the
page, per folder (`folderFacts`, app.js) and per place and column (`showWhenKnown`, columns.js), for as long as the
window is open; a change in a folder forgets its facts, asked again when needed. The facts still come with the
listing, before its first part is drawn, so a column tested on them is there at the first draw. Every listing asks for
the Holds keys of every set in use (`holdsWanted`: the column sets, the panes' columns and filters, the kept filter
sets, the colourings). A scrap's items ask for the facts and the letters of their folders (`askFolderFacts`,
`askScmPerFolder`). A tree tests the rows it shows (`flat`), not every node read. A Show when with a problem (brackets)
shows the column, also in an empty folder. The time of the upward look: [not yet measured].

### 6.3 Manage sets

The column chosen marks its two lines only, not its Show when box, so the field with the focus in the box shows as
anywhere (asked after the first build).

Show when is a combo box on a column's second line; Filter draws the box under the column with `choicegroup.js` (plan
51's choice group, built here: the row, the box headed by the same combo box, the splitter for a list) and the line
editor of `filterlines.js`, loaded by `columnsets.html` with `filters.js`. Differs from 3.4: only the chosen column's box
edits (its lines, arrows, Add, Remove, Lines from filter..., the editor); another column's box shows its lines in short,
and a click on it chooses that column. Removing the last line makes it Always (a column set keeps no empty Show when).
The box's height is kept per set and column with the Manage sets pane (`boxHeights`, as its `split`).

The Holds fields are titled Folder holds, Parent folder holds and A folder above holds, so typing "folder" finds all
three (asked after the first build).

### 6.4 The id and the shipped sets

The host reads `git` as `scm` in column sets (columns, sorts, Show when lines); the page in everything it is sent
(`gitToScm`: column sets, filter sets, colouring sets, a pane's columns and filter). The shipped set Git is Source
control; your order and your folders' choices naming Git follow it, unless you have a set of your own named Git.

### 6.5 Tests

`SourceControlTests` (Git letters with a conflict and a rename; SVN with an external, locks, a missing file, ignored,
from a lower folder; nesting both ways and `.git` as a file; Folder, Parent and A folder above holds, a hidden name);
`FiltersTests.FolderFactsTwoWordsAndTheOldId`; `ColumnsTests.ShowWhenLeavesOutAColumnNoItemOfThePanePasses`; the column
set tests for the renamed set and the old id. The full suite: 403 of 403 passed. The SVN test ran (svn 1.9.4 here); it
writes a line and passes when `svn` or `svnadmin` is not on PATH. Checked by hand by the user (2026-12-13).

### 6.7 A listing waiting for a thread

Found after the build (the user's diagnostics of 2026-12-13 13:14): a folder once listed in 1 ms took 2640 ms. The
folder's facts were looked up on the thread pool before the listing (`Task.Run`), and the pool was held by `git
status` runs: each holds its thread until git ends, and a tree asks for every folder it has read. Now the facts are
looked up at once on a local disk (a few file tests) and on a thread of their own on a share; `scm` and `folderFacts`
run git, svn and their looks on threads of their own (`MainForm.OwnThread`), not on the pool. The number of git runs
at a time is not limited [not yet measured whether that is needed].

### 6.6 The help page

Asked during the build: the letters where a user can act on them. `src/defaults/help/source-control.md`, the first
page of plan 52's help folder; nothing opens it until plan 52 is built.

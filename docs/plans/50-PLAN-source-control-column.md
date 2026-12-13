# Plan 50: A Source control column: one letter per item, Git and SVN, shown only where there is source control

Status: not started; see Status.

- 2026-12-13: draft.

Builds on the Git status column (`docs/plans/executed/11-PLAN-columns.md` 3.1, `src/Shell/GitStatus.cs`, the column `git`
in `src/web/columns.js`), its colours in the shipped colouring set (`docs/plans/executed/46-PLAN-colouring-sets.md` 3.9,
6.11) and the column sets (`docs/plans/executed/28-PLAN-column-sets-window.md`).

## 1. What the plan is about

The Git status column shows a word (Modified, Untracked, ...) and only for Git. Wanted: a Source control column that
shows one letter per file or folder, for Git and for SVN at least, coloured by its value as any column can be. A pane
whose column set holds it shows it only when one of the pane's folders is under source control; elsewhere the column
takes no room.

## 2. The solution, in brief

The Git status column becomes the Source control column (`scm`): one letter per item, the word and the system (Git or
SVN) in its tooltip. The host finds the working copy a folder is in by looking upward for `.git` or `.svn`, then asks
`git status` or `svn status` and turns both into the same letters, with the folder roll-up the Git column already has.
A pane shows the column, when its set holds it, only while at least one of its folders is in a working copy; until then
the column is left out of the layout as if hidden. Filters and colourings keep testing the words; the shipped colourings
and the Git column set move to the new column. The old id `git` is read as `scm` wherever it is saved.

## Status

### Built

| Part | What | Reference |
|---|---|---|

### Not yet built

| Part | What | Waits for | Reference |
|---|---|---|---|
| Letters | One letter per state, the word and the system in the tooltip | -- | 3.1 |
| Find the system | `.git` or `.svn` upward from the folder; nearest wins | -- | 3.2 |
| SVN status | `svn status` into the same letters and folder roll-up | Find the system | 3.3 |
| Shown only with source control | The column in the layout only while a folder of the pane is in a working copy | Find the system | 3.4 |
| Id `scm` | The column renamed; `git` read as `scm` in sets, sorts, filters, colourings, panes | -- | 3.5 |
| Shipped sets | The colourings and the column set on the new column; one-letter width | Id `scm` | 3.6 |
| Tests | Git, SVN, nesting, the show rule, old id read | all above | 3.7 |

## 3. Details

### 3.1 The letters

One set of letters for every system, so a colouring or a filter works the same in a Git and an SVN folder:

| Letter | Word | Git (porcelain XY) | SVN (status column 1, and tree conflicts) |
|---|---|---|---|
| M | Modified | M in X or Y; T (type change) | M; R (replaced); property change (column 2 M) |
| A | Added | A | A |
| D | Deleted | D | D; ! (missing) |
| R | Renamed | R, C | -- (SVN has no rename; a move shows as A and D) |
| C | Conflict | U in X or Y; AA; DD | C; column 2 C; tree conflict (column 7 C); ~ (obstructed) |
| U | Untracked | ?? | ? |
| I | Ignored | !! | I |

A tracked item without changes has no letter, as now. The conflict is `C`, not `!` as in `GitStatus.Code` today: the
column shows letters only. SVN's `X` (external) and `L` (locked) get no letter: [not yet checked] whether users want
them; see Open questions.

A folder's letter is the roll-up `GitStatus.FolderStatus` already makes (conflict; else A when every change under it is
an added file, M otherwise; else U; I only when the folder itself is ignored), the same for SVN. `svn status` names an
unversioned or ignored folder itself, as `git status` does, so the same code serves both.

The cell holds the letter, centred. Its tooltip: `Git: Modified`, `SVN: Conflict`. The sort is by the word, as now.

### 3.2 Which system a folder is in

The host looks upward from the folder for a `.git` (a folder, or a file: a worktree or submodule) or a `.svn` folder.
The nearest wins, so a Git repository inside an SVN working copy is Git, and the other way round. Nothing found: the
folder is not under source control, and no process is started. Today `git rev-parse` is started for every folder
when the column is shown; the upward look replaces it, which also keeps `git` from starting for folders outside a
repository.

The answer to the page becomes `{ system: "git" | "svn", status: { name: letter } }`, or `status: null` outside a
working copy or when the tool is not installed (`Win32Exception`, as now). A share is checked first, as now
(`NetworkGuard.Reachable`).

### 3.3 SVN

`svn status --xml --no-ignore --depth infinity` in the folder (not `-q`: untracked items are wanted). The XML gives
per entry its path, `item` (column 1 as a word: modified, added, deleted, replaced, conflicted, unversioned, ignored,
missing, obstructed, external) and `props` and `tree-conflicted`; the XML is parsed rather than the fixed columns, which
shift between SVN versions. Paths are relative to the folder, so the code that cuts a path to the item of this folder
is shared with Git. `svn` must be on PATH: the command-line client (TortoiseSVN's optional command-line tools, or
another client). Without it the folder counts as not under source control (3.4).

The cost: `svn status` reads the whole working copy under the folder; on a large one at its top that is slow
([not yet calculated]). It runs off the UI thread, as `git status` does, and the column is empty until it answers.
The folder watcher's refresh asks again, as for Git; SVN 1.7+ keeps its database in `.svn\wc.db` at the top, so
`status` does not write in the folder watched (unlike git's index, hence `GIT_OPTIONAL_LOCKS=0`) [not yet checked].

### 3.4 Shown only where there is source control

The column, when the pane's column set holds it and does not hide it, is shown while at least one of the pane's
folders is in a working copy:

- A list: its folder. A search result list or a flat view: the folders its items lie in (`FilterEngine` already reads
  the status per folder).
- A tree: the folders read so far (its root and every expanded folder); expanding a folder in a working copy can
  bring the column in.

Until the answer for the pane's folders comes, the column is left out. It comes in (and goes) with the next layout,
as a column switched on in the set would: the name column's fitting gives it room. Leaving a repository for a folder
outside one takes it out again. A pane whose set sorts on the column keeps the sort; without the column the values are
all empty, so the sort falls through to the next.

So that a pane can know without the column shown, the status is asked whenever the set holds the column (shown or
not by this rule), as it is now when the column is shown or a colouring or filter tests it. The upward look (3.2) keeps
that cheap for folders outside a working copy.

Not changed: "hidden" in the column set stays the user's own switch; this rule only applies to a column that is not
hidden. Manage sets shows the column as in the set, whatever the pane shows.

### 3.5 The id

The column's id becomes `scm`, its title Source control, its kind `scm`. The id `git` is read as `scm` where it can be
saved: the column sets (`columnsets.json`), a pane's own columns and sort (projects, pane memory), filter lines
(`filters.json`), colouring lines and colouring columns (`colouring.json`), macros that name a column [not yet
checked whether any API takes a column id]. They are written back as `scm` on their next save. The item field `x.git`
becomes `x.scm` and `x.scmSystem`; the message `op: 'git'` becomes `op: 'scm'`; `GitStatus` becomes `SourceControl` with
Git and SVN as two readers.

### 3.6 Shipped sets

- `src/defaults/colouring.json`: the three Git colourings become Source control colourings on `scm`, the same words
  and colours (pane1 to pane3). Names: "Source control modified, added, renamed", "... untracked", "... deleted,
  conflict".
- `src/defaults/columnsets.json`: the set Git becomes Source control, with `{ "id": "scm", "width": 2 }`; the header
  title cut to the width as any header is; the tooltip on the header gives the full title. The comment's list of ids
  gets `scm` in place of `git`.

### 3.7 Tests

- `SourceControl` on a temporary Git repository (as the Git tests now, `ColumnsTests.cs`): every letter of 3.1, the
  folder roll-up, conflict as `C`.
- The same on a temporary SVN working copy (`svnadmin create`, `svn checkout file:///...`); skipped when `svn` or
  `svnadmin` is not on PATH, with the reason in the test output.
- Nesting: a Git repository inside an SVN working copy and the reverse; the nearest wins.
- Outside a working copy: no process started (no `git` or `svn`), status null.
- The rule of 3.4 in the page: a list outside a repository has no column; navigating into one brings it; a tree with one
  expanded folder in a repository shows it.
- Reading `git` as `scm`: a column set, a filter line and a colouring line with `git` load and work.
- By hand: a real SVN working copy and a real Git repository, the colours of the shipped set in each theme.

## 4. Open questions

1. SVN's external (`X`) and locked (`L`, and `K` for a lock of your own): a letter of their own (and a word for
   filters), or nothing as planned?
2. A scrap pane holds items from many folders: does the column show there when any item's folder is under source
   control (as a search result list), or never?

## 5. Not used

## 6. As built

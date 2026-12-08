# Plan 43: A Git history pane

Status: not started; see Status.

- 2026-12-07: draft.

Takes the read-only part of GitM8 (`D:\Projects\GitM8`, a WPF Git client that runs `git.exe`) into Foldex. GitM8 stays
a program of its own for everything that changes a repository. Foldex's Git column
(`src/Shell/GitStatus.cs`, plan 11 3.1) already runs `git.exe` per folder; this plan adds the history.

## 1. What this is about

Foldex shows which files Git sees as changed (the Git column), but not the history: the commits, their graph, what a
commit changed. For that you leave Foldex for a Git client, which then has to be pointed at the same folder again.

## 2. The solution, in brief

A new kind of child pane, Git history, that follows its parent as a list does: it shows the history of the repository
the parent's folder is in, as a commit list with its graph, and below it the files of the commit focused and the diff
of the file focused. Read-only: nothing in the repository changes. It is a pane with a page of its own (as the
preview), docked or floating. The Git work is GitM8's Git layer taken over as Foldex's own copy, its views written
again as a Foldex page. An action Open in GitM8 hands the repository to GitM8 for everything else.

## Status

### Built

### Not yet built

| Part | What | Waits for | Reference |
|---|---|---|---|
| Git layer | GitM8's log, commit details, diff and graph layout as Foldex's own host code | -- | 3.1 |
| The pane | the child kind Git history: commit list with graph, files, diff; docked or floating | open questions 1, 2 | 3.2 |
| Following | what it shows for the parent's focused item, and when it reads again | open question 1 | 3.3 |
| Open in GitM8 | an action: GitM8 started on the repository | open question 4 | 3.4 |
| Settings and menus | New child pane > Git history, the ribbon, keys | -- | 3.5 |

## 3. Details

### 3.1 The Git layer

GitM8's `Git/Git.cs` (runs `git.exe`), `Git/GitRepo.cs` (only the reading calls: `GetLogAsync`, `GetRefsAsync`,
`GetCommitDetailsAsync`, `GetCommitFileDiffAsync`), `Git/Models.cs` (`CommitRow`, `CommitDetails`, `FileChange`,
`RefInfo`), `History/CommitGraph.cs` (`Layout` only; its `GraphCell` is WPF) and `Diff/FileDiff.cs` (`Parse` only)
are taken over as a copy under `src/Git/`, as Foldex took LexPen's code before (plan 42 is the same way for folder
compare). They have no package and no WPF in the parts taken. A shared library for both programs is not made: two
programs with their own release pace, and the parts taken are small and settled.

The host answers the pane's asks (log, details, diff) as messages, as it does for the preview. A log is read in pages
(`maxCount`), so a repository with a long history shows its first commits at once.

### 3.2 The pane

A pane with a page of its own (a `PageView`, `docs/plans/executed/14-PLAN-floating-panes.md` 3.0): docked or floating,
both, as every such pane (the list in plan 14 3.7 gets its row).

- Top: the commits, newest first, each row the graph (drawn from `CommitGraph.Layout`'s lanes), the message's first
  line, the branch and tag labels, the author and the date (Foldex's date format, setting dateFormat).
- Below: the files of the focused commit with their status letter (M, A, D, R) in a tree of folders, as GitM8's change
  tree.
- Below that, or at the right: the diff of the focused file, inline, coloured as the theme's.
- The words of the project apply: the focused commit is the one whose files show; there is no selection of commits.
- Its look is Foldex's theme; nothing of GitM8's look is taken.

### 3.3 Following

The pane is a child (`Layout.follow`): when the parent focuses a folder, the pane shows the history of the repository
that folder is in (`git rev-parse --show-toplevel`). The same repository: nothing is read again, the pane stays where
it is. Outside a repository: a message in the pane ("Not in a Git repository"), as a list shows one for a folder it
cannot read. Whether the history is the whole repository's or only the focused folder's (`git log -- <folder>`) is
open question 1.

The pane reads again when the repository's `HEAD` or refs change ([not yet checked]: whether the folder watcher of the
parent sees `.git` changes, or the pane needs a watcher of its own on `.git`).

### 3.4 Open in GitM8

GitM8 takes a repository path as its first argument (`App.xaml.cs`: `new MainWindow(e.Args[0])`). The action Open in
GitM8 starts it on the repository of the active pane's folder. How Foldex finds `GitM8.exe` is open question 4: GitM8
has no installer registration as LexPen has (`Applications\LexPen.exe`, `MainForm.cs`).

### 3.5 Settings and menus

- New child pane (the pane menu, the ribbon's New group) gets Git history beside List, Tree and Preview.
- The settings newChildShow / newRootShow do not offer it: a Git history pane is only made on purpose.
- Keys: [not yet checked] which free key, if any; none is needed for a first build.

### 3.6 Tests

- Host: the Git layer against a test repository made in the test (`git init`, commits, a branch, a merge): the log's
  order and parents, the graph's lanes for the merge, a commit's files, a diff parsed.
- Outside a repository: the message, no error.
- Manual: a child of a tree, walking the tree into and out of repositories; floating and docked again; a long history
  paged.

## 4. Open questions

1. What does the pane show: the whole repository's history, or only the commits that touch the parent's focused
   folder (and, with a file focused in a list parent, that file's history)?
2. The diff: in the pane, as GitM8 shows it, or handed to LexPen's compare (two files, as plan 42 3.4 does for a file
   pair)? In the pane needs no LexPen; LexPen gives a side-by-side view for free.
3. Should the pane be usable as a root (no parent), on a repository chosen by hand, or only as a child?
4. GitM8's path: a setting (a file picker in Settings), a search next to Foldex's own folder, or a registration GitM8's
   build adds?

## 5. Not used

## 6. As built

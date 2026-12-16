# Plan 58: Source control letters read again when git changes them

Status: executed; see Status.

- 2026-12-16: draft.
- 2026-12-16: executed.

Builds on the Source control column (`docs/plans/executed/50-PLAN-source-control-column.md` 3.1 to 3.3, MainForm's op
`scm` and its event `scmFresh`) and on how a window tells the host the folders it shows (`web/app.js` tellWatched, op
`watch`). LexPen is the model: it reads its git marks again when the working copy's `.git\index` is rewritten
(`LexPen/src/MainForm.cs` OnTreeEvent); Foldex does the same, and also for a worktree or submodule, whose index is not
in the working copy (LexPen does not look there).

## 1. What the plan is about

The Source control letters of a folder's items are asked when the folder is shown, and again only when something in
that folder changes on disk (plan 50). A commit, a stage, a checkout or a reset changes git's own data, not the files of
the folders shown, so nothing asks again: a file committed in another program keeps its M in the list and in the tree
until the folder is opened again. Seen on 2026-12-16: `D:\Projects\Bank_Connect\ADR-cleanup\docs\deviations` and its
file kept M after a commit two seconds after the folder was shown. That working copy is a worktree: its `.git` is a
file pointing to `D:\Projects\Bank_Connect\Main\.git\worktrees\ADR-cleanup`, so even a watch of the working copy itself
would not see the commit.

## 2. The solution, in brief

The host watches the git index of every working copy a window shows a folder of: the folder's own working copy, or,
for a folder outside one, the working copies that are its subfolders. The index is found through `.git`, a folder or a
file naming the real git folder (worktree, submodule). When the index is rewritten, the host asks git again for each
folder shown in that working copy whose letters were asked before, and tells the windows showing it the new letters
when they differ (`scmFresh`, as the op `scm` does). Local drives only; SVN not.

## Status

### Built

| Part | What | Reference |
|---|---|---|
| Git folder | `.git` as a folder or a file (`gitdir:`) to the folder holding the index | 3.1; 6 |
| Index watch | per git folder one watcher, for the windows' shown folders, off the UI thread to set up | 3.2; 6 |
| Letters again | the shown folders of that working copy asked again, `scmFresh` to the windows showing them, pane pages too | 3.3; 6 |

### Not yet built

| Part | What | Waits for | Reference |
|---|---|---|---|

## 3. Details

### 3.1 The git folder

`SourceControl.Find` already finds the top of the working copy (the nearest `.git` upward). Its git folder is `.git`
when that is a folder; when it is a file, its line `gitdir: <path>` names it (a worktree:
`<main>\.git\worktrees\<name>`; a submodule: `<parent>\.git\modules\<name>`), relative to the top when not a full
path. The index is the file `index` in that folder. A file without that line: no git folder, nothing watched.

### 3.2 The watch

The op `watch` (every window, the folders its views show, as the page sends them now) also goes to a new
`Shell.ScmWatch`, as it goes to the folder cache. For each folder shown, on a worker thread (finding the top looks at
the disk upward; outside a working copy the folder's subfolders are looked at, as `SourceControl.Of` does for them):

- in a working copy: that working copy's git folder;
- outside one: the git folders of its subfolders that are the top of one (their rows carry the letters of what is under
  them, plan 50 3.2).

One `FileSystemWatcher` per git folder, not recursive, for the file name and last write, kept while any window shows a
folder for it and dropped with the last one (a window closed lets go of all of its). Git rewrites the index as
`index.lock` renamed to `index`, so the rename to `index` counts as well as a change of it; nothing else in the git
folder does. Several changes in a row (a commit writes it more than once) count as one, 300 ms after the last, as
FolderWatch does.

Our own `git status` does not rewrite the index (`GIT_OPTIONAL_LOCKS=0`, plan 50), so asking again does not make the
watch fire again. Another program's status may rewrite it (an IDE); then the letters are asked again each time, which
is the cost of being current.

Not covered: folders on a share (finding the top there could wait on the network; their letters stay as plan 50 has
them), SVN (whether `svn status` itself writes `wc.db` is [not yet checked], which could make the watch fire on its
own asking), and a commit that does not rewrite the index (`git commit` with nothing staged writes nothing; then the
letters did not change either).

### 3.3 Asking again

The index of a git folder rewritten: every folder shown by a window for that git folder whose letters were asked before
(`SourceControl.Known`) is asked again on a worker thread (`OfAndKeep`). When the answer differs from the one kept, the
windows showing that folder are told `scmFresh` with the new letters, as the op `scm` tells it; the page's `scmFreshCame`
puts them on every item of that folder in its views (the list's items, the tree's rows whose folder it is) and sorts,
filters or draws again where they changed. A folder never asked (no Source control column, no colouring or filter
testing it) is not asked now either.

`scmFresh` goes to the pane pages as well (PageEvents in `web/pagedviews.js`), as `folderChanged` does: a list or tree
in a pane page of its own takes the letters there.

### 3.4 Tests

- `SourceControl.GitFolder`: a working copy with a `.git` folder; one with a `.git` file with a full and with a relative
  `gitdir:`; a `.git` file without that line.
- `ScmWatch`: with a temporary working copy made by `git init` (skipped without git): a folder shown, `index` rewritten
  by `git add`, the callback names that folder; a folder outside a working copy with one as its subfolder, the same; the
  window let go of, no callback.
- By hand: a folder in a worktree shown with the Source control column, a file changed (M), then committed in another
  program: the M goes within a second or so, in the list and on the folder's row in the tree.

## 4. Open questions

None.

## 5. Not used

## 6. As built

- Git folder: `SourceControl.GitFolder(top)`, and `SourceControl.GitFoldersFor(folder)` for a shown folder (its working
  copy's git folder; outside one, those of its subfolders with a `.git`; an SVN working copy gives none).
- Index watch: `Shell/ScmWatch.cs`, made next to FolderWatch in `AppHost.Open` (it needs the UI thread's
  synchronization context, there once a window is made). `MainForm`'s op `watch` passes every folder shown to it, the
  cached ones too (FolderWatch gets only the others); a window closed is forgotten (`AppHost.Closed`). The git folders
  of newly shown folders are found on a worker thread; folders on a share are left out (`NetworkGuard.IsNetwork`).
- Letters again: `AppHost.ScmChanged` asks each folder named again with `OfAndKeep` on a worker thread, only when
  `SourceControl.Known` has it, and tells `scmFresh` to each window showing it when the answer differs. `scmFresh` is
  in `PageEvents` (`web/pagedviews.js`), so pane pages get it too; the page's `scmFreshCame` was there already.
- Tests: `ScmWatchTests`: the git folder of a `.git` folder, a `.git` file with a full and a relative `gitdir:`, one
  without that line, and none; with repositories made by git: `git add` in a repository names the folder shown in it
  and the folder outside it that holds it as a subfolder, not the worktree's folder; `git add` in the worktree names
  the worktree's folder (its index in the repository's `.git\worktrees`); a window forgotten is no longer told. The
  tests run ScmWatch on an STA thread of their own with Windows Forms' synchronization context. Full suite: 415 of 415
  passed on the second run; the first had one failure in `FolderSizesTests.WhatARecordTakes` (a memory figure, seen
  failing by chance before this change too).
- Not checked by hand yet: a commit in another program clearing the M in the list and the tree.

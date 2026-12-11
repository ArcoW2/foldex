# Plan 47: Investigating half-read folders, trees that jump to their top, and history steps that go missing

Status: partly executed; see Status and 6. As built.

- 2026-12-11: draft.
- 2026-12-11: partly executed: the means (record, snapshot, self checks, log, debug builds only).
- 2026-12-11: partly executed: the first fix, a pane's state merged between its page and the window (6.7).

An investigation plan: it builds the means to see the defects, then fixes what they show. Builds on the tree
(`src/web/app.js` TreeView: `reveal`, `loadNode`, `reread`, `select`, `init`), the listing channels (`list`,
`listeners`, MainForm `List`), the folder cache (`src/Shell/FolderCache.cs`) and the history per pane
(`docs/plans/executed/17-PLAN-history-per-pane.md`: `recordStep`, `Layout.record`, `keepStep`, `go`). The latest fix in this area:
`a61e81e` (a re-read during a folder's first read took its channel, a reveal waited for ever).

## 1. What the plan is about

Folders are still shown half-read (some of their items missing, or an expander with nothing under it), and a folder
pane's tree still jumps back to its top (This PC, or the profile folder) while the user did not ask for that. Each
time it is fixed for one way it happens, it comes back another way. It cannot be reproduced on demand, and when it
happens nothing records what led to it. It makes the whole app untrustworthy: a file manager that shows a folder
wrongly cannot be believed about any folder.

The history per pane loses steps the same way: it works mostly, and sometimes a place the user went to is not in it.
Seen (2026-12-11): a root tree with a child list, the list active; a drive clicked in the drives bar opens in the
list (the tree goes to the drive); a folder double-clicked in the list; Back goes to where the tree was before the
drive, not to the drive. Back after a double-click in the list works as it should. Both go the same way through the
code (`goTo` and `Layout.execute`: the tree revealed, its focus set, the list following), so the difference is in
timing, which reading the code does not show.

## 2. The solution, in brief

First make it visible, then fix it. Foldex keeps a short record of what happened in every tree, listing and history,
at all times and cheaply. A key, Ctrl+Alt+Shift+D ("it is wrong now"), writes that record and a snapshot of everything Foldex
holds (every pane's state, every tree's nodes, the open listings, the folder cache's state, a screenshot) to one
folder for investigation. The same is written by itself when Foldex catches a wrong state on its own: a tree whose
focus went to its top without the user, a listing answered that does not match the disk, or a place gone to that its
history did not take. A log can be switched on (Ctrl+Alt+Shift+L) and off (Ctrl+Alt+Shift+O): from a snapshot on, every
event, mouse click and key stroke is written until it is switched off, so a problem that takes a while to show is
caught with what led to it. All of it only in a debug build, under the advanced setting Investigate problems (on
there by default). The causes found are fixed one by one, each with a test that reproduces it.

## Status

### Built

| Part | What | Reference |
|---|---|---|
| Event record | A ring of tree, listing, history and sync events in the window's page, the host's of listings and the folder cache | 3.2; 6.1 |
| Snapshot | Ctrl+Alt+Shift+D: page.json, host.json, window.png, disk.json in `Diagnostics\<date time>\` | 3.3; 6.2 |
| Self checks | Tree to its top, reveal not ended, cache differs from disk, history step missing, sync taking back a focus | 3.4; 6.3 |
| Log | Ctrl+Alt+Shift+L on, Ctrl+Alt+Shift+O off: events, clicks, keys and actions to `log.jsonl`, snapshots into its folder | 3.8; 6.4 |
| Debug builds only | The setting Investigate problems (Settings > App > Advanced), in a debug build only, on by default | 3.9; 6.5 |
| Fix: sync merge | A pane's state, written by its page and by the window, merged by revision; the missing history step after a drive click | 1; 3.6; 6.7 |

### Not yet built

| Part | What | Waits for | Reference |
|---|---|---|---|
| Check: tree children | A tree folder whose children differ from what its last listing gave | -- | 3.4 |
| Snapshot: rest | The place cache and StaWorker's queue in host.json; the folder one click away from the status line | -- | 3.3 |
| Review of the code | The ways a read can be left waiting, a focus reset or a step lost, checked one by one | -- | 3.5 |
| Fixes | Each further cause found fixed, with a test that reproduces it | snapshots or logs of the problems | 3.6 |

## 3. Details

### 3.1 What is known

- Two symptoms, maybe one cause: a folder shown half-read, and a tree's focus going to its top. A third, maybe of
  the same kind (state told between pages at the wrong moment): a history step that goes missing (1).
- Seen after a double-click in a child list on a folder (the tree reveals it), after Back and Forward clicked fast,
  and with no clear action. Not reproducible on demand.
- The missing history step, two candidates found by reading the code, neither confirmed:
  - Stale state told back. A tree pane runs in a page of its own (`pagedviews.js`). The window sets the tree's focus
    at once (`goTo`: `Layout.focus`); the tree's page still has to open This PC and the drive, and meanwhile tells
    its pane back (`sync`, `flush` in `viewpage.js`) with its old focus, which overwrites the window's. If the history
    is recorded then, it sees the old folder and only updates that step (`Layout.record`).
  - The debounce. Steps are recorded 400 ms after things rest (`recordStep`); a place left within that time (the
    folder opened right after the drive) is never a step of its own.
- Fixed earlier, each for one way: a newer reveal drops an older one still waiting (`ec2b519`); a re-read of a folder
  on its first read no longer takes its listing channel (`a61e81e`). The second was found by reading the code, not by
  seeing it happen: whether it was the cause of the user's case is not known.

### 3.2 The event record

A ring of the last events [size not yet chosen; it must cover the minutes before the user notices], in the page and
in the host, kept in memory, always on. Cheap: one small object per event, no formatting until written.

Page (one ring for the window, each event with its time and pane): a tree's `reveal` (start, each folder waited on,
dropped by a newer one, not found on its way down and what it fell back to, done); `loadNode` and `reread` (start,
done with the number of items, left waiting); `select` with what called it (user, reveal, init, a following child);
`init` and `setTop`; a listing asked (`list`: channel, req) and answered (`listing` parts, `listed`), and an answer
dropped because its req was no longer wanted; a pane's state `focus` written. History: `recordStep` asked (and by
what), `Layout.record` run (the pane, the place it saw, a step added or the current one updated), `keepStep`, `go`
(Back, Forward: from which step to which); a paged pane's `sync` arriving in the window, with the focus and location it
brought and what the window had before (so an overwrite shows); a `call` sent to a paged pane (method, the focus and
location in the record sent with it).

Host: every `List` (location, channel, req, from the cache or the disk, cancelled, the number of entries, the time);
every change told by a watcher and what the cache did with it; a folder's read started, finished, failed; a watcher
that died; `Check` after a cache hit and what it found different.

The temporary trace of `a61e81e` (kept as a patch in the scratchpad of that session) is the start of the page part,
made permanent and cheap.

### 3.3 The snapshot: Ctrl+Alt+Shift+D

Free in `src/defaults/keys.json` (looked at); action `debug.snapshot`, in the ribbon nowhere, in the key list as
"Write a snapshot for investigation". It writes to the data folder, `Diagnostics\<date time>\`:

- `page.json`: both rings of 3.2 (the host's asked for), the layout and every pane's state, each tree's nodes (id,
  loaded or loading, the number of children, expanded, the focused node, `revealSeq`, `rootLoading`), each list's
  location and entry count, the open `listeners` with their age.
- `host.json`: the folder cache (per folder: complete, reading, the number of items, watcher alive, pending changes,
  last used), the place cache, the listings running with their channel and age, StaWorker's queue, the version and
  commit.
- `window.png`: the window as it is.
- `disk.json`: for each folder shown in a tree or list, what is on disk now (the names), so a half-read folder shows
  as the difference.

A status line says where it was written, with the folder one click away. Nothing leaves the PC. The folder is small
enough to send [size not yet measured]; old snapshots are not deleted by Foldex.

### 3.4 Self checks

Foldex checks itself where a wrong state can be told from a right one, and writes a snapshot by itself when one fails
(at most one per [interval not yet chosen], with a status line message so the user knows; while a log is on, into the
log's folder, 3.8):

- A tree's focus goes to its top (This PC, the profile folder, a child tree's own folder) while the last user action
  was not one that goes there (Home, a click on it, Up at the top).
- A reveal or a folder read that has not ended after [time not yet chosen]: left waiting (the 3.1 kind).
- A listing answered from the cache that `Check` then finds different by more than the changes told since.
- A tree folder whose children differ from what its last listing gave.
- A place gone to by the user (a drive, a typed path, a path bar or bookmark click, `execute` on a folder) that is not
  in the history pane's steps once things rest.
- A paged pane's `sync` that takes back a focus or location the window set after the record it answers was sent.

A failed check is also a line in the log (Verbose), so it is seen even without a snapshot.

### 3.5 Review of the code

Next to the record, the ways it can happen are checked one by one in the code, each written down here as confirmed,
ruled out or open:

- Every path where a listing ends without `listed` reaching the one waiting on it: a cancel (MainForm `List` posts
  nothing when cancelled; the waiter must then be released by whoever cancelled it), a channel reused, a network
  share not reachable, an exception in the host. A waiter left waiting keeps a tree's reveal and that folder's
  children from ever arriving: half-read.
- Every place that resets a tree to its top: `init` followed by `select(ThisPC)` when the pane's state has no focus
  (`app.js` the pane made, the window loaded, panes shown again: several places), `setTop(null)` from `reveal` for a
  path outside the top, `goUpTop`. When does a pane's state lose its focus?
- `quickAccessChanged`, settings changed (`rereadAll`, the archives setting), `put` and its "focused row kept": can
  they drop the focused node?
- The history: the two candidates of 3.1; every place a paged pane's `sync` writes the pane's states in the window
  (`pagedReceive`), and whether a sync can be older than what the window set; every `recordStep` caller, and which
  places can be left within the debounce without a step.
- The folder cache: a folder read cancelled halfway; is it ever kept as complete with part of its items? A watcher
  that dies (the folder made again) while the folder stays complete.

### 3.6 Fixes and tests

Each cause found: a test that reproduces it first (the tree or the layout's history in Jint as `PanesTests` does, or
the host as `FolderCacheTests`), then the fix. The first is the missing history step of 1. The self checks stay after the fixes: they are how it is known that it does not
come back.

### 3.7 Trade-offs

- The record costs memory and a little time on every event. A ring of plain objects keeps both small; if it shows in
  a profile, the host part can be switched on by a setting.
- Self checks can be wrong (a jump to the top the user did want, by a way not listed). They only write a snapshot and
  a log line; they never change what is shown.
- A snapshot holds folder names and paths of the user's disk. It stays on the PC; the user decides what to send.

### 3.8 The log: on and off

Ctrl+Alt+Shift+L (action `debug.logOn`, "Start a log for investigation") writes a snapshot (3.3) to a new
`Diagnostics\<date time>\` folder and from then on writes to `log.jsonl` there, one line per entry, as it comes (a crash
keeps what came before it):

- every event of 3.2, not only the ring's last;
- every mouse click in any page (window, docked or floating pane): the button, Ctrl/Shift/Alt, the pane, the element
  (row, head, bar button, ribbon command) and the item under it;
- every key stroke in any page: the key with its modifiers, the pane, and the action it ran (or none). In a password
  field (an archive's password, a share's log-on) only that a key was typed, never which.

Ctrl+Alt+Shift+O (`debug.logOff`, "Stop the log") writes a closing snapshot into the same folder and ends the log. A
snapshot taken while the log is on (Ctrl+Alt+Shift+D, a self check) goes into the same folder, numbered, and is a line
in the log, so the log shows what came before and after it. While on, the status line shows that a log is being
written; Foldex closing ends it as Stop does. Both keys are free in `src/defaults/keys.json` (looked at).

### 3.9 Only in a debug build

All of this plan's means (the record, the snapshot, the self checks, the log) exist only in a debug build (`#if DEBUG`
in the host; the page is told by the host). There the advanced setting Investigate problems (`investigateProblems`)
switches them, on by default; a release build has neither the setting nor the keys' actions, and keeps no record.

So the copy Foldex is used from day to day (`C:\win32app\Foldex`, published `-c Release` per the README) investigates
nothing: to catch a problem in daily use, publish that copy `-c Debug` for as long as it is looked into.

## 4. Open questions

None.

## 5. Not used

## 6. As built

Built 2026-12-11. Host: `src/Diagnostics.cs`, notes in `FolderCache` and `MainForm.List`, the ops `diagSnapshot`,
`diagLogOn`, `diagLogOff`, `diagLines` in `MainForm`. Page: `src/web/diag.js`, loaded after `pagedviews.js` in the
window's page and every pane's page; the three actions in `actions.js`, their keys in `keys.json`.

### 6.1 The event record

- The page's functions are wrapped by `diag.js` where they are (TreeView `reveal`, `select`, `loadNode`, `reread`,
  `init`, `setTop`, `load`; ListView `load`, `reveal`; `list` and `events.listed`; `Layout.record`, `go`, `focus`;
  `recordStep`, `goTo`, `execute`, `pagedReceive`), so `app.js` carries none of it. `select`, `setTop` and
  `recordStep` note their caller (a few lines of the stack).
- A pane's page sends its events to the window's page (`diag` message), which keeps the one ring of the window:
  5000 events, a number chosen, not measured against minutes of use.
- Host ring, also 5000: `host.list`, `host.listed` (cancelled or not, the entries left, the time), `cache.read`,
  `cache.readDone`, `cache.readFailed`, `cache.waitRead`, `cache.changed` (during a read or not), `cache.watchError`.
  `Diagnostics.Note` is `[Conditional("DEBUG")]`: in a release build the calls and their arguments are not compiled.
- Not recorded: a listing's parts (`listing`), as too many; the place cache.

### 6.2 The snapshot

- The window's page gathers the layout, every tree and list pane's state (a paged pane's asked of its page, 2 s at
  most), its listeners and the ring; the host adds its own state (version, running listings, the folder cache per
  folder: `FolderCache.Dump`) with its ring, the window drawn by PrintWindow, and the folders shown as they are on disk
  (a list's folder, a tree's own folder and its open folders, 200 per tree at most).
- The status line says where it was written; the folder is not one click away yet.

### 6.3 The self checks

- Tree to its top: a root tree's `select` of a top row from deeper down, with no click or key in that pane's page nor
  in the window's within 1 s.
- Reveal not ended: a reveal still the tree's current one 30 s after it started.
- Cache differs: `FolderCache.Check` after a listing from the cache finds items different although every change told
  was put in (`Diagnostics.Failed`); every window is told (`diagCheck`) and writes a snapshot.
- History step missing: 3 s after `goTo` or `execute` on a folder, the place is in none of the history pane's steps.
  This is the check for the drive clicked from the bar (1).
- Sync taking back: a paged pane's `sync` that sets the window's focus of that pane back to what it was before the
  window set it, within 2 s.
- A failed check notes `check.failed` and writes a snapshot, at most one a minute (`check.throttled` noted when one is
  skipped). Not built: the check on a tree folder's children against its last listing.

### 6.4 The log

- Ctrl+Alt+Shift+L: the host opens `Diagnostics\<date time>\log.jsonl` (written per line, so a crash keeps it), the
  pages start recording clicks (element, item, button, modifiers, active pane), keys (key, modifiers; in a password
  field only "(hidden)") and the actions run; a snapshot is written into the log's folder (`snapshot-1`, ...). The
  status line shows LOG while on.
- Ctrl+Alt+Shift+O: a closing snapshot, then the log ends. Foldex closing ends it without a closing snapshot.
- Clicks and keys in the window's page and the tree, list and scrap pages; not in the other panes' pages (Settings,
  Log, Manage ...).

### 6.5 Debug builds only

- `Diagnostics.Available` is `#if DEBUG`; the setting `investigateProblems` (default true) is in `defaults\settings.json`
  for both builds, its row (`debugOnly`) shown only when the host's settings say `investigate`.
- In a release build the three actions exist but are never enabled, so their keys do nothing and F1 lists them greyed.

### 6.6 Tests

- `DiagnosticsTests`: the ring; the log on and off, a snapshot during the log in its folder; a snapshot's files, a
  folder not there written as why not. In a folder of the test's own (`Diagnostics.Root`), never the data folder.
- The page part: parsed and checked for names declared twice on each page (`WebFilesTests`); the keys name known
  actions (`KeysAndRibbonTests`). Not run in the app by me: Ctrl+Alt+Shift+D, L and O, and a self check firing, are
  to be checked by hand.

### 6.7 The first fix: a pane's state merged between its page and the window

Found by the first snapshot (2026-12-11, `check: sync took back the focus the window set`): the drive E: clicked in
the drives bar from a child list of the tree on D:. `goTo` sent the tree's page `reveal(E:\)` with the pane as the
window had it (focus D:\), then set the focus to E:\ in the window. The tree's page took that record and, during the
reveal, told its pane back (`sync`, focus D:\), which overwrote the window's E:\; the history recorded D:\ again and
E:\ was never a step.

The cause is not `goTo`'s order but how a paged pane's state is shared: the page and the window both write it (the
window in `Layout.focus`, following, Back and Forward; the page for every click and move), the page got the window's
version only with a method sent to it, and the window took every sync whole. Any change the window made after its
last record to that page was taken back by the page's next sync.

The repair:

- Every record the window sends a pane's page (its init, a method, a function run, a catch-up) carries a revision; the
  window keeps the last one sent and, as the base, the pane's fields (all but `WindowFields`) as sent.
- The page keeps the revision it took last and sends it with every sync; a record older than the one it took (queued
  while it loaded) it leaves.
- A sync of an older revision than the last sent says nothing of the pane's fields: the page has not yet taken the
  newest record and will take it over what it said.
- A sync of the current revision is merged with the window's fields against the base (`mergeShared` in `panes.js`):
  per key, down through objects (an array is one value), the page's change, the window's change, or the window's
  when both changed. When the result is not what the page has, the window sends it as a new record (`record`), so the
  page catches up; else the page's fields are the new base.
- In the drive case: the page's focus D:\ is the base's, the window's E:\ is kept and sent to the page.

Tests: `PanesTests.APagesSyncAndTheWindowsChangesAreMerged` (each rule of the merge; `sameValue` ignores the order of
keys). The self check on a sync taking back a focus (6.3) stays, to show another way should there be one. Not yet
checked in the app by hand: the drive case again, Back after it.

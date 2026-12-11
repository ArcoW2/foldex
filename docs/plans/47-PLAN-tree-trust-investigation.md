# Plan 47: Investigating half-read folders and trees that jump to their top

Status: not started; see Status.

- 2026-12-11: draft.

An investigation plan: it builds the means to see the defects, then fixes what they show. Builds on the tree
(`src/web/app.js` TreeView: `reveal`, `loadNode`, `reread`, `select`, `init`), the listing channels (`list`,
`listeners`, MainForm `List`) and the folder cache (`src/Shell/FolderCache.cs`). The latest fix in this area:
`a61e81e` (a re-read during a folder's first read took its channel, a reveal waited for ever).

## 1. What the plan is about

Folders are still shown half-read (some of their items missing, or an expander with nothing under it), and a folder
pane's tree still jumps back to its top (This PC, or the profile folder) while the user did not ask for that. Each
time it is fixed for one way it happens, it comes back another way. It cannot be reproduced on demand, and when it
happens nothing records what led to it. It makes the whole app untrustworthy: a file manager that shows a folder
wrongly cannot be believed about any folder.

## 2. The solution, in brief

First make it visible, then fix it. Foldex keeps a short record of what happened in every tree and listing, at all
times and cheaply. A key, Ctrl+Alt+Shift+D ("it is wrong now"), writes that record and a snapshot of everything Foldex
holds (every pane's state, every tree's nodes, the open listings, the folder cache's state, a screenshot) to one
folder for investigation. The same is written by itself when Foldex catches a wrong state on its own: a tree whose
focus went to its top without the user, or a listing answered that does not match the disk. The causes found are fixed
one by one, each with a test that reproduces it.

## Status

### Built

### Not yet built

| Part | What | Waits for | Reference |
|---|---|---|---|
| Event record | A ring of recent tree and listing events, page and host, always on | -- | 3.2 |
| Snapshot | Ctrl+Alt+Shift+D writes record, state and screenshot to a folder | Event record | 3.3 |
| Self checks | Wrong states caught by Foldex itself, each writing a snapshot | Snapshot | 3.4 |
| Review of the code | The ways a read can be left waiting or a focus reset, checked one by one | -- | 3.5 |
| Fixes | Each cause found fixed, with a test that reproduces it | the parts above | 3.6 |

## 3. Details

### 3.1 What is known

- Two symptoms, maybe one cause: a folder shown half-read, and a tree's focus going to its top.
- Seen after a double-click in a child list on a folder (the tree reveals it), after Back and Forward clicked fast,
  and with no clear action. Not reproducible on demand.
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
dropped because its req was no longer wanted; a pane's state `focus` written; history steps.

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
(at most one per [interval not yet chosen], with a status line message so the user knows):

- A tree's focus goes to its top (This PC, the profile folder, a child tree's own folder) while the last user action
  was not one that goes there (Home, a click on it, Up at the top).
- A reveal or a folder read that has not ended after [time not yet chosen]: left waiting (the 3.1 kind).
- A listing answered from the cache that `Check` then finds different by more than the changes told since.
- A tree folder whose children differ from what its last listing gave.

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
- The folder cache: a folder read cancelled halfway; is it ever kept as complete with part of its items? A watcher
  that dies (the folder made again) while the folder stays complete.

### 3.6 Fixes and tests

Each cause found: a test that reproduces it first (the tree in Jint as `PanesTests` does, or the host as
`FolderCacheTests`), then the fix. The self checks stay after the fixes: they are how it is known that it does not
come back.

### 3.7 Trade-offs

- The record costs memory and a little time on every event. A ring of plain objects keeps both small; if it shows in
  a profile, the host part can be switched on by a setting.
- Self checks can be wrong (a jump to the top the user did want, by a way not listed). They only write a snapshot and
  a log line; they never change what is shown.
- A snapshot holds folder names and paths of the user's disk. It stays on the PC; the user decides what to send.

## 4. Open questions

1. Snapshots written by the self checks: always, or only with a setting on (Investigate tree problems)? Suggestion:
   always while this plan is open, a setting after.
2. The key: Ctrl+Alt+Shift+D, or another?

## 5. Not used

## 6. As built

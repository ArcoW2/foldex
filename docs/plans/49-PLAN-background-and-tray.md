# Plan 49: Foldex in the background: started with Windows, a tray icon, little memory while waiting

Status: not started; see Status.

- 2026-12-12: draft.

Builds on closing during a file operation (`docs/plans/02-PLAN-ui-technology.md` 3.9: the last window closes its
project, the process waits in the background), the folder cache and its budget (`docs/plans/executed/24-PLAN-folder-cache.md`,
the setting `folderCacheMB`, `FolderCache.Trim`), the projects (`docs/plans/executed/15-PLAN-projects.md`: a start opens the
project closed last on that desktop, `LastClosedOn`) and the profiles (`docs/plans/executed/41-PLAN-profiles.md`: one
process per profile, its mutex, `ProfileProcesses`). LexPen has no tray icon and does not start with Windows, so there
is no model to follow.

## 1. What this is about

Starting Foldex takes the time of a process start: .NET, the host, the settings, the projects, and an empty folder
cache, so the first folders are read from disk. The user wants Foldex to open faster: started with Windows and never
really ending when its last window closes, so a start only opens a window in a process that is there already, with
its cache warm. A tray icon shows that it runs and has the one way to really end it. While it waits without a window
it should use little memory, but keep some cache, with a setting for how much.

## 2. The solution, in brief

Two settings, off by default: start with Windows (in the background, no window), and keep running when the last
window closes. Kept running, closing the last window closes its project as any close does (plan 02 3.9), and the
process stays without a window; a start of Foldex then opens a window in it at once, the project closed last. While
Foldex runs without a window a tray icon shows it, with New window and Exit Foldex, which really ends it. Without a
window the folder cache is cut to a background budget of its own (a setting), the memory that is no cache is given
back to Windows, and the cache grows again once a window opens.

## Status

### Built

| Part | What | Reference |
|---|---|---|

### Not yet built

| Part | What | Waits for | Reference |
|---|---|---|---|
| Keep running | The setting; the last window closed: its project closed, the process in the background | -- | 3.1 |
| Start with Windows | The setting; Windows' Run entry for the user, `--background`: no window | -- | 3.2 |
| Tray icon | Shown while no window is open (or always: open question 1); New window, Exit Foldex | open question 1 | 3.3 |
| Exit Foldex | Really ends the process, waiting for file operations as plan 02 3.9 | -- | 3.4 |
| Background memory | The cache cut to `backgroundCacheMB` without a window; the rest given back; measured | -- | 3.5 |
| Profiles | Which profiles start with Windows; a tray icon per profile running | open question 2 | 3.6 |
| Tests | | -- | 3.7 |

## 3. Details

### 3.1 Keep running

A setting, `keepRunning` (Settings, App, Start; off): when on, closing the last window closes it and its project as
now (`AppHost.Closed`, `CloseByHand`: no project stays open in the process), and the process does not end. It keeps
its folder cache (cut, 3.5), its watchers on the folders it keeps, the elevated helper as long as `helperMinutes`
says, and the file operations. A start of Foldex reaches it (the profile's mutex and `ProfileProcesses`, as now) and
`Route` opens a window: none to go to, so a new one with the project closed last on that desktop, as a fresh start.
Off, the last window ends the process as plan 02 3.9 says (waiting for file operations).

What a start then saves and what it does not: the process start, .NET, reading the settings and the projects, and the
folders cached; a window's WebView2 is still made anew (its page and its own processes), as it is for a second window
now [not yet measured: a start with and without a process running].

Ended by Windows (log-off, shutdown) the process ends as now; its projects were closed already.

### 3.2 Start with Windows

A setting, `startWithWindows` (Settings, App, Start; off): an entry in the user's Run key
(`HKCU\Software\Microsoft\Windows\CurrentVersion\Run`, value `Foldex`) with `"<Foldex.exe>" --background`, written or
removed when the setting changes, and checked at each start (the exe moved by a new publish: the entry follows). With
`--background` the process starts without a window, as one kept running (3.1). Implies keeping running: a process
started in the background that ended at its first window's close would be gone after one use, so with this setting on,
`keepRunning` is on and shown so.

Windows' own Startup apps page can switch the entry off; Foldex then shows the setting as on but Windows does not start
it [not yet checked how to read that state: `StartupApproved\Run`].

### 3.3 The tray icon

Foldex's icon in the notification area while the process runs without a window. Its menu, Windows' own (a
`NotifyIcon` with a context menu; no page, so no docked or floating: it is no window):

- New window: a window as a start of Foldex opens it (3.1).
- The projects closed last (a few, by name): opened in a new window.
- Settings...: a window with the Settings pane.
- Exit Foldex (3.4).

A click on the icon: New window. The icon's tip: "Foldex (in the background)" and the profile's name when it is not
the first.

### 3.4 Exit Foldex

Ends the process: every window closed as by hand (their projects closed), then the process ends as plan 02 3.9 says: at
once, or after the file operations running. Meanwhile the tray icon stays, its tip "Foldex: ending after the file
operations", its menu only New window (which cancels the ending). Also in the window: the File menu's
Exit (a new action, `app.exit`) does the same, so with keep running on there is a way to end Foldex without the tray.

### 3.5 Memory in the background

Without a window Foldex uses memory for:

- The folder cache: cut to a budget of its own, the setting `backgroundCacheMB` (Settings, App, Memory; 16 to the
  folder cache's budget; default 64 MB: a choice, not a measurement), the folders used longest ago going first
  (`FolderCache.Trim`, as for the normal budget). A window opening: the normal budget again (`folderCacheMB`), the
  cache grows as folders are read. Read ahead stops while there is no window.
- The thumbnails, icons and other caches of the windows: gone with them.
- What .NET keeps: after the cut, a full garbage collection with compaction, and the working set given back to
  Windows (`SetProcessWorkingSetSize(-1, -1)`), so the pages come back from disk when needed.
- WebView2: no window, no WebView2 processes [not yet checked that they all end when the last controller is closed].

Measured before and after (Task Manager's memory of Foldex and its WebView2 processes, with no window, after a day's
use): [not yet measured]. Windows saying memory is short (`lowMemory`, as now) still lets the cache go entirely.

### 3.6 Profiles

One process per profile (plan 41). Start with Windows starts the default profile; the others start when opened, as now,
and keep running too when the setting is on. Each running profile its own tray icon, named by its profile
(open question 2).

### 3.7 Tests

- Keep running: the last window closed, the process runs on; its project is closed; a start opens a window with the
  project closed last; off, the process ends.
- Start with Windows: the Run entry written and removed with the setting; its command line `--background`; a start with
  it opens no window.
- Background memory: without a window the cache is cut to `backgroundCacheMB`, with a window it may grow to
  `folderCacheMB` again; read ahead stops without a window.
- Exit Foldex: every window closed, their projects closed, the process ends; with a copy running, after the copy.
- By hand: the tray icon and its menu; a start while kept running opens at once; the memory with no window, measured.

## 4. Open questions

1. **When the tray icon shows.** Only while Foldex runs without a window (it shows that Foldex still runs, and has
   Exit), or always while the setting keep running is on (Exit at hand with windows open too)?
2. **Profiles.** Start with Windows only the default profile, or every profile that was open when Windows ended
   (as plan 41's `WasOpen`)? And a tray icon per running profile, or one icon with a submenu per profile?
3. **A window kept ready.** The start could be faster still with one window kept made but hidden (its WebView2 ready),
   shown at a start, at the cost of that window's memory and its WebView2 processes while waiting [not yet measured].
   Wanted, perhaps as a setting, or only the process and its cache?

## 5. Not used

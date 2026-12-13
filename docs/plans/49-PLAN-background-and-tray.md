# Plan 49: Foldex in the background: started with Windows, a tray icon, little memory while waiting

Status: not started; see Status.

- 2026-12-12: draft.

Builds on closing during a file operation (`docs/plans/02-PLAN-ui-technology.md` 3.9: the last window closes its
project, the process waits in the background), the folder cache and its budget (`docs/plans/executed/24-PLAN-folder-cache.md`,
the setting `folderCacheMB`, `FolderCache.Trim`), the projects (`docs/plans/executed/15-PLAN-projects.md`: a start opens the
project closed last on that desktop, `LastClosedOn`) and the profiles (`docs/plans/executed/41-PLAN-profiles.md`: one
process per profile, its mutex, `ProfileProcesses`, the profiles open when Foldex last ended, the password). LexPen has
no tray icon and does not start with Windows, so there is no model to follow.

## 1. What this is about

Starting Foldex takes the time of a process start: .NET, the host, the settings, the projects, and an empty folder
cache, so the first folders are read from disk. The user wants Foldex to open faster: started with Windows and never
really ending when its last window closes, so a start only opens a window in a process that is there already, with
its cache warm. A tray icon shows that it runs and has the one way to really end it. While it waits without a window
it should use little memory, but keep some cache, with a setting for how much.

## 2. The solution, in brief

Three settings, off by default: start with Windows (in the background, no window), keep running when the last window
closes, and keep a window ready. Kept running, closing the last window closes its project as any close does (plan 02
3.9), and the process stays without a window; a start of Foldex then opens a window in it at once, the project closed
last, at once again when a hidden window was kept ready. While Foldex runs, one tray icon shows it, with a submenu per
running profile (New window, Exit) and Exit Foldex, which ends every profile, windows open or not. Closing a window
never stops a file operation; Exit does: with file operations or macros running it first lists them as what will be
stopped, the default answer is not to close, and going on cancels them. Started with Windows, every profile open
when Foldex last ended starts, except those with a password. Without a window the folder cache is cut to a background
budget of its own (a setting), the memory that is no cache is given back to Windows, and the cache grows again once a
window opens.

## Status

### Built

| Part | What | Reference |
|---|---|---|

### Not yet built

| Part | What | Waits for | Reference |
|---|---|---|---|
| Keep running | The setting; the last window closed: its project closed, the process in the background | -- | 3.1 |
| Start with Windows | The setting; Windows' Run entry for the user, `--background`: the profiles open at the end, no password, no window | -- | 3.2; 3.6 |
| Tray icon | Always while Foldex runs; one icon for every profile; a submenu per profile | -- | 3.3 |
| Exit | Exit Foldex and a profile's Exit: windows closed, running work listed, then cancelled, the process ends | -- | 3.4 |
| Window kept ready | The setting; a hidden window with its WebView2 made, shown at a start, a new one made behind it | -- | 3.7 |
| Background memory | The cache cut to `backgroundCacheMB` without a window; the rest given back; measured | -- | 3.5 |
| Tests | | -- | 3.8 |

## 3. Details

### 3.1 Keep running

A setting, `keepRunning` (Settings, App, Start; off): when on, closing the last window closes it and its project as
now (`AppHost.Closed`, `CloseByHand`: no project stays open in the process), and the process does not end. It keeps
its folder cache (cut, 3.5), its watchers on the folders it keeps, the elevated helper as long as `helperMinutes`
says, and the file operations. A start of Foldex reaches it (the profile's mutex and `ProfileProcesses`, as now) and
`Route` opens a window: the window kept ready (3.7) when there is one, else a new one, with the project closed last on
that desktop, as a fresh start. Off, the last window ends the process as plan 02 3.9 says (waiting for file
operations).

What a start then saves and what it does not: the process start, .NET, reading the settings and the projects, and the
folders cached; without a window kept ready, a window's WebView2 is still made anew (its page and its own processes),
as it is for a second window now [not yet measured: a start with and without a process running, with and without a
window kept ready].

Ended by Windows (log-off, shutdown) the process ends as now; its projects were closed already.

### 3.2 Start with Windows

A setting, `startWithWindows` (Settings, App, Start; off): an entry in the user's Run key
(`HKCU\Software\Microsoft\Windows\CurrentVersion\Run`, value `Foldex`) with `"<Foldex.exe>" --background`, written or
removed when the setting changes, and checked at each start (the exe moved by a new publish: the entry follows). With
`--background` the process starts without a window, as one kept running (3.1), and starts the other profiles as 3.6
says. Implies keeping running: a process started in the background that ended at its first window's close would be
gone after one use, so with this setting on, `keepRunning` is on and shown so.

The setting is the user's, not the profile's: one Run entry, set from any profile's Settings [not yet checked where
plan 41 keeps settings shared by every profile; the top `State` folder holds `profiles.json`].

Windows' own Startup apps page can switch the entry off; Foldex then shows the setting as on but Windows does not start
it [not yet checked how to read that state: `StartupApproved\Run`].

### 3.3 The tray icon

Foldex's icon in the notification area, always while any profile of Foldex runs, with windows or without. One icon for
every profile: one process per profile (plan 41), so the icon is shown by one of them, the tray owner: the first to
take a named mutex of its own (`Foldex.Tray`, beside the profile mutexes). When the tray owner ends, another running
profile takes the mutex and shows the icon. The menu is Windows' own (a `NotifyIcon` with a context menu; no page, so
no docked or floating: it is no window), made when it opens from the running profiles (`ProfileProcesses`):

- A submenu per running profile, by its name:
  - New window: a window in that profile as a start of Foldex opens it (3.1), routed to its process as `Route` does.
  - The projects closed last in it (a few, by name): opened in a new window.
  - Settings...: a window with the Settings pane.
  - Exit: that profile ends (3.4).
- Exit Foldex: every profile ends (3.4).

With one profile running, its submenu's items are the menu itself (no submenu of one). A click on the icon: New window
in the tray owner's profile when it has no window, else its last active window to the front. The icon's tip:
"Foldex", and the running profiles' names when there are several.

### 3.4 Exit

Exit Foldex (the tray) ends every running profile; a profile's Exit (its submenu, and the File menu's Exit in its
windows: a new action, `app.exit`) ends that one. Either works with windows open: every window of the profile closed as
by hand (their projects closed), then the process ends.

Closing windows, the last one too, never stops a file operation (plan 02 3.9: the process waits for it). Exit is the
one way that does, and it is meant to be used rarely, so it stops the work rather than waiting for it.

Work going on in a profile being ended: file operations (copy, move, delete, also those of the elevated helper) and
running macros. Then first a warning, one for all the profiles being ended, that lists each of them as it runs, per
profile when there are several (a copy: what it copies, from where to where, how far it is, as its progress dialog
says; a macro: its name), under the words that these will be stopped when you go on. Two buttons: Don't close (the
default: Enter, Escape and closing the dialog answer it; nothing is ended, not even the profiles without work) and
Stop and close. Stop and close cancels every file operation as its own Cancel does (what is copied so far stays; the
operation stops where it is) and stops every macro, then closes the windows and ends the processes. Work that ends
while the warning is open drops from its list; when none is left the warning stays until answered.

### 3.5 Memory in the background

Without a window Foldex uses memory for:

- The folder cache: cut to a budget of its own, the setting `backgroundCacheMB` (Settings, App, Memory; 16 to the
  folder cache's budget; default 64 MB: a choice, not a measurement), the folders used longest ago going first
  (`FolderCache.Trim`, as for the normal budget). A window opening: the normal budget again (`folderCacheMB`), the
  cache grows as folders are read. Read ahead stops while there is no window.
- The thumbnails, icons and other caches of the windows: gone with them.
- What .NET keeps: after the cut, a full garbage collection with compaction, and the working set given back to
  Windows (`SetProcessWorkingSetSize(-1, -1)`), so the pages come back from disk when needed.
- WebView2: no window, no WebView2 processes [not yet checked that they all end when the last controller is closed],
  except the window kept ready (3.7).

Measured before and after (Task Manager's memory of Foldex and its WebView2 processes, with no window, after a day's
use; with and without a window kept ready): [not yet measured]. Windows saying memory is short (`lowMemory`, as now)
still lets the cache go entirely, and the window kept ready with it (3.7).

### 3.6 Profiles

One process per profile (plan 41). Started with Windows, every profile that was open when Foldex last ended starts
(plan 41's profiles open at the end), each in its process, in the background, except those with a password: a
password asked at log-on, before the user opened Foldex, is not wanted. With no such profile, the default profile
starts. A profile with a password starts when opened, as now. Every
profile keeps running when `keepRunning` is on.

### 3.7 A window kept ready

A setting, `keepWindowReady` (Settings, App, Start; off; only with `keepRunning` on): while the process runs, one
window is kept made and hidden, its WebView2 and page loaded, no project in it. A start of Foldex shows it with the
project closed last on that desktop, then makes the next hidden window behind it (after the shown one is ready, so it
does not slow the start). Per profile: each running profile its own. It costs the memory of one window and its WebView2
processes while waiting [not yet measured, 3.5]. It is no window to the user: it is not in the taskbar or Alt+Tab, not
counted as the last window (closing the last shown window still means the process runs without a window, 3.1, and
3.5's cut applies), and the tray's Exit closes it without asking.

### 3.8 Tests

- Keep running: the last window closed, the process runs on; its project is closed; a start opens a window with the
  project closed last; off, the process ends.
- Start with Windows: the Run entry written and removed with the setting; its command line `--background`; a start with
  it opens no window; it starts the profiles open at the end without a password, the default profile when there is
  none.
- Tray: one icon with two profiles running; the tray owner ended, the other shows it; the menu's submenu per profile,
  none with one profile.
- Exit: every window closed, their projects closed, the process ends; with a copy running, the warning lists it, its
  default does not close, Stop and close cancels the copy and ends the process; with a macro running, the same;
  closing the last window with a copy running does not stop it.
- Window kept ready: a start shows it; the next one made after; not counted as a window open; gone at Exit.
- Background memory: without a window the cache is cut to `backgroundCacheMB`, with a window it may grow to
  `folderCacheMB` again; read ahead stops without a window.
- By hand: the tray icon and its menu; a start while kept running opens at once, with and without a window kept ready;
  the memory with no window, measured.

## 4. Open questions

None.

## 5. Not used

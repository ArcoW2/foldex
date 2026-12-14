# Plan 49: Foldex in the background: started with Windows, a tray icon, little memory while waiting

Status: executed; see Status and As built.

- 2026-12-12: draft.
- 2026-12-13: partly executed: keep running, start with Windows, the tray icon, Exit, the background memory.
- 2026-12-13: partly executed: a window kept ready; read ahead going on without a window.
- 2026-12-14: partly executed: the tray's projects and Settings, macros and a list that follows in Exit's warning,
  Windows' Startup apps state; checked by hand by the user.
- 2026-12-14: executed.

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
budget of its own (a setting), read ahead goes on within it, the memory that is no cache is given back to Windows, and
the cache grows again once a window opens.

## Status

### Built

| Part | What | Reference |
|---|---|---|
| Keep running | `keepRunning`; the last window closed: its project closed, the process in the background | 3.1; 6.1 |
| Start with Windows | `startWithWindows`; the Run entry; `--background`: no window; the profiles open at the end without a password | 3.2; 3.6; 6.2 |
| Tray icon | One icon for every profile; New window and Exit per profile with a window on the desktop shown now (a submenu each when several); Exit Foldex; a click opens a window | 3.3; 6.3 |
| Exit | Exit Foldex, a profile's Exit, the action `app.exit`: the file operations listed, Don't close the default, Stop and close cancels them | 3.4; 6.4 |
| Background memory | The cache cut to `backgroundCacheMB`, read ahead going on within it, a full collection, the working set given back | 3.5; 6.5 |
| Window kept ready | `keepWindowReady`; a hidden window, its page loaded and waiting for its hello, shown at a start; the next one made behind it | 3.7; 6.7 |
| Tests | A copy running stopped by Exit's cancel; in a debug copy: kept running, a start opening a window in it, Exit, `--background` | 3.8; 6.6 |
| Window kept ready: desktops | The window kept ready comes on the virtual desktop you are on (by the user) | 3.7; 6.7 |
| Tray: more items | The projects closed last and Settings... per profile | 3.3; 6.3 |
| Exit: macros | Running macros in the warning | 3.4; 6.4 |
| Exit: the list follows | Work that ends while the warning is open taken off its list | 3.4; 6.4 |
| Startup apps state | Windows' Startup apps switch (`StartupApproved\Run`) said with the setting | 3.2; 6.2 |
| Checks by hand | The tray icon and its menu with two profiles; the warning; a log-on with Start with Windows (by the user) | 3.8 |
| Measured | The memory over days of use on the user's own data, two profiles (by the user) | 3.5; 6.5 |

### Not yet built

| Part | What | Waits for | Reference |
|---|---|---|---|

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
as it is for a second window now (a start with and without a window kept ready measured: 6.7).

Ended by Windows (log-off, shutdown) the process ends as now; its projects were closed already.

### 3.2 Start with Windows

A setting, `startWithWindows` (Settings, App, Start; off): an entry in the user's Run key
(`HKCU\Software\Microsoft\Windows\CurrentVersion\Run`, value `Foldex`) with `"<Foldex.exe>" --background`, written or
removed when the setting changes, and checked at each start (the exe moved by a new publish: the entry follows). With
`--background` the process starts without a window, as one kept running (3.1), and starts the other profiles as 3.6
says. Implies keeping running: a process started in the background that ended at its first window's close would be
gone after one use, so with this setting on, `keepRunning` is on and shown so.

The Start settings (`keepRunning`, `startWithWindows`, `keepWindowReady`) are the user's, not a profile's: one value
for every profile, set from any profile's Settings, kept in the top data folder's `settings.json` (Default's), and
shown in the group Start marked as independent of profiles: a grey bar inside the left edge, a tag "independent of
profiles" after the title, and hints that say so. One Run entry.

Windows' own Startup apps page can switch the entry off; Foldex then shows the setting as on but Windows does not start
it [not yet checked how to read that state: `StartupApproved\Run`].

### 3.3 The tray icon

Foldex's icon in the notification area, always while any profile of Foldex runs, with windows or without. One icon for
every profile: one process per profile (plan 41), so the icon is shown by one of them, the tray owner: the first to
take a named mutex of its own (`Foldex.Tray`, beside the profile mutexes). When the tray owner ends, another running
profile takes the mutex and shows the icon. The menu is Windows' own (a `NotifyIcon` with a context menu; no page, so
no docked or floating: it is no window), made when it opens from the running profiles with a window on the virtual
desktop shown now (`ProfileProcesses`, asked as a plain start asks, 3.1); a profile with no window there, or none at
all, is not in it (Exit Foldex still ends it):

- A submenu per such profile, by its name:
  - New window: a window in that profile as a start of Foldex opens it (3.1), routed to its process as `Route` does.
  - The projects closed last in it (a few, by name): opened in a new window.
  - Settings...: a window with the Settings pane.
  - Exit: that profile ends (3.4).
- Exit Foldex: every profile ends (3.4).

With one profile there, its submenu's items are the menu itself (no submenu of one). A click on the icon: New window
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
  cache grows as folders are read. Read ahead goes on without a window, within that budget, so the folders you use
  are cached when a window opens (network shares too, with `cacheNetwork`); started with Windows it starts at once.
- The thumbnails, icons and other caches of the windows: gone with them.
- What .NET keeps: after the cut, a full garbage collection with compaction, and the working set given back to
  Windows (`SetProcessWorkingSetSize(-1, -1)`), so the pages come back from disk when needed.
- WebView2: no window, no WebView2 processes [not yet checked that they all end when the last controller is closed],
  except the window kept ready (3.7).

Measured: see 6.5. Windows saying memory is short (`lowMemory`, as now)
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
processes while waiting (measured: 6.5). It is no window to the user: it is not in the taskbar or Alt+Tab, not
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

## 6. As built

Built 2026-12-13 on branch `plan01-foundation`.

### 6.1 Keep running

`AppHost.KeepRunning` (`keepRunning`, or `startWithWindows`, which implies it), read with the cache's settings
(`ConfigureCache`). The last window closed (`Closed`): its project closed as before, then `InBackground` instead of
`ExitWhenOperationsDone`. A start reaches the process over its pipe as before (`Launch`, `Route`: no window, so a new
one with the project closed last on that desktop). Which profiles come back: as at a start while none runs (plan 41
3.3, the profiles open at the end), with "open" meaning has a window, since kept running every profile's process runs.
A profile's mark is set when it gets a window again (`Open`) and cleared when its last window is closed by hand while
another profile has a window (`Closed`, `ProfileProcesses.HasWindows`, pipe `op` `windows`; not while exiting). A start
without a profile, paths or Shift, when no profile has a window (`Program`), brings back the marked profiles (a window
in each, started when not running) and Default only as `DefaultAtStart` says. Close profile ends the process, kept
running or not. Checked in a debug copy with two profiles, keep running on: Default closed first, the other last (the
X's SC_CLOSE), both processes ran on; a start showed only the other, with its project.

Per desktop: a plain start (no profile, no paths, no Shift; `Program`) first asks every running profile when its
window on the desktop shown now was last in front (pipe `op` `here`, `ProfileProcesses.UsedHere`; `AppHost` keeps the
time a window was last activated) and goes to the latest; with no window of Foldex on this desktop, it opens the
profile whose last window there was closed last by hand (`ProfileStore.Profile.ClosedOn`, desktop id -> time, written
by `AppHost.Closed`; not a profile that never opens by itself); only with neither does the start fall back to the
profiles open at the end. The desktop shown now is read from the registry, where Explorer keeps it
(`VirtualDesktop.Current`: `HKCU\...\Explorer\VirtualDesktops\CurrentVirtualDesktop`, on Windows 10 under
`SessionInfo\<session>`), since a process without a window cannot ask Windows' interface. Checked in a debug copy on one
desktop: with Default and the other profile open, the other in front, a start went to the other's window (no new
window); both closed, the other last, a start opened only the other; the close times kept under the desktop id the
registry gives. Not checked: two desktops (by hand). Settings, App: a group Start (Keep running without a window, Start
with Windows) and in Memory Folder cache without a window.

### 6.2 Start with Windows

`Startup.Sync` writes or removes the Run value `Foldex` = `"<exe>" --background`, from the Default profile's process at
each start and change of the settings; it removes only an entry of its own exe, and a debug build writes nothing (it
shares the data folder and would take the published Foldex's place). The Start settings are every profile's
(`SettingsFile.Shared`): `Load` takes them from the top data folder's `settings.json` for any profile, `Write` writes
them there, and a change is told to the other profiles running (pipe `op` `settings`: they read the settings again).
`--background`
(Program): no window; a process running already makes it end; a profile with a password does not start; Default starts
the profiles open at the end the same way. Windows' Startup apps: `Startup.SwitchedOffByWindows` reads
`StartupApproved\Run`'s value `Foldex` (first byte odd: switched off); the Settings page asks it (`op` `startupState`)
and, with the setting on, says under its hint that Foldex does not start with Windows until switched on there. Not
checked with the switch off (no entry on the machine tried).

### 6.3 The tray icon

`Tray.cs`: the process that holds the mutex `<Default's pipe name>-tray` shows a `NotifyIcon` (the exe's icon); the others
try every 3 seconds, so one takes over when it ends. The menu is made when it opens: per running profile with a window on
the desktop shown now (its own windows checked by `VirtualDesktop.OnCurrentDesktop`, another's asked over its pipe, `op`
`here`) New window, the projects closed last (up to 5, not open, newest first; `AppHost.RecentProjects`), each opened
as Manage projects opens one, Settings... (the Settings pane in the profile's window used last, a new window when it has
none: `AppHost.OpenSettings`, the page's action `settings.open`) and Exit (directly in the menu when only one is there),
then Exit Foldex. The tip still names every profile running. Another profile is reached over its pipe (`op`:
`newWindow`, `recent`, `openProject`, `openSettings`, `exit`, `work`; `Program.Ask` reads an answer after "ok"). A left
click: a window of the tray's profile.

### 6.4 Exit

`AppHost.Exit`: the warning (`ConfirmExit`, AskForm) lists the file operations running (what, how many items, the first
one, how far), per profile when several; Don't close is the default. Stop and close: the windows closed as by hand, every
operation asked to stop (`FileOps.CancelAll`: the progress sink refuses the next item, E_ABORT, so Windows ends the
operation there; marked aborted, not failed), up to 10 seconds for them to end, then the process ends. A macro running
is listed too ("Macro <name>"): its page tells the host when one starts and ends (`op` `macroRunning`, kept per window);
it ends with its window. The list follows: the warning asks the work again twice a second (`AskForm.Question.Live`),
what ended goes off, and with nothing left it closes by itself and Exit goes on; the tray's Exit Foldex asks the other
profiles again in the background meanwhile. Differs from 3.4: an operation of the elevated helper (its own process) is
not reached. The action `app.exit` (Exit Foldex, group app: the command palette, keys, the ribbon by Customize); Foldex
has no File menu. Built and tested by the build and the test suite only; not run by hand.

### 6.5 Memory in the background

`InBackground`: the cache's budget `backgroundCacheMB` (16 to the normal budget), a full blocking compacting
collection, `SetProcessWorkingSetSize(-1, -1)`. Read ahead goes on (`ConfigureCache` starts it without a window too:
started with Windows it starts at once); it reads only while the cache has room (`FolderCache.Room`), so within the
background budget. A window opening (`Open`) sets the normal budget again. One sample in a debug copy (Task Manager's working set by
`Get-Process`, the Foldex process only, a few folders read): 121 MB with a window, 63 MB four seconds after the last
window closed; the WebView2 processes not counted.

On the user's own data, by the user (2026-12-14, published Foldex, two profiles running): the memory stays at around
700 to 800 MB in all over days of use, one part around 250 to 300 MB, the other around 450 to 500 MB. The two parts
are the two profiles' processes, each with its own WebView2: read the same day by `Get-Process` (private bytes of
Foldex.exe; working set of its WebView2 browser process, its child processes not counted): `--profile 0` (Default,
no window shown) 290 MB, its WebView2 browser 123 MB (so a window kept ready); `--profile 2` (a window open) 482 MB,
its WebView2 browser 113 MB.

### 6.6 Tests

`FileOpsTests.ACopyRunningIsStoppedByCancelAll` (2000 files: aborted, fewer copied, no error). The full suite passes. In a
debug copy with keep running on: the last window closed, the process stayed (no window); a second start opened a window
in the same process (a window handle after 520 ms, one sample); Exit ended the process (exit code 0); `--background`
started it without a window. The tray icon itself was not seen (not reachable over CDP); not checked by hand.

### 6.7 A window kept ready

`keepWindowReady` (Settings, App, Start: Keep a window ready; only with keep running). `AppHost.MakeReady` makes a
`MainForm` without a project and without showing it (`Prepare`: its handle and its browser's made, the page loaded);
it is not in `windows`, so not counted as a window, not told anything, not in the taskbar or Alt+Tab. Its page says
`ready` and waits: the hello (paths, layout, settings) is sent only once the window is shown and in its project
(`OnShown`, `SendHello`), so it gets the settings as they are then. `Open` takes it (`TakeReady`, `Claim`: its key and
paths), places and shows it as a new window. The next one is made 2 seconds (a choice, not measured) after the shown
window's page had its hello (`Greeted`), or 2 seconds after the setting is turned on or a start in the background
(a UI timer: called from the constructor too). Gone at Exit, when the setting goes off and when Windows says memory is
short (`DropReady`); made again at the next window.

Measured (a debug copy, scratch data, keep running on, `ready.mjs`: a start of the exe until the second pane shows
rows; three starts each, the same session): without a window kept ready 1475, 1497 and 1555 ms; with one 757, 811 and
845 ms. Not checked: which virtual desktop the hidden window comes on when shown (it was made on the desktop current
then); the memory it costs while waiting.

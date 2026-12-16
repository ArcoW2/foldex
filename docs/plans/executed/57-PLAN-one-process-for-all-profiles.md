# Plan 57: One process for all profiles, one folder cache

Status: executed; see Status.

- 2026-12-14: draft.
- 2026-12-16: partly executed: built and unit tested; not yet tried by hand nor measured.
- 2026-12-16: executed.

Changes plan 41 (`docs/plans/executed/41-PLAN-profiles.md` 3.2, 3.3: a process per profile, its mutex and pipe) and
builds on plan 49 (`docs/plans/executed/49-PLAN-background-and-tray.md`: keep running, the tray, Exit, the background
memory) and the folder cache (`docs/plans/executed/24-PLAN-folder-cache.md`). Plan 41 kept the profile parts free of
Foldex's panes so LexPen could take them over; this plan makes the host know about profiles, so LexPen would take over
this form instead.

## 1. What the plan is about

Every profile runs in a Foldex process of its own (plan 41), so each has its own folder cache, folder sizes and
watchers. The cache is a copy of what is on disk or a share, the same for every profile, yet two profiles running hold
two copies, read the same folders twice and watch the same roots twice. Measured on the user's data (plan 49 6.5): two
profiles, one process around 250 to 300 MB, the other around 450 to 500 MB. Only the WebView2 browser needs to be per
profile (its own data folder, cookies, storage); the cache does not.

## 2. The solution, in brief

One Foldex process runs every open profile. What is a profile's own (its data folder, settings, projects, windows, its
WebView2 environment with its own user data folder, read ahead's use and filters) moves from process-wide statics into a
profile object, one per open profile. What is the disk's (the folder cache, folder sizes, the root watchers, the file
operations) is one, shared by all profiles. A profile opens and closes inside the process; a password profile gets no
profile object until its password is given. The settings of what is shared (the cache's, the elevated helper's,
investigate problems) are shared settings; archives as folders stays each profile's, the shared cache listing for the
profile whose window asks. The tray, Exit and Start with Windows talk to the profiles directly instead of over pipes.
The cost: a crash or hang in one profile ends or stops all of them.

## Status

### Built

| Part | What | Reference |
|---|---|---|
| Profile object | `AppHost` is one open profile; its statics instance members, every user given its profile | 3.1; 6 |
| One process | one mutex and pipe per user and exe; a start handed over with its profile; profiles open and close inside it | 3.2; 6 |
| Shared cache | the folder cache, folder sizes, the watchers, read ahead, file operations, elevated helper in `FoldexApp` | 3.3; 6 |
| Cache settings | `folderCacheMB`, `backgroundCacheMB`, `cacheNetwork`, `helperMinutes`, `investigateProblems` shared | 3.3; 6 |
| Archives per profile | `archivesAsFolders` each profile's, for the work of its windows' messages | 3.3; 6 |
| Password and close | a locked profile not loaded until unlocked; Close profile and Exit end the profile, the process stays | 3.4; 6 |
| Tray, Exit, start | the tray's menu, Exit's warning, Exit Foldex, Start with Windows over the open profiles | 3.5; 6 |
| Update over old processes | a profile open in an old process handed the start | 3.6; 6 |
| Tests | unit | 3.7; 6 |
| Tried by hand | two profiles open in one process, each in its own windows; all windows closed, the process kept running | 3.7; 6 |
| Measured | the total memory with two profiles open less than with a process each (the user's check, no figures kept) | 3.7; 6 |

### Not yet built

| Part | What | Waits for | Reference |
|---|---|---|---|

## 3. Details

### 3.1 The profile object

- Today a profile is the process: `AppHost.Profile`, `DataDir` and `ProfileName` are static, read once from
  `FOLDEX_PROFILE`, and `AppHost` itself uses them throughout (its settings, themes, column sets, colouring, projects,
  `Use`, `Filters`, `WebEnvironment`). Outside `AppHost` they are used in `Diagnostics.cs`, `ListerHelper.cs`,
  `MainForm.cs`, `PaneHosts.cs` and `Tray.cs`.
- A profile object (`ProfileHost`, name [not yet decided in code]) holds all of that for one profile: its number and
  name, data folder, settings and the other files of its data folder, projects, windows, the window kept ready, the
  folder use (`Use`) and filters read ahead uses, and its WebView2 environment, made with its own user data folder
  (`DataFolder.StateDir` of its data folder, as now). A `MainForm` belongs to one profile and reaches it instead of the
  statics.
- `AppHost` keeps what is the process's: the shared cache (3.3), the open profiles, the tray, the pipe.
- A setting change, a theme change and the other broadcasts go to the windows of the profile changed; the shared
  settings (`SettingsFile.Shared`, plan 49 6.2) to every profile's windows, as the pipe op `settings` does now.

### 3.2 One process

- One mutex and one pipe per user and exe, without a profile in the name. A start with `--profile N` (or a profile
  chosen by the start rules of plan 49 6.1) reaches the process over the pipe as a start does now, and opens a window
  of that profile, loading the profile first when it is not open.
- `ProfileProcesses` (start, send, running, `UsedHere`, `HasWindows`, `Ended`) becomes calls on the open profiles.
  `Program`'s per-desktop start (plan 49 6.1) asks them directly.
- WebView2: each profile its own environment, with its own user data folder; two in one process are allowed by
  WebView2 [not yet checked by hand: with `ExclusiveUserDataFolderAccess` on for each, and with the browser arguments
  of `WebEnvironment` the same for both].

### 3.3 The shared cache

- One `FolderCache`, one `FolderSizes`, one `RootWatch`, one read ahead for all profiles. A folder read for one profile
  is there for the other.
- Read ahead reads what the profiles use: the folder use of every open profile, merged by score (a folder used by two
  by its best), and the filters of every window (FilterJobs is one).
- The budget: one for the process. In the background means: no window of any profile.
- The settings of what is shared are shared settings (`SettingsFile.Shared`, kept in Default's settings.json, as the
  Start settings): `folderCacheMB`, `backgroundCacheMB`, `cacheNetwork`, and, the elevated helper and the diagnostics
  ring being the process's, `helperMinutes` and `investigateProblems`. A value a profile other than Default had is no
  longer read.
- Archives as folders stays each profile's: it changes what a listing holds (an archive listed and marked as a folder,
  a path in an archive listed by its reader). The cache keeps the files as they are and marks archives when it hands a
  listing out, so one cache serves both: the work a window's message runs (`MainForm.OnMessage`) goes by its profile's
  setting (`Archives.Mine`, flowing into tasks and onto the shell's worker thread); work of no window (folder sizes)
  by whether any open profile has it on.
- `lowMemory`, the trims and the stale marks stay as they are; they were never per profile in meaning.

### 3.4 Password and closing

- A profile with a password: nothing of it is loaded (no settings, no projects, no WebView2 environment) until its
  password is given, as now when its process would start. Once closed, asked again (plan 41 3.4).
- Close profile: its windows closed, its projects closed as any close, its WebView2 environment dropped, its object
  dropped. The process stays while another profile is open, or while keep running is on (plan 49 3.1).
- A file operation started from a profile runs on when that profile closes, as it does when its last window closes now;
  Exit's warning names the profile it came from.

### 3.5 Tray, Exit and start

- The tray: one icon, made by the process (no tray mutex, no taking over). Its menu reads the profiles directly: per
  profile with a window on the desktop shown now New window, the projects closed last, Settings..., Exit (plan 49 6.3).
- A profile's Exit: as Close profile, with the warning for its work. Exit Foldex: one warning for the work of every
  profile, then the process ends. The pipe ops `exit`, `work`, `recent`, `openProject`, `openSettings`, `newWindow`,
  `here`, `windows` are no longer needed between profiles.
- Start with Windows: the one process starts, loading the profiles open at the end without a password (plan 49 3.6).

### 3.6 An update over old processes

- After an update, processes of the old exe (one per profile) may still run. Old Default's mutex and pipe have the one
  name: while it runs, a start goes to it, as before. Another profile still open in an old process is left alone and
  handed a start for it, so it is never open twice (two processes on one WebView2 user data folder); once the old
  processes have ended, every profile opens in the new one.

### 3.7 Trade-offs and tests

- Lost: a profile's crash or hang ends or stops every profile; an unhandled exception in one window took one profile
  down before.
- File operations are the process's: one runs on when the profile it was started from ends, and Exit Foldex's warning
  lists them under File operations, not under a profile.
- Saved: one .NET runtime and one copy of the cache, the sizes and the watchers instead of one per profile. How much:
  [not yet measured]; measured as plan 49 6.5 (two profiles, one with a window, on the user's data) before and after.
- Unit: a folder read for one profile is in the cache for the other; read ahead from two profiles' use; a locked
  profile loads nothing; Close profile drops its windows and environment, the process stays.
- Debug copy: two profiles open in one process, each its own WebView2 user data folder; the tray's menu with both;
  Exit Foldex with work in each; Start with Windows with a password profile among the open ones.

## 4. Open questions

None.

## 5. Not used

## 6. As built

- Process: `FoldexApp` (the `ApplicationContext`): the open profiles, the folder cache, filters, places, folder sizes,
  file operations, read ahead, the folder and git watches, the elevated helper, the cache and disk timers, the shared
  settings (`Configure`), background and ending, the starts (`Start`, `Show`, `Chosen`), the pipe (`Listen`), Exit Foldex
  (`ExitAll`) and the tray.
- Profile: `AppHost` keeps the profile's part: number, data folder, name, settings and files, projects, windows, the
  window kept ready, bookmarks, folder use, lister plugins, its WebView2 environment. The shared parts are reached
  through it (`app.Cache` is the process's), so `MainForm` and the panes changed only where they used statics. A
  profile ends (`End`) on Close profile, its Exit, or its last window closed with keep running off; the process ends
  with none left and keep running off, after the file operations.
- Starts (`Program`): one mutex and pipe, the name Default's process had; a later start hands over its paths, Shift and
  profile. The start rules of plan 41 3.3 and plan 49 3.1 are `FoldexApp.Start`, for the first start and later ones.
  Started with Windows: Default and the profiles open at the last end, those without a password, no window.
- Profiles: the pipe ops between profiles are gone; `ProfileProcesses` keeps the password questions, copying and
  removing a folder (a deleted profile's once it is not open), and knowing an old process (3.6).
- Lister plugins: their helper process is given its profile's data folder (`FOLDEX_PLUGIN_DATA`).
- Diagnostics: one ring for the process; snapshots and logs in the top data folder's `Diagnostics`.
- Tests: `ArchivesTests.ArchivesAsFoldersIsTheSettingOfTheProfileWhoseWorkRuns`,
  `FolderCacheTests.ReadAheadMergesTheOpenProfilesUse`. Not by unit test: the process and its profiles (it needs the
  real data folder and windows).
- A plain start with no profile open yet crashed at first (`Chosen`: `MaxBy` over no tuples throws); fixed.
- Tried by the user on the installed build: two profiles open in one process; the total memory lower than with a
  process per profile. With every window closed Task Manager's Memory (the working set) drops, as InBackground gives it
  back to Windows; the committed memory, the cache in it, stays.
- Not tried: the tray's menu with work running in both profiles, Start with Windows with a password profile.


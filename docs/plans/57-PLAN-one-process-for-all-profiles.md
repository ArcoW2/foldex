# Plan 57: One process for all profiles, one folder cache

Status: not started; see Status.

- 2026-12-14: draft.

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
profile object until its password is given. The tray, Exit and Start with Windows talk to the profiles directly instead
of over pipes. The cost: a crash or hang in one profile ends or stops all of them.

## Status

### Built

| Part | What | Reference |
|---|---|---|

### Not yet built

| Part | What | Waits for | Reference |
|---|---|---|---|
| Profile object | `AppHost`'s per-profile statics (`Profile`, `DataDir`, `ProfileName`, the settings, projects, windows, `WebEnvironment`) on a profile object; every user of them given its profile | -- | 3.1 |
| One process | one mutex and pipe per user and exe; `--profile` routed to that process; opening and closing a profile inside it | Profile object | 3.2 |
| Shared cache | the folder cache, folder sizes, RootWatch and read ahead one for all profiles; read ahead from every open profile's use and filters | Profile object | 3.3 |
| Cache settings | `folderCacheMB`, `backgroundCacheMB`, `cacheNetwork` shared by every profile | open question 1 | 3.3 |
| Password and close | a locked profile not loaded until unlocked; Close profile ends its windows and drops its object, the process stays | One process | 3.4 |
| Tray, Exit, start | the tray's menu, Exit's warning, Exit Foldex, Start with Windows and the per-desktop start over the profile objects, not pipes | One process | 3.5 |
| Update over old processes | a start of the new exe while processes of the old one (one per profile) run | One process | 3.6 |
| Tests | unit and in a debug copy | the parts above | 3.7 |
| Measured | the memory with the same profiles open as in plan 49 6.5, on the user's data | the parts above | 3.7 |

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
- WebView2: two environments with different user data folders in one process are allowed by WebView2
  [not yet checked: with `ExclusiveUserDataFolderAccess` on for each, and with the browser arguments of `WebEnvironment`
  the same for both].

### 3.3 The shared cache

- One `FolderCache`, one `FolderSizes`, one `RootWatch`, one read ahead for all profiles. A folder read for one profile
  is there for the other.
- Read ahead reads what the profiles use: the folder use and the filters of every open profile, merged
  [not yet checked: how `Shell.ReadAhead` orders `Use`; merged by most recent use].
- The budget: one for the process. In the background means: no window of any profile.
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

- After an update, processes of the old exe (one per profile) may still run, with their own pipe names. A start of the
  new exe: [not yet decided: tells each old process to exit (it asks for its work as now), or leaves them and opens
  beside them]. Run once per update at most; the code for it can go after.

### 3.7 Trade-offs and tests

- Lost: a profile's crash or hang ends or stops every profile; an unhandled exception in one window took one profile
  down before.
- Saved: one .NET runtime and one copy of the cache, the sizes and the watchers instead of one per profile. How much:
  [not yet measured]; measured as plan 49 6.5 (two profiles, one with a window, on the user's data) before and after.
- Unit: a folder read for one profile is in the cache for the other; read ahead from two profiles' use; a locked
  profile loads nothing; Close profile drops its windows and environment, the process stays.
- Debug copy: two profiles open in one process, each its own WebView2 user data folder; the tray's menu with both;
  Exit Foldex with work in each; Start with Windows with a password profile among the open ones.

## 4. Open questions

1. **The cache settings.** `folderCacheMB`, `backgroundCacheMB` and `cacheNetwork` are each profile's now; one cache
   has one budget. Move them to the shared settings (one value for every profile, as the Start settings), or take
   Default's?

## 5. Not used

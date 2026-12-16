# Session notes

Where the work stands, for the next session to pick up. Replaced, not added to, at each save.

## 2026-12-15

Next: plan 57, one process for all profiles (`docs/plans/executed/57-PLAN-one-process-for-all-profiles.md`, partly executed). Not to be
built until asked. Each profile keeps its own WebView2 environment; the folder cache, folder sizes, RootWatch and read
ahead become one for all profiles. Open question 1 waits for the user: `folderCacheMB`, `backgroundCacheMB` and
`cacheNetwork` moved to the shared settings, or taken from Default. Not yet checked in it: two WebView2 environments
with their own user data folders in one process; what a start of a new exe does with old per-profile processes.

Done this session:

- Ctrl+O on the parent's children (tabs of one group count as one place); sizes in bytes, short only when too narrow
  (setting); source control column when a subfolder has it; ribbon Columns group "Sets" left of Colouring; a column
  header dimmed while its values come in; the COMException 0x8007139F on close (`MainForm.Reply`).
- Plan 55 executed: the group holding Tree movable, Tree joins whatever is first.
- Plan 49 executed (`docs/plans/executed/49-PLAN-background-and-tray.md`): tray per desktop, recent projects and
  Settings... per profile, macros and a live list in Exit's warning, Startup apps state; the user's memory figures
  in 6.5 (the two parts are the two profiles' processes).
- Folder locks: `Shell/RootWatch.cs`, one watcher per drive or share root; a drive being ejected let go for 10 s.
- Hover, selection and focus mixed over a colouring's background; the colouring's text colour kept only where its
  background lies under it.
- Copy from profile... in Manage sets and Manage colouring (whole sets; password asked).
- Manage column sets: the set's name a box at the top of the right part, Rename... gone.
- Settings: the cache sizes typed in the box after their slider (`typed: true` in `settingrows.js`).

Imostra (not this repo): plan 16 got Take oldest beside Take from file (committed there). The user's request for an
option to write the date taken into the original files instead of a sidecar (when RAW changes says sidecar; default
off) was interrupted and not added; ask whether it is still wanted.

Not checked by hand: the tray items, Exit's live list, the Startup apps note, ejecting a USB drive, Copy from profile,
the name box in Manage column sets, the typed cache sizes.

Pushed to `plan01-foundation` and `main` up to `f356590`. Local only: `eca1083` (plan 49 closed), `50dd5ef` (plan 57
draft), `f82a2df` (typed cache sizes), and this note.

Tests: 411 of 411 passed at the last run. Flaky, seen before: a timing test, `ThumbnailTests`, a `FilterResultsTests`
test.

Still unbuilt, not asked this session: plan 51 (choice group boxes). Untracked and not ours: `Examples/`.

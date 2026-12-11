# Session notes

Where the work stands, for the next session to pick up. Replaced, not added to, at each save.

## 2026-12-11

Next: plan 46, colouring sets (`docs/plans/executed/46-PLAN-colouring-sets.md`, draft). Its four questions answered and written
into the plan (one colour with a theme palette and intensity; whole row or name as a setting; archives tested as files
with attribute Z; bold and italic); added: archive sort. One open question left: archive sort per pane too?

Plan 47 (`docs/plans/47-PLAN-tree-trust-investigation.md`, partly executed): the means are built (event record,
Ctrl+Alt+Shift+D snapshot, self checks, Ctrl+Alt+Shift+L/O log), debug builds only. First fix built: a paged pane's
state merged by revision (6.7; the history step lost after a drive clicked from the bar). Not yet checked in the app.

Plan 48 (`docs/plans/executed/48-PLAN-pane-memory.md`, partly executed): focus store per pane (500 folders, focus and
selection), used when a folder is opened again; new tab as an exact copy; after a copy the arrived items selected
(list and tree) with the copy of the source's focused item focused. Left: a drag between panes copies nothing (needs
a snapshot with the drop notes), and every part checked by hand.

Done this session, all on `main`:

- Plan 45, archives as folders: executed (`docs/plans/executed/45-PLAN-archives-as-folders.md`).
- A reveal no longer waits for ever on a folder changed during its first read (`a61e81e`). The temporary trace used
  for it is in the scratchpad of that session, not in the repository; plan 47 3.2 makes a permanent one.

Not yet checked in the app (plan 45): Windows' own password prompt for a zip, the Password... button for an archive
read by 7-Zip, a drag out of such an archive, the lock and the greyed commands in a read-only archive.

Flaky: `ThumbnailTests.AThumbnailIsMadeOnceKeptAndMadeAgainWhenTheFileChanges` failed once (2026-12-11) and passed on three
runs after; probably the one test seen failing once before.

Untracked and not ours: `Examples/`.

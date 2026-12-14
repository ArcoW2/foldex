# Session notes

Where the work stands, for the next session to pick up. Replaced, not added to, at each save.

## 2026-12-12

Next: plan 49, Foldex in the background (`docs/plans/executed/49-PLAN-background-and-tray.md`, draft). Not to be built until
asked. Three open questions wait for the user:

1. The tray icon only while no window is open, or always while keep running is on.
2. Profiles: only the default profile starts with Windows, or every profile open when Windows ended; one tray icon per
   profile or one with a submenu.
3. A hidden window kept ready for an instant start (its memory and WebView2 processes while waiting).

Plan 02 (`docs/plans/02-PLAN-ui-technology.md`, partly executed): closing the last window during a file operation is
built (3.9, 6.6; `AppHost.ExitWhenOperationsDone`): the project closes, the process waits until the operations are
done, then ends. Not yet checked by hand: close the last window during a large copy; the progress dialog and the copy
go on (its owner window is gone: the risk noted in 6.6), the process ends after, a start meanwhile opens the project
closed last. Still open in plan 02: the older checks by hand (drag, Explorer's menu, Outlook, UAC), Outlook virtual
files (waits for the Outlook check), freeing the `pidl:n` tokens (no design yet).

Done this session (on `main` up to `802c232`, pushed):

- Plan 46, colouring sets: executed (`docs/plans/executed/46-PLAN-colouring-sets.md`): columns per colouring, the
  attribute grid, link kinds and hard links, Git statuses in the default set, named theme colours, shipped sets beside
  the user's own, folder-set columns saved.
- Plan 48, pane memory: executed (`docs/plans/executed/48-PLAN-pane-memory.md`), with the drag fixes: Add to scrap,
  no window or badge flicker, the drag image set before the drag, Escape during a drag only stops it.
- Git status of folders: ignored only when wholly ignored; mixed: empty; any modified or added under it: Modified;
  only added: Added; refreshed on changes in the folder.

Local only, not pushed (branch `plan01-foundation`): `c39cd80` and `482e209` (plan 02), `61d31b0` (plan 49 draft),
and this note.

Tests: the full suite passed after the plan 02 build (398 of 398). Flaky, seen once each:
`ThumbnailTests.AThumbnailIsMadeOnceKeptAndMadeAgainWhenTheFileChanges`, a `FilterResultsTests` test.

Untracked and not ours: `Examples/`.

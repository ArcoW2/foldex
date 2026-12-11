# Plan 48: A pane remembers: the focus per folder, a new tab as its copy, files copied in selected

Status: executed; see Status and 6. As built.

- 2026-12-11: draft.
- 2026-12-11: partly executed: the record of copies (3.6).
- 2026-12-11: partly executed: the focus store, opening a folder, a new tab as a copy, the selection and focus after a copy.
- 2026-12-12: executed.

Builds on the history per pane (`docs/plans/executed/17-PLAN-history-per-pane.md`: steps with focus, its place in the
order `focusAt`, selection; `Layout.lastStepIn`, recall on Back), the tabs (`docs/plans/executed/12-PLAN-docking-and-pane-menu.md`:
a tab is a branch of its parent; `app.js` newTab), the list's reread after a file operation (`ListView.reread`:
what an operation put in the folder becomes the selection) and plan 47's event record (the defects of 3.6 are caught
with it). LexPen has no panes of folders, focus per folder or tabs that copy a pane: no model to follow.

## 1. What the plan is about

- A pane that opens a folder again starts on its first item. Only Back and Forward (the history) and Up (the folder
  come from) bring a focus back. The user wants each pane to remember, per folder, the item it had focused and what
  was selected, also beyond its history: opened again by any way, the folder shows that item focused and those
  selected, or when the item is gone the item now in its place in the order.
- New tab makes a tab that does not copy the pane it was made from: a child's tab follows its parent's focused
  folder with nothing focused or selected and no history; a root's tab opens the folder anew. The user wants an
  exact copy of the pane as it is: its folder, focused and selected items, and its history.
- Copying into a pane does not work as it should. Reported (2026-12-11): Ctrl+C on several selected files in one
  pane, Ctrl+V in another pane, copied only the focused file; dragging files from one pane onto another copies
  nothing. The files copied in are to be selected when the copy is done, with the copy of the file that was focused
  where they came from focused.

## 2. The solution, in brief

Each pane keeps a store of its own, kept with the project: per folder the item last focused there, its place in the
order and the selection, the 500 folders used last. Every way a pane opens a folder (following its parent, a path, a
drive, a bookmark, a double-click) takes the focus and selection from it, after Back's recall and Up's folder come
from. New tab copies the pane whole: its settings, the state it shows, its history and its store; a child's tab then
follows its parent as any child. The copy and drag defects are caught with plan 47's record, each fixed with a test.
What a copy brings into a list or a tree is selected, the copy of the item focused at the source focused.

## Status

### Built

| Part | What | Reference |
|---|---|---|
| Record of copies | Plan 47's record notes what copy, paste, drag and drop send and how each ends | 3.6; 6.1 |
| Focus store | Per pane, per folder: focus, place in the order, selection; kept with the project; 500 folders | 3.1; 6.2 |
| Opening a folder | Following, a list going its own way: focus and selection from the store | 3.2; 3.3; 6.2 |
| New tab as a copy | Settings, state, store and history copied; a child's tab follows its parent | 3.4; 3.5; 6.3 |
| Focus after a copy | The copy of the item focused at the source focused (paste, drop) | 3.7; 6.4 |
| Selected in a tree | What a copy brings into a tree showing files selected, as in a list | 3.7; 6.4 |
| Shift moves | A drop onto a pane copies, Shift held moves; the drag source always told copy | 3.6; 6.5 |
| Drag between panes | A drag from one pane onto another copies (Shift moves) the files dragged | 3.6; 6.5; 6.6 |
| Checks by hand | Each way of copying in, the store, a new tab | 3.8; 6.6 |
| Copy/Move badge | Over a Foldex window a badge at the cursor: Copy or Move and the number of items | 3.6; 6.5 |

### Not yet built

## 3. Details

### 3.1 The focus store

Per pane (`focusIn` on the pane, so it goes with the layout into the project, as `histories` do): per folder (its
path in lower case) the focused item's id, its place in the order then (`focusAt`) and the selection. One store per
pane for all its branches. The folder used last is at the end; past 500 folders the one used longest ago goes.
Written whenever a pane's focus settles in a folder and whenever its history records (`Layout.keepStep`,
`Layout.record`: `remember`), so it is as current as the history. A list and a child tree keep one; a root tree (its
place is its focus), a scrap and a preview do not. The window writes it, so it is one of the fields the window
decides (`WindowFields`).

### 3.2 Opening a folder

The order in which a folder's focus is chosen when a pane opens it:

1. Back or Forward: the step's focus and selection, as before (recall).
2. Up: the folder come from (`cameFrom`); the selection kept is then not used.
3. The store: the item focused there last and the selection.
4. Else the first item.

The ways a pane opens a folder that go through this: a child following its parent (`Layout.follow`, a child tree
too), a list going its own way (`ListView.reveal`: a path, a drive, the path bar, a bookmark, a double-click).

The selection comes back once the folder is read: the pane's state carries `keepSelection`, and the list selects
again what of it is there (`ListView.done`). It is in the state, not the view, so a pane in a page of its own has it
too (Back's own `back` on the view did not reach such a page).

### 3.3 An item gone

The item last focused gone from the folder (deleted, moved): the one now in its place in the order, from `focusAt`,
as Back does (`ListView.done`: `inPlace`).

### 3.4 New tab as a copy

The tab is a pane of the same kind as the one it is made from, so it can be what that kind can be (a list, a tree:
docked and floating, `docs/plans/executed/14-PLAN-floating-panes.md` 3.7); it is made docked, as a tab beside it.

Copied from the pane (`Layout.copyPane`): its own settings (every field but its connections, id, branch colour,
place, name and pin: content, view, columns, sort, filter, show hidden, thumbnail size, a list's ".."), the state it
shows (folder, focus, `focusAt`, selection, to be selected again), its store.

- A child's tab: a new branch of the same parent. The parent's state for the new branch is a copy of the branch
  shown; the tab's folder is that state's focus, the same folder. From then on it follows its parent as any child.
- A root's tab: a new root on the same folder (a tree: its own colour, the same top and focus).

### 3.5 The history of a new tab

The tab gets a copy of the pane's own history. A child's Back uses its parent's history for the branch
(`historyPane`): when that parent goes its own way, its history for the pane's branch is copied for the tab's. From
then on each goes its own way.

### 3.6 Copy and drag: the defects

Reported: Ctrl+C on several selected files, Ctrl+V in another pane: only the focused file copied. A drag from one
pane onto another: nothing copied.

Plan 47's record notes them (`diag.js`): `fileop.send` (the op, its kind, the number of ids and the first of them, the
target, the selection and focus the sending page has of the active pane), `fileop.drop` (a drop on a page: the files
and types it carries, where), `fileop.done`, `fileop.clipboardDone`, `fileop.dragDone`, `fileop.dropped` (what the
host said of a drop: how many files), `list.reread`; the host notes `host.drop` (the files it got with the drop, the
target).

- Ctrl+C/Ctrl+V: works in the build with plan 47's merge of a pane's state (47 6.7): the snapshot of 2026-12-11
  13:52 shows 3 ids sent with 3 selected, and a copy that made 3. The selection reached the window through the same
  sync the merge now handles.
- Drag between panes: the snapshot of 13:52 shows the drag going out with the 3 files and no drop reaching the host;
  the one of 14:14 (with the drop's notes) shows no page getting a drop at all and the drag ending with effect 0
  (nothing took it), while the cursor flickered between the no-drop sign and the drag image. Candidate, not
  confirmed: WebView2 refuses a drag started by Foldex itself (the source page still holds the mouse press it cancelled
  at the drag's start) as it comes back over Foldex. The record now notes per page the drag's enter, leave and over
  (whether the page took it), and in the drag source each change of the effect the target reports with the window
  under the mouse; one more drag and a snapshot confirm it or not.
- The snapshots of 16:54 and 16:55, the same build as 14:14 (`babf5cd`, so without those notes): two drags of 3
  files from a list onto the E: list both worked. The page under the mouse got the drop, the host copied the 3 files,
  they arrived selected; the second drag's source focus (one of the 3) arrived focused, the first's (not one of the
  3) did not match and the first arrived was focused. So the failure is intermittent, not a drag onto Foldex as such.
  What differed at 14:14, not known which matters: another project, the source a tab among others, Office files
  (.docx, .xlsx) of which one has an apostrophe in its name. The candidate above is not confirmed; the repair waits
  for a failing drag recorded with the drag notes (a build from `f6cd424` on).
- Built before the cause is known, as they hold whatever it is: a drop onto a pane copies, Shift held at the drop
  moves (not what came out of an archive); and the badge at the cursor below. A pane tells the drag source copy also
  with Shift, and the host moves the files itself: a source told move deletes them as well (Explorer does), which
  would race the host's move.
- The repair, once confirmed: a drop onto Foldex from Foldex itself not left to WebView2. When the drag ends with the
  button released over a Foldex window (docked or floating) and nothing took it, the host asks that window's page for
  the pane and folder under the mouse, and copies the files there (Shift held: moves), selected and focused as after a
  paste. Over Foldex the drag shows clearly whether it copies or moves, not with the small sign Explorer draws: a
  badge of Foldex's own follows the mouse next to the cursor, a small topmost window without focus that the mouse
  passes through, with a large "Copy" or "Move" (Shift held) label and the number of files. The host shows it while
  the window under the mouse (from `GiveFeedback`) is a Foldex window, docked or floating, and hides it elsewhere and
  when the drag ends. Drags out to other programs and in from them stay as they are.

### 3.7 Selected after a copy

A list (`ListView.reread`): what the operation made in the folder (`made`, moved in, created) becomes the selection.
The focus: the copy of the item that was focused where they came from, else the first that arrived. That item's name
goes with Ctrl+C, Ctrl+X and a drag (`focus`); the host keeps it with the files that went (`clipboardFocus`,
`dragFocus`) and gives it to the operation of a paste or drop of those same files (`Operation.Focus`). Files from
another program (the clipboard replaced, a drop from Explorer) do not match: the first arrived is focused.

A tree showing files (`treesTakeArrived`): the folders the files arrived in that it has open (or its own folder, a
child tree) read again, what arrived selected, focused as above. There is no copy-to-other-pane command; Ctrl+Shift+O
opens the focused folder in the other pane.

### 3.8 Tests

- Focus store: written on a focus, taken when following into the folder again (focus, place, selection, to be
  selected again), the oldest dropped past 500 (`PanesTests.APaneRemembersTheFocusPerFolder`).
- New tab: settings, state, store, history, the parent's history for the tab's branch
  (`PanesTests.ANewTabCopiesItsPane`).
- Copy defects: a test per cause found (3.6).
- By hand: each way of copying in with the selection and focus after; a folder opened again by each way; a new tab of
  a child list, a root list and a root tree, with Back in it.

## 4. Open questions

None.

## 5. Not used

## 6. As built

### 6.1 The record of copies

In `src/web/diag.js` (plan 47): `post` wrapped in every page for the ops clipboard, paste, dragOut, drop, scrapPaste
and fileOp; a drop noted on every page before its handler; `events.fileOp` (finished), `events.clipboardDone`,
`events.dragDone`, `events.dropped` and `ListView.reread` noted; `host.drop` in `MainForm`. The first version gave
`fileop.send` and `fileop.done` a field `kind` that overwrote the event's kind; it is `opKind`.

### 6.2 The focus store and opening a folder

`Layout.remember`, `Layout.recalled` (`panes.js`), called from `keepStep` and `record`; `Layout.follow` and
`ListView.reveal` take it; `ListView.done` selects the kept selection (`keepSelection`), not after Up.

### 6.3 New tab

`Layout.copyPane` (`panes.js`); `newTab` (`app.js`) makes the tab, copies, activates it, follows the parent (a child:
the same folder, nothing to follow) and restores it (its folder read, focus and selection); a root tree inits and
reveals the copied focus.

### 6.4 Focus and selection after a copy

`item.copy`, `item.cut` and a list's drag send the focused item; `MainForm` keeps `clipboardFocus` and `dragFocus`
(`FocusedOf`, `FocusOf`) and sets `Operation.Focus`, told with the finished operation (`focus`); `ListView.reread`
focuses the arrived item of that name; `treesTakeArrived` (`app.js`, from `reloadLists`) does the same for a tree
showing files.

Tests: `PanesTests` as in 3.8; the suite (380) passes. Checked in the app (snapshots of 16:54 and 16:55): a drag
of 3 files onto another list, the 3 selected there, the copy of the item focused at the source focused.

### 6.5 Shift moves; the badge

`dropTarget` (`app.js`) sets the drop effect copy over a folder and sends `move` (Shift held at the drop); the host's
`drop` moves when `ShellDrag.DropMoves` says so: Shift, and none of the files inside an archive or among the copies
out of one Foldex dragged (`dragCopyOnly`, `MainForm`). `DragBadge` (`src/Shell/DragBadge.cs`): a borderless
topmost layered window, no activation, mouse passing through, shown by the drag source's `GiveFeedback` while the
window under the mouse belongs to Foldex (its top window of this process) and takes the drop (effect not 0), with an
arrow cursor; hidden elsewhere, with the shell's cursors. Green for Copy, orange for Move, fixed colours, not the
theme's. Only for drags Foldex starts: a drag in from Explorer with Shift moves, without the badge.

Tests: `DropMoveTests`; the suite (381) passes. The badge not checked in the app yet.

Over a scrap the badge says Add to scrap (blue), Shift or not: a scrap tells the drag link (`app.js` dropTarget), so
nothing is copied or moved there, its items are added (`ShellDrag.DropSource.GiveFeedback`, `DragBadge.Kind`).

A drag over a pane made the window and the badge flicker: the snapshot of 20:52 (`4ab935d`, with the activation
notes) shows the badge taking the activation each time it was shown (`Form.Show` with `TopMost`), the window then
inactive and its page inert, so the target said no drop, the badge hidden, the activation back, and again about ten
times a second. The badge is now shown and hidden with `ShowWindow(SW_SHOWNA)` and `SetWindowPos(SWP_NOACTIVATE)`
and refuses activation by the mouse (`WM_MOUSEACTIVATE`). Not checked in the app by hand yet.

The badge still blinked over a child pane: the snapshot of 20:55 (`71309f9`) shows no activation change any more,
but the target answering no drop and copy in turn at the same place. With ignoreChildPaneActivationClick, the rows of
a child pane that is not active answer no mouse (`data-pane-inert-child`); a drag lifts that on dragenter, and every
dragleave without a related element put it back, also the ones that came from the rows starting or stopping to
answer the mouse. Now only a dragleave that leaves the window does (`leavesWindow`, `app.js`), for the page's inert
state too. Not checked in the app by hand yet.

The drag's image sometimes showed an empty square: none was given, so the shell made it from the items during the
drag, and the icon was not always there in time. Now the image is set before the drag (`ShellDrag.SetImage`:
`IDragSourceHelper.InitializeFromBitmap` with the first item's thumbnail or icon from `Thumbnails.ImageHandle`, 96 px at
the window's DPI, the mouse at its bottom middle); without one (an item in an archive) the shell's own as before. Not
checked in the app by hand yet.

Escape during a drag stopped the drag and also reached the page, which turned the active pane's filter off or on
(WebView2's window is in another process, so the host's drag loop does not take the key from it). Now a page ignores
Escape, down and up, from its dragOut until the host's dragDone (also sent to the panes' pages, `PageEvents`) and a
moment after it, or until a press of the mouse (`draggingOut`, `app.js`). Not checked in the app by hand yet.

### 6.6 Checks by hand

The user checked in the app (2026-12-12): a drag onto another pane brought the files, with the files dragged
selected and the right one focused; going through the history selected and focused the right items. No failing drag
came after the drop was made to copy with the source told copy (6.5), so the intermittent failure of 3.6 was not
caught in a record; a new one is a defect of its own.


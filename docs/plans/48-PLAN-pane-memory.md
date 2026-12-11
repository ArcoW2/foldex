# Plan 48: A pane remembers: the focus per folder, a new tab as its copy, files copied in selected

Status: partly executed; see Status and 6. As built.

- 2026-12-11: draft.
- 2026-12-11: partly executed: the record of copies (3.6).

Builds on the history per pane (`docs/plans/executed/17-PLAN-history-per-pane.md`: steps with focus, its place in the
order `focusAt`, selection; `Layout.lastStepIn`, recall on Back), the tabs (`docs/plans/executed/12-PLAN-docking-and-pane-menu.md`:
a tab is a branch of its parent; `app.js` newTab), the list's reread after a file operation (`ListView.reread`:
what an operation put in the folder becomes the selection) and plan 47's event record (the defects of 3.6 are caught
with it). LexPen has no panes of folders, focus per folder or tabs that copy a pane: no model to follow.

## 1. What the plan is about

- A pane that opens a folder again starts on its first item. Only Back and Forward (the history) and Up (the folder
  come from) bring a focus back. The user wants each pane to remember, per folder, the item it had focused, also
  beyond its history: opened again by any way, the folder shows that item focused, or when it is gone the item now
  in its place in the order.
- New tab makes a tab that does not copy the pane it was made from: a child's tab follows its parent's focused
  folder with nothing focused or selected and no history; a root's tab opens the folder anew. The user wants an
  exact copy of the pane as it is: its folder, focused and selected items, and its history.
- Copying into a pane does not work as it should. Reported (2026-12-11): Ctrl+C on several selected files in one
  pane, Ctrl+V in another pane, copies only the focused file; dragging files from one pane onto another copies
  nothing. And the files copied in are to be selected when the copy is done.

## 2. The solution, in brief

Each pane keeps a store of its own, kept with the project: per folder the item last focused there and its place in
the order, the folders used longest ago dropped past a limit. Every way a pane opens a folder (following its parent,
a path, a drive, a bookmark, a double-click) takes the focus from it, after Back's recall and Up's folder come from.
New tab copies the pane whole: its settings, the state it shows, its history for the branch shown and its store. The
copy and drag defects are caught with plan 47's record (now noting what each copy, paste, drag and drop sends and how
it ends), each fixed with a test; then the selection after a copy is checked in each way of copying in.

## Status

### Built

| Part | What | Reference |
|---|---|---|
| Record of copies | Plan 47's record notes what copy, paste, drag and drop send and how each ends | 3.6; 6.1 |

### Not yet built

| Part | What | Waits for | Reference |
|---|---|---|---|
| Focus store | Per pane, per folder: the focused item and its place in the order; kept with the project; bounded | open questions 1, 2, 5 | 3.1 |
| Opening a folder | Every way a pane opens a folder takes the focus from its store | Focus store | 3.2; 3.3 |
| New tab as a copy | Settings, state, history of the branch shown and store copied | open question 3 | 3.4; 3.5 |
| Copy defects | Ctrl+C/Ctrl+V only the focused file; a drag to another pane copies nothing | a snapshot of each | 3.6 |
| Selected after a copy | Files copied in (paste, drop, drag) selected when done; checked in each way | Copy defects; open question 4 | 3.7 |
| Tests | Automated and by hand | the parts above | 3.8 |

## 3. Details

### 3.1 The focus store

Per pane (`focusIn` on the pane, so it goes with the layout into the project, as `histories` do): per folder (its
path in lower case) the focused item's id and its place in the order then (`focusAt`), and when it was last used.
Written whenever a pane's focus settles in a folder (where `keepStep` writes the history's current step now), so it
is as current as the history. Bounded: past [not yet chosen: open question 1] folders, the one used longest ago goes.

Per pane, or per pane and branch: [open question 5]. A list, a tree and a scrap: a scrap has no folder of its own and
keeps none.

### 3.2 Opening a folder

The order in which a folder's focus is chosen when a pane opens it:

1. Back or Forward: the step's focus, as now (recall).
2. Up: the folder come from, as now (`cameFrom`).
3. The store: the item focused there last, or [open question 2: and the selection].
4. Else the first item, as now.

The ways a pane opens a folder that go through this: a child following its parent (`Layout.follow`), a list going
its own way (`ListView.reveal`: a path, a drive, the path bar, a bookmark, a double-click), a child tree on its
folder (`TreeView.load`).

### 3.3 An item gone

The item last focused gone from the folder (deleted, moved): the one now in its place in the order, from `focusAt`,
as Back does now (`ListView` after a listing: `inPlace`).

### 3.4 New tab as a copy

The tab is a pane of the same kind as the one it is made from, so it can be what that kind can be (a list, a tree:
docked and floating, `docs/plans/executed/14-PLAN-floating-panes.md` 3.7); it is made docked, as a tab beside it, as now.

Copied from the pane: its own settings (content, view, columns and their widths, sort, filter, show hidden, thumbnail
size: every field of the pane but its connections, id, place and name), the state it shows (folder, focus, `focusAt`,
selection), its store (3.1).

- A child's tab: a new branch of the same parent, as now. The parent's state for the new branch is a copy of the
  branch shown, as now; the tab's folder is that state's focus, so the tab shows the same folder. Whether the tab then
  follows its parent as any child does, or stays on the copied folder: [open question 3].
- A root's tab: a new root on the same folder (a tree: the same top and focus), with the state above.

### 3.5 The history of a new tab

A child's Back uses its parent's history for the branch (`historyPane`): the parent's history for the new branch is
a copy of the one for the branch shown. A root's tab gets a copy of the pane's own history for the branch shown. From
then on each goes its own way.

### 3.6 Copy and drag: the defects

Reported: Ctrl+C on several selected files, Ctrl+V in another pane: only the focused file is copied. A drag from one
pane onto another: nothing is copied. Not found by reading the code: Ctrl+C runs in the window's page on the pane's
stand-in (`selectedIds`, `ListView.ids`: the selected items among those its page told in its last sync, which it
sends before an action), and the host puts all ids on the clipboard (`ShellClipboard.Put`).

Plan 47's record notes them from now on (`diag.js`): `fileop.send` (the op, the number of ids and the first of them,
the target, the selection and focus the sending page has of the active pane), `fileop.done` (the operation's kind,
items, ids, the items made, an error), `fileop.clipboardDone`, `fileop.dragDone`, `list.reread` (the operation it
selects after). A snapshot (Ctrl+Alt+Shift+D) right after each case shows where the selection is lost or the drop
goes; each cause is fixed with a test that reproduces it.

### 3.7 Selected after a copy

Built for a list (`ListView.reread`): what the operation made in the folder (`made`, moved in, created) becomes the
selection, the first of it focused and in view. Checked by hand in each way of copying in, once 3.6 is fixed: paste,
a drop from Explorer, a drag from another pane, a copy to the other pane (Ctrl+Shift+O opens the focused folder there;
there is no copy-to-other-pane command). A tree pane showing files: [open question 4].

### 3.8 Tests

- Focus store: written on a focus, read on opening, the oldest dropped past the limit, kept with the layout (Jint,
  `PanesTests`).
- Opening a folder: the order of 3.2; an item gone takes the one in its place.
- New tab: a child's tab and a root's tab copy the state, the history (Back in the tab goes where Back in the pane
  would) and the store; afterwards each goes its own way (Jint for the layout; by hand for the views).
- Copy defects: a test per cause found (3.6).
- By hand: each way of copying in, the files selected after (3.7).

## 4. Open questions

1. The store's limit: how many folders per pane? [not yet chosen; a number of your choice]
2. Remember the selection per folder too, or only the focus?
3. A child's new tab: follows its parent (as every child does) from its copied folder on, or stays on that folder
   (pinned) until you move it?
4. Files copied into a tree pane that shows files: selected there too?
5. The store per pane for all its branches, or per pane and branch (as its states are)?

## 5. Not used

## 6. As built

### 6.1 The record of copies

In `src/web/diag.js` (plan 47): `post` wrapped in every page for the ops clipboard, paste, dragOut, drop, scrapPaste
and fileOp; `events.fileOp` (finished), `events.clipboardDone`, `events.dragDone` and `ListView.reread` noted. Checked:
the page scripts parse and no name is declared twice (`WebFilesTests`); not yet in the app.

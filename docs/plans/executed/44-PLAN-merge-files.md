# Plan 44: Merge files into one

Status: executed; see As built.

- 2026-12-08: draft.
- 2026-12-08: executed.

Builds on the Rename dialog (plan 21, `web/renamedialog.js`) for its window and its token list, on the tokens of
`web/renamer.js` (expandTokens) and on the text check of the preview (`Shell/OwnPreview.cs` LooksLikeText).
LexPen has no such window (its only merge is of projects), so there is nothing to follow there.

## 1. What this is about

There is no way to put the contents of many files into one file. Doing it now means a command line (`copy /b a+b c`)
or an editor, one file at a time.

## 2. The solution, in brief

A new ribbon group Home > Edit gets Merge, enabled when a folder or more than one file is selected. It opens a modal
floating window listing every file that will be merged, in the pane's order and reorderable there; a selected folder
gives the files directly inside it. Below the list: the destination file (by default `merged.txt` in the pane's
folder), and, when the files are text, a box to add a line break where a file does not end with one and a box with a
header line before each file, written with the rename tokens and a drop-down to pick them. Cancel and Merge. Merge
writes the contents one after another on a worker and selects the new file in the pane. Text files are converted
while merging to one encoding, the first file's (UTF-8 when that one is ANSI and another is Unicode), with only the
first file's BOM; other files' bytes go as they are.

## Status

### Built

| Part | What | Reference |
|---|---|---|
| Action and button | file.merge in a new group Home > Edit, enabled as 3.1 says | 3.1; 6 |
| Merge window | modal floating window: the list, the order, the destination, Cancel, Merge | 3.2; 6 |
| Text options | encoding converted; line break where missing; header line with tokens and their drop-down | 3.3; 6 |
| Writing | the contents one after another, on a worker, the destination checked first | 3.4; 6 |
| Tests | unit and test copy | 3.6; 6 |

### Not yet built

| Part | What | Waits for | Reference |
|---|---|---|---|

## 3. Details

### 3.1 The action and the button

- Action `file.merge`, title Merge, group items. Enabled when the selected items, on disk, are one or more folders,
  or more than one file. One file alone: off (nothing to merge).
- In a scrap too: items of several folders are fine, each read from where it is.
- Ribbon: a new group Edit on Home, after Organize, with Merge as a large button. In `defaults/ribbon.json`; a
  user's own ribbon keeps what it has and gets the action through Change the ribbon and F1, as every new action.
- In F1 and for keys as every action; no key by default.

### 3.2 The Merge window

- A modal floating window (plan 14 3.7), as Rename: over the window it came from, moved anywhere, never docks.
  Its row goes in plan 14 3.7's table: `Merge (plan 44) | modal floating window | | | merges the files selected when
  it opened`.
- The list: every file that will be merged, its name and folder, its size.
- A selected folder adds the files directly inside it; its subfolders and their files are left out. Hidden files as
  the pane's Hidden toggle says. They take the folder's place in the order, sorted among themselves as the pane
  sorts.
- The order: as the pane shows the selected items. Reordered in the list by dragging and by Move up / Move down
  (Ctrl+Up, Ctrl+Down); Remove takes a file out of the merge (Del), not off the disk.
- The destination: a text box with the full path, by default `merged.txt` in the pane's folder; in a scrap, in the
  folder of the first file. Browse... beside it, a Save As dialog. A name that exists already: the box is marked
  and Merge asks to overwrite (AskForm) before writing.
- Merge is off while the list is empty, the destination is not a valid path, or the destination is one of the
  files in the list.
- Keyboard: opens with the keyboard in the list; Enter is Merge, Esc cancels, as Rename.

### 3.3 Text files and their options

- Text or not: each file's start checked by the host with the preview's LooksLikeText, when the window opens. The
  merge is text aware when every file in the list looks like text; with one or more that do not, the bytes go as
  they are (as `copy /b`) and the text options below are greyed out, a line under them saying which file is not
  text. The check is redone when a file is removed from the list.
- Each text file's encoding, found as the preview finds it (OwnPreview.Decode): by its BOM (UTF-8, UTF-16 LE or
  BE); without one UTF-8 when the whole file is valid UTF-8, else ANSI. ANSI here is the system's ANSI code page
  (windows-1252 on a Western Windows), not the preview's Latin-1: the characters are written, not only shown, and the
  two differ in 0x80 to 0x9F (the euro sign, curly quotes).
- Text aware, always: every file is decoded and written in the destination's encoding, which is the first file's;
  when the first is ANSI and a later file is UTF-8 or UTF-16, UTF-8 (without a BOM, as the first had none), so no
  character is lost. The destination starts with a BOM only when the first file has one; no other file's BOM is
  written.
- Add a line break where missing: a checkbox, off by default. On: a file that does not end with a line break gets
  one before the next file (or the next header). The line break is the file's own (the first one found in it), CRLF
  when it has none.
- Header: a checkbox and a text field beside it, off by default; no header unless it is on. On: before each file a
  line with the field's text, the tokens expanded for that file, followed by a line break as above.
- The tokens are the rename tokens, in the syntax the setting renameTokens says (`$N`, `$P`, `$1`, `${Column}`, ...
  or the bracket syntax), expanded in the page by renamer.js expandTokens, the counter counting the files in the
  merge order. A drop-down beside the field lists them as Rename's does (renameTokens, each with what it gives for
  the first file); picking one puts it in the field at the cursor. The expanded headers go to the host with the
  list.
- The header and the added line breaks are written in the destination's encoding, as the files are. A header
  character the destination's encoding cannot hold (an ANSI destination) is written as the encoding's replacement
  (`?`); the window marks the header field when that happens for any file.

### 3.4 Writing

- In C# (a small `Shell/FileMerge.cs`, beside FileOps.cs), on a worker: the destination created (or truncated after
  the overwrite answer), then per file its header, its contents in the list's order and the line break when asked and
  missing. Streamed, never read whole: text files through a reader in their own encoding and one writer in the
  destination's (3.3), binary merges byte for byte. A file's encoding is found before writing starts (the UTF-8 check
  reads the whole file once), so the destination's encoding is known up front.
- Progress: the window shows which file is being written; Cancel during the write stops it and deletes the partial
  destination. A file that cannot be read stops the merge with the reason (AskForm), the partial destination deleted.
- Done: the window closes, the pane refreshes and the destination is focused and selected.
- Not through IFileOperation: it has no append, so the merge is not undoable from Explorer's undo. Deleting the new
  file undoes it.
- Elevation: the elevated helper has no task that writes a file, so a destination folder Foldex may not write in gets
  the merge made in a folder of its own under Temp, then moved there by Windows (IFileOperation, replacing a file
  there as already answered), which asks for administrator permission as for any move.

### 3.5 What does not work and why

- `copy /b a+b c` through cmd: a length limit on the command line, no progress, no cancel, quoting of names, no
  BOM handling or headers.
- Reading in JS: the page has no file access; the host does the writing, the page the list, the order and the
  headers.
- The order in which items were clicked: the selection is a set and keeps no click order; keeping one would touch
  every way of selecting (Shift, Ctrl, Select all, the filter). The pane's order, reorderable in the window, is used.

### 3.6 Tests

- Unit (C#): bytes merged in order; a later BOM dropped and the first kept; UTF-16 LE and BE, ANSI and UTF-8 files
  mixed, converted to the first file's encoding, and to UTF-8 after an ANSI first one; an ANSI header character
  that does not fit marked; the line break added only where missing
  and in the file's own style; headers written before each file; binary files merged as they are; a cancel and a
  read failure leave no destination; the destination in the list refused.
- Unit (JS): headers expanded per file in merge order, in both token syntaxes.
- Test copy: Merge enabled and disabled per selection (one file, two files, a folder, in a scrap); a folder giving
  only its own files; the window's order, drag and keys; the text options greyed with a binary file in the list;
  the token drop-down; overwrite asked; the result focused in the pane.
- `docs/xplorer2-features.md`, row Split and merge files: Foldex column to `part: merge built (plan 44)` when built.

## 4. Open questions

None.

## 6. As built

**Where.** `Shell/FileMerge.cs` (Inspect, Target, Fits, Merge); `MainForm.cs` the host's side (mergeList, mergeTarget,
mergeFiles, mergeCancel, saveFile for Browse...); `web/merge.js` the window's page (openMerge: the files asked for, a
folder's sorted by the pane's comparer, a tree's by name; the headers expanded) and the window (mergeHere);
`actions.js` file.merge; `pagedviews.js` PageActions (it runs in the page of the active pane, which has its rows);
`defaults/ribbon.json` the group Edit; `ribbonicons.js` its drawing; the window's row in plan 14 3.7.

**Decided while building.**
- Written to a name of its own beside the destination (`~foldex~<guid>~<name>`) and moved over it when complete:
  a cancel or a failure leaves nothing, and a destination that was there stays as it was until the merge is done.
- A file of ASCII alone (no BOM) fits any encoding: ANSI first and ASCII after it stays ANSI; only Unicode beyond
  ASCII (or UTF-16) after an ANSI first file makes the merge UTF-8. A file with a BOM never counts as ASCII alone.
- An empty file counts as text (the preview's check calls it not text).
- A file's line break is the first one in its first 64 KB; CRLF when there is none there.
- A file that cannot be read when the window opens is listed, marked, and Merge is off until it is removed.
- A destination that is a folder is refused with a message; a full path is needed (drive or share), with no
  character Windows refuses.
- Hidden: a folder's files skip hidden and system files unless the pane shows hidden items.
- The list has one chosen row (no selection of several): Move up, Move down, Remove and the keys act on it.

**How it was tested.**
- `dotnet test`: all 364 passed (the run of 2026-12-08). `FileMergeTests`: each kind found (UTF-8 with and without a
  BOM, ANSI, UTF-16 LE and BE, binary, empty) with its line break; bytes in order and only the first file's BOM;
  UTF-16 LE, UTF-8, ANSI and UTF-16 BE mixed into the first's encoding, ANSI then Unicode into UTF-8, ANSI then ASCII
  staying ANSI; the line break only where missing and in the file's own style; headers; a header that does not fit
  ANSI; a binary file merged byte for byte with the options ignored; a cancel leaving no file and an existing
  destination as it was; a file gone meanwhile failing and leaving nothing. Under Jint (`web/merge.js`): headers in
  both token syntaxes counting in merge order, a move kept in bounds, the destination's problems.
- Test copy over CDP (debug build, a data folder of its own): the ribbon showed the group Edit with Merge; a folder and
  three files selected in a docked list opened the window with the folder's files where the folder stood, in the
  pane's order, the destination `merged.txt` in the pane's folder, the token list filled; a row moved with Ctrl+Up and
  one taken out with Del; line break and header (`== $N`) on, Merge wrote the right bytes (UTF-8 without a BOM, the
  later BOM dropped, each header ending in its file's line break), the window closed and the pane selected and
  focused `merged.txt`. A binary file in the list greyed the text options with its name in the note; with an ANSI file
  first, a header with a character ANSI does not have marked the field, cleared when it was changed; a destination
  that is one of the files turned Merge off; Esc closed the window and nothing was written.

**Not tested.** The question to replace an existing destination (Foldex's own question window, not reachable over
CDP); a cancel while a real merge runs in the app (only in the unit test); the move through Windows for a folder that
needs administrator permission; Merge from a tree pane and from a scrap; Browse...


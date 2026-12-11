# Plan 45: Archives as folders

Status: partly executed; see Status and 6. As built.

- 2026-12-10: draft.
- 2026-12-10: partly executed: the setting, shell archive types found, shown as folders, listed inside.
- 2026-12-10: partly executed: preview of a file inside an archive, the size for an automatic preview.
- 2026-12-10: partly executed: changes and read-only, sizes and dates inside an archive.
- 2026-12-10: partly executed: password for archives Windows opens.
- 2026-12-11: partly executed: the second reader, 7z.dll, with its password.

Builds on the shell listing (`src/Shell/ShellListing.cs` ListShell), the folder cache (plan 24), the own preview's
zip listing (plan 04) and the network log-on (`src/Shell/NetLogon.cs`, the pane's "Log on..." in `src/web/app.js`).
LexPen has nothing like it (no archive code in `..\LexPen\src`), so there is no model to follow.

## 1. What the plan is about

A compressed file (zip, rar, 7z, tar, gz, cab, lzh and the like) is always a file in Foldex: a double-click hands it
to Windows, and its contents can only be seen in the preview's zip listing (zip only). The user wants a setting that
shows such files as folders: opened in the pane, walked into, shown in a tree with an expander, their items copied
out and previewed.

## 2. The solution, in brief

A setting, Archives as folders (off by default). On, an archive is a virtual folder in every pane and tree: double-click
and Enter open it, a tree shows it with an expander, its right-click menu stays the file's own (7-Zip and the like
still there). Types Windows' shell opens as folders are listed and changed through the shell, as far as the shell
allows; other types are read read-only by 7-Zip's `7z.dll` when installed, else by a managed library. A pane showing an archive it cannot change shows a
read-only mark in its head. Previews and copies out extract on a worker thread, never stalling the window; a second
setting sets the size up to which a preview extracts at once; a larger file waits for a button in the preview. A password
is asked in the pane, as a network log-on is.

## Status

### Built

| Part | What | Reference |
|---|---|---|
| Setting | Archives as folders, in the settings window and settings.json; a change reads every pane and tree again | 3.1; 6.1 |
| Which files | An archive found by its type: an archive extension whose handler is a shell folder | 3.2; 6.2 |
| Shown as folder | Lists and trees mark an archive a folder, with an expander; size, date, icon and right-click menu the file's; no folder size | 3.3; 6.3 |
| Listing inside | A path in a shell archive listed by the shell, past the folder cache | 3.4; 6.4 |
| Preview | A file inside an archive extracted on a thread of its own and previewed, its head showing the archive's path plus the path inside | 3.7; 6.5 |
| Preview size | Automatic preview up to a size (100 KB); above it Show preview in the preview | 3.7; 6.5 |
| Changes and read-only | Copy out (a drag or paste out always copies); delete where the shell allows; a zip takes copies in, any other archive is read-only with a lock in the head | 3.6; 6.6 |
| Password, shell | A preview that cannot be extracted silently offers Extract with password..., which lets the shell ask | 3.8; 6.7 |
| Other types, 7-Zip | Types the shell does not open read by 7z.dll when 7-Zip is installed: listed, previewed, copied and dragged out, read-only | 3.9; 6.8 |
| Password, 7-Zip | An archive read by 7z.dll that wants a password: Password... in the pane, asked and kept for the session | 3.8; 6.8 |

### Not yet built

| Part | What | Waits for | Reference |
|---|---|---|---|
| Open and walk | Double-click, Enter, Backspace, Up, address bar, history, reveal into and out of an archive: the generic folder code, to be checked in the app | -- | 3.5 |
| Managed reader | A managed library read when 7-Zip is not installed | question 1 | 3.9 |
| Tests | Automated and by hand | the parts above | 3.10 |

## 3. Details

### 3.1 The setting

`archivesAsFolders` in `src/defaults/settings.json`, false; a row in the settings window (`src/web/settingrows.js`)
in the group of Show extensions and hidden items. Changing it reshows every pane and tree (as Show changed does), since
an archive goes from file to folder or back.

### 3.2 Which files are archives

First the shell decides: a file is a shell archive when its type's handler is a shell folder. On this machine
(registry looked at 2026-12-10):

- `.zip`: CompressedFolder.
- `.cab`: CABFolder.
- `.rar`, `.7z`, `.tar`, `.gz`, `.tgz`, `.bz2`, `.xz`, `.zst`: ArchiveFolder (Windows 11's own archive support).
- `.lzh`, `.lha`, `.iso`: no folder handler.

Asked once per extension and kept for the session: the shell item's attributes (folder and stream both set) of the
first file of that type, which is what `ListShell` already reads (`ShellListing.cs` 278: "a zip file is a folder and
a stream to the shell"). A type the shell does not open (no handler, or the user made another program its default
and the handler is gone [not yet checked whether a UserChoice to another program changes the attributes]) is an
archive when the second reader (3.9) can open it; otherwise it stays a file.

### 3.3 Shown as a folder

A folder on disk is listed from the folder cache (`FolderCache.EntryOf` -> `ShellListing.DiskEntry`), from
FileSystemInfo; an archive there is a FileInfo, so a file. With the setting on, DiskEntry marks an archive's entry a
folder (`folder: true`, and `archive: true` for the parts below that need to tell it from a real folder). Its size,
date, attributes and icon stay the file's.

A tree draws it as a virtual folder with an expander, without looking inside (`subs: true`): reading every archive in
a folder to see whether it has folders would make a folder of archives slow. Opening one that holds only files leaves
an open row with nothing under it, as a share that holds only files does.

The right-click menu of an archive (in its folder, not inside it) is the file's own shell menu, as Explorer shows it:
Open, Open with, 7-Zip, WinRAR and other handlers' items all work as before. That is also how an archive is opened
with its own program while the setting is on.

Folder sizes (plan 37) count an archive as the file it is, not its contents.

### 3.4 Listing inside an archive

A path inside an archive (`D:\x\a.zip`, `D:\x\a.zip\docs`) is fully qualified, so today it would go to the folder
cache, fail on `DirectoryInfo` and fall back to the shell listing (`FolderCache.List` line 214) after a wasted read.
`FolderCache.Caches` gets the setting's rule: a path at or under an archive is not cached. `MainForm.List` then lists
a shell archive with `ShellListing.List`, which binds the path through the shell (the shell parses `D:\x\a.zip\docs`
[not yet checked for the ArchiveFolder types]), and another type with the second reader (3.9). Listing runs on the
listing worker (`StaWorker`), as every listing; the window does not wait on it.

Not watched: a change to the archive file itself is seen by the watch on its folder, and a pane showing the inside is
then read again whole.

Listing a big archive takes as long as its reader takes [not yet measured]; the listing comes in batches with the
progress bar, as any slow place.

### 3.5 Open and walk

Double-click and Enter on an archive open it in the pane (or in the child, per the usual opener rules), as any folder:
`execute` gets `folder: true` from the entry. Backspace and Up from the archive's top go to the folder the archive is
in. The address bar takes a typed path inside an archive. History records it as any folder. The tree's reveal goes
down from the drive into the archive (`TreeView.reveal`: the archive is a child of its folder there, so the walk finds
it).

### 3.6 Changes and read-only

Copy and drag from inside an archive to a folder on disk extract, on the file operation's own thread with its
progress, as any copy [not yet checked whether `FileOps` takes shell items or only paths; if only paths, an archive's
items go through the shell's file operation].

A drag out of an archive is always a copy, never a move: the drag offers copy only, so Shift (move) and a drag to
another folder on the same drive do not take the items out of the archive, and the drop's right-click menu has no
Move here. Cut (Ctrl+X) inside an archive is greyed out for the same reason.

Copy in, delete, rename and new folder inside an archive are offered where the shell allows them for that archive
(the shell item's attributes: can rename, can delete, drop target; CompressedFolder allows them for zip [not yet
checked for ArchiveFolder and CABFolder]). Where it does not, and for every type read by the second reader, the
archive is read-only: those commands are greyed out, a drop is refused, and the pane's head shows a read-only mark (a
lock icon beside the title, its tooltip "Read-only archive"). The mark is for the pane showing the inside; the archive
row in its folder is not marked.

### 3.7 Preview

A file inside an archive has no path on disk; a preview handler or the own preview needs one. The focused file is
extracted to a temp folder under the data folder on a worker thread, and previewed from there; meanwhile the preview
says "Extracting...". Moving the focus on cancels an extraction still running. The window never waits on it. The temp
files are cleared when the preview moves on and on exit.

The preview names the file by its path in the archive, never by the temp copy: the archive's path and file name
followed by the full path inside it, as `D:\archive.zip\folderinarchive\preview.jpg`. Its head shows that path in
full (where a preview of a file on disk shows only the name, `PreviewView` in `app.js`, `x?.name ?? path`), as its
title and its tooltip; so do the "Extracting..." and "Show preview" states, and any message about the file (an
extraction that failed, a wrong password).

When it is extracted follows a second setting, Automatic preview in archives up to (a size). A file below that size
(its unpacked size, as the listing gives it) is extracted as soon as it has the focus. A larger one shows, in the
preview (docked or floating), the file's name and size and a "Show preview" button; a click on it (or Enter while the
preview has the keyboard) extracts and previews. The click holds for the focused file only: the next large file asks
again. 0 means every file asks first. `archivePreviewKB` in `src/defaults/settings.json` (KB; default 100), its row in the settings window under Archives as folders, enabled only while that is on, entered as a size with a
unit (KB, MB, GB).

### 3.8 Password

An archive Windows opens asks for its password itself: its names are listed without one (a zip's names are not
encrypted; looked at), and only copying an item out needs it. A silent copy (the preview's, 3.7) of a protected
item fails without asking, and the shell does not say an item is protected. So the preview then says "This file
could not be extracted from the archive without asking: it may be protected by a password." with Extract with
password..., which copies it again with Windows' own dialogs, owned by the window: the shell asks for the password
and remembers it as it does in Explorer. A copy or drag out runs with those dialogs already, so it asks by itself.

An archive read by the second reader (3.9) is handled as a share that wants a log-on (`app.js` "This machine or
share wants you to log on." and its "Log on..." button): the pane shows "This archive wants a password." and a
"Password..." button; a small dialog asks for it, and the listing or extraction is tried again with it (7z.dll asks
for it through its password callback). A wrong password shows the message again. The password is kept in memory for
the session, per archive, never written to disk.

### 3.9 Other types

Types the shell does not open (lzh, lha, arj, iso and any type whose shell handler is gone) are read by a second
reader, read-only:

- 7-Zip's `7z.dll` when 7-Zip is installed (found through its install folder in the registry,
  `HKLM\SOFTWARE\7-Zip` Path, here `C:\Program Files\7-Zip\`; a 32-bit install [not yet checked]). It reads
  most formats, lzh, arj and iso among them. Its interface (IInArchive and friends) is COM-style without registration:
  declared by hand in Foldex and loaded with its CreateObject export. Only a `7z.dll` of the same bitness as Foldex
  (x64) is used.
- Otherwise a managed library shipped with Foldex. Candidate: SharpCompress [not yet checked which formats it reads,
  whether it reads lzh, and that its licence fits]. With it fewer types open than with 7-Zip; the rest stay files.

The reader for a type is chosen once per session. A type neither reader opens stays a file.

### 3.10 Tests

- Which files: a zip and a 7z in a temp folder are archives, an lzh file is one only through the second reader, a
  text file is not (`ShellListing` tests, as the existing ones on a temp folder).
- Shown as folder: with the setting on, the folder cache's entry of a zip is `folder: true`, off it is a file.
- Listing inside: a zip with a folder and two files lists the folder and the files; a path to the folder inside lists
  that folder's file; not through the folder cache (its read count stays the same).
- Read-only: a 7z's listing says read-only; a zip's does not.
- Other types: an lzh lists through `7z.dll` when it is found, through the managed library when it is not (the 7-Zip
  path pointed elsewhere in the test).
- Preview path: a file in a folder inside a zip is previewed with `<zip path>\<folder>\<file>` in its head, not the
  temp path.
- Copy only: a drag from inside a zip offers copy alone (its allowed effects), also with Shift held; the zip is the
  same afterwards.
- Preview size: a file below the size is extracted at once; one above it shows the button and extracts nothing until
  it is clicked; with 0 every file shows the button.
- Password: a protected zip's listing reports that it wants a password; with the right one it lists.
- Open and walk: layout tests (`PanesTests`) for executing an archive entry, as for a folder.
- By hand: a rar, a 7z and an lzh opened, walked, previewed and copied out; a tree expanded into a zip; a big archive
  opened while the window stays usable; the right-click menu's 7-Zip items on an archive.

## 4. Open questions

1. The managed reader for a PC without 7-Zip: still wanted? On Windows 11 the shell itself opens zip, cab,
   rar, 7z, tar, gz, bz2, xz and zst, so without 7-Zip only lzh, arj, iso, wim, rpm and deb are left. Which of those
   a managed library reads is [not yet checked] (the candidate, SharpCompress: its formats and licence too), and it is
   a NuGet dependency shipped with Foldex. Suggestion: drop it; without 7-Zip those types stay files.

## 5. Not used

## 6. As built

## 6. As built

### 6.1 The setting

`archivesAsFolders` (false) in `src/defaults/settings.json`, its row in Contents > Items (`settingrows.js`). The host
reads it in `AppHost.ConfigureCache` into `Archives.On`. On a change the page reads every tree's folders again
(`TreeView.rereadAll`) and every list again (`settingsChanged`), so the folder cache's entries are marked anew.

### 6.2 Which files

`src/Shell/Archives.cs`. Not by a first file's attributes, as 3.2 had it, but by the registry: an extension in a fixed
list of archive types whose ProgID's CLSID has a `ShellFolder` key (CompressedFolder, CABFolder, ArchiveFolder), read
once per extension. Simpler, needs no file, and the list keeps out other shell folders (a library, a saved search)
and documents that are zips inside (docx, jar). `Archives.ArchiveOf` finds the archive a path is at or under,
looking on disk only at parts with an archive's extension.

### 6.3 Shown as a folder

`Archives.Mark` sets `folder` and `archive` on the entry, and `subs` (and `files` in a tree with files) without
reading the archive. Done where an entry leaves the host: `FolderCache.EntryOf` and `Cached`, `ShellListing.ListFolder`
(uncached) and `Entries` (a scrap); the entry kept in the cache stays the file's, so switching the setting needs no
new read of the disk. A folders-only listing takes archives in. The page treats an `archive` row as a file for its
size (Size column, its tip, the selection's total, a macro's size and name parts), and asks no folder size for it;
`FolderSizes.Count` reports a path at or in an archive as skipped. The right-click menu needed nothing: `ShowMenu`
builds Windows' menu for the path, which is the file's.

### 6.4 Listing inside

`FolderCache.Caches` is false at or under an archive, so `FolderCache.List` hands the path to `ShellListing.List`,
which lists it through the shell (`ListShell`). Checked: the shell parses paths inside zip, 7z and tar on this
machine, nested folders too, and lists a password zip's names without a password. Read-ahead skips archives
(`Directory.Exists` is false for them).

Tested in `ArchivesTests` (a zip and a tar made in the test; its own collection, run alone, since `Archives.On` is
one switch for the process): shell types found and docx, library-ms not; off, a zip is a file; on, an archive is a
folder keeping its size, from the cache, from what it keeps and uncached, and a docx stays a file; a tree of folders
shows it with an expander; `ArchiveOf`; the inside of a zip and a tar listed past the cache, with folders only too.
The size of an item inside an archive comes back empty from `ListShell` [not yet checked whether the shell gives it
as a property].

### 6.5 Preview

`MainForm` case `preview`: for an item inside an archive (`Archives.Inside`) the host first asks the shell its
unpacked size (`System.Size`, `SizeInArchive`; the shell gives it for a zip's items, tested). Above
`archivePreviewKB` (sent by the page as `archiveKB`), or with no size known, it answers with an own preview of kind
`archived`: the properties view with the whole path, its size and a Show preview button (`previewpane.js`, the cloud
file's Download and preview made general: `properties(o, note, button)`). Show preview, or a file up to the size,
has it copied out by `Archives.Extract` on a thread of its own (`StaWorker.Once`) through Windows' copy
(`FileOps.Perform`, silent, no error dialogs) to `Temp\foldex-archive\<process id>\<guid>`; every viewer then gets
that copy (`file`), while every event keeps the path in the archive (`path`), so the page matches it. A copy that
fails shows "This file cannot be read: it could not be extracted from the archive".

Let go: a pane's copy is deleted when it asks for another file or closes (`Archives.Release`); one a viewer still
holds is tried again at the next release. At the end Foldex deletes its own temp folder; at a start, those of
Foldex processes no longer running (`Archives.CleanUp`, `Program.Main`). Differs from 3.7: an extraction is not
stopped when the focus moves on; it runs out on its own thread, the window never waits on it, and its copy is let
go at once. The setting is a range in KB (as Text read for a preview), not a size with a unit; its row is not
disabled while Archives as folders is off.

Page: items listed inside an archive carry `inArchive` (`ListShell`); the preview's head shows the whole path for
them (title and tooltip, a floating window's title too) and "Extracting..." until the host answers; a folder
inside an archive shows "A folder.".

Tested in `ArchivesTests`: `Inside`; an item extracted to Temp with its content, deleted on release; a missing item
gives null; the shell's size of an item in a zip. The rest (the button, the title, a native viewer on the copy) is
[not yet checked in the app].

### 6.6 Changes and read-only; sizes and dates inside

Looked at with the shell item attributes (a zip, a 7z and a tar made with 7-Zip): an item in a zip can be deleted,
copied and dropped into, not renamed; an item in a 7z or tar only copied. The archive file itself says drop target
for both, so it does not tell them apart. So: an archive takes changes only when Windows' own zip folder
(CompressedFolder) opens it (`Archives.Writable`); any other is read-only. Each item listed inside carries the
shell's `canDelete` and `canRename` (`ListShell`); a listing inside a read-only archive says `readOnly`
(`MainForm.List`).

Page: a list of a read-only archive shows a lock in its head (tooltip "Read-only archive"); Paste, New folder and
New file are greyed out there (`readOnlyAt`, filled from every listing); Delete (all three) when an item selected
cannot be deleted; Rename when the focused item cannot be renamed; Cut for any item inside an archive. Host: a drag
of items inside an archive offers copy only (`ShellDrag`); a paste of cut items from inside an archive copies; a
drop or paste into a read-only archive is refused with a status message (`RefusedReadOnly`).

Sizes and dates: each item listed inside gets the shell's System.Size and System.DateModified (`ListShell`), so the
Size and Modified columns are filled.

Tested in `ArchivesTests`: `Writable` for a zip, a tar and a plain folder; the flags of a zip's and a tar's items;
size and date inside a zip and a tar. The lock, the greyed commands, the drag and the refused drop are [not yet
checked in the app].

### 6.7 Password, archives Windows opens

`Archives.Extract` takes an owner window: none, silent (FOF_SILENT, no error UI); with one, Windows' own dialogs.
The preview case asks silently; a failure answers an own preview of kind `protected` (`previewpane.js`, Extract with
password...), whose click asks again with `password`, and the host extracts with its window as owner. A failure
then says it could not be extracted. Tested in `ArchivesTests`: a zip with a password, made with 7-Zip when it is
installed, is not extracted silently, and nothing is asked. The shell's prompt itself is [not yet checked in the
app].

### 6.8 The second reader: 7z.dll

`src/Shell/SevenZip.cs`: 7z.dll of the installed 7-Zip (the 7-Zip registry key, Path), loaded with NativeLibrary;
its formats and their extensions read once (GetNumberOfFormats, GetHandlerProperty2); an archive opened through
CreateObject with the format of its extension, IInArchive declared by hand (classic COM interop, `[ComImport]`, the
callbacks and streams `[ComVisible]` classes as `FileOps.Sink`). Opened per call and closed again, so the file is
never locked; what was read kept per archive while its date is unchanged (a few archives, `Archives.ItemsOf`).
`Archives.Opens` takes a type when the shell or 7z.dll opens it; the shell first.

Listing (`Archives.ListBySevenZip`, from `ShellListing.List`): the direct items of a path inside, folders made up from
the paths where the archive has no entry for them (a wim has none), with size, date, an icon by type, `subs` and
`files` for a tree, and read-only flags. Preview: `Archives.Extract` writes the item through 7z.dll; the size for an
automatic preview from the index (`Archives.SizeOf`). Copy and drag out (`Archives.CopiesFor`, MainForm `clipboard`
and `dragOut`): the items extracted first to a temp folder, a folder with all it holds, off the window's thread, and
those copies put on the clipboard or dragged (copy only); kept until Foldex ends, so a paste after that finds
nothing. A large item makes a drag start late.

Password: 7z.dll asks through ICryptoGetTextPassword; without one given the call is aborted and the listing answers
kind `password`, "This archive wants a password.", which the pane shows with Password... (as Log on...): AskForm's
password box, kept in memory per archive for the session (`Archives.SetPassword`), and listed again. A preview whose
extraction wanted one offers Extract with password..., which asks the same way first.

Tested in `ArchivesTests`: a wim (no shell handler here) made with 7-Zip: a folder, its top and a folder two deep
listed, sizes and dates, read-only, an item extracted, a folder and a file copied out with their contents; a 7z with
encrypted names read straight through `SevenZip`: says it wants a password, a wrong one fails, the right one lists
and extracts. Both skipped without 7-Zip. The Password... button and a drag out are [not yet checked in the app].

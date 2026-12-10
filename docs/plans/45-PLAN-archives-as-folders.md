# Plan 45: Archives as folders

Status: not started; see Status.

- 2026-12-10: draft.

Builds on the shell listing (`src/Shell/ShellListing.cs` ListShell), the folder cache (plan 24) and the own preview's
zip listing (plan 04). LexPen has nothing like it (no archive code in `..\LexPen\src`), so there is no model to follow.

## 1. What the plan is about

A compressed file (zip, rar, 7z, tar, gz, cab and the like) is always a file in Foldex: a double-click hands it to
Windows, and its contents can only be seen in the preview's zip listing (zip only). The user wants a setting that shows
such files as folders: opened in the pane, walked into, shown in a tree with an expander, their items copied out.

## 2. The solution, in brief

A setting, Archives as folders (off by default). On, a file whose type Windows' shell opens as a folder (its own zip,
cab and archive folders) is a folder in every pane and tree: double-click and Enter open it in the pane, a tree shows
it with an expander. What is inside is listed by the shell, as Foldex lists This PC or a phone, not by the folder cache.
It is read-only apart from what the shell allows (copy out; zip also copy in and delete). Types the shell does not open
(lzh, lha) stay files.

## Status

### Built

| Part | What | Reference |
|---|---|---|

### Not yet built

| Part | What | Waits for | Reference |
|---|---|---|---|
| Setting | Archives as folders, in the settings window and settings.json | -- | 3.1 |
| Which files | An archive found by its type's shell handler, kept per extension | -- | 3.2 |
| Shown as folder | Lists and trees mark an archive a folder (expander, folder icon kept as the shell's) | Which files | 3.3 |
| Listing inside | A path in an archive listed by the shell, past the folder cache | Which files | 3.4 |
| Open and walk | Double-click, Enter, Backspace, Up, address bar, history into and out of an archive | Listing inside | 3.5 |
| Copy out | Copy and drag from an archive to a folder on disk | Listing inside; question 2 | 3.6 |
| Preview | A file inside an archive previewed | Listing inside; question 3 | 3.7 |
| Tests | Automated and by hand | the parts above | 3.8 |

## 3. Details

### 3.1 The setting

`archivesAsFolders` in `src/defaults/settings.json`, false; a row in the settings window (`src/web/settingrows.js`)
in the group of Show extensions and hidden items. Changing it reshows every pane and tree (as Show changed does), since
an archive goes from file to folder or back.

### 3.2 Which files are archives

Not a list of extensions of Foldex's own: the shell decides. A file is an archive when its type's handler is a shell
folder. On this machine (registry looked at 2026-12-10):

- `.zip`: CompressedFolder.
- `.cab`: CABFolder.
- `.rar`, `.7z`, `.tar`, `.gz`, `.tgz`, `.bz2`, `.xz`, `.zst`: ArchiveFolder (Windows 11's own archive support).
- `.lzh`, `.lha`, `.iso`: no folder handler (an iso mounts as a drive instead). These stay files.

Asked once per extension and kept for the session: the shell item's attributes (folder and stream both set) of the
first file of that type, which is what `ListShell` already reads (`ShellListing.cs` 278: "a zip file is a folder and
a stream to the shell"). A user who made 7-Zip or WinRAR the default for a type may lose the shell's folder handler
for it; then that type is a file, as Explorer also shows it [not yet checked whether a UserChoice to another program
changes the attributes].

### 3.3 Shown as a folder

A folder on disk is listed from the folder cache (`FolderCache.EntryOf` -> `ShellListing.DiskEntry`), from
FileSystemInfo; an archive there is a FileInfo, so a file. With the setting on, DiskEntry marks an archive's entry a
folder (`folder: true`, and `archive: true` for the parts below that need to tell it from a real folder). Its size,
date and attributes stay the file's. A tree draws it with an expander without looking inside (`subs: true`): reading
every archive in a folder to see whether it has folders would make a folder of archives slow. Opening one that holds
only files leaves an open row with nothing under it, as a share that holds only files does.

Folder sizes (plan 37) count an archive as the file it is, not its contents.

### 3.4 Listing inside an archive

A path inside an archive (`D:\x\a.zip`, `D:\x\a.zip\docs`) is fully qualified, so today it would go to the folder
cache, fail on `DirectoryInfo` and fall back to the shell listing (`FolderCache.List` line 214) after a wasted read.
`FolderCache.Caches` gets the setting's rule: a path at or under an archive is not cached; `MainForm.List` then lists
it with `ShellListing.List`, which binds the path through the shell (the shell parses `D:\x\a.zip\docs`
[not yet checked for the ArchiveFolder types]). Not watched: a change to the archive file itself is seen by the watch
on its folder, and a pane showing the inside is then read again whole.

Listing a big archive takes as long as the shell takes [not yet measured]; the listing comes in batches with the
progress bar, as any slow place.

### 3.5 Open and walk

Double-click and Enter on an archive open it in the pane (or in the child, per the usual opener rules), as any folder:
`execute` gets `folder: true` from the entry. Backspace and Up from the archive's top go to the folder the archive is
in. The address bar takes a typed path inside an archive. History records it as any folder. The tree's reveal goes
down from the drive into the archive (`TreeView.reveal`: the archive is a child of its folder there, so the walk finds
it).

To open an archive with its program while the setting is on: Shift+Enter or the right-click menu's Open, as for a
folder [open question 1].

### 3.6 Copy out

Copy and drag from inside an archive to a folder on disk go through the shell's file operation, which extracts. Foldex's
own copy works on paths on disk [not yet checked whether `FileOps` takes shell items or only paths]. Delete, rename and
new folder inside an archive are offered only where the shell allows them (zip); elsewhere greyed out.

### 3.7 Preview

A file inside an archive has no path on disk; a preview handler or the own preview needs one. Options in question 3.

### 3.8 Tests

- Which files: a zip and a 7z in a temp folder are archives, an lzh file is not (`ShellListing` tests, as the
  existing ones on a temp folder).
- Shown as folder: with the setting on, the folder cache's entry of a zip is `folder: true`, off it is a file.
- Listing inside: a zip with a folder and two files lists the folder and the files; a path to the folder inside lists
  that folder's file; not through the folder cache (its read count stays the same).
- Open and walk: layout tests (`PanesTests`) for executing an archive entry, as for a folder.
- By hand: a rar and a 7z opened, walked and copied out; a tree expanded into a zip.

## 4. Open questions

1. With the setting on, how is an archive opened with its own program (7-Zip, WinRAR)? Suggestion: the right-click
   menu's Open and Shift+Enter, as Total Commander does with Ctrl+PgDn versus Enter.
2. Copy into and delete from an archive: only what the shell allows (zip), or read-only for every type? Suggestion:
   read-only first; copy out only.
3. Preview of a file inside an archive: extract it to a temp folder for the preview (works for every viewer), or no
   preview inside archives? Suggestion: extract on demand, up to a size limit, the temp files cleared on exit.
4. Types the shell does not open (lzh, lha, and any type whose default is another program): leave them files, or
   read them some other way (Total Commander WCX plugins, as `docs/xplorer2-features.md` "Enter archive" lists, or a
   library)? Suggestion: shell only in this plan; WCX as a plan of its own.
5. Should an archive in a tree show its expander (3.3) at all, or only open in a list? Suggestion: expander, as
   folders.

## 5. Not used

## 6. As built

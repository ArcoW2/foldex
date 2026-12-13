# Plan 52: Help: markdown pages shipped with Foldex, opened from where they are needed

Status: partly executed; see Status.

- 2026-12-13: draft.
- 2026-12-13: partly executed: `src/defaults/help/source-control.md`, written with plan 50.

Builds on the macros' guide (`src/defaults/macros/README.md`, opened by the action behind `macroHelp` in
`src/MainForm.cs` as Windows opens a `.md`), Foldex's own markdown viewer in the preview (`docs/plans/executed/04-PLAN-preview.md`,
`docs/plans/executed/33-PLAN-preview-plugins.md`), F1's list of keys, and the Source control column's letters
(`docs/plans/executed/50-PLAN-source-control-column.md` 3.1), the first page that needs a place. LexPen has no help of this kind
(its "editor help" is a formatting bar), so there is no model to follow.

## 1. What the plan is about

What a user needs to act on Foldex's own signs has no place: the Source control column's letters, the attribute
letters, the colouring set's colours, the filter fields. The README is the wrong place: it is for the repository
(features, install, requirements, build, data folder, releasing), it is not shipped with the app, and it is not
opened from inside it. The macros have a guide of their own, opened from Manage macros, but nothing else has.

## 2. The solution, in brief

A help folder shipped with the defaults, `defaults\help`, of markdown pages: one per subject, and an index page
linking them all. Foldex opens a page in its own markdown viewer, in a floating preview window (as F3 opens one), so
its links to other pages work and it follows the theme. It is reached from a Help action (in the ribbon and the
command palette) that opens the index, and from where a subject is met: a column header's menu ("Help on this
column"), Manage sets, Manage filters, Manage colouring, Manage macros. The README keeps what belongs to the repository
and links to the help for the rest; the macros' guide moves into the help folder.

## Status

### Built

| Part | What | Reference |
|---|---|---|
| Source control page | `src/defaults/help/source-control.md`: the letters, their words, what to do; colours, filters, Show when | 3.5; plan 50 3.1, 3.4 |

### Not yet built

| Part | What | Waits for | Reference |
|---|---|---|---|
| Help folder | `defaults\help`: index.md and the pages, shipped with the app | -- | 3.1 |
| Opening a page | A page in Foldex's markdown viewer in a floating preview window; links between pages | -- | 3.2 |
| Help action | `app.help`: the index; ribbon, palette; its key | open question 1 | 3.3 |
| Help where needed | Help on this column; a Help button in Manage sets, filters, colouring, macros | Opening a page | 3.4 |
| First pages | index, attributes, filter fields, colouring, column sets, macros (moved); Source control is there | Help folder | 3.5 |
| README | What is the repository's stays; the rest a link to the help | First pages | 3.6 |
| Tests | Links resolve, every page in the index, plain ASCII | all above | 3.7 |

## 3. Details

### 3.1 The help folder

`src\defaults\help\`, copied with the defaults (`Foldex.csproj` already copies `defaults\**`): `index.md` and one
page per subject, `kebab-case.md`. A page starts with its title (`# Source control column`), says what the user sees
first (a table of letters, colours, fields), then what to do with it. Links between pages are relative
(`[Filters](filters.md)`). Plain ASCII, as every text of Foldex. Not in the data folder: the help is Foldex's, not the
user's, and is replaced with each new version.

### 3.2 Opening a page

In Foldex's own markdown viewer (the preview's), in a floating preview window as F3 opens one for an item: the theme's
colours, its own fonts, and a link to another help page opens in that same window (back and forward as the preview
has them). A link to a web page opens in the browser. Not Windows' `.md` program, as the macros' guide is opened now:
there may be none, or one that does not follow links between files. The window can be docked as any preview window
can (plan 14 3.7: both).

[not yet checked: whether the preview's markdown viewer follows a relative link to another `.md` in its own window;
if not, that is part of this part.]

### 3.3 The Help action

`app.help` (title Help, group app): opens the index. In the ribbon's first tab, at the right end, and in the command
palette. Its key: open question 1 (F1 lists the keys now).

### 3.4 Help where it is needed

- A column header's right-click menu: "Help on this column" for Foldex's own columns that have a page (Source
  control, Attributes, Size of a folder, GPS); not for Windows' properties.
- Manage sets, Manage filters, Manage colouring: a Help button at the bottom, opening their page.
- Manage macros: its Macro guide button opens the moved guide in the help window (3.2), not Windows' program.

### 3.5 The first pages

- `index.md`: what each page is for, linked.
- `source-control.md`: there already, written with plan 50: the letters, their words, Git and SVN, what each means and
  what to do about it; colours, filters, sorting; Show when on Source control system (plan 50 3.1, 3.4). This plan
  links it from the index and from the column's "Help on this column", and opens it in the help window.
- `attributes.md`: the Attributes column's letters (`R H S A C E L J W X K O Z`, `filters.js FilterAttributes`).
- `filters.md`: the fields, the conditions per kind, And / Or / Not / brackets, slow fields, the folder facts.
- `colouring.md`: colourings, the theme colours by name, intensity.
- `column-sets.md`: sets, folders' sets, Shown, Show when, fitting, Give way.
- `macros.md`: the macros' guide, moved from `defaults\macros\README.md`.

### 3.6 The README

Keeps: what Foldex is, Features (short, as now), Install, Requirements, Build and run, Data folder, Testing,
Releasing, License. Themes and Right-click menus become help pages (their text moved, the README linking to them). A
line under Features: the help, in the app (Help) and in `src/defaults/help/`.

### 3.7 Tests

- Every relative link in a help page points to a page that is there; every page is linked from the index.
- Every page is plain ASCII (as the encoding guard of the other shipped files).
- By hand: Help opens the index in a floating preview window; a link to another page opens it there, back returns;
  Help on this column on Source control opens its page; the macros' guide opens in the help window; every theme.

## 4. Open questions

1. **Its key.** F1 lists the keys now. Help on F1 (the key list moving to Shift+F1, or to a link on the help index),
   or Help on another key and F1 as it is?
2. **Themes and Right-click menus** (3.6): move those README sections into help pages, or leave them in the README too?

## 5. Not used

## 6. As built

### 6.1 The Source control page (2026-12-13)

`src/defaults/help/source-control.md` was written with plan 50, so the column's letters have a page from the start; the
help folder (`src\defaults\help`) exists with it and is copied to the output by `defaults\**`. Nothing opens it yet:
that waits for the rest of this plan.

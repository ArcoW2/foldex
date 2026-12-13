# Source control value column

The Source control value column shows, per file or folder, its state in the Git repository or SVN working copy it is
in. A filter can also test Source control system: Git or SVN, the system of the folder the item is in, whether the
item has changed or not. A clean working copy has a system but no values.
Foldex finds which one by looking upward from the folder for a `.git` or a `.svn`; the nearest wins. It asks `git` or
`svn` for the states, so the command-line tool must be installed and on PATH (for SVN: TortoiseSVN's command-line
tools, or another client).

## The letters

| Letter | Word | What it means | What you may want to do |
|---|---|---|---|
| (none) | | Tracked, no change | Nothing |
| M | Modified | Changed since the last commit (its contents or, in SVN, its properties) | Commit it, or revert it |
| A | Added | New, added to be committed | Commit it |
| D | Deleted | Deleted (in SVN also: missing, gone without `svn delete`) | Commit the delete, or restore it |
| R | Renamed | Renamed or copied (Git; SVN shows a move as A and D) | Commit it |
| C | Conflict | A merge or update left a conflict (in SVN also: a tree conflict, an obstructed item) | Resolve it, then mark it resolved |
| U | Untracked | Not in the repository | Add it, or ignore it |
| I | Ignored | Matched by an ignore rule | Nothing |
| X | External | An SVN external: a folder from another repository (`svn:externals`) | Update it as its own working copy |
| L | Locked | Locked in this working copy (SVN `svn lock`); after the state: `ML` is modified and locked | Commit, then the lock is released; or `svn unlock` |

A folder shows what is under it: C when there is a conflict anywhere under it; else A when every change under it is an
added file, M when there is any other change; else U when it holds only untracked items. A folder that is untracked,
ignored or external as a whole shows that letter itself. Locks held by others are not shown: that would ask the
server for every folder.

Hover over a cell for its system and words, for example `SVN: Modified, locked`.

## Colours, filters, sorting

Filters and colourings test the words, not the letters: `Source control value is one of Modified, Added` finds both. An item
with two words (`ML`) passes when either is chosen. Sorting by the column sorts by the words.

The shipped colouring set Standard colours Modified, Added and Renamed; Untracked; and Deleted and Conflict, each in
one of the theme's pane colours.

## Shown only where there is source control

The shipped column set Source control shows the column only where it means something: its Show when is
`Source control system has a value`, so a pane shows it while at least one of its items is in a Git repository or an
SVN working copy. Elsewhere the column takes no room. Any column can be given a Show when in Manage sets.

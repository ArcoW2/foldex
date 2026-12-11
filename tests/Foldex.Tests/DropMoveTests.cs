using Foldex.Shell;

namespace Foldex.Tests;

// A drop onto a pane copies, Shift held moves (docs/plans/executed/48-PLAN-pane-memory.md 3.6); copies out of an archive Foldex
// dragged are only ever copied (plan 45 3.6).
public class DropMoveTests
{
    [Fact]
    public void ShiftMovesExceptWhatCameOutOfAnArchive()
    {
        string[] files = [@"D:\work\a.txt", @"D:\work\b.txt"];
        Assert.False(ShellDrag.DropMoves(false, files, []));
        Assert.True(ShellDrag.DropMoves(true, files, []));
        Assert.False(ShellDrag.DropMoves(true, files, [@"d:\WORK\b.txt"]));
        Assert.True(ShellDrag.DropMoves(true, files, [@"D:\other\b.txt"]));
    }
}

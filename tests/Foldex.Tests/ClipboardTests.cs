using System.Diagnostics;
using System.Runtime.InteropServices;
using Foldex.Shell;

namespace Foldex.Tests;

// The clipboard held by another program (CLIPBRD_E_CANT_OPEN): a write waits up to half a second, then says Busy
// instead of throwing. Nothing is written to the clipboard here: the user's own stays as it was.
public class ClipboardTests
{
    [DllImport("user32.dll", SetLastError = true)] static extern bool OpenClipboard(IntPtr owner);
    [DllImport("user32.dll", SetLastError = true)] static extern bool CloseClipboard();

    [Fact]
    public void AWriteToAClipboardHeldElsewhereSaysBusy()
    {
        using var opened = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        var holder = new Thread(() =>
        {
            var held = OpenClipboard(IntPtr.Zero);
            opened.Set();
            release.Wait();
            if (held) CloseClipboard();
        });
        holder.Start();
        opened.Wait();
        try
        {
            string? text = "not run", files = "not run";
            long ms = 0;
            var writer = new Thread(() =>
            {
                var clock = Stopwatch.StartNew();
                text = ShellClipboard.PutText("x");
                ms = clock.ElapsedMilliseconds;
                files = ShellClipboard.Put([@"C:\Windows\win.ini"], false);
            });
            writer.SetApartmentState(ApartmentState.STA);
            writer.Start();
            writer.Join();
            Assert.Equal(ShellClipboard.Busy, text);
            Assert.Equal(ShellClipboard.Busy, files);
            Assert.InRange(ms, 400, 5000);
        }
        finally
        {
            release.Set();
            holder.Join();
        }
    }
}

using System.Runtime.InteropServices;

namespace Foldex.Shell;

/// <summary>
/// Dragging items out of Foldex into Explorer, Outlook, LexPen (docs/plans/02-PLAN-ui-technology.md 3.6): the page
/// reports the drag start, the host starts the shell's own drag with a shell data object, so the drag image and the
/// copy or move rules are Explorer's. On the UI thread, while the mouse button is still down.
/// </summary>
static class ShellDrag
{
    /// <summary>The drop effect the target chose (copy 1, move 2, link 4; 0: none), or an error.</summary>
    public static (uint Effect, string? Error, string Source) Start(IWin32Window owner, IReadOnlyList<string> ids, bool copyOnly = false)
    {
        // The page reports the drag start a moment later; when the button is up by then, no drag (it would never end).
        if (!DropSource.ButtonDown()) return (0, "the mouse button was released before the drag started", "");
        IntPtr[] pidls;
        try { pidls = Native.IdLists(ids); }
        catch (Exception ex) when (ex is COMException or ArgumentException or IOException or UnauthorizedAccessException) { return (0, ex.Message, ""); }
        try
        {
            var (data, source) = DataObject(pidls);
            if (data == IntPtr.Zero) return (0, "the shell made no data object for these items", source);
            var dropSource = Marshal.GetComInterfaceForObject<DropSource, IDropSource>(new DropSource());
            try
            {
                // Items inside an archive are only ever copied out, whatever keys are held (plan 45 3.6).
                var inArchive = copyOnly || ids.Any(id => Archives.ArchiveOf(id) is { } a && !id.Equals(a, StringComparison.OrdinalIgnoreCase));
                Foldex.Diagnostics.Note("drag.start", "items", ids.Count, "source", source);
                var hr = Native.SHDoDragDrop(owner.Handle, data, dropSource,
                    inArchive ? Native.DropEffectCopy : Native.DropEffectCopy | Native.DropEffectMove | Native.DropEffectLink, out var effect);
                Foldex.Diagnostics.Note("drag.end", "hr", hr, "effect", effect);
                return hr < 0 ? (0, $"the drag failed (0x{hr:X8})", source) : (effect, null, source);
            }
            finally
            {
                Marshal.Release(dropSource);
                Marshal.Release(data);
            }
        }
        finally { Native.FreeIdLists(pidls); }
    }

    // From the items' shell array first; for items of different folders, where that may fail, a data object of the
    // absolute ID lists (docs/plans/06 3.4).
    static (IntPtr Data, string Source) DataObject(IntPtr[] pidls)
    {
        try
        {
            Native.SHCreateShellItemArrayFromIDLists((uint)pidls.Length, pidls, out var array);
            var hr = array.BindToHandler(IntPtr.Zero, Native.BhidDataObject, Native.IidIDataObject, out var ptr);
            Marshal.ReleaseComObject(array);
            if (hr >= 0) return (ptr, "array");
        }
        catch (COMException) { }
        return Native.SHCreateDataObject(IntPtr.Zero, (uint)pidls.Length, pidls, IntPtr.Zero, Native.IidIDataObject, out var data) >= 0
            ? (data, "idlists") : (IntPtr.Zero, "none");
    }

    [ComImport, Guid("00000121-0000-0000-c000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IDropSource
    {
        [PreserveSig] int QueryContinueDrag([MarshalAs(UnmanagedType.Bool)] bool fEscapePressed, uint grfKeyState);
        [PreserveSig] int GiveFeedback(uint dwEffect);
    }

    // The default drop source reads the button from this thread's input state, which never sees the release: the mouse
    // belongs to WebView2's window, in the browser's process. The drag then never dropped and never ended, and Foldex
    // could not be closed (plan 02 6.2, item 2). This one reads the real button state.
    [ComVisible(true)]
    internal sealed class DropSource : IDropSource
    {
        const int Drop = 0x00040100, Cancel = 0x00040101, UseDefaultCursors = 0x00040102;
        const int VkLButton = 0x01, VkRButton = 0x02;

        public static bool ButtonDown() => (GetAsyncKeyState(VkLButton) & 0x8000) != 0 || (GetAsyncKeyState(VkRButton) & 0x8000) != 0;

        public int QueryContinueDrag(bool fEscapePressed, uint grfKeyState)
        {
            var answer = fEscapePressed ? Cancel : ButtonDown() ? 0 : Drop;
            if (answer != 0) Foldex.Diagnostics.Note("drag.continue", "escape", fEscapePressed, "answer", answer == Drop ? "drop" : "cancel");
            return answer;
        }

        // The effect the target under the mouse reports, noted when it changes (plan 47; a drag onto Foldex itself
        // flickered between none and copy, docs/plans/48-PLAN-pane-memory.md 3.6), with the window under the mouse.
        uint lastEffect = uint.MaxValue;
        public int GiveFeedback(uint dwEffect)
        {
            if (dwEffect != lastEffect)
            {
                GetCursorPos(out var at);
                Foldex.Diagnostics.Note("drag.feedback", "effect", dwEffect, "x", at.X, "y", at.Y, "window", WindowFromPoint(at).ToString("X"));
                lastEffect = dwEffect;
            }
            return UseDefaultCursors;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct Point { public int X, Y; }

        [DllImport("user32.dll")]
        static extern bool GetCursorPos(out Point point);

        [DllImport("user32.dll")]
        static extern IntPtr WindowFromPoint(Point point);

        [DllImport("user32.dll")]
        static extern short GetAsyncKeyState(int vKey);
    }
}

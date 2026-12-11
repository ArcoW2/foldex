using System.Runtime.InteropServices;

namespace Foldex.Shell;

/// <summary>
/// Dragging items out of Foldex into Explorer, Outlook, LexPen (docs/plans/02-PLAN-ui-technology.md 3.6): the page
/// reports the drag start, the host starts the shell's own drag with a shell data object, so the drag image and the
/// copy or move rules are Explorer's. On the UI thread, while the mouse button is still down.
/// </summary>
static class ShellDrag
{
    /// <summary>Whether a drag of Foldex's own is going on (SHDoDragDrop): the main window notes its activation messages
    /// meanwhile (plan 47's record; a drag over another pane made the window flicker as if it took the focus).</summary>
    public static bool Active { get; private set; }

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
            // Items inside an archive are only ever copied out, whatever keys are held (plan 45 3.6).
            var inArchive = copyOnly || ids.Any(id => Archives.ArchiveOf(id) is { } a && !id.Equals(a, StringComparison.OrdinalIgnoreCase));
            SetImage(data, ids[0], (owner as Control)?.DeviceDpi ?? 96);
            using var badge = new DragBadge(ids.Count);
            var dropSource = Marshal.GetComInterfaceForObject<DropSource, IDropSource>(new DropSource(badge, inArchive));
            try
            {
                Foldex.Diagnostics.Note("drag.start", "items", ids.Count, "source", source);
                Active = true;
                int hr;
                uint effect;
                try
                {
                    hr = Native.SHDoDragDrop(owner.Handle, data, dropSource,
                        inArchive ? Native.DropEffectCopy : Native.DropEffectCopy | Native.DropEffectMove | Native.DropEffectLink, out effect);
                }
                finally { Active = false; }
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

    /// <summary>
    /// Whether a drop onto a pane moves the files: Shift held at the drop (docs/plans/executed/48-PLAN-pane-memory.md 3.6), unless
    /// they are items inside an archive or copies out of one Foldex dragged (`copyOnly`): those are only ever copied.
    /// </summary>
    public static bool DropMoves(bool shift, IReadOnlyList<string> files, IReadOnlyCollection<string> copyOnly) =>
        shift && !files.Any(f => copyOnly.Contains(f, StringComparer.OrdinalIgnoreCase)
            || Archives.ArchiveOf(f) is { } a && !f.Equals(a, StringComparison.OrdinalIgnoreCase));

    // From the items' shell array first; for items of different folders, where that may fail, a data object of the
    // absolute ID lists (docs/plans/06 3.4).
    // The drag's image set before the drag: the first item's thumbnail or icon, as Windows gives it, the mouse at its
    // bottom middle. Without one the shell made it during the drag and its square sometimes stayed empty (the image not
    // there in time; plan 48 6.5). None to be had (an item in an archive): the shell's own, as before.
    static void SetImage(IntPtr data, string first, int dpi)
    {
        var size = 96 * dpi / 96;
        var hbitmap = Thumbnails.ImageHandle(first, size);
        if (hbitmap == IntPtr.Zero) return;
        var image = Thumbnails.SizeOf(hbitmap);
        object? helper = null;
        try
        {
            helper = Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("4657278A-411B-11D2-839A-00C04FD918D0"))!);
            var shd = new ShDragImage { cx = image.Width, cy = image.Height, x = image.Width / 2, y = image.Height, hbitmap = hbitmap, colorKey = 0xFFFFFFFF };
            // Taken: the helper owns the bitmap from now on.
            if (((IDragSourceHelper)helper!).InitializeFromBitmap(ref shd, data) >= 0) hbitmap = IntPtr.Zero;
        }
        catch (Exception ex) when (ex is COMException or InvalidCastException) { }
        finally
        {
            if (hbitmap != IntPtr.Zero) Thumbnails.Free(hbitmap);
            if (helper is not null) Marshal.ReleaseComObject(helper);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    struct ShDragImage
    {
        public int cx, cy, x, y;
        public IntPtr hbitmap;
        public uint colorKey;
    }

    [ComImport, Guid("DE5BF786-477A-11D2-839D-00C04FD918D0"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDragSourceHelper
    {
        [PreserveSig] int InitializeFromBitmap(ref ShDragImage image, IntPtr dataObject);
        [PreserveSig] int InitializeFromWindow(IntPtr hwnd, IntPtr point, IntPtr dataObject);
    }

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
    internal sealed class DropSource(DragBadge? badge = null, bool copyOnly = false) : IDropSource
    {
        const int Drop = 0x00040100, Cancel = 0x00040101, UseDefaultCursors = 0x00040102;
        const int VkLButton = 0x01, VkRButton = 0x02, VkShift = 0x10;

        public static bool ButtonDown() => (GetAsyncKeyState(VkLButton) & 0x8000) != 0 || (GetAsyncKeyState(VkRButton) & 0x8000) != 0;

        public int QueryContinueDrag(bool fEscapePressed, uint grfKeyState)
        {
            var answer = fEscapePressed ? Cancel : ButtonDown() ? 0 : Drop;
            if (answer != 0) Foldex.Diagnostics.Note("drag.continue", "escape", fEscapePressed, "answer", answer == Drop ? "drop" : "cancel");
            return answer;
        }

        // The effect the target under the mouse reports, noted when it changes (plan 47; a drag onto Foldex itself
        // flickered between none and copy, docs/plans/executed/48-PLAN-pane-memory.md 3.6), with the window under the mouse.
        uint lastEffect = uint.MaxValue;
        IntPtr lastForeground = IntPtr.MaxValue;
        public int GiveFeedback(uint dwEffect)
        {
            GetCursorPos(out var at);
            var window = WindowFromPoint(at);
            // The window in front, noted when it changes during the drag (which window took the focus, and when).
            var front = GetForegroundWindow();
            if (front != lastForeground)
            {
                Foldex.Diagnostics.Note("drag.foreground", "window", front.ToString("X"), "under", window.ToString("X"), "x", at.X, "y", at.Y);
                lastForeground = front;
            }
            if (dwEffect != lastEffect)
            {
                Foldex.Diagnostics.Note("drag.feedback", "effect", dwEffect, "x", at.X, "y", at.Y, "window", window.ToString("X"));
                lastEffect = dwEffect;
            }
            // Over a Foldex window that takes the drop: the badge says copy or move (Shift), next to a plain arrow, so
            // the shell's small copy sign does not contradict it (a pane is always told copy; plan 48 3.6).
            if (badge is null || dwEffect == 0 || !Ours(window))
            {
                badge?.Hide();
                return UseDefaultCursors;
            }
            // A scrap tells link (app.js dropTarget): its items are added, nothing moves, Shift or not.
            const uint EffectCopy = 1, EffectLink = 4;
            var does = (dwEffect & EffectLink) != 0 && (dwEffect & EffectCopy) == 0 ? DragBadge.Kind.Scrap
                : !copyOnly && (GetAsyncKeyState(VkShift) & 0x8000) != 0 ? DragBadge.Kind.Move : DragBadge.Kind.Copy;
            badge.Show(at.X, at.Y, does);
            Cursor.Current = Cursors.Default;
            return 0;
        }

        // A window of a Foldex form, docked or floating: WebView2's own windows are of the browser's process, so by
        // the top window they belong to.
        static bool Ours(IntPtr window)
        {
            var top = GetAncestor(window, GaRoot);
            if (top == IntPtr.Zero) return false;
            GetWindowThreadProcessId(top, out var process);
            return process == (uint)Environment.ProcessId;
        }

        const uint GaRoot = 2;

        [DllImport("user32.dll")]
        static extern IntPtr GetAncestor(IntPtr window, uint flags);

        [DllImport("user32.dll")]
        static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);

        [StructLayout(LayoutKind.Sequential)]
        struct Point { public int X, Y; }

        [DllImport("user32.dll")]
        static extern bool GetCursorPos(out Point point);

        [DllImport("user32.dll")]
        static extern IntPtr WindowFromPoint(Point point);

        [DllImport("user32.dll")]
        static extern short GetAsyncKeyState(int vKey);

        [DllImport("user32.dll")]
        static extern IntPtr GetForegroundWindow();
    }
}

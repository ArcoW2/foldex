namespace Foldex.Shell;

/// <summary>
/// The badge next to the cursor while Foldex drags items over a Foldex window (docs/plans/executed/48-PLAN-pane-memory.md 3.6):
/// a large Copy or Move (Shift held), or Add to scrap over a scrap (nothing moves there: its items stay where they are),
/// and the number of items, in place of the small sign the shell draws. A topmost
/// window that never takes the focus and that the mouse passes through. Docked or floating does not apply: it is no
/// pane, only a sign that follows the mouse.
/// </summary>
sealed class DragBadge : Form
{
    static readonly Color CopyBack = Color.FromArgb(0x1E, 0x6B, 0x3A), MoveBack = Color.FromArgb(0xB0, 0x52, 0x14),
        ScrapBack = Color.FromArgb(0x1F, 0x4E, 0x8C);

    /// <summary>What the drop would do: copy, move, or add the items to a scrap.</summary>
    public enum Kind { Copy, Move, Scrap }

    readonly string count;
    Kind kind;
    bool shown;
    Font? verbFont, countFont;

    public DragBadge(int items)
    {
        count = items == 1 ? "1 item" : $"{items} items";
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        TopMost = true;
        DoubleBuffered = true;
        Opacity = 0.95;   // layered, so the mouse passes through with WS_EX_TRANSPARENT
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            const int Transparent = 0x20, ToolWindow = 0x80, NoActivate = 0x08000000;
            var p = base.CreateParams;
            p.ExStyle |= Transparent | ToolWindow | NoActivate;
            return p;
        }
    }

    /// <summary>Shown at the cursor (screen pixels), above and to the right of it, saying what the drop does.</summary>
    public void Show(int x, int y, Kind does)
    {
        var scale = DeviceDpi / 96f;
        verbFont ??= new Font("Segoe UI", 15f * scale, FontStyle.Bold, GraphicsUnit.Pixel);
        countFont ??= new Font("Segoe UI", 12f * scale, FontStyle.Regular, GraphicsUnit.Pixel);
        if (does != kind || !shown)
        {
            kind = does;
            Size = Measure(scale);
            Invalidate();
        }
        Location = new Point(x + (int)(16 * scale), y - Height - (int)(4 * scale));
        if (!shown) { base.Show(); shown = true; }
    }

    public new void Hide()
    {
        if (!shown) return;
        base.Hide();
        shown = false;
    }

    string Verb => kind switch { Kind.Move => "Move", Kind.Scrap => "Add to scrap", _ => "Copy" };

    Size Measure(float scale)
    {
        var verb = TextRenderer.MeasureText(Verb, verbFont);
        var items = TextRenderer.MeasureText(count, countFont);
        var pad = (int)(8 * scale);
        return new Size(pad + verb.Width + pad / 2 + items.Width + pad, Math.Max(verb.Height, items.Height) + pad);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var scale = DeviceDpi / 96f;
        var pad = (int)(8 * scale);
        e.Graphics.Clear(kind switch { Kind.Move => MoveBack, Kind.Scrap => ScrapBack, _ => CopyBack });
        using (var edge = new Pen(Color.FromArgb(0xE0, 0xE0, 0xE0))) e.Graphics.DrawRectangle(edge, 0, 0, Width - 1, Height - 1);
        var verb = TextRenderer.MeasureText(Verb, verbFont);
        TextRenderer.DrawText(e.Graphics, Verb, verbFont, new Rectangle(pad, 0, verb.Width, Height), Color.White,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left);
        TextRenderer.DrawText(e.Graphics, count, countFont, new Rectangle(pad + verb.Width + pad / 2, 0, Width, Height), Color.White,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { verbFont?.Dispose(); countFont?.Dispose(); }
        base.Dispose(disposing);
    }
}

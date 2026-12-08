using System.Text;

namespace Foldex.Shell;

/// <summary>
/// Merge: the contents of files one after another into a new file (docs/plans/executed/44-PLAN-merge-files.md 3.3, 3.4). Text
/// files are converted to one encoding while merging, the first file's (UTF-8 when that one is ANSI and another holds
/// Unicode beyond ASCII), with only the first file's BOM; with one file that is not text, every file's bytes go as
/// they are. Written to a name of its own beside the destination and put in its place when all of it is there, so a
/// cancel or a failure leaves nothing behind (and an existing destination as it was).
/// </summary>
static class FileMerge
{
    public enum Kind { Binary, Utf8, Utf16LE, Utf16BE, Ansi }

    /// <summary>A file as the merge sees it: text or not, its encoding, whether it starts with a BOM, whether it holds
    /// ASCII alone (it then fits any encoding), and its line break (its first one; CRLF when it has none).</summary>
    public sealed record Info(string Path, long Size, Kind Kind, bool Bom, bool Ascii, string LineBreak)
    {
        public bool Text => Kind != Kind.Binary;
    }

    const int Chunk = 64 * 1024;

    /// <summary>The system's ANSI code page (windows-1252 on a Western Windows), not the preview's Latin-1: the
    /// characters are written, and the two differ in 0x80 to 0x9F.</summary>
    public static Encoding Ansi(EncoderFallback? fallback = null)
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        var cp = CodePagesEncodingProvider.Instance.GetEncoding(0)?.CodePage ?? 1252;
        return Encoding.GetEncoding(cp, fallback ?? EncoderFallback.ReplacementFallback, DecoderFallback.ReplacementFallback);
    }

    /// <summary>A file's kind, read from its start (and, without a BOM, all of it once for the UTF-8 check).</summary>
    public static Info Inspect(string path)
    {
        using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, Chunk);
        var start = new byte[Chunk];
        var got = file.ReadAtLeast(start, start.Length, false);
        var head = start.AsSpan(0, got);
        Kind kind;
        var bom = false;
        var ascii = false;
        if (head.StartsWith((byte[])[0xEF, 0xBB, 0xBF])) (kind, bom) = (Kind.Utf8, true);
        else if (head.StartsWith((byte[])[0xFF, 0xFE])) (kind, bom) = (Kind.Utf16LE, true);
        else if (head.StartsWith((byte[])[0xFE, 0xFF])) (kind, bom) = (Kind.Utf16BE, true);
        else if (got > 0 && !OwnPreview.LooksLikeText(head)) kind = Kind.Binary;
        else kind = Kind.Utf8;   // an empty file too: text, nothing in it
        if (kind == Kind.Utf8)
        {
            // Valid UTF-8 all through, else ANSI; ASCII alone when no byte is above 0x7F.
            var decoder = new UTF8Encoding(false, true).GetDecoder();
            var valid = true;
            ascii = !bom;
            var buffer = start;
            var n = got;
            try
            {
                while (n > 0)
                {
                    var from = buffer == start && bom ? 3 : 0;
                    if (ascii) foreach (var b in buffer.AsSpan(from, n - from)) if (b > 0x7F) { ascii = false; break; }
                    decoder.GetCharCount(buffer, from, n - from, false);
                    buffer = buffer == start ? new byte[Chunk] : buffer;
                    n = file.Read(buffer, 0, buffer.Length);
                }
                decoder.GetCharCount([], 0, 0, true);
            }
            catch (DecoderFallbackException) { valid = false; }
            if (!valid) (kind, ascii) = (Kind.Ansi, false);
        }
        var lineBreak = "\r\n";
        if (kind != Kind.Binary)
        {
            var text = ReadEncoding(kind).GetString(head[(bom ? Preamble(kind).Length : 0)..]);
            var at = text.IndexOfAny(['\r', '\n']);
            if (at >= 0) lineBreak = text[at] == '\n' ? "\n" : at + 1 < text.Length && text[at + 1] == '\n' ? "\r\n" : at + 1 < text.Length ? "\r" : "\r\n";
        }
        return new Info(path, file.Length, kind, bom, ascii, lineBreak);
    }

    /// <summary>The merged file's encoding and whether it starts with a BOM: the first file's; UTF-8 without a BOM when
    /// the first is ANSI and another holds UTF-8 beyond ASCII or is UTF-16, so no character is lost.</summary>
    public static (Kind Kind, bool Bom) Target(IReadOnlyList<Info> files)
    {
        if (files.Count == 0 || files.Any(f => !f.Text)) return (Kind.Binary, false);
        var first = files[0];
        if (first.Kind == Kind.Ansi && files.Skip(1).Any(f => f.Kind is Kind.Utf16LE or Kind.Utf16BE || f.Kind == Kind.Utf8 && !f.Ascii))
            return (Kind.Utf8, false);
        return (first.Kind, first.Bom);
    }

    /// <summary>Whether text can be written in a kind without a character turned into `?` (only ANSI can fail).</summary>
    public static bool Fits(Kind kind, string text)
    {
        if (kind != Kind.Ansi) return true;
        try { Ansi(EncoderFallback.ExceptionFallback).GetByteCount(text); return true; }
        catch (EncoderFallbackException) { return false; }
    }

    // Reading: with the preamble, so StreamReader skips a file's own BOM; writing: without, the BOM written once.
    static Encoding ReadEncoding(Kind kind) => kind switch
    {
        Kind.Utf16LE => new UnicodeEncoding(false, true),
        Kind.Utf16BE => new UnicodeEncoding(true, true),
        Kind.Ansi => Ansi(),
        _ => new UTF8Encoding(true),
    };
    static Encoding WriteEncoding(Kind kind) => kind switch
    {
        Kind.Utf16LE => new UnicodeEncoding(false, false),
        Kind.Utf16BE => new UnicodeEncoding(true, false),
        Kind.Ansi => Ansi(),
        _ => new UTF8Encoding(false),
    };
    static byte[] Preamble(Kind kind) => ReadEncoding(kind).GetPreamble();

    /// <summary>Merges `files` in their order into `dest`. Text (every file text): `lineBreak` adds one after a file
    /// that does not end with one (not after the last); `headers` (one per file, or null) a line before each file.
    /// `progress` gets the index of the file being written. Throws on a failure or a cancel, leaving no file.</summary>
    public static void Merge(IReadOnlyList<Info> files, string dest, bool lineBreak, IReadOnlyList<string>? headers,
        Action<int>? progress, CancellationToken cancel)
    {
        var folder = Path.GetDirectoryName(dest)!;
        var temp = Path.Combine(folder, $"~foldex~{Guid.NewGuid():N}~{Path.GetFileName(dest)}");
        try
        {
            using (var output = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None, Chunk))
                Write(files, output, lineBreak, headers, progress, cancel);
            File.Move(temp, dest, true);
        }
        catch
        {
            try { File.Delete(temp); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            throw;
        }
    }

    static void Write(IReadOnlyList<Info> files, Stream output, bool lineBreak, IReadOnlyList<string>? headers,
        Action<int>? progress, CancellationToken cancel)
    {
        var (kind, bom) = Target(files);
        if (kind == Kind.Binary)
        {
            var buffer = new byte[Chunk];
            for (var i = 0; i < files.Count; i++)
            {
                progress?.Invoke(i);
                using var input = new FileStream(files[i].Path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, Chunk);
                int n;
                while ((n = input.Read(buffer, 0, buffer.Length)) > 0)
                {
                    cancel.ThrowIfCancellationRequested();
                    output.Write(buffer, 0, n);
                }
            }
            return;
        }
        if (bom) output.Write(Preamble(kind));
        using var writer = new StreamWriter(output, WriteEncoding(kind), Chunk, leaveOpen: true);
        var chars = new char[Chunk];
        for (var i = 0; i < files.Count; i++)
        {
            progress?.Invoke(i);
            cancel.ThrowIfCancellationRequested();
            var f = files[i];
            if (headers?[i] is { } header)
            {
                writer.Write(header);
                writer.Write(f.LineBreak);
            }
            using var reader = new StreamReader(f.Path, ReadEncoding(f.Kind), false, Chunk);
            var last = '\n';
            var any = false;
            int n;
            while ((n = reader.Read(chars, 0, chars.Length)) > 0)
            {
                cancel.ThrowIfCancellationRequested();
                writer.Write(chars, 0, n);
                last = chars[n - 1];
                any = true;
            }
            if (lineBreak && any && last is not ('\n' or '\r') && i < files.Count - 1) writer.Write(f.LineBreak);
        }
        writer.Flush();
    }
}

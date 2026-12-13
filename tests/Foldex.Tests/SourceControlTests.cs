using System.Diagnostics;
using Foldex.Shell;
using Xunit.Abstractions;

namespace Foldex.Tests;

// The Source control column's host side (docs/plans/executed/50-PLAN-source-control-column.md 3.1 to 3.3, 3.6): the letters of a
// folder's items in a Git repository and an SVN working copy, which system is nearest, and what folders hold.
public class SourceControlTests(ITestOutputHelper output) : IDisposable
{
    readonly string dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "foldex-scm-" + Guid.NewGuid().ToString("N"))).FullName;

    public void Dispose()
    {
        // A repository's files are read-only in places (.git/objects, .svn/pristine).
        foreach (var f in Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories)) File.SetAttributes(f, FileAttributes.Normal);
        Directory.Delete(dir, true);
    }

    // A tool run in a folder, its exit code 0 checked; null when it is not installed.
    static string? Run(string tool, string folder, params string[] args) => RunAs(true, tool, folder, args);

    static string? RunAs(bool check, string tool, string folder, params string[] args)
    {
        var start = new ProcessStartInfo(tool) { WorkingDirectory = folder, CreateNoWindow = true, UseShellExecute = false,
            RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var a in args) start.ArgumentList.Add(a);
        try
        {
            using var p = Process.Start(start)!;
            var text = p.StandardOutput.ReadToEnd();
            var error = p.StandardError.ReadToEnd();
            p.WaitForExit();
            if (check) Assert.True(p.ExitCode == 0, $"{tool} {string.Join(' ', args)}: {error}");
            return text;
        }
        catch (System.ComponentModel.Win32Exception) { return null; }
    }

    static void Git(string folder, params string[] args) => Assert.NotNull(Run("git", folder, args));

    void GitRepo(string folder)
    {
        Git(folder, "init", "-q");
        Git(folder, "config", "user.email", "test@example.com");
        Git(folder, "config", "user.name", "Test");
    }

    static string Letters(Dictionary<string, string> s, string name) => s.GetValueOrDefault(name) ?? "";

    static Dictionary<string, string> StatusOf(string folder, string system)
    {
        var found = SourceControl.Of(folder)!;
        Assert.Equal(system, found["system"]!.GetValue<string>());
        return found["status"]!.AsObject().ToDictionary(p => p.Key, p => p.Value!.GetValue<string>(), StringComparer.OrdinalIgnoreCase);
    }

    [Fact]
    public void TheLettersOfAGitFoldersItems()
    {
        GitRepo(dir);
        File.WriteAllText(Path.Combine(dir, "kept.txt"), "kept, moved later");
        File.WriteAllText(Path.Combine(dir, "changed.txt"), "a");
        File.WriteAllText(Path.Combine(dir, "gone.txt"), "a");
        Directory.CreateDirectory(Path.Combine(dir, "sub"));
        File.WriteAllText(Path.Combine(dir, "sub", "inner.txt"), "a");
        Directory.CreateDirectory(Path.Combine(dir, "project", "bin"));
        File.WriteAllText(Path.Combine(dir, "project", "code.cs"), "a");
        Directory.CreateDirectory(Path.Combine(dir, "grown"));
        File.WriteAllText(Path.Combine(dir, "grown", "old.txt"), "a");
        File.WriteAllText(Path.Combine(dir, "both.txt"), "base\n");
        File.WriteAllText(Path.Combine(dir, ".gitignore"), "skip.log\nbin/\nbuild/\n");
        Git(dir, "add", ".");
        Git(dir, "commit", "-q", "-m", "first");
        // A conflict: the same line changed on two branches, merged.
        Git(dir, "checkout", "-q", "-b", "other");
        File.WriteAllText(Path.Combine(dir, "both.txt"), "theirs\n");
        Git(dir, "commit", "-q", "-am", "theirs");
        Git(dir, "checkout", "-q", "-");
        File.WriteAllText(Path.Combine(dir, "both.txt"), "ours\n");
        Git(dir, "commit", "-q", "-am", "ours");
        RunAs(false, "git", dir, "merge", "-q", "other");   // fails: the conflict
        File.WriteAllText(Path.Combine(dir, "changed.txt"), "b");
        File.WriteAllText(Path.Combine(dir, "sub", "inner.txt"), "b");
        File.Delete(Path.Combine(dir, "gone.txt"));
        Git(dir, "mv", "kept.txt", "moved.txt");
        File.WriteAllText(Path.Combine(dir, "new.txt"), "a");
        File.WriteAllText(Path.Combine(dir, "skip.log"), "a");
        File.WriteAllText(Path.Combine(dir, "project", "bin", "out.dll"), "a");   // ignored, in a tracked folder
        Directory.CreateDirectory(Path.Combine(dir, "build"));
        File.WriteAllText(Path.Combine(dir, "build", "out.dll"), "a");   // a folder ignored as a whole
        File.WriteAllText(Path.Combine(dir, "grown", "new.txt"), "a");
        Git(dir, "add", Path.Combine("grown", "new.txt"));   // only an added file in it
        var s = StatusOf(dir, "git");
        Assert.Equal("M", Letters(s, "changed.txt"));
        Assert.Equal("D", Letters(s, "gone.txt"));
        Assert.Equal("R", Letters(s, "moved.txt"));
        Assert.Equal("C", Letters(s, "both.txt"));
        Assert.Equal("M", Letters(s, "sub"));   // a folder: something under it changed
        Assert.Equal("U", Letters(s, "new.txt"));
        Assert.Equal("I", Letters(s, "skip.log"));
        Assert.Equal("", Letters(s, "project"));   // ignored files in it, its other files tracked: no state
        Assert.Equal("I", Letters(s, "build"));
        Assert.Equal("A", Letters(s, "grown"));   // only added under it
        Assert.Equal("", Letters(s, ".gitignore"));
    }

    [Fact]
    public void TheLettersOfAnSvnWorkingCopysItemsWithAnExternalAndALock()
    {
        var repo = Path.Combine(dir, "repo");
        if (Run("svnadmin", dir, "create", repo) is null || Run("svn", dir, "--version", "--quiet") is null)
        {
            output.WriteLine("Not tested: svn or svnadmin is not on PATH (the SVN command-line tools).");
            return;
        }
        var url = new Uri(repo).AbsoluteUri;   // file:///C:/...
        var wc = Path.Combine(dir, "wc");
        Run("svn", dir, "checkout", "-q", url, wc);
        File.WriteAllText(Path.Combine(wc, "kept.txt"), "a");
        File.WriteAllText(Path.Combine(wc, "changed.txt"), "a");
        File.WriteAllText(Path.Combine(wc, "locked.txt"), "a");
        File.WriteAllText(Path.Combine(wc, "lockedchanged.txt"), "a");
        File.WriteAllText(Path.Combine(wc, "missing.txt"), "a");
        Directory.CreateDirectory(Path.Combine(wc, "lib"));
        File.WriteAllText(Path.Combine(wc, "lib", "inner.txt"), "a");
        Run("svn", wc, "add", "-q", "kept.txt", "changed.txt", "locked.txt", "lockedchanged.txt", "missing.txt", "lib");
        Run("svn", wc, "commit", "-q", "-m", "first");
        Run("svn", wc, "update", "-q");
        Run("svn", wc, "propset", "-q", "svn:externals", $"{url}/lib ext", ".");
        Run("svn", wc, "propset", "-q", "svn:ignore", "*.log", ".");
        Run("svn", wc, "commit", "-q", "-m", "an external");
        Run("svn", wc, "update", "-q");
        Run("svn", wc, "lock", "locked.txt", "lockedchanged.txt");
        File.WriteAllText(Path.Combine(wc, "changed.txt"), "b");
        File.WriteAllText(Path.Combine(wc, "lockedchanged.txt"), "b");
        File.WriteAllText(Path.Combine(wc, "lib", "inner.txt"), "b");
        File.Delete(Path.Combine(wc, "missing.txt"));
        File.WriteAllText(Path.Combine(wc, "new.txt"), "a");
        File.WriteAllText(Path.Combine(wc, "skip.log"), "a");
        File.WriteAllText(Path.Combine(wc, "added.txt"), "a");
        Run("svn", wc, "add", "-q", "added.txt");
        var s = StatusOf(wc, "svn");
        Assert.Equal("M", Letters(s, "changed.txt"));
        Assert.Equal("L", Letters(s, "locked.txt"));
        Assert.Equal("ML", Letters(s, "lockedchanged.txt"));
        Assert.Equal("D", Letters(s, "missing.txt"));
        Assert.Equal("A", Letters(s, "added.txt"));
        Assert.Equal("U", Letters(s, "new.txt"));
        Assert.Equal("I", Letters(s, "skip.log"));
        Assert.Equal("M", Letters(s, "lib"));
        Assert.Equal("X", Letters(s, "ext"));
        Assert.Equal("", Letters(s, "kept.txt"));
        // From a folder lower in the working copy, as from its top.
        Assert.Equal("M", Letters(StatusOf(Path.Combine(wc, "lib"), "svn"), "inner.txt"));
    }

    [Fact]
    public void TheNearestWorkingCopyWinsAndOutsideOneNoneIsFound()
    {
        var outer = Path.Combine(dir, "outer");
        Directory.CreateDirectory(Path.Combine(outer, ".svn"));   // as SVN 1.7+ marks a working copy's top
        var inner = Directory.CreateDirectory(Path.Combine(outer, "a", "inner")).FullName;
        GitRepo(inner);
        Directory.CreateDirectory(Path.Combine(inner, "deep"));
        Assert.Equal("git", SourceControl.Find(Path.Combine(inner, "deep"))?.System);
        Assert.Equal("svn", SourceControl.Find(Path.Combine(outer, "a"))?.System);
        Assert.Equal(outer, SourceControl.Find(Path.Combine(outer, "a"))?.Top);
        // The other way round: an SVN working copy in a Git repository.
        var svnIn = Directory.CreateDirectory(Path.Combine(inner, "vendor", ".svn")).Parent!.FullName;
        Assert.Equal("svn", SourceControl.Find(svnIn)?.System);
        // A worktree or submodule: .git is a file.
        var sub = Directory.CreateDirectory(Path.Combine(outer, "sub")).FullName;
        File.WriteAllText(Path.Combine(sub, ".git"), "gitdir: elsewhere");
        Assert.Equal("git", SourceControl.Find(sub)?.System);
        var plain = Directory.CreateDirectory(Path.Combine(dir, "plain")).FullName;
        if (SourceControl.Find(Path.GetTempPath()) is null)
        {
            Assert.Null(SourceControl.Find(plain));
            Assert.Null(SourceControl.Of(plain));
        }
    }

    [Fact]
    public void WhatAFolderItsParentAndTheFoldersAboveHold()
    {
        var top = Directory.CreateDirectory(Path.Combine(dir, "top")).FullName;
        var mid = Directory.CreateDirectory(Path.Combine(top, "mid")).FullName;
        var low = Directory.CreateDirectory(Path.Combine(mid, "low")).FullName;
        File.WriteAllText(Path.Combine(top, "All.fxsln"), "");
        File.WriteAllText(Path.Combine(mid, "App.csproj"), "");
        var hidden = Path.Combine(low, ".marker");
        File.WriteAllText(hidden, "");
        File.SetAttributes(hidden, FileAttributes.Hidden);
        var keys = new[] { "folderHolds:*.csproj", "parentHolds:*.csproj", "aboveHolds:*.fxsln", "folderHolds:.marker",
            "folderHolds:*.dproj;*.csproj", "aboveHolds:nothing.fxhere" };
        bool Holds(string folder, string key) => SourceControl.Facts(folder, keys)["holds"]![key]!.GetValue<bool>();
        Assert.True(Holds(mid, "folderHolds:*.csproj"));
        Assert.False(Holds(low, "folderHolds:*.csproj"));
        Assert.True(Holds(low, "parentHolds:*.csproj"));
        Assert.False(Holds(mid, "parentHolds:*.csproj"));
        Assert.True(Holds(low, "aboveHolds:*.fxsln"));
        Assert.True(Holds(mid, "aboveHolds:*.fxsln"));
        Assert.False(Holds(top, "aboveHolds:*.fxsln"));   // in the folder itself, not above it
        Assert.True(Holds(low, "folderHolds:.marker"));   // a hidden one too
        Assert.True(Holds(mid, "folderHolds:*.dproj;*.csproj"));
        Assert.False(Holds(low, "aboveHolds:nothing.fxhere"));
    }
}

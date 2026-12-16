using System.Diagnostics;
using System.Runtime.ExceptionServices;
using Foldex.Shell;

namespace Foldex.Tests;

// Source control letters read again when git changes them (docs/plans/executed/58-PLAN-source-control-after-git.md 3.1, 3.2): the
// git folder of a working copy, and the watch of its index for the folders shown, in repositories made here by git.
public class ScmWatchTests : IDisposable
{
    readonly string dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "foldex-scmwatch-" + Guid.NewGuid().ToString("N"))).FullName;

    public void Dispose()
    {
        foreach (var f in Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories)) File.SetAttributes(f, FileAttributes.Normal);
        try { Directory.Delete(dir, true); } catch (IOException) { }
    }

    static void Git(string folder, params string[] args)
    {
        var start = new ProcessStartInfo("git") { WorkingDirectory = folder, CreateNoWindow = true, UseShellExecute = false,
            RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var a in args) start.ArgumentList.Add(a);
        using var p = Process.Start(start)!;
        p.StandardOutput.ReadToEnd();
        var error = p.StandardError.ReadToEnd();
        p.WaitForExit();
        Assert.True(p.ExitCode == 0, $"git {string.Join(' ', args)}: {error}");
    }

    // A repository with one file committed, and a folder in it.
    string Repo(string name)
    {
        var repo = Directory.CreateDirectory(Path.Combine(dir, name)).FullName;
        Git(repo, "init", "-q");
        Git(repo, "config", "user.email", "test@example.com");
        Git(repo, "config", "user.name", "Test");
        Directory.CreateDirectory(Path.Combine(repo, "a"));
        File.WriteAllText(Path.Combine(repo, "a", "one.txt"), "one");
        Git(repo, "add", ".");
        Git(repo, "commit", "-q", "-m", "one");
        return repo;
    }

    // `test` on a thread of its own with Windows Forms' synchronization context (ScmWatch's timer and posts), given a
    // pump: messages handled until its condition holds or the time is up; whether it held.
    static void OnUiThread(Action<Func<Func<bool>, int, bool>> test)
    {
        Exception? failed = null;
        var thread = new Thread(() =>
        {
            try
            {
                SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
                test((until, ms) =>
                {
                    var end = DateTime.Now.AddMilliseconds(ms);
                    while (!until() && DateTime.Now < end)
                    {
                        Application.DoEvents();
                        Thread.Sleep(10);
                    }
                    return until();
                });
            }
            catch (Exception ex) { failed = ex; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (failed is not null) ExceptionDispatchInfo.Capture(failed).Throw();
    }

    [Fact]
    public void TheGitFolderOfAWorkingCopy()
    {
        var plain = Directory.CreateDirectory(Path.Combine(dir, "plain")).FullName;
        Directory.CreateDirectory(Path.Combine(plain, ".git"));
        Assert.Equal(Path.Combine(plain, ".git"), SourceControl.GitFolder(plain));

        var full = Directory.CreateDirectory(Path.Combine(dir, "full")).FullName;
        File.WriteAllText(Path.Combine(full, ".git"), $"gitdir: {Path.Combine(dir, "main", ".git", "worktrees", "full")}\n");
        Assert.Equal(Path.Combine(dir, "main", ".git", "worktrees", "full"), SourceControl.GitFolder(full));

        var relative = Directory.CreateDirectory(Path.Combine(dir, "relative")).FullName;
        File.WriteAllText(Path.Combine(relative, ".git"), "gitdir: ../main/.git/modules/relative\n");
        Assert.Equal(Path.Combine(dir, "main", ".git", "modules", "relative"), SourceControl.GitFolder(relative));

        var odd = Directory.CreateDirectory(Path.Combine(dir, "odd")).FullName;
        File.WriteAllText(Path.Combine(odd, ".git"), "something else\n");
        Assert.Null(SourceControl.GitFolder(odd));
        Assert.Null(SourceControl.GitFolder(Directory.CreateDirectory(Path.Combine(dir, "none")).FullName));
    }

    [Fact]
    public void TheIndexRewrittenNamesTheFoldersShownInThatWorkingCopy()
    {
        var repo = Repo("repo");
        var worktree = Path.Combine(dir, "worktree");
        Git(repo, "worktree", "add", "-q", worktree);
        var window = new object();
        var told = new List<string>();
        OnUiThread(pump =>
        {
            using var watch = new ScmWatch(folders => { lock (told) told.AddRange(folders.Where(f => f.Windows.Contains(window)).Select(f => f.Folder)); });
            // A folder in a repository, a folder outside one with that repository as a subfolder, a folder in a worktree.
            watch.Set(window, [Path.Combine(repo, "a"), dir, Path.Combine(worktree, "a")]);
            pump(() => false, 1000);   // the git folders found and watched

            File.WriteAllText(Path.Combine(repo, "a", "two.txt"), "two");
            Git(repo, "add", ".");
            Assert.True(pump(() => { lock (told) return told.Count >= 2; }, 5000), "told: " + string.Join(", ", told));
            lock (told)
            {
                Assert.Contains(Path.Combine(repo, "a"), told);
                Assert.Contains(dir, told);
                Assert.DoesNotContain(Path.Combine(worktree, "a"), told);   // the worktree has an index of its own
                told.Clear();
            }

            // The worktree's index is in the repository's .git\worktrees, not in the worktree.
            File.WriteAllText(Path.Combine(worktree, "a", "three.txt"), "three");
            Git(worktree, "add", ".");
            Assert.True(pump(() => { lock (told) return told.Contains(Path.Combine(worktree, "a")); }, 5000), "told: " + string.Join(", ", told));
            lock (told) told.Clear();

            // The window let go of: nothing more.
            watch.Forget(window);
            File.WriteAllText(Path.Combine(repo, "a", "four.txt"), "four");
            Git(repo, "add", ".");
            Assert.False(pump(() => { lock (told) return told.Count > 0; }, 1500));
        });
    }
}

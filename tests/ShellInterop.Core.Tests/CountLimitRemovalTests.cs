using ShellInterop.Core.JumpLists;
using ShellInterop.Core.JumpLists.Native;

namespace ShellInterop.Core.Tests;

/// <summary>
/// SHELL-JL-COUNT-LIMIT-REMOVE01-REV01 (SHELL-DD-001): the library imposes no item-count limit; inputs beyond the former
/// 100 / 100 / 1000 caps reach the (fake) COM calls complete and in order. Fake Shell only: no real Shell evidence, and no
/// statement about what Windows accepts or displays.
/// </summary>
public class CountLimitRemovalTests
{
    private const int Many = 150;   // beyond the former 100-item caps

    private static JumpListEntry T(string id) => JumpListEntry.ForTask(Samples.Task(id));

    private static JumpListEntry K(string id) => JumpListEntry.ForKeyedTask("k" + id, Samples.Task(id));

    private static JumpListEntry Sep() => JumpListEntry.Separator();

    private static JumpDestinationDefinition Dest(string id) => new() { Key = "d" + id, Link = Samples.Task("D" + id) };

    private static JumpRemovedDestinationTracking Track(string[]? excluded = null, params JumpDestinationMatch[] matchOnly)
        => new() { ExcludedDestinationKeys = excluded ?? [], MatchOnly = matchOnly };

    private static string[] Titles(IEnumerable<JumpListEntry> entries) => entries.Select(e => e.IsSeparator ? "-" : e.Task!.Title).ToArray();

    private static string[] Args(IEnumerable<JumpTaskDefinition> tasks) => tasks.Select(t => t.Arguments).ToArray();

    private static int Count(FakeShell shell, string call) => shell.Calls.Count(c => c == call);

    private static JumpCategoryDefinition Cat(string id, int destinations, JumpListEntry?[]? fallback = null) => new()
    {
        Name = "C" + id,
        Destinations = Enumerable.Range(0, destinations).Select(i => Dest($"{id}-{i}")).ToArray(),
        TasksFallback = fallback,
    };

    // ------------------------------------------------------------------ C01

    [Fact]
    public async Task C01_OrdinaryTasksBeyondFormerLimit_ReachTheShellCompleteInOrderWithKeys()
    {
        var entries = Enumerable.Range(0, Many).SelectMany(i => i % 50 == 49 ? new[] { K(i.ToString()), Sep() } : new[] { K(i.ToString()) }).ToArray();
        var def = JumpListDefinition.FromEntries(Samples.AppId, entries);
        Assert.Empty(JumpListValidator.Validate(def, Samples.Options()));

        var shell = new FakeShell();
        using var publisher = Samples.Publisher(shell);
        var r = await publisher.ApplyAsync(def);

        Assert.True(r.Succeeded);
        Assert.Equal(Many, r.RequestedTaskCount);
        Assert.Equal(Titles(entries), Titles(shell.LastEntries));
        Assert.Equal(entries.Select(e => e.Key), shell.LastEntries.Select(e => e.Key));
        Assert.Equal(entries.Select(e => e.Task?.Arguments), shell.LastEntries.Select(e => e.Task?.Arguments));
        Assert.Equal(Titles(shell.LastEntries), Titles(r.CommittedTasks!));
        Assert.Equal(Many, shell.Store.Count);
        Assert.Equal(1, Count(shell, "BeginList"));
        Assert.Equal(0, Count(shell, "AbortList"));
    }

    // ------------------------------------------------------------------ C02

    [Fact]
    public async Task C02_CategoryDestinationsBeyondFormerLimit_ReachAppendCategoryCompleteInOrder()
    {
        var category = Cat("1", Many);
        var def = JumpListDefinition.FromEntriesWithCategories(Samples.AppId, [T("U")], [category], Track());
        Assert.Empty(JumpListValidator.Validate(def, Samples.Options()));

        var shell = new FakeShell();
        using var publisher = Samples.Publisher(shell);
        var r = await publisher.ApplyAsync(def);

        Assert.True(r.Succeeded);
        Assert.Equal(JumpListDisplayMode.CategoryAndTasks, r.EffectiveDisplayMode);
        var appended = Assert.Single(shell.AppendedCategories);
        Assert.Equal("C1", appended.Name);
        Assert.Equal(Args(category.Destinations.Select(d => d.Link)), Args(appended.Links));
    }

    // ------------------------------------------------------------------ C03

    private static JumpListEntry[] Block(string prefix, int n) => Enumerable.Range(0, n).Select(i => T($"{prefix}{i}")).ToArray();

    [Theory]
    [InlineData(1)]   // first AppendCategory denied: same session (Initial path)
    [InlineData(2)]   // later AppendCategory denied: Abort + re-Begin (PrivacyFallbackRetry path)
    public async Task C03_CategoryFallbacks_IndividuallyOrJointlyBeyondFormerLimit_AreAllPublished(int deniedCall)
    {
        // Single list beyond the cap (120), and two lists below the cap (60 + 60) whose concatenation exceeds it.
        foreach (var (a, b) in new[] { (120, 30), (60, 60) })
        {
            var fa = Block("A", a);
            var fb = Block("B", b);
            var def = JumpListDefinition.FromEntriesWithCategories(Samples.AppId, [T("U")], [Cat("1", 1, fa), Cat("2", 1, fb)], Track());
            Assert.Empty(JumpListValidator.Validate(def, Samples.Options()));

            var shell = new FakeShell();
            shell.AppendCategoryHrByCall[deniedCall] = Hresults.AccessDenied;
            using var publisher = Samples.Publisher(shell);
            var r = await publisher.ApplyAsync(def);

            Assert.True(r.Succeeded);
            Assert.Equal(JumpListDisplayMode.TasksFallback, r.EffectiveDisplayMode);
            string[] expected = [.. Titles([T("U")]), "-", .. Titles(fa), "-", .. Titles(fb)];
            Assert.Equal(expected, Titles(shell.LastEntries));
            Assert.Equal(expected, Titles(r.CommittedTasks!));
            Assert.True(expected.Length > 100);
            Assert.Equal(1, Count(shell, "CreateTasks"));
            Assert.Equal(1, Count(shell, "AddUserTasks"));
            Assert.Equal(1, Count(shell, "CommitList"));
            Assert.Equal(deniedCall == 1 ? 1 : 2, Count(shell, "BeginList"));
            Assert.Equal(deniedCall == 1 ? 0 : 1, Count(shell, "AbortList"));
        }
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task C03_FullPrivacyFallbackBeyondFormerLimit_IsPublishedAsAWhole(int deniedCall)
    {
        var full = Enumerable.Range(0, Many).Select(i => (JumpListEntry?)T("P" + i)).ToArray();
        var def = JumpListDefinition.FromEntriesWithCategories(Samples.AppId, [T("U")], [Cat("1", 1), Cat("2", 1)], Track())
            .WithPrivacyFallbackEntries(full);
        Assert.Empty(JumpListValidator.Validate(def, Samples.Options()));

        var shell = new FakeShell();
        shell.AppendCategoryHrByCall[deniedCall] = Hresults.AccessDenied;
        using var publisher = Samples.Publisher(shell);
        var r = await publisher.ApplyAsync(def);

        Assert.True(r.Succeeded);
        Assert.Equal(Titles(full!), Titles(shell.LastEntries));
        Assert.Equal(Titles(full!), Titles(r.CommittedTasks!));
        Assert.Equal(1, Count(shell, "CommitList"));
        Assert.Equal(deniedCall == 1 ? 0 : 1, Count(shell, "AbortList"));
    }

    // ------------------------------------------------------------------ C04

    [Fact]
    public async Task C04_MatchOnlyBeyondFormerLimit_IsStillMatchedAgainstTheRemovedList()
    {
        const int total = 1200;
        const int target = 1100;   // positioned after the former 1000-entry limit
        var matches = Enumerable.Range(0, total).Select(i => new JumpDestinationMatch("m" + i, "--m=" + i, Samples.Exe)).ToArray();
        JumpListDefinition Def(string[]? excluded = null)
            => JumpListDefinition.FromEntries(Samples.AppId, [T("U")], null, Track(excluded, matches));

        Assert.Empty(JumpListValidator.Validate(Def(), Samples.Options()));

        var shell = new FakeShell();
        shell.Removed.Add(new RawRemovedDestination(RawRemovedKind.Link, Samples.Exe, "--m=" + target));
        using var publisher = Samples.Publisher(shell);
        var pending = await publisher.ApplyAsync(Def());

        Assert.Equal(JumpListApplyStatus.RemovedDestinationsPending, pending.Status);
        var matched = Assert.Single(pending.RemovedDestinations);
        Assert.Equal("m" + target, matched.Key);
        Assert.Equal(RemovedDestinationKind.Matched, matched.Kind);
        Assert.False(matched.AlreadyExcluded);
        Assert.Equal(0, Count(shell, "CommitList"));
        Assert.Equal(1, Count(shell, "AbortList"));

        // The caller persists the key and applies again: the same removal is now known, and the commit proceeds.
        var again = await publisher.ApplyAsync(Def(["m" + target]));
        Assert.True(again.Succeeded);
        Assert.True(Assert.Single(again.RemovedDestinations).AlreadyExcluded);
        Assert.Equal(1, Count(shell, "CommitList"));
        // MatchOnly entries are matching input only: never published as tasks or destinations.
        Assert.Equal(["Task U"], Titles(shell.LastEntries));
        Assert.Equal(0, Count(shell, "CreateDestinations"));
        Assert.Equal(0, Count(shell, "AppendCategory"));
    }

    // ------------------------------------------------------------------ C05

    [Fact]
    public async Task C05_ShellFailuresWithInputBeyondFormerLimit_KeepHResultPhaseStateAndReleaseResources()
    {
        var entries = Block("T", Many);

        var create = new FakeShell { CreateTasksHr = Hresults.Custom, FailTaskIndex = 120 };
        using (var p = Samples.Publisher(create))
        {
            var r = await p.ApplyAsync(JumpListDefinition.FromEntries(Samples.AppId, entries));
            Assert.Equal(JumpListApplyStatus.TaskCreationFailed, r.Status);
            Assert.Equal(JumpListFailurePhase.CreateTask, r.FailurePhase);
            Assert.Equal(Hresults.Custom, r.HResult);
            Assert.Equal(120, r.Error!.TaskIndex);
            Assert.Equal(JumpListShellState.Unchanged, r.ShellState);
            Assert.Null(r.CommittedTasks);
            Assert.Equal(1, Count(create, "AbortList"));
            Assert.Equal(0, Count(create, "CommitList"));
            Assert.Equal(create.ListsCreated, create.ListsDisposed);
        }

        var add = new FakeShell { AddTasksHr = Hresults.Custom };
        using (var p = Samples.Publisher(add))
        {
            var r = await p.ApplyAsync(JumpListDefinition.FromEntries(Samples.AppId, entries));
            Assert.Equal(JumpListApplyStatus.AddTasksFailed, r.Status);
            Assert.Equal(Hresults.Custom, r.HResult);
            Assert.Null(r.CommittedTasks);
            Assert.Equal(1, Count(add, "AbortList"));
            Assert.Equal(0, Count(add, "CommitList"));
            Assert.Equal(add.HandlesCreated, add.HandlesDisposed);
            Assert.Equal(add.ListsCreated, add.ListsDisposed);
        }

        var commit = new FakeShell { CommitHr = Hresults.Custom };
        using (var p = Samples.Publisher(commit))
        {
            var r = await p.ApplyAsync(JumpListDefinition.FromEntries(Samples.AppId, entries));
            Assert.Equal(JumpListApplyStatus.CommitFailed, r.Status);
            Assert.Equal(Hresults.Custom, r.HResult);
            Assert.Equal(JumpListShellState.Unknown, r.ShellState);
            Assert.Null(r.CommittedTasks);
            Assert.Equal(0, Count(commit, "AbortList"));
            Assert.Equal(1, Count(commit, "CommitList"));
            Assert.Equal(commit.HandlesCreated, commit.HandlesDisposed);
        }

        var def = JumpListDefinition.FromEntriesWithCategories(Samples.AppId, [T("U")], [Cat("1", Many)], Track());
        var createDest = new FakeShell { CreateDestinationsHr = Hresults.Custom };
        using (var p = Samples.Publisher(createDest))
        {
            var r = await p.ApplyAsync(def);
            Assert.Equal(JumpListApplyStatus.TaskCreationFailed, r.Status);
            Assert.Equal(Hresults.Custom, r.HResult);
            Assert.Equal(1, Count(createDest, "AbortList"));
            Assert.Equal(0, Count(createDest, "CommitList"));
            Assert.Equal(createDest.ListsCreated, createDest.ListsDisposed);
        }

        var append = new FakeShell { AppendCategoryHr = Hresults.Custom };
        using (var p = Samples.Publisher(append))
        {
            var r = await p.ApplyAsync(def);
            Assert.Equal(JumpListApplyStatus.CategoryAppendFailed, r.Status);
            Assert.Equal(JumpListFailurePhase.AppendCategory, r.FailurePhase);
            Assert.Equal(Hresults.Custom, r.HResult);
            Assert.Equal(1, Count(append, "AbortList"));
            Assert.Equal(0, Count(append, "CommitList"));
            Assert.Equal(append.HandlesCreated, append.HandlesDisposed);
        }
    }

    // ------------------------------------------------------------------ C06

    [Fact]
    public void C06_InvalidInputStaysInvalid_WhenTheListIsLarge()
    {
        string[] Codes(JumpListDefinition d) => JumpListValidator.Validate(d, Samples.Options()).Select(e => e.Code).ToArray();

        // A single bad item among many is still reported, and no count-based code exists any more.
        var tasks = Block("T", Many).Append(JumpListEntry.ForTask(Samples.Task("bad") with { Arguments = "" })).ToArray();
        var codes = Codes(JumpListDefinition.FromEntries(Samples.AppId, tasks));
        Assert.Contains("Arguments.Empty", codes);
        Assert.DoesNotContain(codes, c => c.Contains("TooMany", StringComparison.Ordinal));

        // Duplicate destination keys / arguments, category without tracking, long keys: unchanged contracts.
        var dup = new JumpCategoryDefinition { Name = "C", Destinations = [Dest("1"), Dest("1")] };
        Assert.Contains("Destination.KeyDuplicate", Codes(JumpListDefinition.FromEntriesWithCategories(Samples.AppId, [T("U")], [dup], Track())));
        Assert.Contains("Tracking.Required", Codes(JumpListDefinition.FromEntriesWithCategories(Samples.AppId, [T("U")], [Cat("1", Many)], null)));
        var longKey = new JumpCategoryDefinition { Name = "C", Destinations = [new() { Key = new string('k', JumpListValidator.MaxKeyLength + 1), Link = Samples.Task("L") }] };
        Assert.Contains("Destination.KeyInvalid", Codes(JumpListDefinition.FromEntriesWithCategories(Samples.AppId, [T("U")], [longKey], Track())));
        var badMatch = new JumpDestinationMatch("m", "", Samples.Exe);
        Assert.Contains("Match.Arguments.Empty", Codes(JumpListDefinition.FromEntries(Samples.AppId, [T("U")], null, Track(null, badMatch))));

        // Fallback integrity: unknown keys and category/full conflict.
        var unknown = JumpListDefinition.FromEntriesWithCategories(Samples.AppId, [T("U")], [Cat("1", 1)], Track())
            .WithPrivacyFallbackEntries(Enumerable.Range(0, Many).Select(i => (JumpListEntry?)T("P" + i)).Append(JumpListEntry.ForKeyedTask("nope", Samples.Task("X"))));
        Assert.Contains("FullFallback.Invalid", Codes(unknown));
        var conflict = JumpListDefinition.FromEntriesWithCategories(Samples.AppId, [T("U")], [Cat("1", 1, Block("A", Many))], Track())
            .WithPrivacyFallbackEntries([T("P")]);
        Assert.Contains("FullFallback.CategoryFallbackConflict", Codes(conflict));
    }
}

using ShellInterop.Core.JumpLists;
using ShellInterop.Core.JumpLists.Native;

namespace ShellInterop.Core.Tests;

/// <summary>SHELL-JL-KEYED-TASKS-REPLAY-01: opt-in Key exclusion / separator normalization of ordinary Entries. Fake Shell only.</summary>
public class TaskEntryExclusionTests
{
    private static JumpListEntry T(string id) => JumpListEntry.ForTask(Samples.Task(id));
    private static JumpListEntry K(string id) => JumpListEntry.ForKeyedTask("k" + id, Samples.Task(id));
    private static JumpListEntry Sep() => JumpListEntry.Separator();

    private static JumpRemovedDestinationTracking Track(string[]? excluded = null, params JumpDestinationMatch[] matchOnly)
        => new() { ExcludedDestinationKeys = excluded ?? [], MatchOnly = matchOnly };

    private static JumpListDefinition TasksOnly(JumpListEntry?[] entries, JumpRemovedDestinationTracking? tracking = null)
        => JumpListDefinition.FromEntries(Samples.AppId, entries, null, tracking);

    private static string[] Titles(IEnumerable<JumpListEntry> entries) => entries.Select(e => e.IsSeparator ? "-" : e.Task!.Title).ToArray();

    private static int Count(FakeShell shell, string call) => shell.Calls.Count(c => c == call);

    private static JumpListEntry?[] Mixed => [Sep(), K("1"), Sep(), K("2"), Sep(), T("3"), Sep(), Sep(), K("4"), Sep()];

    // ---------------------------------------------------------------- A. default, immutability, With-chain

    [Fact]
    public void Model_DefaultsFalse_ToggleReturnsCopy_AndEverySettingSurvivesEveryWith()
    {
        var plain = TasksOnly([T("1")], Track());
        Assert.False(plain.ApplyTaskEntryExclusion);
        Assert.False(new JumpListDefinition(Samples.AppId, [Samples.Task("1")]).ApplyTaskEntryExclusion);
        Assert.False(JumpListDefinition.FromEntries(Samples.AppId, [T("1")]).ApplyTaskEntryExclusion);

        var on = plain.WithTaskEntryExclusion(true);
        Assert.True(on.ApplyTaskEntryExclusion);
        Assert.False(plain.ApplyTaskEntryExclusion);                       // original unchanged
        Assert.False(on.WithTaskEntryExclusion(false).ApplyTaskEntryExclusion);
        Assert.True(on.ApplyTaskEntryExclusion);

        var full = on.WithAutoSeparateTasksFallback(false).WithPrivacyFallbackEntries([T("P")]);
        Assert.True(full.ApplyTaskEntryExclusion);
        Assert.False(full.AutoSeparateTasksFallback);
        Assert.Single(full.PrivacyFallbackEntries!);
        var back = full.WithTaskEntryExclusion(false);
        Assert.False(back.AutoSeparateTasksFallback);                      // other settings kept by the new With
        Assert.Single(back.PrivacyFallbackEntries!);
        Assert.Same(plain.RemovedDestinationTracking!.ExcludedDestinationKeys, plain.RemovedDestinationTracking.ExcludedDestinationKeys);
        Assert.Equal(plain.Entries, back.Entries);
        Assert.Equal(plain.Categories, back.Categories);
        Assert.NotNull(back.RemovedDestinationTracking);
    }

    [Fact]
    public async Task OptionOff_PublishesOrdinaryEntriesExactlyAsGiven_KeysKeptNotExcluded()
    {
        var shell = new FakeShell();
        using var publisher = Samples.Publisher(shell);
        var r = await publisher.ApplyAsync(TasksOnly(Mixed, Track(["k1", "k2"])));
        Assert.True(r.Succeeded);
        Assert.Equal(["-", "Task 1", "-", "Task 2", "-", "Task 3", "-", "-", "Task 4", "-"], Titles(r.CommittedTasks!));
        Assert.Equal(["k1", "k2", "k4"], r.CommittedTasks!.Where(e => e.Key is not null).Select(e => e.Key!));
        Assert.Equal(Titles(r.CommittedTasks!), Titles(shell.LastEntries));
    }

    // ---------------------------------------------------------------- B. replay without category

    [Fact]
    public async Task Replay_FromFullFallbackCommittedTasks_AppliesPersistedKeysAndNormalizes_ApplyAsyncAndPlanned()
    {
        // 1) complete replacement succeeds under privacy denial
        var cat = new JumpCategoryDefinition { Name = "C", Destinations = [new() { Key = "k9", Link = Samples.Task("D9") }] };
        var first = new FakeShell();
        first.AppendCategoryHrByCall[1] = Hresults.AccessDenied;
        var match = new JumpDestinationMatch("k9", Samples.Task("D9").Arguments, Samples.Exe);
        JumpDestinationMatch[] matches = [match, new("k1", Samples.Task("1").Arguments, Samples.Exe), new("k2", Samples.Task("2").Arguments, Samples.Exe)];
        var full = JumpListDefinition.FromEntriesWithCategories(Samples.AppId, [T("U")], [cat], Track(null, matches[1..]))
            .WithPrivacyFallbackEntries([K("9"), Sep(), K("1"), Sep(), K("2"), Sep(), T("3")]);
        JumpListApplyResult r1;
        using (var p = Samples.Publisher(first)) r1 = await p.ApplyAsync(full);
        Assert.True(r1.Succeeded, string.Join(",", r1.ValidationErrors.Select(e => e.Code + e.Message)));

        // 2) the caller saves and rebuilds them (public factories only), with k1/k9 persisted as removed
        var saved = r1.CommittedTasks!.Select(e => e.IsSeparator ? Sep() : e.Key is { } k ? JumpListEntry.ForKeyedTask(k, e.Task!) : JumpListEntry.ForTask(e.Task!)).ToArray();
        var tracking = Track(["k1", "k9"], matches);
        var replayDef = TasksOnly(saved, tracking).WithTaskEntryExclusion(true);

        foreach (bool planned in new[] { false, true })
        {
            var shell = new FakeShell();
            using var publisher = Samples.Publisher(shell);
            var r = planned
                ? await publisher.ApplyPlannedAsync(TasksOnly(saved, tracking), _ => replayDef)
                : await publisher.ApplyAsync(replayDef);
            Assert.True(r.Succeeded);
            Assert.Equal(["Task 2", "-", "Task 3"], Titles(r.CommittedTasks!));
            Assert.Equal(["Task 2", "-", "Task 3"], Titles(shell.LastEntries));          // AddUserTasks input == CommittedTasks
            Assert.Equal(0, shell.AppendCategoryCalls);
            var kept = r.CommittedTasks!.First();
            Assert.Equal(("k2", Samples.Task("2")), (kept.Key, kept.Task));              // Key + every launch attribute
            Assert.Equal(1, Count(shell, "CommitList"));
        }
        Assert.Equal(7, saved.Length);                                                    // inputs not mutated
    }

    [Fact]
    public async Task OptionOn_NoExcludedKeys_StillNormalizesSeparators_KeylessNeverExcluded_OrderKept()
    {
        var shell = new FakeShell();
        using var publisher = Samples.Publisher(shell);
        var entries = Mixed;
        var r = await publisher.ApplyAsync(TasksOnly(entries, Track()).WithTaskEntryExclusion(true));
        Assert.Equal(["Task 1", "-", "Task 2", "-", "Task 3", "-", "Task 4"], Titles(r.CommittedTasks!));
        Assert.Equal(10, entries.Length);

        var noTracking = new FakeShell();
        using var p2 = Samples.Publisher(noTracking);
        var r2 = await p2.ApplyAsync(TasksOnly([Sep(), K("1"), Sep(), Sep()]).WithTaskEntryExclusion(true));
        Assert.Equal(["Task 1"], Titles(r2.CommittedTasks!));
    }

    [Fact]
    public async Task OptionOn_AllExcluded_CommitsEmpty_WithoutAddUserTasks_AndNeverRevives()
    {
        var shell = new FakeShell();
        shell.Seed(Samples.Task("Old"));
        using var publisher = Samples.Publisher(shell);
        var r = await publisher.ApplyAsync(TasksOnly([K("1"), Sep(), K("2")], Track(["k1", "k2"])).WithTaskEntryExclusion(true));
        Assert.True(r.Succeeded);
        Assert.NotNull(r.CommittedTasks);
        Assert.Empty(r.CommittedTasks!);
        Assert.Equal(0, Count(shell, "CreateTasks"));
        Assert.Equal(0, Count(shell, "AddUserTasks"));
        Assert.Equal(1, Count(shell, "CommitList"));
        Assert.Empty(shell.Store);
    }

    // ---------------------------------------------------------------- C. removed-destination tracking

    [Fact]
    public async Task Tracking_PendingNeverCommits_ThenPersistedKeyIsExcludedOnReapply_SameExeOtherArgsIsDistinct_OrdinaryTasksAreNotMatchers()
    {
        var oldA = new JumpDestinationMatch("oldA", "--old=A", Samples.Exe);
        var oldB = new JumpDestinationMatch("oldB", "--old=B", Samples.Exe);
        var entries = new[] { JumpListEntry.ForKeyedTask("oldA", Samples.Task("oldA")), JumpListEntry.ForKeyedTask("oldB", Samples.Task("oldB")), T("3") };
        var shell = new FakeShell();
        shell.Seed(Samples.Task("Prev"));
        shell.Removed.Add(new(RawRemovedKind.Link, Samples.Exe, "--old=A"));
        using var publisher = Samples.Publisher(shell);

        var pending = await publisher.ApplyAsync(TasksOnly(entries, Track(null, oldA, oldB)).WithTaskEntryExclusion(true));
        Assert.Equal(JumpListApplyStatus.RemovedDestinationsPending, pending.Status);
        Assert.Equal("oldA", pending.RemovedDestinations.Single().Key);                   // same exe, args decide
        Assert.Null(pending.CommittedTasks);
        Assert.DoesNotContain("CommitList", shell.Calls);
        Assert.Equal(["Task Prev"], shell.Store.Select(t => t.Title));

        var again = await publisher.ApplyAsync(TasksOnly(entries, Track(["oldA"], oldA, oldB)).WithTaskEntryExclusion(true));
        Assert.True(again.Succeeded);
        Assert.Equal(["Task oldB", "Task 3"], Titles(again.CommittedTasks!));

        // an ordinary keyed task's own arguments are NOT a matcher: this removal is Foreign, not Matched/Pending
        var foreign = new FakeShell();
        foreign.Removed.Add(new(RawRemovedKind.Link, Samples.Exe, Samples.Task("3").Arguments));
        using var p2 = Samples.Publisher(foreign);
        var r = await p2.ApplyAsync(TasksOnly([K("3")], Track()).WithTaskEntryExclusion(true));
        Assert.True(r.Succeeded);
        Assert.Equal(RemovedDestinationKind.Foreign, r.RemovedDestinations.Single().Kind);
    }

    // ---------------------------------------------------------------- D. mixed configurations / planner / fallback

    private static JumpCategoryDefinition Cat(params JumpListEntry?[] fallback)
        => new() { Name = "C", Destinations = [new() { Key = "kd", Link = Samples.Task("D") }], TasksFallback = fallback.Length == 0 ? null : fallback };

    [Fact]
    public async Task CategoryNormalPublication_AppliesToOrdinaryTasks_AndCategoryDestinationsStayUntouched()
    {
        var shell = new FakeShell();
        using var publisher = Samples.Publisher(shell);
        var def = JumpListDefinition.FromEntriesWithCategories(Samples.AppId, [Sep(), K("1"), Sep(), T("2")], [Cat()], Track(["k1"])).WithTaskEntryExclusion(true);
        var r = await publisher.ApplyAsync(def);
        Assert.True(r.Succeeded);
        Assert.Equal(JumpListDisplayMode.CategoryAndTasks, r.EffectiveDisplayMode);
        Assert.Equal(["Task 2"], Titles(r.CommittedTasks!));
        Assert.Single(shell.AppendedCategories);
    }

    [Fact]
    public async Task PerCategoryTasksFallback_OrdinaryPartIsNormalized_FullFallbackIsUnaffectedByTheFlag()
    {
        var def = JumpListDefinition.FromEntriesWithCategories(Samples.AppId, [K("1"), Sep(), T("2"), Sep()],
            [Cat(JumpListEntry.ForKeyedTask("kd", Samples.Task("f")), Sep(), T("g"))], Track(["k1"]));
        foreach (bool flag in new[] { false, true })
        {
            var shell = new FakeShell();
            shell.AppendCategoryHrByCall[1] = Hresults.AccessDenied;
            using var publisher = Samples.Publisher(shell);
            var r = await publisher.ApplyAsync(def.WithTaskEntryExclusion(flag));
            Assert.True(r.Succeeded, string.Join(",", r.ValidationErrors.Select(e => e.Code + e.Message)));
            Assert.Equal(flag ? ["Task 2", "-", "Task f", "-", "Task g"] : ["Task 1", "-", "Task 2", "-", "Task f", "-", "Task g"], Titles(r.CommittedTasks!));
        }

        // complete replacement: same result with the flag on or off, ordinary entries never mixed in
        var full = JumpListDefinition.FromEntriesWithCategories(Samples.AppId, [K("1"), Sep(), T("2"), Sep()], [Cat()], Track(["k1"]))
            .WithPrivacyFallbackEntries([T("P1"), Sep(), T("P2")]);
        foreach (bool flag in new[] { false, true })
        {
            var shell = new FakeShell();
            shell.AppendCategoryHrByCall[1] = Hresults.AccessDenied;
            using var publisher = Samples.Publisher(shell);
            var r = await publisher.ApplyAsync(full.WithTaskEntryExclusion(flag));
            Assert.Equal(["Task P1", "-", "Task P2"], Titles(r.CommittedTasks!));
        }
    }

    [Fact]
    public async Task Planner_InitialAndRetry_EachUseTheirOwnAdoptedDefinitionsFlag()
    {
        JumpListDefinition Candidate(bool flag) => JumpListDefinition.FromEntriesWithCategories(Samples.AppId, [K("1"), Sep(), T("2")],
            [Cat(), new() { Name = "C2", Destinations = [new() { Key = "kd2", Link = Samples.Task("D2") }] }], Track(["k1"])).WithTaskEntryExclusion(flag);

        // later denial: Initial opts in, Retry does not (and the reverse); the Initial setting is never carried over
        foreach (bool initialFlag in new[] { true, false })
        {
            var shell = new FakeShell();
            shell.AppendCategoryHrByCall[2] = Hresults.AccessDenied;
            using var publisher = Samples.Publisher(shell);
            var phases = new List<JumpListPlanPhase>();
            var r = await publisher.ApplyPlannedAsync(Candidate(false), ctx =>
            {
                phases.Add(ctx.Phase);
                return Candidate(ctx.Phase == JumpListPlanPhase.Initial ? initialFlag : !initialFlag);
            });
            Assert.True(r.Succeeded);
            Assert.Equal([JumpListPlanPhase.Initial, JumpListPlanPhase.PrivacyFallbackRetry], phases);
            Assert.Equal(initialFlag ? ["Task 1", "-", "Task 2"] : ["Task 2"], Titles(r.CommittedTasks!));   // Retry's flag decides
            Assert.Single(shell.CommittedSets);
        }

        // first denial: no retry planner call, the Initial definition's flag applies in the same session
        var s1 = new FakeShell();
        s1.AppendCategoryHrByCall[1] = Hresults.AccessDenied;
        using var p1 = Samples.Publisher(s1);
        var r1 = await p1.ApplyPlannedAsync(Candidate(false), _ => Candidate(true));
        Assert.Equal(["Task 2"], Titles(r1.CommittedTasks!));
        Assert.Equal(1, Count(s1, "BeginList"));
        Assert.Equal(0, Count(s1, "AbortList"));
    }

    // ---------------------------------------------------------------- E. failure contract (existing suites cover Abort/Commit paths generally)

    [Fact]
    public async Task OptionOn_CommitFailure_IsUnknownWithoutCommittedTasks_AndNeverRetried()
    {
        var shell = new FakeShell { CommitHr = unchecked((int)0x80004005) };
        using var publisher = Samples.Publisher(shell);
        var r = await publisher.ApplyAsync(TasksOnly([K("1"), T("2")], Track(["k1"])).WithTaskEntryExclusion(true));
        Assert.Equal(JumpListApplyStatus.CommitFailed, r.Status);
        Assert.Equal(JumpListShellState.Unknown, r.ShellState);
        Assert.Null(r.CommittedTasks);
        Assert.Equal(1, Count(shell, "CommitList"));
        Assert.Equal(0, Count(shell, "AbortList"));
    }
}

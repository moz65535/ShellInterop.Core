using ShellInterop.Core.JumpLists;
using ShellInterop.Core.JumpLists.Native;

namespace ShellInterop.Core.Tests;

/// <summary>SHELL-JL-FULL-FALLBACK-TASKS-01: PrivacyFallbackEntries and CommittedTasks. Fake Shell only (no real Shell evidence).</summary>
public class FullFallbackTasksTests
{
    private static JumpDestinationDefinition Dest(string id) => new() { Key = "k" + id, Link = Samples.Task("D" + id) };

    private static JumpCategoryDefinition Cat(string id, params JumpListEntry?[] fallback)
        => new() { Name = "C" + id, Destinations = [Dest(id)], TasksFallback = fallback.Length == 0 ? null : fallback };

    private static JumpListEntry T(string id) => JumpListEntry.ForTask(Samples.Task(id));

    private static JumpListEntry K(string id) => JumpListEntry.ForKeyedTask("k" + id, Samples.Task("P" + id));

    private static JumpListEntry Sep() => JumpListEntry.Separator();

    private static JumpRemovedDestinationTracking Track(string[]? excluded = null, params JumpDestinationMatch[] matchOnly)
        => new() { ExcludedDestinationKeys = excluded ?? [], MatchOnly = matchOnly };

    /// <summary>Normal: [Task U, Task Common] + categories 1..n. Full fallback (when given) replaces everything on denial.</summary>
    private static JumpListDefinition Def(JumpListEntry?[]? full, string[]? excluded = null, params string[] cats)
    {
        var d = JumpListDefinition.FromEntriesWithCategories(Samples.AppId, [T("U"), T("Common")],
            (cats.Length == 0 ? ["1", "2"] : cats).Select(i => Cat(i)).ToArray(), Track(excluded));
        return full is null ? d : d.WithPrivacyFallbackEntries(full);
    }

    private static string[] Titles(IEnumerable<JumpListEntry> entries) => entries.Select(e => e.IsSeparator ? "-" : e.Task!.Title).ToArray();

    private static string[] Shown(FakeShell shell) => Titles(shell.LastEntries);

    private static int Count(FakeShell shell, string call) => shell.Calls.Count(c => c == call);

    private static readonly JumpListEntry?[] Full = [T("P1"), Sep(), T("P2"), T("Common")];

    // ------------------------------------------------------------------ model / validation

    [Fact]
    public void Model_UnspecifiedEmptyAndSpecified_AreDistinct_AndSurviveCopies()
    {
        var plain = Def(null);
        var empty = Def([]);
        var list = new List<JumpListEntry?> { T("P1") };
        var specified = Def(null).WithPrivacyFallbackEntries(list);
        list.Add(T("P2"));   // the input was copied

        Assert.Null(plain.PrivacyFallbackEntries);
        Assert.NotNull(empty.PrivacyFallbackEntries);
        Assert.Empty(empty.PrivacyFallbackEntries!);
        Assert.Single(specified.PrivacyFallbackEntries!);
        Assert.Null(plain.WithAutoSeparateTasksFallback(false).PrivacyFallbackEntries);
        Assert.Empty(empty.WithAutoSeparateTasksFallback(false).PrivacyFallbackEntries!);
        Assert.Single(specified.WithAutoSeparateTasksFallback(false).PrivacyFallbackEntries!);
        Assert.False(specified.WithAutoSeparateTasksFallback(false).WithPrivacyFallbackEntries([]).AutoSeparateTasksFallback);
        Assert.Null(specified.WithPrivacyFallbackEntries(null).PrivacyFallbackEntries);   // back to unspecified; original unchanged
        Assert.Single(specified.PrivacyFallbackEntries!);
    }

    [Fact]
    public void Validation_RejectsConflictNullUnknownKeyTooManyAndBadTask()
    {
        string[] Codes(JumpListDefinition d) => JumpListValidator.Validate(d, Samples.Options()).Select(e => e.Code).ToArray();

        Assert.Empty(Codes(Def(Full)));
        Assert.Empty(Codes(Def([])));
        var conflict = JumpListDefinition.FromEntriesWithCategories(Samples.AppId, [T("U")], [Cat("1", K("1"))], Track()).WithPrivacyFallbackEntries([T("P1")]);
        Assert.Contains("FullFallback.CategoryFallbackConflict", Codes(conflict));
        Assert.Contains("FullFallback.Invalid", Codes(Def([null])));
        Assert.Contains("FullFallback.Invalid", Codes(Def([JumpListEntry.ForKeyedTask("nope", Samples.Task("X"))])));
        Assert.Contains("FullFallback.Invalid", Codes(Def(Enumerable.Range(0, 101).Select(i => T("P" + i)).ToArray())));
        var bad = Def([JumpListEntry.ForTask(Samples.Task("B") with { Arguments = "" })]);
        Assert.Contains("FullFallback.Arguments.Empty", Codes(bad));
    }

    // ------------------------------------------------------------------ normal publication

    [Fact]
    public async Task NormalPublication_IsUnchangedByASpecifiedFullFallback()
    {
        var without = new FakeShell();
        var with = new FakeShell();
        using (var p1 = Samples.Publisher(without)) Assert.True((await p1.ApplyAsync(Def(null))).Succeeded);
        JumpListApplyResult r;
        using (var p2 = Samples.Publisher(with)) r = await p2.ApplyAsync(Def(Full));

        Assert.True(r.Succeeded);
        Assert.Equal(JumpListDisplayMode.CategoryAndTasks, r.EffectiveDisplayMode);
        Assert.Equal(without.Calls, with.Calls);
        Assert.Equal(Shown(without), Shown(with));
        Assert.Equal(["Task U", "Task Common"], Shown(with));
        Assert.Equal(["Task U", "Task Common"], Titles(r.CommittedTasks!));
        Assert.Equal(2, with.AppendedCategories.Count);
    }

    // ------------------------------------------------------------------ first denial

    [Fact]
    public async Task FirstCategoryDenied_UsesFullFallbackOnly_InOrder_InTheSameSession()
    {
        var shell = new FakeShell();
        shell.AppendCategoryHrByCall[1] = Hresults.AccessDenied;
        using var publisher = Samples.Publisher(shell);
        var r = await publisher.ApplyAsync(Def(Full));

        Assert.True(r.Succeeded);
        Assert.Equal(JumpListDisplayMode.TasksFallback, r.EffectiveDisplayMode);
        Assert.Equal(JumpListFallbackReason.PrivacyAccessDenied, r.FallbackReason);
        Assert.Equal(["Task P1", "-", "Task P2", "Task Common"], Shown(shell));   // no ordinary "Task U", no auto separator/heading
        Assert.Equal(Shown(shell), Titles(r.CommittedTasks!));
        Assert.Equal(1, Count(shell, "BeginList"));
        Assert.Equal(0, Count(shell, "AbortList"));
        Assert.Equal(1, Count(shell, "CommitList"));
        Assert.Equal(1, shell.AppendCategoryCalls);
    }

    [Fact]
    public async Task FirstCategoryDenied_PlannedPath_DoesNotCallTheRetryPlanner()
    {
        var shell = new FakeShell();
        shell.AppendCategoryHrByCall[1] = Hresults.AccessDenied;
        using var publisher = Samples.Publisher(shell);
        var phases = new List<JumpListPlanPhase>();
        var r = await publisher.ApplyPlannedAsync(Def(null), ctx => { phases.Add(ctx.Phase); return Def(Full); });
        Assert.True(r.Succeeded);
        Assert.Equal([JumpListPlanPhase.Initial], phases);
        Assert.Equal(["Task P1", "-", "Task P2", "Task Common"], Titles(r.CommittedTasks!));
    }

    [Fact]
    public async Task Unspecified_KeepsTheExistingFallbackAndReportsItAsCommitted()
    {
        var shell = new FakeShell();
        shell.AppendCategoryHrByCall[1] = Hresults.AccessDenied;
        var def = JumpListDefinition.FromEntriesWithCategories(Samples.AppId, [T("U")], [Cat("1", K("1")), Cat("2", K("2"))], Track());
        using var publisher = Samples.Publisher(shell);
        var r = await publisher.ApplyAsync(def);
        Assert.Equal(["Task U", "-", "Task P1", "-", "Task P2"], Titles(r.CommittedTasks!));
        Assert.Equal(Shown(shell), Titles(r.CommittedTasks!));
    }

    // ------------------------------------------------------------------ later denial

    [Fact]
    public async Task LaterCategoryDenied_ApplyAsync_AbortsReBeginsPublishesFullFallbackOnce()
    {
        var shell = new FakeShell();
        shell.AppendCategoryHrByCall[2] = Hresults.AccessDenied;
        using var publisher = Samples.Publisher(shell);
        var r = await publisher.ApplyAsync(Def(Full));

        Assert.True(r.Succeeded);
        Assert.Equal(["Task P1", "-", "Task P2", "Task Common"], Titles(r.CommittedTasks!));
        Assert.Equal(2, shell.AppendCategoryCalls);   // the normal categories are not published again
        Assert.Single(shell.CommittedSets);           // no intermediate commit
        Assert.DoesNotContain(shell.AppendedCategories, c => c.Name == "C2");
        var calls = shell.Calls.Where(c => c is "BeginList" or "AbortList" or "CommitList" or "CreateTasks" or "AddUserTasks").ToArray();
        Assert.Equal(["BeginList", "AbortList", "BeginList", "CreateTasks", "AddUserTasks", "CommitList"], calls);
    }

    [Fact]
    public async Task LaterCategoryDenied_PlannedPath_UsesTheRetryPlannersListNotTheInitialOne()
    {
        var shell = new FakeShell();
        shell.AppendCategoryHrByCall[2] = Hresults.AccessDenied;
        using var publisher = Samples.Publisher(shell);
        var slots = new List<uint>();
        var r = await publisher.ApplyPlannedAsync(Def(null), ctx =>
        {
            slots.Add(ctx.BeginListSlots);
            return ctx.Phase == JumpListPlanPhase.Initial ? Def([T("Initial")]) : Def([T("Retry"), T("Common")]);
        });
        Assert.True(r.Succeeded);
        Assert.Equal(["Task Retry", "Task Common"], Titles(r.CommittedTasks!));
        Assert.Equal(2, slots.Count);
    }

    [Fact]
    public async Task RetryPlannerWithoutFullFallback_FallsBackToTheExistingBehaviour_NotTheInitialList()
    {
        var shell = new FakeShell();
        shell.AppendCategoryHrByCall[2] = Hresults.AccessDenied;
        using var publisher = Samples.Publisher(shell);
        var r = await publisher.ApplyPlannedAsync(Def(null), ctx => ctx.Phase == JumpListPlanPhase.Initial ? Def(Full) : Def(null));
        Assert.True(r.Succeeded);
        Assert.Equal(["Task U", "Task Common"], Titles(r.CommittedTasks!));   // retry plan has no category fallback: ordinary entries only
    }

    [Fact]
    public async Task ExplicitEmpty_IsNotUnspecified_AndNeverRevivesOrdinaryEntries()
    {
        foreach (int deniedCall in new[] { 1, 2 })
        {
            var shell = new FakeShell();
            shell.Seed(Samples.Task("Old"));
            shell.AppendCategoryHrByCall[deniedCall] = Hresults.AccessDenied;
            using var publisher = Samples.Publisher(shell);
            var r = await publisher.ApplyAsync(Def([]));

            Assert.True(r.Succeeded);
            Assert.NotNull(r.CommittedTasks);
            Assert.Empty(r.CommittedTasks!);
            Assert.Equal(JumpListDisplayMode.CategorySkipped, r.EffectiveDisplayMode);
            Assert.Equal(0, Count(shell, "CreateTasks"));
            Assert.Equal(0, Count(shell, "AddUserTasks"));
            Assert.Equal(1, Count(shell, "CommitList"));
            Assert.Empty(shell.Store);   // committed empty: the old Tasks are cleared, nothing revived
        }
    }

    // ------------------------------------------------------------------ exclusion / normalization

    [Fact]
    public async Task Exclusion_AppliesToFullFallbackOnlyItems_AndSeparatorsAreNormalized()
    {
        var shell = new FakeShell();
        shell.AppendCategoryHrByCall[1] = Hresults.AccessDenied;
        // k9 exists only in MatchOnly and in the full fallback (never in ordinary Entries): still excluded.
        var match = new JumpDestinationMatch("k9", "--p9", Samples.Exe);
        JumpListEntry?[] full = [Sep(), K("9"), Sep(), K("1"), Sep(), Sep(), T("Common"), Sep()];
        var def = JumpListDefinition.FromEntriesWithCategories(Samples.AppId, [T("U")], [Cat("1"), Cat("2")], Track(["k9"], match))
            .WithPrivacyFallbackEntries(full);
        using var publisher = Samples.Publisher(shell);
        var r = await publisher.ApplyAsync(def);
        Assert.True(r.Succeeded);
        Assert.Equal(["Task P1", "-", "Task Common"], Titles(r.CommittedTasks!));
        Assert.Equal(Shown(shell), Titles(r.CommittedTasks!));
    }

    [Fact]
    public async Task LaterDenial_ReBeginUsesTheNewRemovedList_PendingRemovalAbortsWithoutCommit()
    {
        var shell = new FakeShell();
        shell.AppendCategoryHrByCall[2] = Hresults.AccessDenied;
        // The first session reads nothing; the retry session reports a NEW removal of k1.
        shell.RemovedByReadCall[1] = [];
        shell.RemovedByReadCall[2] = [new RawRemovedDestination(RawRemovedKind.Link, Samples.Exe, Samples.Task("D1").Arguments)];
        using var publisher = Samples.Publisher(shell);
        var r = await publisher.ApplyAsync(Def(Full));
        Assert.Equal(JumpListApplyStatus.RemovedDestinationsPending, r.Status);
        Assert.Null(r.CommittedTasks);
        Assert.Equal(0, Count(shell, "CommitList"));
        Assert.Equal(2, Count(shell, "AbortList"));
    }

    // ------------------------------------------------------------------ safety

    [Fact]
    public async Task AbortFailure_DoesNotReBegin_AndCommittedTasksIsNull()
    {
        var shell = new FakeShell();
        shell.AppendCategoryHrByCall[2] = Hresults.AccessDenied;
        shell.AbortHr = Hresults.Fail;
        using var publisher = Samples.Publisher(shell);
        var r = await publisher.ApplyAsync(Def(Full));
        Assert.Equal(JumpListApplyStatus.AbortFailed, r.Status);
        Assert.Null(r.CommittedTasks);
        Assert.Equal(1, Count(shell, "BeginList"));
        Assert.Equal(0, Count(shell, "CommitList"));
    }

    [Fact]
    public async Task CommitFailure_IsNotSuccess_NoReissue_CommittedTasksIsNull()
    {
        var shell = new FakeShell();
        shell.AppendCategoryHrByCall[1] = Hresults.AccessDenied;
        shell.CommitHr = Hresults.Fail;
        using var publisher = Samples.Publisher(shell);
        var r = await publisher.ApplyAsync(Def(Full));
        Assert.Equal(JumpListApplyStatus.CommitFailed, r.Status);
        Assert.Equal(JumpListShellState.Unknown, r.ShellState);
        Assert.Null(r.CommittedTasks);
        Assert.Equal(1, Count(shell, "CommitList"));
        Assert.Equal(1, Count(shell, "BeginList"));
    }

    [Fact]
    public async Task NonPrivacyFailuresAndRetryBeginFailure_DoNotReportCommittedTasks()
    {
        var append = new FakeShell { AppendCategoryHr = Hresults.Fail };
        using (var p = Samples.Publisher(append))
        {
            var r = await p.ApplyAsync(Def(Full));
            Assert.Equal(JumpListApplyStatus.CategoryAppendFailed, r.Status);
            Assert.Null(r.CommittedTasks);
        }

        var addTasks = new FakeShell { AddTasksHr = Hresults.Fail };
        addTasks.AppendCategoryHrByCall[1] = Hresults.AccessDenied;
        using (var p = Samples.Publisher(addTasks))
        {
            var r = await p.ApplyAsync(Def(Full));
            Assert.Equal(JumpListApplyStatus.AddTasksFailed, r.Status);
            Assert.Null(r.CommittedTasks);
        }

        var begin = new FakeShell { FailBeginFromCall = 2 };
        begin.AppendCategoryHrByCall[2] = Hresults.AccessDenied;
        using (var p = Samples.Publisher(begin))
        {
            var r = await p.ApplyAsync(Def(Full));
            Assert.Equal(JumpListApplyStatus.BeginFailed, r.Status);
            Assert.Null(r.CommittedTasks);
            Assert.Equal(0, Count(begin, "CommitList"));
        }
    }

    [Fact]
    public async Task CommittedTasks_IsAnImmutableSnapshot_AndEmptyCommitIsNonNull()
    {
        var shell = new FakeShell();
        using var publisher = Samples.Publisher(shell);
        var r = await publisher.ApplyAsync(Def(null));
        var list = Assert.IsAssignableFrom<IList<JumpListEntry>>(r.CommittedTasks);
        Assert.Throws<NotSupportedException>(() => list.Add(T("X")));
        Assert.Throws<NotSupportedException>(() => list.Clear());

        var empty = await publisher.ApplyAsync(JumpListDefinition.FromEntries(Samples.AppId, []));
        Assert.True(empty.Succeeded);
        Assert.NotNull(empty.CommittedTasks);
        Assert.Empty(empty.CommittedTasks!);
        Assert.False(empty.VisuallyConfirmed);
    }

    [Fact]
    public async Task PrivacyRestored_NextApplyReturnsToNormalPublication()
    {
        var shell = new FakeShell();
        shell.AppendCategoryHrByCall[1] = Hresults.AccessDenied;   // only the first Apply is denied
        using var publisher = Samples.Publisher(shell);
        var denied = await publisher.ApplyAsync(Def(Full));
        var normal = await publisher.ApplyAsync(Def(Full));
        Assert.Equal(["Task P1", "-", "Task P2", "Task Common"], Titles(denied.CommittedTasks!));
        Assert.Equal(JumpListDisplayMode.CategoryAndTasks, normal.EffectiveDisplayMode);
        Assert.Equal(["Task U", "Task Common"], Titles(normal.CommittedTasks!));
    }
}

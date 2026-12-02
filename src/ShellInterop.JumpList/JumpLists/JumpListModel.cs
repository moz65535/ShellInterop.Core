namespace ShellInterop.Core.JumpLists;

/// <summary>One entry of the Jump List "Tasks" category. Immutable.</summary>
public sealed record JumpTaskDefinition
{
    /// <summary>Display name (System.Title). Required.</summary>
    public required string Title { get; init; }

    /// <summary>Optional tooltip.</summary>
    public string? Description { get; init; }

    /// <summary>Absolute path of the executable the task launches.</summary>
    public required string ApplicationPath { get; init; }

    /// <summary>Command-line arguments. The Shell requires a non-empty value for every task.</summary>
    public required string Arguments { get; init; }

    /// <summary>Optional absolute working directory.</summary>
    public string? WorkingDirectory { get; init; }

    /// <summary>
    /// Absolute path of the file that holds the icon (.exe/.dll/.ico). The Shell requires an icon location.
    /// </summary>
    /// <remarks>
    /// Passed to <c>IShellLink::SetIconLocation</c>. A success HRESULT only means the API accepted the value; it does not
    /// guarantee that the resource exists, that <see cref="IconResourceIndex"/> is right, or that the intended icon is shown.
    /// If the call fails, link creation stops and the apply result normally reports a failure (the Jump List update is aborted);
    /// the library neither publishes the link without an icon nor picks a substitute icon. Choosing the resource and handling
    /// failures is the caller's responsibility. By default an empty or nonexistent path is rejected during validation.
    /// </remarks>
    public required string IconResourcePath { get; init; }

    /// <summary>Icon index (or negative resource id) within <see cref="IconResourcePath"/>; the meaning is defined by the Shell and the caller is responsible for choosing it correctly. Default 0.</summary>
    public int IconResourceIndex { get; init; }
}

/// <summary>One ordered Tasks entry: either an executable task or a separator.</summary>
public sealed class JumpListEntry
{
    private JumpListEntry(JumpTaskDefinition? task, bool separator, string? key = null) { Task = task; IsSeparator = separator; Key = key; }
    public JumpTaskDefinition? Task { get; }
    public bool IsSeparator { get; }

    /// <summary>
    /// Optional logical identifier chosen by the caller (not stored in the Shell). While the Key is in
    /// <see cref="JumpRemovedDestinationTracking.ExcludedDestinationKeys"/> the entry is dropped from
    /// <see cref="JumpCategoryDefinition.TasksFallback"/>, from <see cref="JumpListDefinition.PrivacyFallbackEntries"/>, and from the
    /// ordinary <see cref="JumpListDefinition.Entries"/> only when <see cref="JumpListDefinition.ApplyTaskEntryExclusion"/> is true.
    /// Otherwise the Key is only kept (it appears in <see cref="JumpListApplyResult.CommittedTasks"/>) and does not exclude ordinary entries.
    /// </summary>
    public string? Key { get; }

    public static JumpListEntry ForTask(JumpTaskDefinition task) => new(task ?? throw new ArgumentNullException(nameof(task)), false);

    /// <summary>A task bound to a caller-owned logical Key (see <see cref="Key"/>).</summary>
    public static JumpListEntry ForKeyedTask(string key, JumpTaskDefinition task)
        => new(task ?? throw new ArgumentNullException(nameof(task)), false, key ?? throw new ArgumentNullException(nameof(key)));

    public static JumpListEntry Separator() => new(null, true);
    internal static JumpListEntry LegacyTask(JumpTaskDefinition? task) => new(task, false);
}

/// <summary>The complete desired Tasks list for one AppUserModelID. Applying it replaces whatever Tasks existed.</summary>
public sealed class JumpListDefinition
{
    public JumpListDefinition(string? appUserModelId, IEnumerable<JumpTaskDefinition?>? tasks)
    {
        AppUserModelId = appUserModelId;
        Categories = Array.AsReadOnly(Array.Empty<JumpCategoryDefinition?>());
        Tasks = Array.AsReadOnly(tasks is null ? [] : tasks.ToArray());
        Entries = Array.AsReadOnly(Tasks.Select(JumpListEntry.LegacyTask).ToArray());
    }

    private JumpListDefinition(string? appUserModelId, JumpListEntry?[] entries,
        JumpCategoryDefinition?[]? categories = null, JumpRemovedDestinationTracking? tracking = null,
        JumpListEntry?[]? privacyFallbackEntries = null)
    {
        PrivacyFallbackEntries = privacyFallbackEntries is null ? null : Array.AsReadOnly(privacyFallbackEntries);
        Categories = Array.AsReadOnly(categories ?? []);
        Category = Categories.Count == 1 ? Categories[0] : null;
        RemovedDestinationTracking = tracking;
        AppUserModelId = appUserModelId;
        Entries = Array.AsReadOnly(entries);
        Tasks = Array.AsReadOnly(entries.Where(e => e is null || !e.IsSeparator).Select(e => e?.Task).ToArray());
    }

    /// <summary>Build from ordered entries. Entries are the authoritative input; Tasks is their task-only view.</summary>
    public static JumpListDefinition FromEntries(string? appUserModelId, IEnumerable<JumpListEntry?> entries)
        => new(appUserModelId, (entries ?? throw new ArgumentNullException(nameof(entries))).ToArray());

    /// <summary>
    /// Build with a custom category and/or removed-destination tracking. A category REQUIRES tracking (validated).
    /// Collections are copied, so later changes by the caller do not affect the definition.
    /// </summary>
    public static JumpListDefinition FromEntries(string? appUserModelId, IEnumerable<JumpListEntry?> entries,
        JumpCategoryDefinition? category, JumpRemovedDestinationTracking? tracking)
        => new(appUserModelId, (entries ?? throw new ArgumentNullException(nameof(entries))).ToArray(),
            category is null ? null : [Snapshot(category)], SnapshotTracking(tracking));

    /// <summary>
    /// Build with several custom categories, appended in the given order (the order is the display priority; nothing is sorted).
    /// Names must be unique (case-insensitive); Keys and Arguments are unique across ALL categories. An empty list means Tasks only.
    /// Tracking is required whenever there is at least one category. Null elements are reported by validation.
    /// </summary>
    public static JumpListDefinition FromEntriesWithCategories(string? appUserModelId, IEnumerable<JumpListEntry?> entries,
        IEnumerable<JumpCategoryDefinition?> categories, JumpRemovedDestinationTracking? tracking)
        => new(appUserModelId, (entries ?? throw new ArgumentNullException(nameof(entries))).ToArray(),
            (categories ?? throw new ArgumentNullException(nameof(categories))).Select(c => c is null ? null : Snapshot(c)).ToArray(),
            SnapshotTracking(tracking));

    private static JumpCategoryDefinition Snapshot(JumpCategoryDefinition category) => category with
    {
        Destinations = category.Destinations?.ToArray()!,
        TasksFallback = category.TasksFallback?.ToArray(),
    };

    private static JumpRemovedDestinationTracking? SnapshotTracking(JumpRemovedDestinationTracking? tracking)
        => tracking is null ? null : tracking with
        {
            MatchOnly = tracking.MatchOnly?.ToArray()!,
            ExcludedDestinationKeys = tracking.ExcludedDestinationKeys?.ToArray()!,
        };

    /// <summary>
    /// Whether the publisher inserts its own separator between the fixed Tasks and the first TasksFallback block, and between
    /// several fallback blocks (default true). False inserts none; separators the caller put in Entries or in a fallback list
    /// are always kept as given. Per definition: a planner's returned definition decides for its own session
    /// (<see cref="JumpListPlanPhase.Initial"/> and <see cref="JumpListPlanPhase.PrivacyFallbackRetry"/> independently).
    /// </summary>
    public bool AutoSeparateTasksFallback { get; private init; } = true;

    /// <summary>Returns a copy with <see cref="AutoSeparateTasksFallback"/> set; the original is unchanged.</summary>
    public JumpListDefinition WithAutoSeparateTasksFallback(bool enabled)
        => new(AppUserModelId, Entries.ToArray(), Categories.ToArray(), RemovedDestinationTracking, PrivacyFallbackEntries?.ToArray())
        { AutoSeparateTasksFallback = enabled, ApplyTaskEntryExclusion = ApplyTaskEntryExclusion };

    /// <summary>
    /// UNRELEASED (development; not part of 0.2.0-preview.3). Opt-in, default <c>false</c>. When <c>true</c>, the ordinary
    /// <see cref="Entries"/> that are actually published (no category, the normal category publication, and the ordinary part of
    /// the existing per-category <see cref="JumpCategoryDefinition.TasksFallback"/> session) get the same two steps the
    /// complete-replacement list (<see cref="PrivacyFallbackEntries"/>) already gets: entries made with
    /// <see cref="JumpListEntry.ForKeyedTask"/> whose Key is in <see cref="JumpRemovedDestinationTracking.ExcludedDestinationKeys"/>
    /// are dropped, then leading, trailing and consecutive separators are removed. Keyless entries are never dropped; order and launch
    /// attributes are kept. Without tracking there are no excluded Keys, so only the separator normalization applies.
    /// When <c>false</c> the ordinary entries are published exactly as given (Keys are kept but not used to exclude, separators are not changed).
    /// A selected <see cref="PrivacyFallbackEntries"/> list is unaffected by this flag. The Key is a logical identifier owned by the caller:
    /// it is not stored in the Shell, this option adds no removal tracking for ordinary Tasks, and the caller persists the excluded
    /// Keys. A planner's returned definition decides for its own session (Initial and PrivacyFallbackRetry independently).
    /// </summary>
    public bool ApplyTaskEntryExclusion { get; private init; }

    /// <summary>Returns a copy with <see cref="ApplyTaskEntryExclusion"/> set; the original is unchanged. UNRELEASED (development).</summary>
    public JumpListDefinition WithTaskEntryExclusion(bool enabled)
        => new(AppUserModelId, Entries.ToArray(), Categories.ToArray(), RemovedDestinationTracking, PrivacyFallbackEntries?.ToArray())
        { AutoSeparateTasksFallback = AutoSeparateTasksFallback, ApplyTaskEntryExclusion = enabled };

    /// <summary>
    /// UNRELEASED (development; not part of the published 0.2.0-preview.2). An optional, complete, ordered replacement for the
    /// whole Tasks list, used ONLY when AppendCategory fails with E_ACCESSDENIED (privacy setting/policy).
    /// <list type="bullet">
    /// <item><description><c>null</c> (default): unspecified. The existing fallback applies (ordinary <see cref="Entries"/> followed by each category's <see cref="JumpCategoryDefinition.TasksFallback"/>).</description></item>
    /// <item><description>Non-empty: specified. This list ALONE is published as Tasks in the fallback session; the ordinary <see cref="Entries"/> and every <see cref="JumpCategoryDefinition.TasksFallback"/> are not added. Combining it with a category <c>TasksFallback</c> is a validation error (<c>FullFallback.CategoryFallbackConflict</c>).</description></item>
    /// <item><description>Empty: an explicit empty definition. The fallback session publishes no Tasks and still commits (the Shell's Tasks list is cleared, like an empty <see cref="Entries"/>). It is never treated as unspecified.</description></item>
    /// </list>
    /// The caller's order is kept. Only these changes are made: keyed entries (<see cref="JumpListEntry.ForKeyedTask"/>) whose Key is
    /// excluded are dropped, then leading, trailing and consecutive separators are removed. No separator or heading is added
    /// (<see cref="AutoSeparateTasksFallback"/> does not apply). It does not affect a normal (non-denied) publication.
    /// </summary>
    public IReadOnlyList<JumpListEntry?>? PrivacyFallbackEntries { get; }

    /// <summary>
    /// Returns a copy with <see cref="PrivacyFallbackEntries"/> set (<c>null</c> = unspecified, empty = explicitly empty); the
    /// original is unchanged. The entries are copied. UNRELEASED (development).
    /// </summary>
    public JumpListDefinition WithPrivacyFallbackEntries(IEnumerable<JumpListEntry?>? entries)
        => new(AppUserModelId, Entries.ToArray(), Categories.ToArray(), RemovedDestinationTracking, entries?.ToArray())
        { AutoSeparateTasksFallback = AutoSeparateTasksFallback, ApplyTaskEntryExclusion = ApplyTaskEntryExclusion };

    /// <summary>The custom categories in display order (read-only snapshot). Empty = Tasks only. This is the canonical set.</summary>
    public IReadOnlyList<JumpCategoryDefinition?> Categories { get; }

    /// <summary>
    /// Single-category compatibility view: the category when <see cref="Categories"/> has exactly one element, otherwise null
    /// (no category, or several, in which case no single one represents the list).
    /// </summary>
    public JumpCategoryDefinition? Category { get; }

    /// <summary>
    /// Opt-in removed-destination tracking. When set, BeginList's removed list is read on every Apply (even without a
    /// category) so the caller can persist user removals before CommitList consumes them. Null = the removed list is
    /// neither read nor protected, and CommitList discards it.
    /// </summary>
    public JumpRemovedDestinationTracking? RemovedDestinationTracking { get; }

    /// <summary>Explicit AppUserModelID. Never inferred.</summary>
    public string? AppUserModelId { get; }

    /// <summary>Ordered tasks only, excluding separators; may be empty.</summary>
    public IReadOnlyList<JumpTaskDefinition?> Tasks { get; }

    /// <summary>Authoritative ordered entries, including separators. An empty list clears Tasks.</summary>
    public IReadOnlyList<JumpListEntry?> Entries { get; }
}

/// <summary>How a removed-list link is allowed to be matched to a known destination.</summary>
public enum JumpDestinationPathPolicy
{
    /// <summary>Arguments (Ordinal) AND path (OrdinalIgnoreCase) must both match. Equal Arguments with another path is Ambiguous, never silently accepted.</summary>
    RequirePathMatch,

    /// <summary>The caller asserts that Arguments alone is a stable identifier unique to this application, so a different path (moved/updated exe) still matches with <see cref="MatchConfidence.ArgumentsOnly"/>.</summary>
    AllowArgumentsOnly,
}

/// <summary>A custom-category destination: a caller-owned stable Key plus the link shown in the category.</summary>
public sealed record JumpDestinationDefinition
{
    /// <summary>Stable caller identifier (not a display name, not an index). Non-empty, unique within the definition.</summary>
    public required string Key { get; init; }

    /// <summary>Same requirements as a Tasks entry; Arguments must be unique within the definition (Ordinal).</summary>
    public required JumpTaskDefinition Link { get; init; }

    public JumpDestinationPathPolicy PathPolicy { get; init; } = JumpDestinationPathPolicy.RequirePathMatch;
}

/// <summary>Matching-only identity (no link is created): recognises hidden or already-excluded destinations in the removed list.</summary>
public sealed record JumpDestinationMatch(
    string Key,
    string Arguments,
    string? ApplicationPath = null,
    JumpDestinationPathPolicy PathPolicy = JumpDestinationPathPolicy.RequirePathMatch);

/// <summary>The single custom category appended before Tasks.</summary>
public sealed record JumpCategoryDefinition
{
    /// <summary>Category title, 1..256 characters, no control characters.</summary>
    public required string Name { get; init; }

    /// <summary>Destinations to show. Keys in <see cref="JumpRemovedDestinationTracking.ExcludedDestinationKeys"/> are skipped.</summary>
    public required IReadOnlyList<JumpDestinationDefinition> Destinations { get; init; }

    /// <summary>
    /// Used ONLY when AppendCategory fails with E_ACCESSDENIED (privacy setting/policy). Explicit static commands the caller
    /// chose; destinations are never converted automatically. Null = no fallback (the category is skipped).
    /// Entries made with <see cref="JumpListEntry.ForKeyedTask"/> are dropped while their Key is excluded.
    /// The library does not reject fallback tasks that share a path and arguments with an ordinary task or another fallback
    /// task; Windows display of identical commands is not guaranteed for every Shell version. Do not put history-derived items here.
    /// </summary>
    public IReadOnlyList<JumpListEntry?>? TasksFallback { get; init; }
}

/// <summary>Removed-destination tracking contract. Independent of whether a category is used.</summary>
public sealed record JumpRemovedDestinationTracking
{
    /// <summary>Identities to recognise in the removed list although they are not displayed now (hidden group, previously registered items).</summary>
    public IReadOnlyList<JumpDestinationMatch> MatchOnly { get; init; } = [];

    /// <summary>Keys the caller has ALREADY PERSISTED as user-removed. Never pass an unsaved removal: the library commits only when every detected removal is in this set.</summary>
    public IReadOnlyCollection<string> ExcludedDestinationKeys { get; init; } = [];
}

public enum RemovedDestinationKind
{
    /// <summary>Recognised as a known destination.</summary>
    Matched,

    /// <summary>A readable link that matches no known destination. Reported only; does not block Commit.</summary>
    Foreign,

    /// <summary>A Shell item (not a link), e.g. system-tracked recent items. Reported only; does not block Commit.</summary>
    ForeignItem,

    /// <summary>Could not be read completely (COM error, truncation, no path). Blocks Commit.</summary>
    Unreadable,

    /// <summary>Arguments match a known destination but the path differs and the definition does not allow that. Blocks Commit.</summary>
    Ambiguous,
}

public enum MatchConfidence { None, Exact, ArgumentsOnly }

/// <summary>One entry of the Shell's removed-destinations list as classified by the library.</summary>
public sealed record RemovedDestination(
    string? Key,
    RemovedDestinationKind Kind,
    MatchConfidence Confidence,
    bool AlreadyExcluded,
    string? ApplicationPath,
    string? Arguments);

/// <summary>What the COM calls did. This is not visual confirmation.</summary>
public enum JumpListDisplayMode
{
    /// <summary>Not applied (the call did not succeed) or not applicable.</summary>
    None,
    /// <summary>No category requested.</summary>
    TasksOnly,
    /// <summary>AppendCategory, AddUserTasks and CommitList all reported success.</summary>
    CategoryAndTasks,
    /// <summary>A category was requested but every destination was excluded, so none was appended.</summary>
    CategoryEmpty,
    /// <summary>AppendCategory returned E_ACCESSDENIED; the caller's TasksFallback was added to Tasks.</summary>
    TasksFallback,
    /// <summary>AppendCategory returned E_ACCESSDENIED and no fallback was specified; the category was omitted.</summary>
    CategorySkipped,
}

public enum JumpListFallbackReason { None, PrivacyAccessDenied }

public enum JumpListApplyStatus
{
    Success = 0,
    ValidationFailed = 1,
    /// <summary>CoCreate / SetAppID / BeginList failed. No update session exists, nothing to abort.</summary>
    BeginFailed = 2,
    TaskCreationFailed = 3,
    AddTasksFailed = 4,
    /// <summary>CommitList returned a failure. The Shell state is reported as Unknown; AbortList is deliberately not used.</summary>
    CommitFailed = 5,
    /// <summary>A pre-commit failure occurred and AbortList itself failed.</summary>
    AbortFailed = 6,
    DeleteFailed = 7,
    /// <summary>An unexpected exception left the outcome indeterminate.</summary>
    UnknownState = 8,
    Cancelled = 9,
    PublisherDisposed = 10,

    /// <summary>
    /// NOT a failure and NOT committed: new user removals were detected and AbortList was called. The caller must persist
    /// the returned Matched keys, add them to ExcludedDestinationKeys and Apply again.
    /// </summary>
    RemovedDestinationsPending = 11,

    /// <summary>The removed list could not be identified safely (unreadable or ambiguous item, or it could not be read). Nothing was committed.</summary>
    RemovedDestinationUnidentifiable = 12,

    /// <summary>AppendCategory failed with an HRESULT other than E_ACCESSDENIED; AbortList was called and nothing was committed.</summary>
    CategoryAppendFailed = 13,

    // Values above are the published 0.2.0-preview.1 numbering and are fixed explicitly; new members are appended only.
    /// <summary>The caller's <see cref="JumpListPlanner"/> threw, returned null, or returned an unusable definition. AbortList was called and nothing was committed.</summary>
    PlanFailed = 14,
}

public enum JumpListFailurePhase
{
    None,
    Validation,
    ProcessAppIdCheck,
    CreateList,
    SetAppId,
    BeginList,
    CreateTask,
    AddUserTasks,
    CommitList,
    AbortList,
    DeleteList,
    ReadRemoved,
    AppendCategory,
    Unexpected,

    /// <summary>The caller's <see cref="JumpListPlanner"/> failed (see <see cref="JumpListApplyStatus.PlanFailed"/>).</summary>
    PlanGeneration,
}

/// <summary>Which BeginList session a <see cref="JumpListPlanner"/> call belongs to.</summary>
public enum JumpListPlanPhase
{
    /// <summary>The first session: categories (if any) will be appended, then Tasks.</summary>
    Initial,

    /// <summary>
    /// The session re-opened after AppendCategory failed with E_ACCESSDENIED and the first session was aborted. No category is
    /// appended in this session; only the TasksFallback entries and ordinary entries of the returned plan are published.
    /// </summary>
    PrivacyFallbackRetry,
}

/// <summary>Information handed to a <see cref="JumpListPlanner"/> while the BeginList session is open.</summary>
public sealed record JumpListPlanContext
{
    /// <summary>
    /// The value returned by ICustomDestinationList::BeginList for THIS session (its pcMinSlots out parameter), passed through unchanged.
    /// Nothing is subtracted, clamped or defaulted (0 stays 0). It is a value reported by the Shell; it is not a guaranteed
    /// number of rows Explorer will display, which also depends on pins, Tasks, categories, display state and user settings,
    /// and it may differ between sessions (a privacy fallback retry calls BeginList again and reports its own value).
    /// </summary>
    public required uint BeginListSlots { get; init; }

    public required JumpListPlanPhase Phase { get; init; }

    /// <summary>Classified removed destinations of this session (empty when tracking is off). Pending/unidentifiable removals never reach the planner: the session is aborted before.</summary>
    public IReadOnlyList<RemovedDestination> RemovedDestinations { get; init; } = [];

    /// <summary>Keys already persisted as user-removed (from the candidate definition's tracking). The publisher applies them to category destinations, category/complete fallback lists, and the ordinary entries only when the adopted definition has <see cref="JumpListDefinition.ApplyTaskEntryExclusion"/> set.</summary>
    public IReadOnlyCollection<string> ExcludedDestinationKeys { get; init; } = [];
}

/// <summary>
/// Chooses what to publish after BeginList succeeded, from <see cref="JumpListPlanContext.BeginListSlots"/>. Invoked on the
/// Jump List STA worker while the COM session is open (once per BeginList: again on a privacy fallback retry).
/// Keep it fast and synchronous: do not block on, or call, the same publisher, and do not touch UI objects.
/// Return the definition to publish (same AppUserModelId; tracking presence must equal the candidate definition's), or null to
/// abort without committing. An exception also aborts without committing (<see cref="JumpListApplyStatus.PlanFailed"/>).
/// </summary>
public delegate JumpListDefinition? JumpListPlanner(JumpListPlanContext context);

/// <summary>What the library can claim about the Shell's stored list after the call.</summary>
public enum JumpListShellState
{
    /// <summary>No change was committed (validation/begin failure, or a pre-commit failure followed by a successful AbortList).</summary>
    Unchanged,
    /// <summary>The Shell API reported success. This is NOT visual confirmation of the taskbar.</summary>
    Applied,
    Unknown,
}

public sealed record JumpListValidationError(string Code, string Message, int? TaskIndex = null);

public sealed record JumpListError(JumpListFailurePhase Phase, int? HResult, string Message, int? TaskIndex = null)
{
    public string HResultText => HResult is { } h ? $"0x{unchecked((uint)h):X8}" : "UNKNOWN";
}

public sealed record JumpListApplyResult
{
    public required JumpListApplyStatus Status { get; init; }

    public bool Succeeded => Status == JumpListApplyStatus.Success;

    public JumpListFailurePhase FailurePhase => Error?.Phase ?? JumpListFailurePhase.None;

    /// <summary>HRESULT of the primary failure; null when not applicable or not obtainable (reported as UNKNOWN, never guessed).</summary>
    public int? HResult => Error?.HResult;

    public int RequestedTaskCount { get; init; }

    public JumpListShellState ShellState { get; init; } = JumpListShellState.Unknown;

    public JumpListError? Error { get; init; }

    /// <summary>For AbortFailed: the failure that made the abort necessary.</summary>
    public JumpListError? PrecedingError { get; init; }

    public IReadOnlyList<JumpListValidationError> ValidationErrors { get; init; } = [];

    /// <summary>Set only when Status is Success: which COM path was taken. Not visual confirmation.</summary>
    public JumpListDisplayMode EffectiveDisplayMode { get; init; }

    /// <summary>Why the category was not appended as requested (E_ACCESSDENIED); None otherwise.</summary>
    public JumpListFallbackReason FallbackReason { get; init; }

    /// <summary>Classified removed list (only when tracking was enabled and the list was read). For Pending, persist the Matched entries that are not AlreadyExcluded.</summary>
    public IReadOnlyList<RemovedDestination> RemovedDestinations { get; init; } = [];

    /// <summary>Non-fatal observations such as COM cleanup problems.</summary>
    public IReadOnlyList<string> Diagnostics { get; init; } = [];

    /// <summary>
    /// pcMinSlots of the last BeginList that succeeded (the one whose session was committed or last used); null when BeginList was
    /// never reached or failed. Same caveats as <see cref="JumpListPlanContext.BeginListSlots"/>.
    /// </summary>
    public uint? BeginListSlots { get; init; }

    /// <summary>
    /// UNRELEASED (development). The ordered Tasks (tasks and separators) the library handed to AddUserTasks in the session whose
    /// CommitList succeeded: after the adopted/re-planned definition, any privacy fallback, and the exclusion/separator
    /// normalization that applied (always for a complete fallback list; for ordinary entries only with
    /// <see cref="JumpListDefinition.ApplyTaskEntryExclusion"/>). It can be saved and rebuilt into ordinary entries with
    /// <see cref="JumpListEntry.ForKeyedTask"/>/<see cref="JumpListEntry.ForTask"/>/<see cref="JumpListEntry.Separator"/>. <c>null</c> = not determined (Status is not Success: nothing was committed, or the outcome is
    /// unknown); a non-null empty list = the commit succeeded with no Tasks. Immutable snapshot; never the requested Entries.
    /// It describes what the library committed, not what Explorer shows (see <see cref="VisuallyConfirmed"/>).
    /// </summary>
    public IReadOnlyList<JumpListEntry>? CommittedTasks { get; init; }

    public TimeSpan QueueWait { get; init; }

    public TimeSpan Elapsed { get; init; }

    /// <summary>Always false: the library cannot observe the taskbar. Whether the entries really appear needs a human check on the real Windows Shell.</summary>
    public bool VisuallyConfirmed => false;
}

public enum JumpListPublisherState
{
    Running,

    /// <summary>No new requests are accepted; an in-flight COM transaction (if any) is still finishing.</summary>
    ShuttingDown,

    /// <summary>The STA worker has exited and every COM reference has been released.</summary>
    Stopped,
}

/// <summary>Outcome of <see cref="IJumpListPublisher.ShutdownAsync"/>. A timeout is reported as such, never as success.</summary>
public sealed record JumpListShutdownResult(
    bool Completed,
    bool TimedOut,
    bool OperationWasInFlight,
    int DiscardedPendingRequests,
    TimeSpan Elapsed);

public interface IJumpListPublisher : IDisposable
{
    JumpListPublisherState State { get; }

    /// <summary>
    /// Graceful stop: rejects new requests, completes queued-but-unstarted requests as PublisherDisposed, WAITS for the
    /// in-flight COM transaction to finish and release its objects, then waits for the STA worker to exit.
    /// Never aborts a thread or interrupts COM. If the timeout elapses first, <see cref="JumpListShutdownResult.Completed"/>
    /// is false and the publisher stays in ShuttingDown; call again to keep waiting. Safe to call repeatedly and concurrently.
    /// </summary>
    Task<JumpListShutdownResult> ShutdownAsync(TimeSpan? timeout = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Replaces the Tasks category for <see cref="JumpListDefinition.AppUserModelId"/> with the given tasks in one
    /// BeginList..CommitList transaction. Requests are executed one at a time, in submission order.
    /// </summary>
    Task<JumpListApplyResult> ApplyAsync(JumpListDefinition definition, CancellationToken cancellationToken = default);

    /// <summary>
    /// Same transaction as <see cref="ApplyAsync"/>, but what is published is decided inside it, after BeginList, by
    /// <paramref name="planner"/> from the Shell-reported slot count.
    /// <paramref name="candidates"/> is the full candidate set: it supplies the AppUserModelId, the removed-destination
    /// tracking and every identity that may appear in the removed list (so include ALL destinations the planner might choose
    /// from). It is validated and, if the planner is never reached (e.g. BeginList fails), nothing from it is published.
    /// The planner's result is validated with the same rules; the candidates' tracking (excluded keys) stays authoritative.
    /// On a privacy fallback (E_ACCESSDENIED) the session is aborted, BeginList is called again and the planner is called again
    /// with the new slot count (<see cref="JumpListPlanPhase.PrivacyFallbackRetry"/>).
    /// </summary>
    Task<JumpListApplyResult> ApplyPlannedAsync(JumpListDefinition candidates, JumpListPlanner planner, CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes the whole custom Jump List of an AppUserModelID (cleanup/uninstall use only; not for group switching).
    /// </summary>
    Task<JumpListApplyResult> DeleteListAsync(string? appUserModelId, CancellationToken cancellationToken = default);
}

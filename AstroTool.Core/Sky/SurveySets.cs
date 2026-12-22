using System.Globalization;
using System.Text.Json.Serialization;

namespace AstroTool.Core.Sky;

/// <summary>
/// What counts as a structure to be measured in a survey set, written down before measuring (BAJR 2024: a "solar"
/// pattern in roundhouse doorways came from dropping the structures that did not fit). Every field is free text; an
/// empty one is "not recorded".
/// </summary>
public sealed record SurveyRules
{
    /// <summary>Site or area covered, e.g. "Ring cairns, Strathnairn, both banks of the Nairn".</summary>
    public string Area { get; init; } = "";
    /// <summary>Which structures, e.g. "every roundhouse with a surviving entrance".</summary>
    public string StructureType { get; init; } = "";
    /// <summary>What is measured as the orientation, e.g. "entrance axis, from the centre out through the door".</summary>
    public string Axis { get; init; } = "";
    /// <summary>Who measured.</summary>
    public string MeasuredBy { get; init; } = "";
    /// <summary>When the survey started (as the user writes it).</summary>
    public string DateStarted { get; init; } = "";
    /// <summary>Anything else: inclusion and exclusion criteria, how a doubtful case is decided.</summary>
    public string Criteria { get; init; } = "";

    [JsonIgnore] public bool IsBlank => new[] { Area, StructureType, Axis, MeasuredBy, DateStarted, Criteria }.All(string.IsNullOrWhiteSpace);

    /// <summary>The same rules with each field trimmed (null read from a file becomes empty).</summary>
    public SurveyRules Trimmed() => new()
    {
        Area = (Area ?? "").Trim(), StructureType = (StructureType ?? "").Trim(), Axis = (Axis ?? "").Trim(),
        MeasuredBy = (MeasuredBy ?? "").Trim(), DateStarted = (DateStarted ?? "").Trim(), Criteria = (Criteria ?? "").Trim(),
    };
}

/// <summary>One version of a set's rules and when it was written (wall clock, UTC). The first is the original.</summary>
public sealed record SurveyRulesVersion(DateTimeOffset WrittenUtc, SurveyRules Rules);

/// <summary>Something done to a set, kept for good: created, renamed, rules amended, a sightline excluded or included
/// again, closed. <see cref="Text"/> is plain English.</summary>
public sealed record SurveyEvent(DateTimeOffset Utc, string Kind, string Text);

/// <summary>
/// A survey set: a named group of field-log sightlines, its inclusion rules written down first, every structure kept.
/// Sightlines are tied to it by their <see cref="SurveyMembership"/>. A closed set is read-only (it can still be
/// exported and described).
/// </summary>
public sealed record SurveySet
{
    public string Id { get; init; } = "";
    public string Name { get; init; } = "";
    public DateTimeOffset CreatedUtc { get; init; }
    /// <summary>Every version of the rules, oldest first; never empty for a set made by <see cref="SurveySets.Create"/>.</summary>
    public IReadOnlyList<SurveyRulesVersion> Rules { get; init; } = Array.Empty<SurveyRulesVersion>();
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public DateTimeOffset? ClosedUtc { get; init; }
    public IReadOnlyList<SurveyEvent> Events { get; init; } = Array.Empty<SurveyEvent>();

    [JsonIgnore] public bool IsClosed => ClosedUtc is not null;
    /// <summary>The rules now in force (the latest version), or blank rules.</summary>
    [JsonIgnore] public SurveyRules Current => Rules.Count > 0 ? Rules[^1].Rules : new SurveyRules();
}

/// <summary>A sightline's place in a survey set: which set, when it joined (wall clock, UTC), and, if it was
/// excluded later, why and when.</summary>
public sealed record SurveyMembership
{
    public string SetId { get; init; } = "";
    public DateTimeOffset JoinedUtc { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public SurveyExclusion? Excluded { get; init; }
}

/// <summary>Why a sightline was excluded from its set's analysis, and when. It stays in the set.</summary>
public sealed record SurveyExclusion(string Reason, DateTimeOffset Utc);

/// <summary>The saved survey sets and which one new sightlines join (null: none).</summary>
public sealed record SurveyBook
{
    public IReadOnlyList<SurveySet> Sets { get; init; } = Array.Empty<SurveySet>();
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? ActiveId { get; init; }
}

/// <summary>A set with its sightlines from the log, in log order: all of them, those analysed and those excluded.</summary>
public sealed record SurveySetView(SurveySet Set, IReadOnlyList<Measurement> Members, IReadOnlyList<Measurement> Included,
    IReadOnlyList<Measurement> Excluded)
{
    /// <summary>When the first sightline joined (wall clock), or null when there is none.</summary>
    public DateTimeOffset? FirstJoinedUtc => Members.Count == 0 ? null : Members.Min(m => m.Survey!.JoinedUtc);
}

/// <summary>
/// Survey sets: creating, renaming, amending, closing; sightlines joining; exclusion with a stated reason (never a
/// deletion); the counts and the text the curvigram and the methods paragraph give. Pure functions: the app's
/// MeasurementStore saves the results.
/// </summary>
public static class SurveySets
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>A new open set, its rules the first version, written now.</summary>
    public static SurveySet Create(string name, SurveyRules rules, DateTimeOffset nowUtc, string? id = null)
    {
        name = (name ?? "").Trim();
        if (name.Length == 0) name = "Survey set " + nowUtc.ToString("yyyy-MM-dd", Inv);
        return new SurveySet
        {
            Id = id ?? Guid.NewGuid().ToString("N"),
            Name = name,
            CreatedUtc = nowUtc,
            Rules = new[] { new SurveyRulesVersion(nowUtc, rules.Trimmed()) },
            Events = new[] { new SurveyEvent(nowUtc, "created", $"Created \"{name}\" with its rules") },
        };
    }

    /// <summary>The set renamed (the old name kept in its events); null with the reason when it cannot be.</summary>
    public static SurveySet? Rename(SurveySet set, string name, DateTimeOffset nowUtc, out string? why)
    {
        name = (name ?? "").Trim();
        if (set.IsClosed) { why = "The set is closed: it can be exported but not changed."; return null; }
        if (name.Length == 0) { why = "Give the set a name."; return null; }
        why = null;
        if (name == set.Name) return set;
        return set with { Name = name, Events = Append(set.Events, new SurveyEvent(nowUtc, "renamed", $"Renamed from \"{set.Name}\" to \"{name}\"")) };
    }

    /// <summary>A new version of the rules, added after the others (earlier versions are kept, and the methods
    /// paragraph says when each was written); null with the reason when it cannot be.</summary>
    public static SurveySet? Amend(SurveySet set, SurveyRules rules, int membersSoFar, DateTimeOffset nowUtc, out string? why)
    {
        if (set.IsClosed) { why = "The set is closed: it can be exported but not changed."; return null; }
        why = null;
        rules = rules.Trimmed();
        if (rules == set.Current) return set;
        return set with
        {
            Rules = Append(set.Rules, new SurveyRulesVersion(nowUtc, rules)),
            Events = Append(set.Events, new SurveyEvent(nowUtc, "rules", $"Rules amended after {Count(membersSoFar, "sightline")}")),
        };
    }

    /// <summary>The set closed: read-only from now on.</summary>
    public static SurveySet Close(SurveySet set, DateTimeOffset nowUtc) => set.IsClosed ? set
        : set with { ClosedUtc = nowUtc, Events = Append(set.Events, new SurveyEvent(nowUtc, "closed", "Closed")) };

    /// <summary>A new sightline joins the active set (if there is one and it is open); one already in a set is left as
    /// it is.</summary>
    public static Measurement Join(Measurement m, SurveySet? active, DateTimeOffset nowUtc) =>
        m.Survey is null && active is { IsClosed: false } s ? m with { Survey = new SurveyMembership { SetId = s.Id, JoinedUtc = nowUtc } } : m;

    /// <summary>A sightline as an import brings it in: not in any set here (a set's rules and timing belong to the log
    /// that measured it).</summary>
    public static Measurement ForImport(Measurement m) => m.Survey is null ? m : m with { Survey = null };

    /// <summary>
    /// Exclude a member from the set's analysis with a stated reason. It stays in the set (counted, listed and exported
    /// as excluded) and the event is kept. Null with the reason when it cannot be: no reason given, a closed set, not a
    /// member, already excluded.
    /// </summary>
    public static (SurveySet Set, Measurement Measurement)? Exclude(SurveySet set, Measurement m, string reason, DateTimeOffset nowUtc, out string? why)
    {
        reason = (reason ?? "").Trim();
        if (m.Survey?.SetId != set.Id) { why = "That sightline is not in this set."; return null; }
        if (set.IsClosed) { why = "The set is closed: it can be exported but not changed."; return null; }
        if (m.Survey.Excluded is not null) { why = "That sightline is already excluded."; return null; }
        if (reason.Length == 0) { why = "Say why it is excluded: the reason is reported with the results."; return null; }
        why = null;
        var em = m with { Survey = m.Survey with { Excluded = new SurveyExclusion(reason, nowUtc) } };
        return (set with { Events = Append(set.Events, new SurveyEvent(nowUtc, "excluded", $"Excluded {Label(m)}: {reason}")) }, em);
    }

    /// <summary>Take an exclusion back. The set's events keep both the exclusion and its reversal.</summary>
    public static (SurveySet Set, Measurement Measurement)? Include(SurveySet set, Measurement m, DateTimeOffset nowUtc, out string? why)
    {
        if (m.Survey?.SetId != set.Id) { why = "That sightline is not in this set."; return null; }
        if (set.IsClosed) { why = "The set is closed: it can be exported but not changed."; return null; }
        if (m.Survey.Excluded is not { } ex) { why = "That sightline is not excluded."; return null; }
        why = null;
        var im = m with { Survey = m.Survey with { Excluded = null } };
        return (set with { Events = Append(set.Events, new SurveyEvent(nowUtc, "included", $"Included {Label(m)} again (it had been excluded: {ex.Reason})")) }, im);
    }

    /// <summary>The set's sightlines from <paramref name="log"/>, in log order.</summary>
    public static SurveySetView View(SurveySet set, IEnumerable<Measurement> log)
    {
        var members = log.Where(m => m.Survey?.SetId == set.Id).ToList();
        return new SurveySetView(set, members, members.Where(m => m.Survey!.Excluded is null).ToList(),
            members.Where(m => m.Survey!.Excluded is not null).ToList());
    }

    /// <summary>Excluded counts by reason, most frequent first (ties in the order first excluded).</summary>
    public static IReadOnlyList<(string Reason, int Count)> Reasons(SurveySetView v) => v.Excluded
        .GroupBy(m => m.Survey!.Excluded!.Reason, StringComparer.Ordinal)
        .Select(g => (Reason: g.Key, Count: g.Count(), First: g.Min(m => m.Survey!.Excluded!.Utc)))
        .OrderByDescending(x => x.Count).ThenBy(x => x.First)
        .Select(x => (x.Reason, x.Count)).ToList();

    /// <summary>"12 measured, 2 excluded (collapsed entrance; modern wall ×2)" or "12 measured, none excluded".</summary>
    public static string CountLine(SurveySetView v)
    {
        string head = $"{v.Members.Count.ToString(Inv)} measured, ";
        if (v.Excluded.Count == 0) return head + "none excluded";
        return head + $"{v.Excluded.Count.ToString(Inv)} excluded (" + string.Join("; ", Reasons(v).Select(r => r.Count == 1 ? r.Reason : $"{r.Reason} ×{r.Count}")) + ")";
    }

    /// <summary>The line the random-orientation test's result carries: what it was run on and what was left out.</summary>
    public static string TestCaption(SurveySetView v) =>
        $"Tested on the {Count(v.Included.Count, "included sightline")} of survey set \"{v.Set.Name}\": {CountLine(v)}"
        + (v.Excluded.Count == 0 ? "." : $"; the {Count(v.Excluded.Count, "excluded sightline")} {(v.Excluded.Count == 1 ? "is" : "are")} not in the test.");

    /// <summary>How many times an exclusion was taken back.</summary>
    public static int Reversals(SurveySet set) => set.Events.Count(e => e.Kind == "included");

    /// <summary>A sightline's short label for events: "az 112.50°, δ −12.30° (Hut 4)".</summary>
    public static string Label(Measurement m)
    {
        string note = (m.Note ?? "").Trim();
        if (note.Length > 40) note = note[..40] + "…";
        return $"az {m.AzimuthDeg.ToString("F2", Inv)}°, δ {Signed(m.DeclinationDeg)}°" + (note.Length > 0 ? $" ({note})" : "");
    }

    /// <summary>Wall-clock time as "2026-12-17 09:14 UTC".</summary>
    public static string Utc(DateTimeOffset t) => t.ToUniversalTime().ToString("yyyy-MM-dd HH:mm", Inv) + " UTC";

    /// <summary>The rules as one line of text: "area: …; structures: …; axis: …; measured by: …; survey started: …;
    /// criteria: …", each empty field "not recorded".</summary>
    public static string RulesText(SurveyRules r)
    {
        static string V(string? s) => string.IsNullOrWhiteSpace(s) ? "not recorded" : s.Trim();
        return $"area: {V(r.Area)}; structures: {V(r.StructureType)}; axis: {V(r.Axis)}; measured by: {V(r.MeasuredBy)}; survey started: {V(r.DateStarted)}; criteria: {V(r.Criteria)}";
    }

    private static string Signed(double x) => (x < 0 ? "−" : "+") + Math.Abs(x).ToString("F2", Inv);
    internal static string Count(int k, string what) => k.ToString(Inv) + " " + what + (k == 1 ? "" : "s");
    private static IReadOnlyList<T> Append<T>(IReadOnlyList<T> list, T item) { var l = new List<T>(list) { item }; return l; }
}

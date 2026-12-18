using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace AstroTool.Core.Sky;

/// <summary>
/// A survey set as CSV or GeoJSON: the field log's own formats (<see cref="Measurements.ToCsv(IEnumerable{Measurement})"/>,
/// <see cref="FieldData.ToGeoJson"/>) for every member, excluded ones too, with the set's name, rules and each
/// sightline's included/excluded state added after the existing columns and properties, so readers of the older files
/// keep theirs.
/// </summary>
public static class SurveySetExport
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>The CSV columns added after the field log's (in this order).</summary>
    public static readonly string[] CsvColumns =
    {
        "survey_set", "survey_rules", "survey_rules_written_utc", "survey_rules_versions", "survey_set_closed_utc",
        "joined_utc", "included", "exclusion_reason", "excluded_utc",
    };

    private static string Iso(DateTimeOffset t) => t.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", Inv);

    /// <summary>Every member, in log order: the field log's CSV then <see cref="CsvColumns"/> ("yes"/"no" in
    /// <c>included</c>; the reason and time only for excluded ones).</summary>
    public static string ToCsv(SurveySetView v) => ToCsv(v, photoColumns: false);

    /// <summary>As <see cref="ToCsv(SurveySetView)"/>; with <paramref name="photoColumns"/>, the photo columns of a
    /// bundle (<see cref="SightlinePhotos.CsvColumns"/>) after all the others.</summary>
    public static string ToCsv(SurveySetView v, bool photoColumns)
    {
        var set = v.Set;
        string rules = SurveySets.RulesText(set.Current);
        string written = set.Rules.Count > 0 ? Iso(set.Rules[^1].WrittenUtc) : "";
        string versions = set.Rules.Count.ToString(Inv);
        string closed = set.ClosedUtc is { } c ? Iso(c) : "";
        var columns = photoColumns ? CsvColumns.Concat(SightlinePhotos.CsvColumns).ToArray() : CsvColumns;
        return Measurements.ToCsv(v.Members, columns, m =>
        {
            var s = m.Survey!;
            var cells = new[]
            {
                set.Name, rules, written, versions, closed, Iso(s.JoinedUtc),
                s.Excluded is null ? "yes" : "no", s.Excluded?.Reason ?? "", s.Excluded is { } e ? Iso(e.Utc) : "",
            };
            return photoColumns ? cells.Concat(SightlinePhotos.CsvCells(m)) : cells;
        });
    }

    private static readonly JsonSerializerOptions Out = new()
    {
        WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>
    /// The field log's GeoJSON of every member, with <c>astrotool.surveySet</c> (name, every version of the rules with
    /// when it was written, created, closed, counts, exclusions by reason, the set's events) and on each sightline
    /// <c>surveySet</c>, <c>included</c>, <c>exclusionReason</c>, <c>excludedUtc</c>, <c>joinedUtc</c> after its other
    /// properties. Imports back as ordinary sightlines (the saved record is unchanged).
    /// </summary>
    public static string ToGeoJson(SurveySetView v, FieldSite? site, double lineLengthM, DateTimeOffset? exportedUtc = null)
    {
        var set = v.Set;
        var root = JsonNode.Parse(FieldData.ToGeoJson(site, v.Members, lineLengthM, exportedUtc))!.AsObject();

        var rules = new JsonArray();
        foreach (var r in set.Rules)
            rules.Add(new JsonObject
            {
                ["writtenUtc"] = Iso(r.WrittenUtc),
                ["area"] = r.Rules.Area, ["structureType"] = r.Rules.StructureType, ["axis"] = r.Rules.Axis,
                ["measuredBy"] = r.Rules.MeasuredBy, ["dateStarted"] = r.Rules.DateStarted, ["criteria"] = r.Rules.Criteria,
                ["text"] = SurveySets.RulesText(r.Rules),
            });
        var reasons = new JsonArray();
        foreach (var (reason, count) in SurveySets.Reasons(v)) reasons.Add(new JsonObject { ["reason"] = reason, ["count"] = count });
        var events = new JsonArray();
        foreach (var e in set.Events) events.Add(new JsonObject { ["utc"] = Iso(e.Utc), ["kind"] = e.Kind, ["text"] = e.Text });
        root["astrotool"]!.AsObject()["surveySet"] = new JsonObject
        {
            ["id"] = set.Id,
            ["name"] = set.Name,
            ["createdUtc"] = Iso(set.CreatedUtc),
            ["closedUtc"] = set.ClosedUtc is { } c ? Iso(c) : null,
            ["firstSightlineUtc"] = v.FirstJoinedUtc is { } first ? Iso(first) : null,
            ["rules"] = rules,
            ["measured"] = v.Members.Count,
            ["included"] = v.Included.Count,
            ["excluded"] = v.Excluded.Count,
            ["exclusions"] = reasons,
            ["summary"] = SurveySets.CountLine(v),
            ["events"] = events,
        };

        // Sightline features are written in member order after the optional site feature.
        int k = 0;
        foreach (var f in root["features"]!.AsArray())
        {
            var p = f!["properties"]!.AsObject();
            if ((string?)p["kind"] != "sightline") continue;
            var s = v.Members[k++].Survey!;
            p["surveySet"] = set.Name;
            p["included"] = s.Excluded is null;
            p["exclusionReason"] = s.Excluded?.Reason;
            p["excludedUtc"] = s.Excluded is { } e ? Iso(e.Utc) : null;
            p["joinedUtc"] = Iso(s.JoinedUtc);
        }
        return root.ToJsonString(Out);
    }
}

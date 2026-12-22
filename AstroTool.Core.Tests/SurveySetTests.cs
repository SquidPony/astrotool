using System.Text.Json;
using Xunit;
using AstroTool.Core.Sky;
using AstroTool.Services;

namespace AstroTool.Core.Tests;

/// <summary>
/// Survey sets (2026-12-17): rules written before measuring, every structure kept, exclusions only with a reason and
/// always counted; old field logs load unchanged; the curvigram, the methods paragraph and the exports report the set
/// honestly. The store tests run on the app's real MeasurementStore over the in-memory Preferences stand-in.
/// </summary>
[Collection(FieldLogStoreCollection.Name)]
public class SurveySetTests
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);
    private static readonly GeoLocation Site = new(52.0, -1.5, 100);
    private static readonly DateTimeOffset T0 = new(2026, 6, 20, 8, 0, 0, TimeSpan.Zero);

    // A field log as saved before survey sets (and before methods and the atmosphere).
    private const string OldLog = """
        [{"ut":9473.25,"latitudeDeg":58.197,"longitudeDeg":-6.745,"heightM":40,"site":"Callanish",
          "azimuthDeg":180.5,"apparentAltitudeDeg":0.62,"azimuthErrDeg":0.5,"altitudeErrDeg":0.1,
          "declinationDeg":-31.25,"declinationMinDeg":-31.5,"declinationMaxDeg":-31,"source":"compass","note":"east stone"}]
        """;

    private static Measurement M(double az, string note = "", double ut = 9473.25) =>
        Measurements.Reduce(new SkyTime(ut), Site, "Hut circle", az, 0.5, 1.0, 0.25, "manual", note);

    /// <summary>A store on fresh saved data; <paramref name="log"/> and <paramref name="sets"/> are the saved JSON (null: none).</summary>
    private static MeasurementStore Store(string? log = null, string? sets = null, Func<DateTimeOffset>? clock = null)
    {
        Preferences.Default.Set<string?>("measurements.v1", log);
        Preferences.Default.Set<string?>("surveysets.v1", sets);
        var s = new MeasurementStore();
        if (clock != null) s.Clock = clock;
        return s;
    }

    private static Func<DateTimeOffset> Ticking(DateTimeOffset start, TimeSpan step)
    {
        var t = start - step;
        return () => t += step;
    }

    private static SurveyRules Rules => new()
    {
        Area = "Upper valley", StructureType = "every roundhouse with a surviving entrance",
        Axis = "centre out through the entrance", MeasuredBy = "", DateStarted = "2026-06-20", Criteria = "doubtful entrances kept and noted",
    };

    // ------------------------------------------------------------------ storage

    [Fact]
    public void Old_log_loads_unchanged_with_no_sets_and_saves_without_survey_fields()
    {
        var list = JsonSerializer.Deserialize<List<Measurement>>(OldLog, Web)!;
        Assert.Null(list[0].Survey);
        string again = JsonSerializer.Serialize(list, Web);
        Assert.DoesNotContain("survey", again, StringComparison.OrdinalIgnoreCase);

        lock (Preferences.Default)
        {
            var s = Store(OldLog);
            Assert.Single(s.Items);
            Assert.Equal(list[0], s.Items[0]);
            Assert.Empty(s.Sets);
            Assert.Null(s.Active);
            s.Add(M(90));
            Assert.Null(s.Items[1].Survey);
            // The saved log is still readable by the old shape: no survey key anywhere.
            Assert.DoesNotContain("survey", Preferences.Default.Get<string?>("measurements.v1", null)!, StringComparison.OrdinalIgnoreCase);
            Assert.True(s.Remove(s.Items[0]));
        }
    }

    [Fact]
    public void Sets_memberships_and_exclusions_round_trip_through_saving()
    {
        lock (Preferences.Default)
        {
            var s = Store(clock: Ticking(T0, TimeSpan.FromMinutes(10)));
            var set = s.CreateSet("Valley huts", Rules);
            s.Add(M(90, "Hut 1"));
            s.Add(M(135, "Hut 2"));
            Assert.Null(s.Exclude(s.Items[1], "entrance robbed out"));
            Assert.Null(s.AmendRules(set.Id, Rules with { MeasuredBy = "R. H." }));

            var back = new MeasurementStore();
            Assert.Equal(2, back.Items.Count);
            var bs = Assert.Single(back.Sets);
            Assert.Equal(set.Id, bs.Id);
            Assert.Equal("Valley huts", bs.Name);
            Assert.Equal(T0, bs.CreatedUtc);
            Assert.Equal(2, bs.Rules.Count);
            Assert.Equal(Rules.Trimmed(), bs.Rules[0].Rules);
            Assert.Equal("R. H.", bs.Current.MeasuredBy);
            Assert.Equal(new[] { "created", "excluded", "rules" }, bs.Events.Select(e => e.Kind));
            Assert.Equal(set.Id, back.Active?.Id);
            Assert.Equal(set.Id, back.Items[0].Survey!.SetId);
            Assert.Equal(T0 + TimeSpan.FromMinutes(10), back.Items[0].Survey!.JoinedUtc);
            Assert.Null(back.Items[0].Survey!.Excluded);
            Assert.Equal("entrance robbed out", back.Items[1].Survey!.Excluded!.Reason);
            Assert.Equal(s.Items[1], back.Items[1]); // records compare by value: the whole sightline is kept
        }
    }

    // ------------------------------------------------------------------ joining

    [Fact]
    public void New_sightlines_join_the_active_open_set_only()
    {
        lock (Preferences.Default)
        {
            var s = Store(clock: Ticking(T0, TimeSpan.FromMinutes(1)));
            s.Add(M(10));                                   // no set yet
            var a = s.CreateSet("A", Rules);
            s.Add(M(20));                                   // joins A
            Assert.True(s.SetActive(null));
            s.Add(M(30));                                   // paused: joins nothing
            var b = s.CreateSet("B", new SurveyRules());
            s.Add(M(40));                                   // joins B (the new set is active)
            Assert.True(s.SetActive(a.Id));
            Assert.Null(s.CloseSet(a.Id));
            Assert.Null(s.Active);                          // closing the active set leaves none active
            Assert.False(s.SetActive(a.Id));                // a closed set cannot be made active
            s.Add(M(50));

            Assert.Equal(new string?[] { null, a.Id, null, b.Id, null }, s.Items.Select(m => m.Survey?.SetId));
            Assert.Single(s.View(s.Set(a.Id)!).Members);
            Assert.Single(s.View(s.Set(b.Id)!).Members);
        }
    }

    [Fact]
    public void Imported_sightlines_join_no_set()
    {
        lock (Preferences.Default)
        {
            var s = Store(clock: Ticking(T0, TimeSpan.FromMinutes(1)));
            var set = s.CreateSet("A", Rules);
            var foreign = M(77, ut: 9000) with { Survey = new SurveyMembership { SetId = "elsewhere", JoinedUtc = T0 } };
            var mine = M(88, ut: 9001) with { Survey = new SurveyMembership { SetId = set.Id, JoinedUtc = T0 } };
            var plan = s.Merge(new[] { foreign, mine });
            Assert.Equal(2, plan.ToAdd.Count);
            Assert.All(s.Items, m => Assert.Null(m.Survey));
            Assert.Empty(s.View(set).Members);
        }
    }

    // ------------------------------------------------------------------ exclusions

    [Fact]
    public void Exclusion_needs_a_reason_and_keeps_the_sightline_counted()
    {
        lock (Preferences.Default)
        {
            var s = Store(clock: Ticking(T0, TimeSpan.FromMinutes(1)));
            var set = s.CreateSet("Huts", Rules);
            for (int i = 0; i < 4; i++) s.Add(M(60 + 30 * i, $"Hut {i + 1}"));
            s.Add(M(5));
            Assert.NotNull(s.Exclude(s.Items[0], "   "));                     // no reason: refused
            Assert.Null(s.Items[0].Survey!.Excluded);
            Assert.Null(s.Exclude(s.Items[0], "  entrance robbed out "));
            Assert.Null(s.Exclude(s.Items[2], "modern wall"));
            Assert.Null(s.Exclude(s.Items[3], "modern wall"));
            Assert.NotNull(s.Exclude(s.Items[3], "again"));                    // already excluded

            var v = s.View(s.Set(set.Id)!);
            Assert.Equal(5, v.Members.Count);
            Assert.Equal(2, v.Included.Count);
            Assert.Equal(3, v.Excluded.Count);
            Assert.Equal("entrance robbed out", v.Excluded[0].Survey!.Excluded!.Reason);
            Assert.Equal("5 measured, 3 excluded (modern wall ×2; entrance robbed out)", SurveySets.CountLine(v));

            // Members are never deleted, not even by Clear; exclusions can be taken back and both events stay.
            Assert.False(s.Remove(s.Items[0]));
            s.SetActive(null);
            s.Add(M(300));
            Assert.Equal(1, s.Clear());
            Assert.Equal(5, s.Items.Count);
            Assert.Null(s.Include(s.Items[2]));
            var after = s.View(s.Set(set.Id)!);
            Assert.Equal(2, after.Excluded.Count);
            Assert.Equal(1, SurveySets.Reversals(after.Set));
            Assert.Equal(new[] { "created", "excluded", "excluded", "excluded", "included" }, after.Set.Events.Select(e => e.Kind));
            Assert.Contains("modern wall", after.Set.Events[^1].Text);
        }
    }

    [Fact]
    public void A_closed_set_is_read_only()
    {
        lock (Preferences.Default)
        {
            var s = Store(clock: Ticking(T0, TimeSpan.FromMinutes(1)));
            var set = s.CreateSet("Huts", Rules);
            s.Add(M(90));
            s.Add(M(120));
            Assert.Null(s.Exclude(s.Items[1], "collapsed"));
            Assert.Null(s.CloseSet(set.Id));
            Assert.NotNull(s.Exclude(s.Items[0], "late doubt"));
            Assert.NotNull(s.Include(s.Items[1]));
            Assert.NotNull(s.RenameSet(set.Id, "Other"));
            Assert.NotNull(s.AmendRules(set.Id, new SurveyRules { Area = "changed" }));
            Assert.False(s.Replace(s.Items[0], s.Items[0] with { Note = "edited" }));
            Assert.False(s.Remove(s.Items[0]));
            Assert.Equal("Huts", s.Set(set.Id)!.Name);
            Assert.Equal("", s.Items[0].Note);
            Assert.NotNull(s.Set(set.Id)!.ClosedUtc);
        }
    }

    [Fact]
    public void Editing_a_member_keeps_its_membership()
    {
        lock (Preferences.Default)
        {
            var s = Store(clock: Ticking(T0, TimeSpan.FromMinutes(1)));
            s.CreateSet("Huts", Rules);
            s.Add(M(90));
            var original = s.Items[0];
            Assert.True(s.Replace(original, Measurements.WithErrors(original, 2, 1) with { Note = "edited", Survey = null }));
            Assert.Equal(original.Survey, s.Items[0].Survey);
            Assert.Equal("edited", s.Items[0].Note);
        }
    }

    // ------------------------------------------------------------------ pure rules

    [Fact]
    public void Rename_and_amend_keep_the_history()
    {
        var set = SurveySets.Create("  ", Rules, T0, "id1");
        Assert.Equal("Survey set 2026-06-20", set.Name);
        var renamed = SurveySets.Rename(set, "Huts", T0.AddHours(1), out var why)!;
        Assert.Null(why);
        Assert.Contains("Survey set 2026-06-20", renamed.Events[^1].Text);
        Assert.Null(SurveySets.Rename(renamed, " ", T0, out why));
        Assert.NotNull(why);
        Assert.Same(renamed, SurveySets.Amend(renamed, Rules, 0, T0, out _)); // unchanged rules: no new version
        var amended = SurveySets.Amend(renamed, Rules with { Axis = "door jambs" }, 3, T0.AddDays(1), out _)!;
        Assert.Equal(2, amended.Rules.Count);
        Assert.Equal("centre out through the entrance", amended.Rules[0].Rules.Axis);
        Assert.Contains("after 3 sightlines", amended.Events[^1].Text);
    }

    // ------------------------------------------------------------------ curvigram

    private static SurveySetView ViewOf(int n, params (int Index, string Reason)[] excluded)
    {
        var set = SurveySets.Create("Valley huts", Rules, T0, "set1");
        var log = new List<Measurement> { M(200, "not in the set") };
        for (int i = 0; i < n; i++) log.Add(SurveySets.Join(M(40 + 23 * i, $"Hut {i + 1}"), set, T0.AddHours(2 + i)));
        foreach (var (k, reason) in excluded)
        {
            var r = SurveySets.Exclude(set, log[k + 1], reason, T0.AddDays(1), out _)!.Value;
            set = r.Set;
            log[k + 1] = r.Measurement;
        }
        return SurveySets.View(set, log);
    }

    [Fact]
    public void Curvigram_takes_the_included_members_and_says_what_was_left_out()
    {
        var v = ViewOf(6, (1, "entrance robbed out"), (4, "modern wall"));
        var inputs = Curvigram.FromSurveySet(v, m => m.Note);
        Assert.Equal(new[] { "Hut 1", "Hut 3", "Hut 4", "Hut 6" }, inputs.Select(i => i.Name));
        var curve = Curvigram.Curve(inputs);
        Assert.Equal(4, curve.Reduced.Count);
        Assert.Equal(v.Included[0].DeclinationDeg, curve.Reduced[0].DeclinationDeg, 9);
        Assert.Equal(v.Included[0].AzimuthErrDeg, inputs[0].AzimuthSigmaDeg);

        string caption = SurveySets.TestCaption(v);
        Assert.Equal("Tested on the 4 included sightlines of survey set \"Valley huts\": 6 measured, 2 excluded (entrance robbed out; modern wall); the 2 excluded sightlines are not in the test.", caption);
        Assert.Equal("Tested on the 3 included sightlines of survey set \"Valley huts\": 3 measured, none excluded.", SurveySets.TestCaption(ViewOf(3)));
    }

    // ------------------------------------------------------------------ methods paragraph

    [Fact]
    public void Paragraph_states_rules_timing_counts_and_reasons_without_inventing()
    {
        var v = ViewOf(4, (2, "entrance robbed out"));
        string p = MethodsParagraph.Write(v, "1.24.0", DeltaTModel.StephensonMorrisonHohenkerk);
        Assert.StartsWith("The structures were recorded as the survey set \"Valley huts\", whose inclusion rules were written down in AstroTool on 2026-06-20 08:00 UTC, 2 h 0 min before the first sightline was recorded (2026-06-20 10:00 UTC): ", p);
        Assert.Contains("area: Upper valley; structures: every roundhouse with a surviving entrance; axis: centre out through the entrance; measured by: not recorded; survey started: 2026-06-20; criteria: doubtful entrances kept and noted.", p);
        Assert.Contains("Of the 4 sightlines measured, 1 was excluded from the analysis after measurement, each with a stated reason: \"entrance robbed out\"; the analysis uses the remaining 3", p);
        Assert.Contains("4 sightlines were recorded", p); // the ordinary paragraph covers every member, excluded ones too
        Assert.EndsWith("The set was still open when this paragraph was written.", p);
        Assert.DoesNotContain("amended", p);
        Assert.DoesNotContain("taken back", p);
    }

    [Fact]
    public void Paragraph_reports_amendments_reversals_closing_and_rules_written_late()
    {
        var set = SurveySets.Create("Late", new SurveyRules(), T0.AddDays(3), "s2");
        var log = new List<Measurement>
        {
            M(90) with { Survey = new SurveyMembership { SetId = "s2", JoinedUtc = T0 } },
            M(100) with { Survey = new SurveyMembership { SetId = "s2", JoinedUtc = T0.AddDays(4) } },
        };
        set = SurveySets.Amend(set, new SurveyRules { Axis = "long axis" }, 1, T0.AddDays(3.5), out _)!;
        var ex = SurveySets.Exclude(set, log[0], "doubtful", T0.AddDays(5), out _)!.Value;
        var inc = SurveySets.Include(ex.Set, ex.Measurement, T0.AddDays(5.1), out _)!.Value;
        log[0] = inc.Measurement;
        set = SurveySets.Close(inc.Set, T0.AddDays(6));
        string p = MethodsParagraph.Write(SurveySets.View(set, log), null, DeltaTModel.EspenakMeeus);
        Assert.Contains("written down in AstroTool on 2026-06-23 08:00 UTC, 3 days after the first sightline was recorded (2026-06-20 08:00 UTC): area: not recorded; structures: not recorded; axis: not recorded; measured by: not recorded; survey started: not recorded; criteria: not recorded.", p);
        Assert.Contains("The rules were amended once, on 2026-06-23 20:00 UTC (after one sightline); as last amended they read: area: not recorded; structures: not recorded; axis: long axis;", p);
        Assert.Contains("none of the 2 sightlines was excluded", p);
        Assert.Contains("One exclusion was later taken back", p);
        Assert.EndsWith("The set was closed on 2026-06-26 08:00 UTC.", p);
    }

    [Fact]
    public void Paragraph_does_not_double_the_full_stop_after_rules_that_end_in_one()
    {
        // QA 2026-12-18: criteria typed as a sentence read "…at least 3 m..".
        var set = SurveySets.Create("Stops", new SurveyRules { Criteria = "Passages of at least 3 m." }, T0, "st");
        set = SurveySets.Amend(set, new SurveyRules { Criteria = "Passages of at least 2 m." }, 0, T0.AddDays(1), out _)!;
        string p = MethodsParagraph.Write(SurveySets.View(set, new[] { M(90) }), "1", DeltaTModel.EspenakMeeus);
        Assert.Contains("criteria: Passages of at least 3 m. ", p);
        Assert.Contains("criteria: Passages of at least 2 m. ", p);
        Assert.DoesNotContain("m..", p);
    }

    [Fact]
    public void Paragraph_for_an_empty_set()
    {
        var set = SurveySets.Create("Empty", Rules, T0, "e");
        string p = MethodsParagraph.Write(SurveySets.View(set, new[] { M(90) }), "1", DeltaTModel.EspenakMeeus);
        Assert.Contains("no sightline had been recorded in the set when this paragraph was written", p);
        Assert.Contains("No sightline has been recorded in the set.", p);
        Assert.DoesNotContain("were recorded at", p);
    }

    // ------------------------------------------------------------------ export

    [Fact]
    public void Csv_adds_the_set_columns_after_the_field_log_columns()
    {
        var v = ViewOf(3, (1, "modern wall, rebuilt"));
        var rows = SurveySetExport.ToCsv(v).Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(l => l.TrimEnd('\r')).ToArray();
        // The set's columns follow the field log's; only the two points' numbers (review 2 #7) come after them.
        string points = "," + string.Join(",", SightlineMethods.CsvPointColumns), none = new string(',', SightlineMethods.CsvPointColumns.Length);
        string logHeader = Measurements.ToCsv(Array.Empty<Measurement>()).TrimEnd('\r', '\n')[..^points.Length];
        Assert.Equal(logHeader + "," + string.Join(",", SurveySetExport.CsvColumns) + points, rows[0]);
        Assert.Equal("survey_set,survey_rules,survey_rules_written_utc,survey_rules_versions,survey_set_closed_utc,joined_utc,included,exclusion_reason,excluded_utc",
            string.Join(",", SurveySetExport.CsvColumns));
        Assert.Equal(4, rows.Length); // the 3 members, the excluded one too; not the sightline outside the set
        string rules = SurveySets.RulesText(Rules); // no comma in it, so not quoted
        Assert.EndsWith($",Valley huts,{rules},2026-06-20T08:00:00Z,1,,2026-06-20T10:00:00Z,yes,," + none, rows[1]);
        Assert.EndsWith($",Valley huts,{rules},2026-06-20T08:00:00Z,1,,2026-06-20T11:00:00Z,no,\"modern wall, rebuilt\",2026-06-21T08:00:00Z" + none, rows[2]);
        // Each row starts with the field log's own cells for that sightline.
        var plain = Measurements.ToCsv(new[] { v.Members[0] }).Split('\n')[1].TrimEnd('\r');
        Assert.StartsWith(plain[..^none.Length] + ",", rows[1]);
    }

    [Fact]
    public void GeoJson_carries_the_set_and_each_sightlines_state_and_imports_back()
    {
        var v = ViewOf(3, (2, "collapsed"));
        string json = SurveySetExport.ToGeoJson(v, new FieldSite("Valley", 52, -1.5, 100), 1000, T0);
        using var doc = JsonDocument.Parse(json);
        var meta = doc.RootElement.GetProperty("astrotool");
        Assert.Equal(FieldData.Format, meta.GetProperty("format").GetString());
        Assert.Equal(3, meta.GetProperty("sightlines").GetInt32());
        var ss = meta.GetProperty("surveySet");
        Assert.Equal("Valley huts", ss.GetProperty("name").GetString());
        Assert.Equal(3, ss.GetProperty("measured").GetInt32());
        Assert.Equal(2, ss.GetProperty("included").GetInt32());
        Assert.Equal(1, ss.GetProperty("excluded").GetInt32());
        Assert.Equal("2026-06-20T08:00:00Z", ss.GetProperty("rules")[0].GetProperty("writtenUtc").GetString());
        Assert.Equal("every roundhouse with a surviving entrance", ss.GetProperty("rules")[0].GetProperty("structureType").GetString());
        Assert.Equal("collapsed", ss.GetProperty("exclusions")[0].GetProperty("reason").GetString());
        Assert.Equal("2026-06-20T10:00:00Z", ss.GetProperty("firstSightlineUtc").GetString());

        var lines = doc.RootElement.GetProperty("features").EnumerateArray()
            .Where(f => f.GetProperty("properties").GetProperty("kind").GetString() == "sightline").ToList();
        Assert.Equal(3, lines.Count);
        var names = lines[2].GetProperty("properties").EnumerateObject().Select(p => p.Name).ToList();
        // The set's properties come after every property the field log's GeoJSON already had.
        Assert.Equal(new[] { "measurement", "surveySet", "included", "exclusionReason", "excludedUtc", "joinedUtc" }, names.Skip(names.IndexOf("measurement")));
        Assert.True(lines[0].GetProperty("properties").GetProperty("included").GetBoolean());
        Assert.False(lines[2].GetProperty("properties").GetProperty("included").GetBoolean());
        Assert.Equal("collapsed", lines[2].GetProperty("properties").GetProperty("exclusionReason").GetString());
        Assert.Equal(JsonValueKind.Null, lines[0].GetProperty("properties").GetProperty("exclusionReason").ValueKind);

        // Read back as ordinary field data: every member, nothing lost.
        var back = FieldData.Parse(json);
        Assert.Empty(back.Problems);
        Assert.Equal(v.Members.Select(m => m.AzimuthDeg), back.Measurements.Select(m => m.AzimuthDeg));
        Assert.Equal("collapsed", back.Measurements[2].Survey?.Excluded?.Reason);
        Assert.Null(SurveySets.ForImport(back.Measurements[2]).Survey);
    }
}

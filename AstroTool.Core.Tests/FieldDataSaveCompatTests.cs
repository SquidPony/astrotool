using System.Text.Json;
using Xunit;
using AstroTool.Core.Sky;

namespace AstroTool.Core.Tests;

/// <summary>
/// Save-file safety for the field-data work (2026-12-11): an import appends records to <c>measurements.v1</c> and the
/// instrument editor replaces entries of <c>sky.options.v1</c>'s instrument list. Neither may change what is saved: the
/// same keys, so the build on the phone today (and older ones) read the file the new build writes, and the reverse.
/// </summary>
public class FieldDataSaveCompatTests
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    private static string[] Keys(JsonElement o) => o.EnumerateObject().Select(p => p.Name).ToArray();

    [Fact]
    public void Field_log_after_an_import_is_saved_with_the_same_keys_as_before()
    {
        var existing = FieldDataTests.Sample().Take(2).ToList();
        var imported = FieldData.Parse(FieldData.ToGeoJson(null, FieldDataTests.Sample(), 1000)).Measurements;
        var log = FieldData.Merge(existing, imported);
        Assert.Equal(4, log.Count);

        using var doc = JsonDocument.Parse(JsonSerializer.Serialize(log, Web));
        Assert.Equal(JsonValueKind.Array, doc.RootElement.ValueKind);
        foreach (var rec in doc.RootElement.EnumerateArray())
            Assert.Equal(new[]
            {
                "ut", "latitudeDeg", "longitudeDeg", "heightM", "site", "azimuthDeg", "apparentAltitudeDeg", "azimuthErrDeg",
                "altitudeErrDeg", "declinationDeg", "declinationMinDeg", "declinationMaxDeg", "source", "note", "pressureHPa",
                "temperatureC",
            }, Keys(rec));
        // And it loads back as the store loads it.
        Assert.Equal(log, JsonSerializer.Deserialize<List<Measurement>>(doc.RootElement.GetRawText(), Web));
    }

    [Fact]
    public void Imported_records_with_missing_text_fields_are_saved_with_empty_strings_not_nulls()
    {
        // A record whose site/source/note were dropped by other software: an older build would show "null"-less text
        // only if the saved strings are never null.
        const string bare = """
            [{"ut":1,"latitudeDeg":0,"longitudeDeg":0,"heightM":0,"azimuthDeg":4,"apparentAltitudeDeg":0,"azimuthErrDeg":0,
              "altitudeErrDeg":0,"declinationDeg":0,"declinationMinDeg":0,"declinationMaxDeg":0}]
            """;
        var m = Assert.Single(FieldData.Parse(bare).Measurements);
        Assert.Equal("", m.Site);
        Assert.Equal("", m.Source);
        Assert.Equal("", m.Note);
        Assert.DoesNotContain("null", JsonSerializer.Serialize(m, Web));
    }

    [Fact]
    public void An_instrument_edited_in_place_is_saved_with_the_same_keys()
    {
        var list = new List<Instrument>
        {
            new() { Name = "Binoculars 10×50", Kind = Instrument.Binoculars, TrueFieldDeg = 6.5 },
            new() { Name = "80 mm f/7.5 + 25 mm", Kind = Instrument.Telescope, FocalLengthMm = 600, EyepieceMm = 25, ApparentFieldDeg = 52 },
        };
        string before = JsonSerializer.Serialize(list, Web);
        // What the Settings editor does on Save: a new instrument from the form replaces the one at that place.
        list[1] = new Instrument { Name = "80 mm + 10 mm", Kind = Instrument.Telescope, FocalLengthMm = 600, EyepieceMm = 10,
            FieldStopMm = 9.5, ApparentFieldDeg = Instrument.ApparentFieldFromStop(9.5, 10) };
        string after = JsonSerializer.Serialize(list, Web);

        using var a = JsonDocument.Parse(before);
        using var b = JsonDocument.Parse(after);
        Assert.Equal(a.RootElement.GetArrayLength(), b.RootElement.GetArrayLength());
        for (int i = 0; i < a.RootElement.GetArrayLength(); i++)
            Assert.Equal(Keys(a.RootElement[i]), Keys(b.RootElement[i]));
        Assert.Equal(a.RootElement[0].GetRawText(), b.RootElement[0].GetRawText()); // the other instrument untouched
        var back = JsonSerializer.Deserialize<List<Instrument>>(after, Web)!;
        Assert.Equal("80 mm + 10 mm", back[1].Name);
        Assert.Equal(9.5, back[1].FieldStopMm);
    }
}

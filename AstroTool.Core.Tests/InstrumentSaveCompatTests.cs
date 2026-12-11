using System.Text.Json;
using Xunit;
using AstroTool.Core.Models;
using AstroTool.Core.Services;
using AstroTool.Core.Sky;

namespace AstroTool.Core.Tests;

/// <summary>
/// Save-file safety for the Core types the app keeps in its settings (System.Text.Json, Web defaults, as SkySettings
/// does): instruments saved before the eyepiece field stop existed, and places saved with a stand-in time zone id.
/// </summary>
public class InstrumentSaveCompatTests
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    // Exactly what 1.14.0 (92c6fd6) wrote for its two seeded instruments: no fieldStopMm, read-only magnification.
    private const string Saved114 = """
        [{"name":"Binoculars 10×50","kind":"binoculars","trueFieldDeg":6.5,"focalLengthMm":0,"eyepieceMm":0,"apparentFieldDeg":0,"sensorWidthMm":0,"sensorHeightMm":0,"rotationDeg":0,"magnification":0},
         {"name":"80 mm f/7.5 + 25 mm","kind":"telescope","trueFieldDeg":0,"focalLengthMm":600,"eyepieceMm":25,"apparentFieldDeg":52,"sensorWidthMm":0,"sensorHeightMm":0,"rotationDeg":0,"magnification":24}]
        """;

    [Fact]
    public void Instruments_saved_before_field_stops_load_unchanged()
    {
        var list = JsonSerializer.Deserialize<List<Instrument>>(Saved114, Web)!;
        Assert.Equal(2, list.Count);
        Assert.Equal("Binoculars 10×50", list[0].Name);
        Assert.Equal(6.5, list[0].Field()!.Value.Width, 12);
        Assert.Equal("Binoculars 10×50 · 6.5°", list[0].Label());
        Assert.Equal("80 mm f/7.5 + 25 mm", list[1].Name);
        Assert.Equal(0, list[1].FieldStopMm);
        Assert.False(list[1].UsesFieldStop);
        Assert.Equal(52.0 / 24, list[1].Field()!.Value.Width, 12); // 2.1667°
        Assert.Equal("80 mm f/7.5 + 25 mm · 24× · 2.2°", list[1].Label());
    }

    [Fact]
    public void Field_stop_instrument_round_trips_and_keeps_its_field_for_an_older_build()
    {
        var t = new Instrument
        {
            Name = "80 mm + 25 mm (stop 22.7)", Kind = Instrument.Telescope, FocalLengthMm = 600, EyepieceMm = 25,
            FieldStopMm = 22.7, ApparentFieldDeg = Instrument.ApparentFieldFromStop(22.7, 25),
        };
        var json = JsonSerializer.Serialize(new List<Instrument> { t }, Web);
        var back = JsonSerializer.Deserialize<List<Instrument>>(json, Web)![0];
        Assert.Equal(22.7, back.FieldStopMm);
        Assert.True(back.UsesFieldStop);
        Assert.Equal(t.Field(), back.Field());
        Assert.Equal(2.1677, back.Field()!.Value.Width, 4);

        // A build from before field stops reads the same JSON without fieldStopMm: apparent field / magnification.
        using var doc = JsonDocument.Parse(json);
        double apparent = doc.RootElement[0].GetProperty("apparentFieldDeg").GetDouble();
        Assert.Equal(52.02, apparent, 2);
        Assert.Equal(back.Field()!.Value.Width, apparent / (600.0 / 25), 9);
    }

    [Theory]
    [InlineData("LMT", 0)]
    [InlineData("LAT", 0)]
    [InlineData("UTC+03:00", 180)]
    [InlineData("UTC-05:30", -330)]
    public void Zone_returns_the_stand_in_for_a_typed_place(string id, int offsetMinutes)
    {
        var astro = new AstronomyService { Location = new ObserverLocation { Latitude = 31.8, Longitude = 35.2, Name = "Typed", TimeZoneId = id } };
        var zone = astro.Zone;
        Assert.Equal(id, zone.Id);
        Assert.Equal(TimeSpan.FromMinutes(offsetMinutes), zone.BaseUtcOffset);
        Assert.False(zone.SupportsDaylightSavingTime);
    }

    [Fact]
    public void Saved_place_keeps_its_stand_in_zone_id()
    {
        foreach (var id in new[] { "LMT", "LAT", "UTC+03:00" })
        {
            var loc = new ObserverLocation { Latitude = 31.8, Longitude = 35.2, Name = "Typed", TimeZoneId = id };
            var back = JsonSerializer.Deserialize<ObserverLocation>(JsonSerializer.Serialize(loc, Web), Web)!;
            Assert.Equal(id, back.TimeZoneId);
            Assert.Equal(id, new AstronomyService { Location = back }.Zone.Id);
        }
    }

    [Fact]
    public void Zone_falls_back_to_the_device_zone_for_an_unknown_id()
    {
        var astro = new AstronomyService { Location = new ObserverLocation { TimeZoneId = "Not/AZone" } };
        Assert.Equal(TimeZoneInfo.Local.Id, astro.Zone.Id);
    }
}

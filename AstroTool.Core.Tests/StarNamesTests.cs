using System.Text.Json;
using Xunit;
using AstroTool.Core.Sky;

namespace AstroTool.Core.Tests;

/// <summary>
/// "Names in other cultures" (<see cref="StarNames"/>): the bundled tables parse, every row carries a source, a licence
/// that allows reuse and a certainty label, the share-alike rows stay in their own file, star ids resolve, the app's own
/// MUL.APIN and decan rows match their layer files, and Settings credits every licence and source used.
/// Data: AstroTool.Core/Data/StarNames (README.md there), built by scripts/skycultures/build_star_names.py.
/// </summary>
public class StarNamesTests
{
    private static string Repo => DeepTimeDiagnostics.FindRepo();
    private static string Settings => File.ReadAllText(Path.Combine(Repo, "AstroTool", "Components", "Pages", "SettingsPage.razor"));

    [Fact]
    public void Both_files_parse_and_are_modest()
    {
        var by = StarNames.Parse(StarNames.ByFile).ToList();
        var sa = StarNames.Parse(StarNames.BySaFile).ToList();
        Assert.True(by.Count > 100, by.Count.ToString());
        Assert.True(sa.Count > 300, sa.Count.ToString());
        Assert.Equal(by.Count + sa.Count, StarNames.All.Count);
        Assert.InRange(StarNames.All.Count, 300, 1000); // "a few hundred", bright stars only
    }

    [Fact]
    public void Every_row_has_name_stars_source_licence_and_certainty()
    {
        foreach (var n in StarNames.All)
        {
            var row = $"{n.CultureId} {n.Name}";
            Assert.False(string.IsNullOrWhiteSpace(n.Name), row);
            Assert.False(string.IsNullOrWhiteSpace(n.Culture), row);
            Assert.False(string.IsNullOrWhiteSpace(n.Source), row);
            Assert.False(string.IsNullOrWhiteSpace(n.Licence), row);
            Assert.False(string.IsNullOrWhiteSpace(n.Certainty), row);
            Assert.False(string.IsNullOrWhiteSpace(n.Evidence), row);
            Assert.NotEmpty(n.Hips);
        }
    }

    [Fact]
    public void No_row_uses_a_disallowed_licence()
    {
        foreach (var n in StarNames.All)
        {
            Assert.Contains(n.Licence, StarNames.AllowedLicences);
            Assert.DoesNotContain("ND", n.Licence);
            Assert.DoesNotContain("NC", n.Licence);
            Assert.DoesNotContain("GPL", n.Licence);
        }
    }

    [Fact]
    public void Share_alike_rows_are_only_in_the_share_alike_file()
    {
        Assert.All(StarNames.Parse(StarNames.ByFile), n => Assert.DoesNotContain("SA", n.Licence));
        Assert.All(StarNames.Parse(StarNames.BySaFile), n => Assert.StartsWith("CC BY-SA ", n.Licence));
        var dir = Path.Combine(Repo, "AstroTool.Core", "Data", "StarNames");
        var notice = File.ReadAllText(Path.Combine(dir, "LICENSE-CC-BY-SA.md"));
        Assert.Contains("https://creativecommons.org/licenses/by-sa/4.0/legalcode", notice);
        Assert.Contains("CC BY-SA 3.0", notice);
        Assert.True(File.Exists(Path.Combine(dir, "README.md")));
    }

    [Fact]
    public void Excluded_cultures_are_absent()
    {
        // Withdrawn by their author (Ojibwe, Lakota); BY-ND, NC or GPL in Stellarium (README "Not included").
        string[] excluded =
        {
            "ojibwe", "lakota", "dakota", "babylonian_mulapin", "babylonian_seleucid", "egyptian_dendera", "greek_almagest",
            "arabic_al-sufi", "arabic_arabian_peninsula", "arabic_indigenous", "kamilaroi", "lokono", "maya", "potawatomi",
            "khoi-san", "xhosa", "zulu", "balinese", "korean", "navajo", "inuit", "aztec", "egyptian", "tupi",
        };
        var ids = StarNames.All.Select(n => n.CultureId).ToHashSet();
        foreach (var x in excluded) Assert.DoesNotContain(x, ids);
        Assert.DoesNotContain(StarNames.All, n => n.Culture.Contains("Ojibwe", StringComparison.OrdinalIgnoreCase)
                                                || n.Culture.Contains("Lakota", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Star_ids_resolve_to_catalogue_stars()
    {
        foreach (var n in StarNames.All)
            Assert.Equal(n.Hips.Length, n.CatalogStars.Count());
        Assert.True(StarNames.Stars.Count > 150, StarNames.Stars.Count.ToString());
    }

    [Fact]
    public void Certainty_uses_the_sources_own_labels()
    {
        foreach (var n in StarNames.All)
        {
            if (n.CultureId is "mulapin" or "decans")
                Assert.Contains(n.Certainty, new[] { "firm", "probable", "uncertain" });
            else if (n.CultureId == "norse_edda")
                Assert.Contains("not always certain", n.Certainty);
            else
                Assert.StartsWith("as given by ", n.Certainty);
        }
    }

    [Fact]
    public void Known_names_are_there()
    {
        var sirius = StarNames.ForStar(32349);
        Assert.Contains(sirius, n => n.CultureId == "mulapin" && n.Name == "KAK.SI.SA₂" && n.Certainty == "firm");
        Assert.Contains(sirius, n => n.CultureId == "decans" && n.Name == "spdt" && n.Certainty == "firm");
        Assert.Contains(sirius, n => n.CultureId == "chinese_song_dynasty" && n.Native == "天狼");
        Assert.Contains(sirius, n => n.CultureId == "iau_wgsn" && n.Native == "Σείριος" && n.Licence == "CC BY");
        Assert.Contains(StarNames.ForId("hip:21421"), n => n.CultureId == "indian" && n.Name == "Rohiṇī" && n.Meaning == "Red");
        Assert.Empty(StarNames.ForId("M31"));
        // Single-star names come before group names.
        var aldebaran = StarNames.ForStar(21421);
        Assert.DoesNotContain(aldebaran.SkipWhile(n => !n.IsGroup), n => !n.IsGroup);
    }

    [Fact]
    public void App_own_rows_match_the_layer_files()
    {
        var data = Path.Combine(Repo, "AstroTool", "wwwroot", "data");
        using var mul = JsonDocument.Parse(File.ReadAllText(Path.Combine(data, "mulapin.json")));
        var mulCert = mul.RootElement.GetProperty("entries").EnumerateArray()
            .ToLookup(e => e.GetProperty("name").GetString()!, e => e.GetProperty("cert").GetString()!);
        foreach (var n in StarNames.All.Where(n => n.CultureId == "mulapin"))
            Assert.Contains(n.Certainty, mulCert[n.Name]);
        using var dec = JsonDocument.Parse(File.ReadAllText(Path.Combine(data, "decans.json")));
        var decCert = dec.RootElement.GetProperty("entries").EnumerateArray()
            .SelectMany(e => e.GetProperty("decans").EnumerateArray().Select(d => (d.GetString()!, e.GetProperty("cert").GetString()!)))
            .ToLookup(x => x.Item1, x => x.Item2);
        foreach (var n in StarNames.All.Where(n => n.CultureId == "decans"))
            Assert.Contains(n.Certainty, decCert[n.Name]);
        Assert.Contains(StarNames.All, n => n.CultureId == "mulapin");
        Assert.Contains(StarNames.All, n => n.CultureId == "decans");
    }

    [Fact]
    public void Settings_credits_every_licence_and_source_used()
    {
        var s = Settings;
        Assert.Contains("Names in other cultures", s);
        foreach (var lic in StarNames.All.Select(n => n.Licence).Distinct())
            Assert.Contains(lic, s);
        foreach (var id in StarNames.All.Select(n => n.CultureId).Distinct().Where(i => i is not ("iau_wgsn" or "mulapin" or "decans")))
            Assert.Contains($"\"{id}\"", s);
        Assert.Contains("IAU Working Group on Star Names", s);
        Assert.Contains("exopla.net/star-names/modern-iau-star-names", s);
        Assert.Contains("Data/StarNames/star-names-cc-by-sa.csv", s);
    }
}

using AstroTool.Core.Sky;
using AstroTool.Services;
using Xunit;

namespace AstroTool.Core.Tests;

/// <summary>
/// A view link's layers are for that view only (review 3 #2): <see cref="ViewLink.ShownOptions"/> never takes
/// refraction, and <see cref="SkySettings"/> (compiled into the tests with stand-ins for MAUI Preferences) keeps
/// writing her own layers until she changes one or keeps them.
/// </summary>
[Collection(FieldLogStoreCollection.Name)] // the Preferences stand-in is one shared store: no other test may run alongside
public class LinkLayersTests
{
    private static readonly ViewLinkData Link = new() { Layers = new[] { "constellations", "labels" }, Grid = "eq" };

    [Fact]
    public void A_link_never_carries_refraction()
    {
        var shown = ViewLink.ShownOptions(Link);
        Assert.False(shown.ContainsKey("refraction"));
        Assert.Equal(true, shown["constellations"]);
        Assert.Equal(false, shown["archaeo"]);
        Assert.Equal("eq", shown["grid"]);
        Assert.Empty(ViewLink.ShownOptions(new ViewLinkData()));
        Assert.False(ViewLink.ShownOptions(new ViewLinkData { Layers = new[] { "refraction" } }).ContainsKey("refraction"));
    }

    private static SkySettings Fresh()
    {
        Preferences.Default.Clear();
        Preferences.Default.Set("sky.defaults.v2", true);
        var s = new SkySettings();
        s.Options.Refraction = true;
        s.Options.Archaeo = true;
        s.Options.MyLines = true;
        s.Options.HorizonBand = true;
        s.Options.Constellations = false;
        s.Options.Crosshair = false;
        s.Save();
        return s;
    }

    [Fact]
    public void A_save_after_a_link_writes_her_own_layers()
    {
        var s = Fresh();
        s.ShowLayers(ViewLink.ShownOptions(Link));
        Assert.True(s.ShowingLinkLayers);
        Assert.True(s.Options.Constellations);  // on screen as in the link
        Assert.False(s.Options.Archaeo);
        Assert.Equal("eq", s.Options.Grid);
        Assert.True(s.Options.Refraction);      // never taken from the link

        // Entering the live sky turns the crosshair on and saves (Home.ToggleAr).
        s.Options.Crosshair = true;
        s.Save();

        var saved = new SkySettings().Options;
        Assert.True(saved.Refraction);
        Assert.True(saved.Archaeo);
        Assert.True(saved.MyLines);
        Assert.True(saved.HorizonBand);
        Assert.False(saved.Constellations);
        Assert.Equal("none", saved.Grid);
        Assert.True(saved.Crosshair);           // changed since the link: hers
        Assert.True(s.Options.Constellations);  // the screen still shows the link's
    }

    [Fact]
    public void A_layer_she_changes_is_hers_and_keep_saves_the_rest()
    {
        var s = Fresh();
        s.ShowLayers(ViewLink.ShownOptions(Link));
        s.Options.Grid = "altaz"; // the link's grid was eq; she picks another
        s.Save();
        Assert.Equal("altaz", new SkySettings().Options.Grid);
        Assert.False(new SkySettings().Options.Constellations);

        s.KeepLinkLayers();
        Assert.False(s.ShowingLinkLayers);
        var kept = new SkySettings().Options;
        Assert.True(kept.Constellations);
        Assert.False(kept.Archaeo);
        Assert.True(kept.Refraction);
    }

    [Fact]
    public void My_layers_puts_hers_back_and_a_second_link_keeps_the_first_ones_own()
    {
        var s = Fresh();
        s.ShowLayers(ViewLink.ShownOptions(Link));
        s.ShowLayers(ViewLink.ShownOptions(new ViewLinkData { Layers = new[] { "ground" } }));
        Assert.False(s.Options.Constellations);
        Assert.True(s.Options.Ground);
        s.RestoreOwnLayers();
        Assert.False(s.ShowingLinkLayers);
        Assert.True(s.Options.Archaeo);
        Assert.True(s.Options.MyLines);
        Assert.Equal("none", s.Options.Grid); // the second link named no grid; the first one's was not hers either
    }
}

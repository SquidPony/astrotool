using Xunit;

namespace AstroTool.Core.Tests;

/// <summary>
/// Licences and credits: Settings › Data and accuracy (AstroTool/Components/Pages/SettingsPage.razor) must name each
/// bundled source with its licence, and its counts must match the data files the scripts wrote.
/// </summary>
public class CreditsTests
{
    private static string Repo => DeepTimeDiagnostics.FindRepo();
    private static string Settings => File.ReadAllText(Path.Combine(Repo, "AstroTool", "Components", "Pages", "SettingsPage.razor"));

    [Theory]
    [InlineData("ESA/Gaia/DPAC (acknowledgement: A. Moitinho), CC BY-SA 3.0 IGO")]                  // Milky Way
    [InlineData("<b>The Tycho-2 Catalogue</b>")]
    [InlineData("Astronomy &amp; Astrophysics 355, L27")]
    [InlineData("(I/259). Credit: ESA. Licence: CC BY-NC 3.0 IGO")]
    [InlineData("<b>The Hipparcos Catalogue</b> (ESA 1997, ESA SP-1200; CDS VizieR I/239)")]
    [InlineData("van Leeuwen 2007; I/311). Credit: ESA. Licence: CC BY-NC 3.0 IGO")]
    [InlineData("Bright Star Catalogue (Hoffleit &amp; Warren 1991; V/50)")]
    [InlineData("(G. A. Gontcharov 2006, Astronomy Letters 32, 759; CDS VizieR III/252)")]
    [InlineData("(Kervella, Mignard, Mérand &amp; Thévenin 2016, Astronomy &amp; Astrophysics 594, A107)")]
    [InlineData("<b>Gaia DR3</b> (ESA/Gaia/DPAC)")]
    [InlineData("Bond et al. (2015, 2017)")]
    [InlineData("<b>FK5</b> (Fricke et al. 1988)")]
    [InlineData("(T. D. Brandt 2021, Astrophysical Journal Supplement 254, 42)")]
    [InlineData("This work has made use of data from the European Space Agency (ESA) mission Gaia (www.cosmos.esa.int/gaia), processed by the Gaia Data Processing and Analysis Consortium (DPAC, www.cosmos.esa.int/web/gaia/dpac/consortium). Funding for the DPAC has been provided by national institutions, in particular the institutions participating in the Gaia Multilateral Agreement.")]
    [InlineData("GCVS 5.1 (N. N. Samus, E. V. Kazarovets, O. V. Durlevich, N. N. Kireeva &amp; E. N. Pastukhova 2017, Astronomy Reports 61, 80; CDS VizieR B/gcvs)")]
    [InlineData("<b>Oracc GKAB</b>, Mul-Apin 1 (Q002715), oracc.museum.upenn.edu/cams/gkab, CC BY-SA 3.0")]
    [InlineData("Egyptian decans (Tools card and the optional sky layer): names, order and T/K list numbers from the <b>Ancient Egyptian Astronomy</b> database")]
    [InlineData("(Egyptian pages by S. M. Hoffmann, J. A. Belmonte et al., ase.exopla.net), CC BY 4.0")]
    [InlineData("<b>Stellarium</b> sky culture \"egyptian\" (K. Berglund after J. A. Belmonte, reworked by S. M. Hoffmann; GPL-2.0)")]
    [InlineData("Names in other cultures (a star's details and Tools › Star names across cultures): star names from <b>Stellarium</b> sky cultures")]
    [InlineData("Name origins of IAU names from the <b>IAU Working Group on Star Names</b> (WGSN), exopla.net/star-names/modern-iau-star-names (retrieved 2026-12-18), CC BY")]
    [InlineData("<b>OpenNGC</b> by Mattia Verga (github.com/mattiaverga/OpenNGC), CC BY-SA 4.0")]
    [InlineData("Meteor showers (Events): peak solar longitudes, activity periods, radiants and their daily drift, speeds, population indices and ZHRs from the <b>IMO 2026 Meteor Shower Calendar</b> (J. Rendtel, ed., International Meteor Organization, IMO INFO(3-25), imo.net), Tables 5 and 6, cited as facts")]
    [InlineData("<b>d3-celestial</b> © 2015 Olaf Frohn, BSD 3-Clause licence")]
    [InlineData("pictures from <b>ESA/Hubble</b> (esahubble.org), <b>ESA/Webb</b> (esawebb.org) and <b>ESO</b> (eso.org), each under the Creative Commons Attribution 4.0 licence (CC BY 4.0, creativecommons.org/licenses/by/4.0/) with the credit line its publisher gives")] // famous deep looks
    [InlineData("The Nancy Grace Roman Space Telescope's first images (released 7 December 2026) are from <b>NASA and STScI</b> (stsci.edu), processed at STScI and Caltech/IPAC: no copyright is claimed on them and they may be used freely as in the public domain (STScI Content Use Policy, stsci.edu/copyright); NASA and STScI ask to be credited, and the full credit line is shown under each picture.")] // Roman's first images
    [InlineData("Their use here does not imply endorsement by ESA, NASA, CSA, STScI, Caltech/IPAC, ESO or the EHT Collaboration.")]
    public void Settings_names_the_source(string credit) => Assert.Contains(credit, Settings);

    [Fact]
    public void Hipparcos_Gaia_count_matches_binary_motions_csv()
    {
        int n = File.ReadLines(Path.Combine(Repo, "scripts", "data", "binary_motions.csv"))
            .Count(l => l.Contains("\"Hipparcos-Gaia 25-year proper motion (Brandt 2021"));
        Assert.True(n > 100, n.ToString());
        Assert.Contains($"; {n} more from the <b>Hipparcos–Gaia Catalog of Accelerations</b>", Settings);
    }
}

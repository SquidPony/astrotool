// AstroTool addition to the vendored Astronomy Engine (MIT, see LICENSE in this folder).
//
// Astronomy Engine is accurate to about 1 arcminute near the present, but its series drift over millennia:
// against JPL's DE441 the Moon is ~54' off at 2000 BCE (its 1954 lunar theory uses an older tidal acceleration,
// giving an error that grows as t squared) and the Sun ~4.5'. These empirical corrections were fitted to DE441
// positions at 8,600 random epochs from 9999 BCE to 9999 CE, all of DE441 that JPL Horizons serves
// (scripts/data/fetch_de441_samples.py, DeepTimeDiagnostics.WriteCoefficients), in time segments
// (LongTermFit.SegmentEdges), and checked on 1,310 other random epochs and in DeepTimeAccuracyTests.
// Random epochs matter: a regular grid aliases the Moon's and Earth's periodic errors into the fit.

using System;
using System.Collections.Generic;

namespace CosineKitty
{
    public static partial class Astronomy
    {
        /// <summary>
        /// Turns the long-term corrections off on the calling thread (to measure or refit the raw engine).
        /// </summary>
        [ThreadStatic] public static bool RawEngineOnThisThread;

        /// <summary>
        /// Puts precession, mean obliquity and sidereal time back on the stock IAU 2006 polynomials on the calling
        /// thread (to measure the difference from the long-term model). Sidereal times already remembered inside an
        /// <see cref="AstroTime"/> are not recomputed: use fresh instances after changing this.
        /// </summary>
        [ThreadStatic] public static bool Iau2006PrecessionOnThisThread;

        // ΔT: the engine's DeltaT delegate is fixed to AstroTool.Core.Sky.DeltaT.Seconds (patch in astronomy.cs).
        // Choose the model with DeltaT.Model (process-wide) or DeltaT.Use (scoped to the calling context). The
        // long-term corrections below are functions of TT only (T = time.tt centuries), so they hold under any ΔT model.

        private const double ArcminToRad = Math.PI / (180.0 * 60.0);

        /// <summary>Moon: correct the mean-ecliptic-of-date longitude and latitude (radians). T: TT centuries since J2000.</summary>
        internal static void CorrectMoon(double T, ref double lon, ref double lat)
        {
            if (RawEngineOnThisThread) return;
            var (dl, db) = LongTermFit.Moon(T);
            lon -= dl * ArcminToRad;
            lat -= db * ArcminToRad;
        }

        /// <summary>Planets (VSOP87 order: Mercury=0 … Neptune=7, Earth=2 excluded): heliocentric lon/lat (radians) and radius (AU).</summary>
        internal static void CorrectPlanet(int index, double T, ref double lon, ref double lat, ref double rad)
        {
            if (RawEngineOnThisThread || index == 2) return;
            var (dl, db, dr) = LongTermFit.Planet(index, T);
            lon -= dl * ArcminToRad;
            lat -= db * ArcminToRad;
            rad /= 1 + dr * 1e-6;
        }

        /// <summary>Which VSOP87 body a model belongs to (index into the vsop table), or -1.</summary>
        private static int VsopIndex(vsop_model_t model)
        {
            for (int i = 0; i < vsop.Length; i++)
                if (ReferenceEquals(model.lon.series, vsop[i].lon.series)) return i;
            return -1;
        }

        /// <summary>Earth: correct VSOP87 heliocentric ecliptic longitude and latitude (radians) and radius (AU). T: TT centuries since J2000.</summary>
        internal static void CorrectEarth(double T, ref double lon, ref double lat, ref double rad)
        {
            if (RawEngineOnThisThread) return;
            // Fitted to the geocentric Sun: Earth's longitude error equals the Sun's, its latitude error is the negative.
            // The radius matters for the planets: an Earth 1e-4 AU out of place moves Venus near conjunction by 1'.
            var (dl, db, dr) = LongTermFit.Sun(T);
            lon -= dl * ArcminToRad;
            lat += db * ArcminToRad;
            rad /= 1 + dr * 1e-6;
        }
    }

    /// <summary>Basis functions and coefficients (arcminutes; planet radius in parts per million) of the long-term corrections.</summary>
    public static partial class LongTermFit
    {
        /// <summary>
        /// Corrections are fitted on April 9999 BCE – December 9999 CE (TT centuries from J2000), which is what JPL
        /// Horizons serves of DE441 (T = −119.9774 … +79.9983). Beyond that the polynomial and the
        /// size of every periodic term are held at their values at the edge. For the Sun, the Moon and the inner
        /// planets the periodic terms keep turning (they are all fast: a year or less, Mars-Jupiter terms a few
        /// years). For Jupiter to Neptune the whole correction is held still: their slow resonant terms (periods of
        /// 900 to 4,300 years) partly cancel against the polynomial, and letting one run on without the other throws
        /// those planets tens of degrees off within decades.
        /// </summary>
        public const double MinT = -119.977, MaxT = 79.998;

        /// <summary>
        /// The span is cut into segments with their own coefficients: one polynomial cannot follow 200 centuries.
        /// Segments are 2,500 years long, 1,500 before 8001 BCE (where the errors of the stock engine grow fastest)
        /// and 2,000 at the far end.
        /// Segment k runs from SegmentEdges[k] to SegmentEdges[k+1]; it is fitted on that span widened by
        /// <see cref="SegmentBlend"/> at each end, and neighbours are blended smoothly across an inner edge.
        /// </summary>
        public static readonly double[] SegmentEdges = { MinT, -105.0, -90.0, -65.0, -40.0, -15.0, 10.0, 35.0, 60.0, MaxT };

        /// <summary>Half-width (centuries) of the blend across an inner segment edge.</summary>
        public const double SegmentBlend = 2.5;

        /// <summary>Degree of the polynomial part, and highest power of time multiplying the periodic terms.</summary>
        public const int PolynomialDegree = 4, ModulationOrder = 3;

        /// <summary>Coefficients of one segment (generated, see LongTermFit.Coefficients.cs).</summary>
        public sealed class Segment
        {
            public double[] SunLon = Array.Empty<double>(), SunLat = Array.Empty<double>(), SunRad = Array.Empty<double>();
            public double[] MoonLon = Array.Empty<double>(), MoonLat = Array.Empty<double>();
            public double[][] PlanetLon = Array.Empty<double[]>(), PlanetLat = Array.Empty<double[]>(), PlanetRad = Array.Empty<double[]>();
        }

        private static double Dot(double[] c, double[] basis)
        {
            if (c.Length != basis.Length)
                throw new InvalidOperationException("LongTermFit.Coefficients.cs does not match the basis: refit (DeepTimeDiagnostics.WriteCoefficients).");
            double v = 0;
            for (int i = 0; i < c.Length; i++) v += c[i] * basis[i];
            return v;
        }

        private static double Clamp(double T) => T < MinT ? MinT : T > MaxT ? MaxT : T;

        /// <summary>Time within a span scaled to -1 … +1 (the polynomial variable: keeps the fit well conditioned).</summary>
        public static double Scaled(double t, double from, double to) => (2 * t - from - to) / (to - from);

        /// <summary>The segment holding <paramref name="t"/> and, within the blend zone of an inner edge, its neighbour and the neighbour's weight.</summary>
        private static (int K, int Other, double OtherWeight) Locate(double t)
        {
            int n = SegmentEdges.Length - 1, k = 0;
            while (k < n - 1 && t >= SegmentEdges[k + 1]) k++;
            if (k > 0 && t < SegmentEdges[k] + SegmentBlend)
            {
                double x = (t - SegmentEdges[k] + SegmentBlend) / (2 * SegmentBlend);
                return (k, k - 1, 1 - x * x * (3 - 2 * x));
            }
            if (k < n - 1 && t > SegmentEdges[k + 1] - SegmentBlend)
            {
                double x = (t - SegmentEdges[k + 1] + SegmentBlend) / (2 * SegmentBlend);
                return (k, k + 1, x * x * (3 - 2 * x));
            }
            return (k, -1, 0);
        }

        private static double U(int k, double t) => Scaled(t, SegmentEdges[k], SegmentEdges[k + 1]);

        /// <summary>Sun (geocentric): longitude and latitude corrections (arcminutes) and distance (ppm). T: TT centuries since J2000.</summary>
        public static (double Lon, double Lat, double Rad) Sun(double T)
        {
            if (Segments.Length != SegmentEdges.Length - 1) return (0, 0, 0); // coefficients not generated yet
            double t = Clamp(T);
            var (k, other, w) = Locate(t);
            var b = SunBasis(T, U(k, t));
            double lon = Dot(Segments[k].SunLon, b), lat = Dot(Segments[k].SunLat, b), rad = Dot(Segments[k].SunRad, b);
            if (other >= 0)
            {
                b = SunBasis(T, U(other, t));
                lon += w * (Dot(Segments[other].SunLon, b) - lon);
                lat += w * (Dot(Segments[other].SunLat, b) - lat);
                rad += w * (Dot(Segments[other].SunRad, b) - rad);
            }
            return (lon, lat, rad);
        }

        /// <summary>Moon: corrections to the longitude and latitude of date, arcminutes.</summary>
        public static (double Lon, double Lat) Moon(double T)
        {
            if (Segments.Length != SegmentEdges.Length - 1) return (0, 0);
            double t = Clamp(T);
            var (k, other, w) = Locate(t);
            double lon = Dot(Segments[k].MoonLon, MoonBasis(T, U(k, t), false));
            double lat = Dot(Segments[k].MoonLat, MoonBasis(T, U(k, t), true));
            if (other >= 0)
            {
                lon += w * (Dot(Segments[other].MoonLon, MoonBasis(T, U(other, t), false)) - lon);
                lat += w * (Dot(Segments[other].MoonLat, MoonBasis(T, U(other, t), true)) - lat);
            }
            return (lon, lat);
        }

        /// <summary>Planet (VSOP87 index, not Earth): heliocentric longitude and latitude corrections (arcminutes) and radius (ppm).</summary>
        public static (double Lon, double Lat, double Rad) Planet(int index, double T)
        {
            if (Segments.Length != SegmentEdges.Length - 1) return (0, 0, 0);
            double t = Clamp(T);
            var (k, other, w) = Locate(t);
            var s = Segments[k];
            if (s.PlanetLon[index].Length == 0) return (0, 0, 0);
            double phase = index < 4 ? T : t; // see MinT: the giant planets' terms stop at the edge, the others turn on
            var b = PlanetBasis(index, phase, U(k, t));
            double lon = Dot(s.PlanetLon[index], b), lat = Dot(s.PlanetLat[index], b), rad = Dot(s.PlanetRad[index], b);
            if (other >= 0)
            {
                s = Segments[other];
                b = PlanetBasis(index, phase, U(other, t));
                lon += w * (Dot(s.PlanetLon[index], b) - lon);
                lat += w * (Dot(s.PlanetLat[index], b) - lat);
                rad += w * (Dot(s.PlanetRad[index], b) - rad);
            }
            return (lon, lat, rad);
        }

        /// <summary>Mean anomalies (degrees, T in centuries) for the planet basis: [deg at J2000, deg per century].</summary>
        private static readonly double[,] MeanAnomaly =
        {
            { 174.7948, 149472.5153 }, { 50.4161, 58517.8039 }, { 357.5291, 35999.0503 }, { 19.3730, 19139.8585 },
            { 20.0202, 3034.6874 }, { 317.0207, 1222.1138 }, { 141.0498, 428.4670 }, { 256.2250, 218.4595 },
        };

        /// <summary>Polynomial in u, then u^0 … u^order times sine and cosine of each argument.</summary>
        private static double[] Build(double u, double[] args, int degree, int order)
        {
            var b = new double[degree + 1 + (order + 1) * args.Length * 2];
            double p = 1;
            for (int k = 0; k <= degree; k++) { b[k] = p; p *= u; }
            // Sine and cosine of each argument once, not once per power of u (the same values: results are unchanged).
            var sc = new double[args.Length * 2];
            for (int i = 0; i < args.Length; i++) (sc[2 * i], sc[2 * i + 1]) = Math.SinCos(args[i]);
            int j = degree + 1;
            p = 1;
            for (int k = 0; k <= order; k++)
            {
                for (int i = 0; i < sc.Length; i++) b[j++] = p * sc[i];
                p *= u;
            }
            return b;
        }

        /// <summary>
        /// Planet basis at T centuries (u: time scaled to the segment): a polynomial, plus powers of u times sine and
        /// cosine of the planet's mean anomaly and its double, and for the giant planets the near-resonant arguments
        /// (great inequality 2Mj−5Ms and its double, Mj−2Ms, Mj−Ms, 3M, Ms−2Mu, Mu−2Mn).
        /// </summary>
        public static double[] PlanetBasis(int index, double T, double u, int degree = PolynomialDegree, int order = ModulationOrder)
        {
            const double rad = Math.PI / 180;
            double M(int i) => (MeanAnomaly[i, 0] + MeanAnomaly[i, 1] * T) * rad;
            double m = M(index), gi = 2 * M(4) - 5 * M(5);
            double[] args = index < 4
                ? (index == 3 ? new[] { m, 2 * m, 3 * m, 4 * m, m - M(4), 2 * (m - M(4)), m - 2 * M(4), 2 * m - M(4) } : new[] { m, 2 * m, 3 * m, 4 * m, 5 * m })
                : index < 6
                ? new[] { m, 2 * m, gi, 2 * gi, M(4) - 2 * M(5), M(4) - M(5), 3 * m, M(5) - 2 * M(6), M(6) - 2 * M(7),
                          gi + m, gi - m, gi + 2 * m, gi - 2 * m, 2 * (M(4) - M(5)), 3 * (M(4) - M(5)) }
                : new[] { m, 2 * m, gi, 2 * gi, M(4) - 2 * M(5), M(4) - M(5), 3 * m, M(5) - 2 * M(6), M(6) - 2 * M(7) };
            return Build(u, args, degree, order);
        }

        /// <summary>
        /// Sun (Earth's orbit): a polynomial plus powers of u times the first three harmonics of Earth's mean anomaly
        /// and the Moon's elongation (the Earth circles the Earth-Moon barycentre).
        /// </summary>
        public static double[] SunBasis(double T, double u, int degree = PolynomialDegree, int order = ModulationOrder)
        {
            double m = (357.5291092 + 35999.0502909 * T) * Math.PI / 180;
            double d = (297.8501921 + 445267.1114034 * T) * Math.PI / 180;
            return Build(u, new[] { m, 2 * m, 3 * m, d }, degree, order);
        }

        /// <summary>
        /// Moon: a polynomial plus powers of u times sine and cosine of the main lunar arguments (mean elements from
        /// Meeus, Astronomical Algorithms ch. 47): secular drifts in those elements show up as periodic errors whose
        /// amplitude changes with time.
        /// </summary>
        public static double[] MoonBasis(double T, double u, bool latitude, int degree = PolynomialDegree, int order = ModulationOrder)
        {
            const double rad = Math.PI / 180;
            double D = (297.8501921 + 445267.1114034 * T) * rad;
            double M = (357.5291092 + 35999.0502909 * T) * rad;
            double Mp = (134.9633964 + 477198.8675055 * T) * rad;
            double F = (93.2720950 + 483202.0175233 * T) * rad;
            double[] args = latitude
                ? new[] { F, Mp + F, Mp - F, 2 * D - F, 2 * D + F - Mp, 2 * D - F - Mp, 2 * D + F, 2 * Mp + F, M + F, M - F, 2 * Mp - F, 3 * F }
                : new[] { Mp, 2 * D - Mp, 2 * D, 2 * Mp, M, 2 * F, D, 2 * D - M, 2 * D - Mp - M, Mp + M, Mp - M, 2 * D + Mp, 3 * Mp, 2 * D - 2 * Mp, 4 * D - Mp, 4 * D - 2 * Mp };
            return Build(u, args, degree, order);
        }
    }
}

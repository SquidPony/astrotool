// AstroTool addition to the vendored Astronomy Engine (MIT, see LICENSE in this folder).
//
// Astronomy Engine is accurate to about 1 arcminute near the present, but its series drift over millennia:
// against JPL's DE441 the Moon is ~54' off at 2000 BCE (its 1954 lunar theory uses an older tidal acceleration,
// giving an error that grows as t squared) and the Sun ~4.5'. These empirical corrections were fitted to DE441
// positions at 2,400 random epochs from 3000 BCE to 3000 CE (scripts/data/fetch_de441_samples.py, test
// DeepTimeDiagnostics.WriteCoefficients) and checked on 400 other random epochs and in DeepTimeAccuracyTests.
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
            lon -= LongTermFit.Evaluate(LongTermFit.MoonLonCoefficients, LongTermFit.MoonBasis(T, false)) * ArcminToRad;
            lat -= LongTermFit.Evaluate(LongTermFit.MoonLatCoefficients, LongTermFit.MoonBasis(T, true)) * ArcminToRad;
        }

        /// <summary>Planets (VSOP87 order: Mercury=0 … Neptune=7, Earth=2 excluded): heliocentric lon/lat (radians) and radius (AU).</summary>
        internal static void CorrectPlanet(int index, double T, ref double lon, ref double lat, ref double rad)
        {
            if (RawEngineOnThisThread || index == 2) return;
            var lonC = LongTermFit.PlanetLonCoefficients[index];
            if (lonC.Length == 0) return;
            var basis = LongTermFit.PlanetBasis(index, T);
            lon -= LongTermFit.Evaluate(lonC, basis) * ArcminToRad;
            lat -= LongTermFit.Evaluate(LongTermFit.PlanetLatCoefficients[index], basis) * ArcminToRad;
            rad /= 1 + LongTermFit.Evaluate(LongTermFit.PlanetRadCoefficients[index], basis) * 1e-6;
        }

        /// <summary>Which VSOP87 body a model belongs to (index into the vsop table), or -1.</summary>
        private static int VsopIndex(vsop_model_t model)
        {
            for (int i = 0; i < vsop.Length; i++)
                if (ReferenceEquals(model.lon.series, vsop[i].lon.series)) return i;
            return -1;
        }

        /// <summary>Earth: correct VSOP87 heliocentric ecliptic longitude and latitude (radians). T: TT centuries since J2000.</summary>
        internal static void CorrectEarth(double T, ref double lon, ref double lat)
        {
            if (RawEngineOnThisThread) return;
            var basis = LongTermFit.SunBasis(T);
            // Fitted to the geocentric Sun: Earth's longitude error equals the Sun's, its latitude error is the negative.
            lon -= LongTermFit.Evaluate(LongTermFit.SunLonCoefficients, basis) * ArcminToRad;
            lat += LongTermFit.Evaluate(LongTermFit.SunLatCoefficients, basis) * ArcminToRad;
        }
    }

    /// <summary>Basis functions and coefficients (arcminutes) of the long-term corrections.</summary>
    public static partial class LongTermFit
    {
        /// <summary>Corrections are fitted on 3000 BCE – 3000 CE; beyond that the basis is held at the edge value.</summary>
        public const double MinT = -50.0, MaxT = 10.0;

        public static double Evaluate(double[] c, double[] basis)
        {
            if (c.Length != basis.Length) return 0; // coefficients not generated yet
            double v = 0;
            for (int i = 0; i < c.Length; i++) v += c[i] * basis[i];
            return v;
        }

        private static double Clamp(double T) => T < MinT ? MinT : T > MaxT ? MaxT : T;

        /// <summary>Mean anomalies (degrees, T in centuries) for the planet basis: [deg at J2000, deg per century].</summary>
        private static readonly double[,] MeanAnomaly =
        {
            { 174.7948, 149472.5153 }, { 50.4161, 58517.8039 }, { 357.5291, 35999.0503 }, { 19.3730, 19139.8585 },
            { 20.0202, 3034.6874 }, { 317.0207, 1222.1138 }, { 141.0498, 428.4670 }, { 256.2250, 218.4595 },
        };

        /// <summary>
        /// Planet basis: polynomial of degree 4 in T, plus T^0..T^3 times sine/cosine of the planet's mean anomaly and
        /// its double, and for the giant planets the near-resonant arguments (great inequality 2Mj−5Ms and its double, Mj−2Ms, Mj−Ms, 3M, Ms−2Mu, Mu−2Mn).
        /// </summary>
        public static double[] PlanetBasis(int index, double T)
        {
            double t = Clamp(T);
            const double rad = Math.PI / 180;
            double M(int i) => (MeanAnomaly[i, 0] + MeanAnomaly[i, 1] * T) * rad;
            var args = new List<double> { M(index), 2 * M(index) };
            if (index >= 4)
            {
                args.Add(2 * M(4) - 5 * M(5));
                args.Add(4 * M(4) - 10 * M(5));
                args.Add(M(4) - 2 * M(5));
                args.Add(M(4) - M(5));
                args.Add(3 * M(index));
                args.Add(M(5) - 2 * M(6));
                args.Add(M(6) - 2 * M(7));
            }
            var b = new double[5 + 4 * args.Count * 2];
            double p = 1;
            for (int k = 0; k <= 4; k++) { b[k] = p; p *= t; }
            int j = 5;
            for (int k = 0; k <= 3; k++)
            {
                double tk = Math.Pow(t, k);
                foreach (double a in args) { b[j++] = tk * Math.Sin(a); b[j++] = tk * Math.Cos(a); }
            }
            return b;
        }

        /// <summary>Sun (Earth's orbit): polynomial of degree 4 in T plus T^0..T^3 times harmonics of Earth's mean anomaly.</summary>
        public static double[] SunBasis(double T)
        {
            double t = Clamp(T);
            double m = (357.5291092 + 35999.0502909 * T) * Math.PI / 180;
            var b = new double[5 + 4 * 4];
            double p = 1;
            for (int k = 0; k <= 4; k++) { b[k] = p; p *= t; }
            int j = 5;
            for (int k = 0; k <= 3; k++)
            {
                double tk = Math.Pow(t, k);
                b[j++] = tk * Math.Sin(m); b[j++] = tk * Math.Cos(m);
                b[j++] = tk * Math.Sin(2 * m); b[j++] = tk * Math.Cos(2 * m);
            }
            return b;
        }

        /// <summary>
        /// Moon: polynomial of degree 4 in T plus T, T², T³ times sine and cosine of the main lunar arguments
        /// (mean elements from Meeus, Astronomical Algorithms ch. 47): secular drifts in those elements show up as
        /// periodic errors whose amplitude grows with time.
        /// </summary>
        public static double[] MoonBasis(double T, bool latitude)
        {
            double t = Clamp(T);
            const double rad = Math.PI / 180;
            double D = (297.8501921 + 445267.1114034 * T) * rad;
            double M = (357.5291092 + 35999.0502909 * T) * rad;
            double Mp = (134.9633964 + 477198.8675055 * T) * rad;
            double F = (93.2720950 + 483202.0175233 * T) * rad;
            double[] args = latitude ? new[] { F, Mp + F, Mp - F, 2 * D - F } : new[] { Mp, 2 * D - Mp, 2 * D, 2 * Mp, M, 2 * F };
            var b = new double[5 + 3 * args.Length * 2];
            double p = 1;
            for (int k = 0; k <= 4; k++) { b[k] = p; p *= t; }
            int i = 5;
            for (int k = 1; k <= 3; k++)
            {
                double tk = Math.Pow(t, k);
                foreach (double a in args) { b[i++] = tk * Math.Sin(a); b[i++] = tk * Math.Cos(a); }
            }
            return b;
        }
    }
}

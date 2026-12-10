// AstroTool: Pluto from a Chebyshev series fitted to JPL DE441 (see README.md here and PlutoFit.Coefficients.cs).
#nullable disable
using System;

namespace CosineKitty
{
    /// <summary>
    /// Pluto (the Pluto system's barycentre) from the solar-system barycentre, J2000 equator (ICRF), from JPL DE441:
    /// one Chebyshev series per piece (36,520.4 days) and coordinate for T = <see cref="MinT"/> … <see cref="MaxT"/> TT centuries
    /// from J2000 (April 9999 BCE – December 9999 CE, all of DE441 that JPL Horizons serves). The series is within 0.25″ of DE441 as seen from the barycentre.
    /// </summary>
    internal static partial class PlutoFit
    {
        internal const double MinTt = MinT * 36525;
        internal const double MaxTt = MaxT * 36525;

        internal static bool Covers(double tt) => tt >= MinTt && tt <= MaxTt;

        /// <summary>Barycentric position (AU) and velocity (AU/day) at TT days from J2000; clamped to the fitted span.</summary>
        internal static void State(double tt, out TerseVector r, out TerseVector v)
        {
            int count = Data.Length / (3 * Terms);
            double x = (Math.Min(Math.Max(tt, MinTt), MaxTt) - MinTt) / SegmentDays;
            int seg = Math.Min((int)x, count - 1);
            double u = 2 * (x - seg) - 1;

            // T_k(u) and its derivative k·U_{k-1}(u), by the two recurrences.
            Span<double> t = stackalloc double[Terms];
            Span<double> d = stackalloc double[Terms];
            t[0] = 1; d[0] = 0;
            t[1] = u; d[1] = 1;
            double uPrev = 1, uCur = 2 * u;   // U_0, U_1
            for (int k = 2; k < Terms; k++)
            {
                t[k] = 2 * u * t[k - 1] - t[k - 2];
                d[k] = k * uCur;
                double next = 2 * u * uCur - uPrev;
                uPrev = uCur;
                uCur = next;
            }

            Span<double> p = stackalloc double[3];
            Span<double> q = stackalloc double[3];
            int at = seg * 3 * Terms;
            for (int c = 0; c < 3; c++)
            {
                double sp = 0, sq = 0;
                for (int k = Terms - 1; k >= 0; k--)   // small terms first
                {
                    int coeff = Data[at + c * Terms + k];
                    sp += coeff * t[k];
                    sq += coeff * d[k];
                }
                p[c] = sp * Unit;
                q[c] = sq * Unit * (2 / SegmentDays);
            }
            r = new TerseVector(p[0], p[1], p[2]);
            v = new TerseVector(q[0], q[1], q[2]);
        }
    }
}

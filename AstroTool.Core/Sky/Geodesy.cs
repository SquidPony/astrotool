namespace AstroTool.Core.Sky;

/// <summary>
/// A geodesic between two places on the WGS84 ellipsoid: its length and the azimuths (degrees clockwise from true
/// north) at the start and at the end, the end one pointing onwards along the line.
/// </summary>
public readonly record struct Geodesic(double DistanceM, double InitialBearingDeg, double FinalBearingDeg);

/// <summary>Distances and bearings between places on the ellipsoid (WGS84).</summary>
public static class Geodesy
{
    /// <summary>WGS84 semi-major axis (m) and flattening (NIMA TR8350.2, 3rd ed., 2000, Table 3.1).</summary>
    public const double WgsA = 6378137.0, WgsF = 1 / 298.257223563;

    private const double Deg = Math.PI / 180;

    /// <summary>
    /// The inverse geodesic problem by Vincenty's method: T. Vincenty, "Direct and inverse solutions of geodesics on
    /// the ellipsoid with application of nested equations", Survey Review 23 (176), 88–93 (1975), eqs. (13)–(21),
    /// iterated on λ until it changes by less than 10⁻¹² rad. Accurate to well under a millimetre in length and
    /// 10⁻⁶° in azimuth for any pair of points that are not nearly antipodal (checked against Karney 2013's worked
    /// examples and GeographicLib's GeodSolve). For nearly antipodal points (within about half a degree of the
    /// opposite side of the Earth) the iteration does not converge: the result is then null rather than a wrong
    /// bearing. Also null for two coincident points, which have no bearing.
    /// <para>
    /// The bearing is geodetic: from the ellipsoid's normal and the meridian. An azimuth measured with a theodolite
    /// levelled by gravity (astronomic) differs by the Laplace correction, η·tan φ, where η is the east–west
    /// deflection of the vertical: a few arcseconds in most places, up to about 0.01° in high mountains.
    /// </para>
    /// </summary>
    public static Geodesic? Inverse(double lat1Deg, double lon1Deg, double lat2Deg, double lon2Deg,
        double a = WgsA, double f = WgsF)
    {
        if (!double.IsFinite(lat1Deg) || !double.IsFinite(lon1Deg) || !double.IsFinite(lat2Deg) || !double.IsFinite(lon2Deg)
            || Math.Abs(lat1Deg) > 90 || Math.Abs(lat2Deg) > 90) return null;
        double b = (1 - f) * a;
        double L = Wrap180(lon2Deg - lon1Deg) * Deg;
        double u1 = Math.Atan((1 - f) * Math.Tan(lat1Deg * Deg)), u2 = Math.Atan((1 - f) * Math.Tan(lat2Deg * Deg));
        double sinU1 = Math.Sin(u1), cosU1 = Math.Cos(u1), sinU2 = Math.Sin(u2), cosU2 = Math.Cos(u2);
        double lambda = L, sinSigma = 0, cosSigma = 0, sigma = 0, cos2Alpha = 0, cos2SigmaM = 0, sinLambda = 0, cosLambda = 0;
        bool converged = false;
        for (int iter = 0; iter < 200; iter++)
        {
            sinLambda = Math.Sin(lambda); cosLambda = Math.Cos(lambda);
            double p = cosU2 * sinLambda, q = cosU1 * sinU2 - sinU1 * cosU2 * cosLambda;
            sinSigma = Math.Sqrt(p * p + q * q);
            if (sinSigma == 0) return null; // coincident points (or the poles): no bearing
            cosSigma = sinU1 * sinU2 + cosU1 * cosU2 * cosLambda;
            sigma = Math.Atan2(sinSigma, cosSigma);
            double sinAlpha = cosU1 * cosU2 * sinLambda / sinSigma;
            cos2Alpha = 1 - sinAlpha * sinAlpha;
            cos2SigmaM = cos2Alpha != 0 ? cosSigma - 2 * sinU1 * sinU2 / cos2Alpha : 0; // equatorial line: cos²α = 0
            double c = f / 16 * cos2Alpha * (4 + f * (4 - 3 * cos2Alpha));
            double prev = lambda;
            lambda = L + (1 - c) * f * sinAlpha
                * (sigma + c * sinSigma * (cos2SigmaM + c * cosSigma * (-1 + 2 * cos2SigmaM * cos2SigmaM)));
            if (Math.Abs(lambda) > Math.PI) return null; // nearly antipodal: the method breaks down
            if (Math.Abs(lambda - prev) < 1e-12) { converged = true; break; }
        }
        if (!converged) return null;
        double uSq = cos2Alpha * (a * a - b * b) / (b * b);
        double A = 1 + uSq / 16384 * (4096 + uSq * (-768 + uSq * (320 - 175 * uSq)));
        double B = uSq / 1024 * (256 + uSq * (-128 + uSq * (74 - 47 * uSq)));
        double deltaSigma = B * sinSigma * (cos2SigmaM + B / 4 * (cosSigma * (-1 + 2 * cos2SigmaM * cos2SigmaM)
            - B / 6 * cos2SigmaM * (-3 + 4 * sinSigma * sinSigma) * (-3 + 4 * cos2SigmaM * cos2SigmaM)));
        double s = b * A * (sigma - deltaSigma);
        double a1 = Math.Atan2(cosU2 * sinLambda, cosU1 * sinU2 - sinU1 * cosU2 * cosLambda) / Deg;
        double a2 = Math.Atan2(cosU1 * sinLambda, -sinU1 * cosU2 + cosU1 * sinU2 * cosLambda) / Deg;
        return new Geodesic(s, Mod360(a1), Mod360(a2));
    }

    private static double Wrap180(double x) => ((x % 360) + 540) % 360 - 180;
    private static double Mod360(double x) => ((x % 360) + 360) % 360;
}

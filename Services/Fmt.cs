// Fmt.cs - one small helper to show numbers the same way everywhere.
using System.Globalization;
namespace QueueTools.Services;

public static class Fmt
{
    public static string F(double v, int d = 4) =>
        double.IsPositiveInfinity(v) ? "inf" : double.IsNegativeInfinity(v) ? "-inf"
        : double.IsNaN(v) ? "-" : v.ToString("F" + d, CultureInfo.InvariantCulture);
}

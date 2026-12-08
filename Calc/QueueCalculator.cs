// QueueCalculator.cs - formulas for M/M/c, M/G/c and G/G/c (taken from the formula sheet).
// No page code here. Rates are "per time unit", times are in that same time unit.
using System.Globalization;
namespace QueueTools.Calc;

public enum CalcModel { MMc, MGc, GGc }
public enum DistKind { Normal, Uniform }

/// <summary>A time distribution typed by the user: Normal (mean, sd) or Uniform (min, max).</summary>
public class TimeDist
{
    public DistKind Kind { get; set; } = DistKind.Normal;
    public double P1 { get; set; } = 2;      // Normal: mean      | Uniform: minimum (a)
    public double P2 { get; set; } = 0.5;    // Normal: std dev   | Uniform: maximum (b)

    public double Mean => Kind == DistKind.Normal ? P1 : (P1 + P2) / 2;
    public double Variance => Kind == DistKind.Normal ? P2 * P2 : (P2 - P1) * (P2 - P1) / 12.0;

    public string Check(string name)
    {
        if (Kind == DistKind.Normal)
            return P1 > 0 && P2 >= 0 ? "" : $"{name} Normal: mean must be more than 0 and std deviation cannot be negative.";
        return P1 >= 0 && P2 > P1 ? "" : $"{name} Uniform: need 0 <= minimum < maximum.";
    }
}

public class CalcResult
{
    public string Error { get; set; } = "";
    public bool Stable { get; set; }
    public int Servers { get; set; }
    public double Lambda { get; set; }
    public double Mu { get; set; }
    public double OfferedLoad { get; set; }      // a = lambda / mu
    public double Rho { get; set; }
    public double Idle => 1 - Rho;
    public double P0 { get; set; }
    public double Ca2 { get; set; }
    public double Cs2 { get; set; }
    public double Lq { get; set; }
    public double Wq { get; set; }
    public double W { get; set; }
    public double L { get; set; }
    public double[] ServerUtilization { get; set; } = Array.Empty<double>();
    public List<string> Steps { get; } = new();   // the calculation shown line by line
}

public static class QueueCalculator
{
    static string N(double v) => v.ToString("0.####", CultureInfo.InvariantCulture);

    // ---------- the three public models ----------
    public static CalcResult MMc(int c, double lambda, double mu)
    {
        var r = Start(c, lambda, mu);
        if (r.Error != "" || !r.Stable) return r;
        r.Lq = MMcLq(r);
        r.Steps.Add("Lq = P0 * a^c * rho / (c! (1 - rho)^2) = " + N(r.Lq));
        return Finish(r);
    }

    public static CalcResult MGc(int c, double lambda, TimeDist service)
    {
        string bad = service.Check("Service");
        if (bad != "") return new CalcResult { Error = bad };
        var r = Start(c, lambda, 1 / service.Mean);
        if (r.Error != "" || !r.Stable) return r;
        r.Cs2 = service.Variance / Math.Pow(1 / r.Mu, 2);
        r.Steps.Add($"Cs^2 = variance / (1/mu)^2 = {N(service.Variance)} / {N(Math.Pow(1 / r.Mu, 2))} = {N(r.Cs2)}");
        r.Lq = MMcLq(r) * (1 + r.Cs2) / 2;
        r.Steps.Add($"Lq = Lq(M/M/c) * (1 + Cs^2) / 2 = {N(r.Lq)}");
        return Finish(r);
    }

    public static CalcResult GGc(int c, TimeDist arrival, TimeDist service)
    {
        string bad = arrival.Check("Arrival") + service.Check("Service");
        if (bad != "") return new CalcResult { Error = bad };
        var r = Start(c, 1 / arrival.Mean, 1 / service.Mean);
        if (r.Error != "" || !r.Stable) return r;
        r.Ca2 = arrival.Variance / Math.Pow(1 / r.Lambda, 2);
        r.Cs2 = service.Variance / Math.Pow(1 / r.Mu, 2);
        r.Steps.Add($"Ca^2 = {N(r.Ca2)},  Cs^2 = {N(r.Cs2)}");
        if (c == 1)   // single server: the G/G/1 formula of the sheet
        {
            double p2 = r.Rho * r.Rho;
            r.Lq = p2 * (1 + r.Cs2) * (r.Ca2 + p2 * r.Cs2) / (2 * (1 - r.Rho) * (1 + p2 * r.Cs2));
            r.Steps.Add("Lq = rho^2 (1+Cs^2)(Ca^2 + rho^2 Cs^2) / (2(1-rho)(1+rho^2 Cs^2)) = " + N(r.Lq));
        }
        else          // several servers: Allen-Cunneen
        {
            r.Lq = MMcLq(r) * (r.Ca2 + r.Cs2) / 2;
            r.Steps.Add($"Lq = Lq(M/M/c) * (Ca^2 + Cs^2) / 2 = {N(r.Lq)}");
        }
        return Finish(r);
    }

    // ---------- shared small steps ----------
    // checks the inputs, then fills a, rho and P0 (the same for all three models)
    static CalcResult Start(int c, double lambda, double mu)
    {
        var r = new CalcResult { Servers = c, Lambda = lambda, Mu = mu };
        if (c < 1) { r.Error = "Servers must be at least 1."; return r; }
        if (!(lambda > 0) || !(mu > 0) || double.IsInfinity(mu)) { r.Error = "Rates and times must be more than 0."; return r; }

        r.OfferedLoad = lambda / mu;
        r.Rho = lambda / (c * mu);
        r.Stable = r.Rho < 1;
        r.Steps.Add($"a = lambda / mu = {N(lambda)} / {N(mu)} = {N(r.OfferedLoad)}");
        r.Steps.Add($"rho = lambda / (c * mu) = {N(lambda)} / ({c} * {N(mu)}) = {N(r.Rho)}");
        if (!r.Stable) { r.Error = "rho is 1 or more, so the queue grows forever. Add servers or reduce the arrival rate."; return r; }

        // P0 = [ sum(n = 0..c-1) a^n / n!  +  a^c / (c! (1 - rho)) ]^-1
        double sum = 0, term = 1;                 // term = a^n / n!
        for (int n = 0; n < c; n++) { sum += term; term *= r.OfferedLoad / (n + 1); }
        r.P0 = 1 / (sum + term / (1 - r.Rho));    // after the loop, term = a^c / c!
        r.Steps.Add("P0 = " + N(r.P0));
        return r;
    }

    // Lq of the exact M/M/c model: P0 * a^c * rho / (c! (1 - rho)^2)
    static double MMcLq(CalcResult r)
    {
        double term = 1;                          // a^c / c!
        for (int n = 1; n <= r.Servers; n++) term *= r.OfferedLoad / n;
        return r.P0 * term * r.Rho / Math.Pow(1 - r.Rho, 2);
    }

    // Wq, W, L and the utilization of each server
    static CalcResult Finish(CalcResult r)
    {
        r.Wq = r.Lq / r.Lambda;
        r.W = r.Wq + 1 / r.Mu;
        r.L = r.Lambda * r.W;
        r.ServerUtilization = Enumerable.Repeat(r.Rho, r.Servers).ToArray();   // servers share the load equally
        r.Steps.Add($"Wq = Lq / lambda = {N(r.Wq)}");
        r.Steps.Add($"W = Wq + 1/mu = {N(r.W)}");
        r.Steps.Add($"L = lambda * W = {N(r.L)}");
        return r;
    }
}

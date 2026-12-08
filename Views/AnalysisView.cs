// AnalysisView.cs - the Analysis tool screen: chi-square tests on the chosen CSV file.
// It runs again whenever the file changes, and the "Run test" button runs it on demand.
// All calculations are in the Analysis folder; this file only shows the report.
using System.Windows;
using System.Windows.Controls;
using QueueingModel;
using QueueTools.Services;
using static QueueTools.Services.Fmt;
namespace QueueTools.Views;

public class AnalysisView : ScrollViewer
{
    readonly DataState data;
    double alpha = 0.05;
    readonly TextBlock fileText = Ui.Text("", 13, true);
    readonly StackPanel content = new();

    public AnalysisView(DataState data)
    {
        this.data = data;
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
        var root = new StackPanel { Margin = new Thickness(16) };
        Content = root;
        root.Children.Add(Ui.Text("Analysis: chi-square testing", 21, true));
        root.Children.Add(Ui.Note("Tests which distribution fits the inter-arrival and service times, then picks the queue model. Choose another file with the upload box in the side panel."));

        var alphas = new[] { 0.01, 0.05, 0.10 };
        root.Children.Add(Ui.Card(null, fileText, Ui.Wrap(
            Ui.Combo("Significance level α", new[] { "0.01", "0.05", "0.10" }, 1, i => { alpha = alphas[i]; Run(); }, 120),
            Ui.Btn("Run chi-square test on this file", Run))));
        root.Children.Add(content);

        data.Changed += Run;      // a new file was chosen: test it straight away
        Run();
    }

    void Run()
    {
        fileText.Text = "File: " + data.Name;
        content.Children.Clear();
        try { Show(AnalysisRunner.Run(data.Path, alpha)); }
        catch (Exception ex) { content.Children.Add(Ui.Card(null, Ui.Text("ERROR: " + ex.Message, 13, true, Ui.Bad))); }
    }

    // ---------- the report, step by step (same steps as the old console program) ----------
    void Show(AnalysisReport r)
    {
        var o = content.Children;
        o.Add(Ui.Card("Step 1: Read data",
            Ui.Text($"Columns used: {r.ArrivalHeader}, {r.StartHeader}, {r.EndHeader}"),
            Ui.Text($"Patients: {r.Patients}  |  Inter-arrival times: {r.InterArrivalCount}  |  Service times: {r.Patients}"),
            Ui.Note("Inter-arrival = arrival(i) − arrival(i−1);  Service time = service end − service start.")));

        o.Add(Ui.Card("Step 2: Means, variances, λ, μ, ρ",
            Ui.Text($"Mean inter-arrival = {F(r.Arrival.Mean)} min, variance = {F(r.Arrival.Variance)}"),
            Ui.Text($"Mean service time = {F(r.Service.Mean)} min, variance = {F(r.Service.Variance)}, min = {F(r.Service.Min)}, max = {F(r.Service.Max)}"),
            Ui.Text($"λ = 1 / {F(r.Arrival.Mean)} = {F(r.Lambda)} per min"),
            Ui.Text($"μ = 1 / {F(r.Service.Mean)} = {F(r.Mu)} per min"),
            Ui.Text($"ρ = λ / μ = {F(r.Lambda)} / {F(r.Mu)} = {F(r.Rho)}", 13, true),
            Ui.Text($"Observed average waiting time in the data = {F(r.ObservedWait)} min"),
            Ui.Text($"Patients already waiting when service started: {r.WaitingAtOpening}")));

        o.Add(Ui.Text("Step 3: Chi-square tests on several distributions", 15, true));
        o.Add(Ui.Note("chi-square = Σ (Observed − Expected)² / Expected, expected = n · (F(upper) − F(lower)). A distribution FITS when chi-square ≤ critical value (equivalently p-value > α)."));
        o.Add(Block(r.ArrivalTest));
        o.Add(Block(r.ServiceTest));

        o.Add(Ui.Card("Step 4: Distributions used and why this model",
            Ui.Text($"Arrival process: {r.ArrivalTest.Verdict}  → letter {r.ArrivalTest.Letter}"),
            Ui.Text($"Service process: {r.ServiceTest.Verdict}  → letter {r.ServiceTest.Letter}"),
            Ui.Note("Rules: both Exponential = M/M/1;  only arrivals Exponential = M/G/1;  otherwise = G/G/1. (Geometric is the whole-minute Exponential, so it counts as M.)"),
            Ui.Text($"Selected model = {r.ModelName} because {r.Decision.Rule}.", 13, true)));

        var step5 = Ui.Card($"Step 5: {r.ModelName} calculations");
        var b = Ui.Body(step5);
        if (r.Rho >= 1 || r.Metrics == null)
        {
            b.Children.Add(Ui.Text($"ρ = {F(r.Rho)} ≥ 1 → UNSTABLE. Arrivals are faster than service, so Lq, Wq, W, L cannot be calculated.", 13, true, Ui.Bad));
            b.Children.Add(Ui.Text($"Proof from data: first patient waited {F(r.FirstWait, 1)} min, last patient waited {F(r.LastWait, 1)} min."));
        }
        else
        {
            var m = r.Metrics;
            b.Children.Add(Ui.Text($"Stability check: ρ = {F(r.Rho)} < 1 → stable, formulas can be used.", 13, false, Ui.Good));
            var rows = new List<object[]> { new object[] { "λ (arrival rate)", F(m.Lambda) + " per min" }, new object[] { "μ (service rate)", F(m.Mu) + " per min" } };
            foreach (var (label, value) in m.Extras) rows.Add(new object[] { label, F(value) });
            rows.Add(new object[] { "ρ (utilization)", F(m.Rho) });
            rows.Add(new object[] { "Idle time (1 − ρ)", F(m.IdleProbability) });
            rows.Add(new object[] { "Lq (avg in queue)", F(m.Lq) });
            rows.Add(new object[] { "Wq (avg wait in queue)", F(m.Wq) + " min" });
            rows.Add(new object[] { "W (avg time in system)", F(m.W) + " min" });
            rows.Add(new object[] { "L (avg in system)", F(m.L) });
            b.Children.Add(Ui.Table(new[] { "Measure", "Value" }, rows));
            b.Children.Add(Ui.Note($"Observed average wait in the data = {F(r.ObservedWait)} min versus formula Wq = {F(m.Wq)} min." +
                (r.WaitingAtOpening > 0 ? $" The formulas describe the steady state. The {r.WaitingAtOpening} patients waiting before opening add extra waiting that the formulas do not include." : "")));
        }
        o.Add(step5);
    }

    // all tests for ONE variable (arrivals or service)
    static UIElement Block(VariableAnalysis a)
    {
        var card = Ui.Card("Distribution tests: " + a.Label);
        var b = Ui.Body(card);
        b.Children.Add(Ui.Text($"n = {a.Stats.Count}, mean = {F(a.Stats.Mean)}, variance = {F(a.Stats.Variance)}, min = {F(a.Stats.Min)}, max = {F(a.Stats.Max)}"));
        if (a.Deterministic)
        {
            b.Children.Add(Ui.Text("Variance is 0: every value is identical, so the variable is Deterministic (no test needed).", 13, true));
            return card;
        }
        if (a.Discrete) b.Children.Add(Ui.Note("Data are whole numbers (rounded to the minute): bins are built on half-minute edges (e.g. 1.5, 2.5, 3.5)."));
        b.Children.Add(Ui.Note($"Bins with expected count < {ChiSquareTest.MinExpected:F0} are merged with a neighbour. df = bins − 1 − parameters."));

        foreach (var f in a.Fits) b.Children.Add(FitCard(f));
        foreach (var s in a.Skipped) b.Children.Add(Ui.Note(s));

        b.Children.Add(Ui.Text($"Summary ({a.Label})", 13, true));
        b.Children.Add(Ui.Table(new[] { "Distribution", "Chi-sq", "df", "Critical", "p-value", "Result" }, a.Fits.Select(f => f.Testable
            ? new object[] { f.Distribution.Name, F(f.Statistic), f.DegreesOfFreedom, F(f.CriticalValue), F(f.PValue, 6), Ui.Text(f.Fits ? "FITS" : "rejected", 12.5, true, f.Fits ? Ui.Good : Ui.Bad) }
            : new object[] { f.Distribution.Name, "-", f.DegreesOfFreedom, "-", "-", "not testable (df < 1)" })));

        if (a.Accepted != null)
            b.Children.Add(Ui.Text($"⇒ {a.Label} follow the {a.Accepted.Distribution.Name} distribution (highest p-value among those that fit).", 13, true));
        else
            b.Children.Add(Ui.Text($"⇒ No tested distribution fits {a.Label}. Treated as General (G)." +
                (a.Closest != null ? $" Lowest chi-square among the testable ones: {a.Closest.Distribution.Name} ({F(a.Closest.Statistic)}), still rejected." : "") +
                (a.Fits.Any(f => !f.Testable) ? " Distributions marked 'not testable' had too few bins (df < 1), so they could be neither accepted nor rejected." : ""), 13, true));
        return card;
    }

    // one chi-square table for one distribution
    static UIElement FitCard(FitResult r)
    {
        var p = new StackPanel { Margin = new Thickness(0, 8, 0, 0) };
        p.Children.Add(Ui.Text($"{r.Distribution.Name}  ({r.Distribution.ParameterText})", 13, true));
        p.Children.Add(Ui.Table(new[] { "Bin", "Lower", "Upper", "Observed", "Expected", "Chi-sq" },
            r.Bins.Select((x, i) => new object[] { i + 1, F(x.Lower), F(x.Upper), x.Observed, F(x.Expected), F(x.Contribution) })));
        if (!r.Testable)
            p.Children.Add(Ui.Note($"df = {r.Bins.Count} bins − 1 − {r.Distribution.ParameterCount} parameter(s) = {r.DegreesOfFreedom} → test NOT possible (needs df ≥ 1)."));
        else
        {
            p.Children.Add(Ui.Text($"Chi-square = {F(r.Statistic)}, df = {r.Bins.Count} − 1 − {r.Distribution.ParameterCount} = {r.DegreesOfFreedom}, critical ({F(r.Alpha, 3)}) = {F(r.CriticalValue)}, p-value = {F(r.PValue, 6)}"));
            p.Children.Add(Ui.Text(r.Fits ? "→ chi-square ≤ critical: FITS" : "→ chi-square > critical: REJECTED", 13, true, r.Fits ? Ui.Good : Ui.Bad));
        }
        return p;
    }
}

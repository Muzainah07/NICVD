// AnalysisRunner.cs - runs steps 1 to 5 of the old console program and returns everything in one object.
// The page only shows this report; no calculation happens in the page.
namespace QueueingModel;
using System;
using System.Globalization;
using System.IO;
public class AnalysisReport
{
    public string ArrivalHeader { get; set; } = "";
    public string StartHeader { get; set; } = "";
    public string EndHeader { get; set; } = "";
    public int Patients { get; set; }
    public int InterArrivalCount { get; set; }
    public SampleStats Arrival { get; set; } = null!;
    public SampleStats Service { get; set; } = null!;
    public double Lambda { get; set; }
    public double Mu { get; set; }
    public double Rho { get; set; }
    public double ObservedWait { get; set; }
    public int WaitingAtOpening { get; set; }
    public double FirstWait { get; set; }
    public double LastWait { get; set; }
    public VariableAnalysis ArrivalTest { get; set; } = null!;
    public VariableAnalysis ServiceTest { get; set; } = null!;
    public ModelDecision Decision { get; set; } = null!;
    public string ModelName { get; set; } = "";
    public QueueMetrics? Metrics { get; set; }          // null when rho >= 1 (unstable)
}

public static class AnalysisRunner
{
    public static AnalysisReport Run(string path, double alpha)
    {
        // STEP 1: read the file
        var (headers, rows) = DataLoader.ReadCsv(path);
        int ac = FindColumn(headers, "arrival", "min");
        int sc = FindColumn(headers, "start", "min");
        int ec = FindColumn(headers, "end", "min");
        var patients = DataLoader.BuildRecords(rows, ac, sc, ec);

        var interArrivals = new List<double>();
        for (int i = 1; i < patients.Count; i++) interArrivals.Add(patients[i].Arrival - patients[i - 1].Arrival);
        var serviceTimes = patients.Select(p => p.ServiceTime).ToList();

        // STEP 2: means, variances, lambda, mu, rho
        var arr = new SampleStats(interArrivals);
        var svc = new SampleStats(serviceTimes);
        double lambda = 1.0 / arr.Mean, mu = 1.0 / svc.Mean, rho = lambda / mu;
        double firstStart = patients[0].ServiceStart;

        // STEP 3 + 4: chi-square tests, then the model choice
        var arrTest = DistributionAnalysis.Analyze("Inter-arrival times", interArrivals, alpha);
        var svcTest = DistributionAnalysis.Analyze("Service times", serviceTimes, alpha);
        var decision = ModelSelector.Decide(arrTest, svcTest);

        // STEP 5: formulas (only when stable)
        QueueMetrics? m = null;
        if (rho < 1)
            m = decision.Model == ModelType.MM1 ? QueueModels.MM1(lambda, mu)
              : decision.Model == ModelType.MG1 ? QueueModels.MG1(lambda, mu, svc.Variance)   // sigma^2 = variance of service time
              : QueueModels.GG1(lambda, mu, arr.Variance, svc.Variance);

        return new AnalysisReport
        {
            ArrivalHeader = headers[ac], StartHeader = headers[sc], EndHeader = headers[ec],
            Patients = patients.Count, InterArrivalCount = interArrivals.Count,
            Arrival = arr, Service = svc, Lambda = lambda, Mu = mu, Rho = rho,
            ObservedWait = patients.Average(p => p.Wait),
            WaitingAtOpening = patients.Count(p => p.Arrival < firstStart),
            FirstWait = patients[0].Wait, LastWait = patients[^1].Wait,
            ArrivalTest = arrTest, ServiceTest = svcTest, Decision = decision,
            ModelName = decision.Model == ModelType.MM1 ? "M/M/1" : decision.Model == ModelType.MG1 ? "M/G/1" : "G/G/1",
            Metrics = m
        };
    }

    // Finds the column whose header contains both words (e.g. "arrival" and "min").
    static int FindColumn(string[] headers, string word1, string word2)
    {
        for (int i = 0; i < headers.Length; i++)
        {
            string h = headers[i].ToLowerInvariant();
            if (h.Contains(word1) && h.Contains(word2)) return i;
        }
        throw new InvalidDataException($"No column header contains '{word1}' and '{word2}'.");
    }
}

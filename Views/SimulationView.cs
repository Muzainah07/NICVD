// SimulationView.cs - the Simulation tool screen. It only collects the settings, calls Simulator.Run
// (the logic in the Logic folder) and shows the answer. No queue calculation is done here.
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using QueueSim.Logic;
using static QueueTools.Services.Fmt;
namespace QueueTools.Views;

public class SimulationView : ScrollViewer
{
    // colours: index 0 = FIFO, 1..3 = priority 1..3
    static readonly Brush[] Col = { Ui.Hex("#3b82f6"), Ui.Hex("#ef4444"), Ui.Hex("#f59e0b"), Ui.Hex("#22c55e") };

    readonly Settings s = new();                         // everything the user types
    readonly WrapPanel preRow = new();                   // preemptive / non-preemptive choice
    readonly WrapPanel paramPanel = new();               // fields that change with the model
    readonly WrapPanel metrics = new();                  // utilization and basic metrics
    readonly TextBlock stability = Ui.Text("");
    readonly TextBlock source = Ui.Note("");
    readonly StackPanel outPanel = new() { Visibility = Visibility.Collapsed };
    RadioButton rbMM = null!, rbFifo = null!;

    public SimulationView()
    {
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
        var root = new StackPanel { Margin = new Thickness(16) };
        Content = root;
        root.Children.Add(Ui.Text("Queue Simulator", 21, true));
        root.Children.Add(Ui.Note("General discrete-event simulator: FIFO or priority, M/M/c, M/G/c and G/G/c with any number of servers. Times are in minutes."));

        // 1. mechanism
        rbFifo = Ui.Radio("mech", "Standard (FIFO)", true, () => { s.Priority = false; Refresh(); });
        preRow.Children.Add(Ui.Radio("pre", "Non-preemptive (a started service is never interrupted)", true, () => { s.Preemptive = false; Refresh(); }));
        preRow.Children.Add(Ui.Radio("pre", "Preemptive resume (a higher priority customer takes the server, the interrupted one continues later)", false, () => { s.Preemptive = true; Refresh(); }));
        root.Children.Add(Ui.Card("1. Mechanism", Ui.Wrap(rbFifo,
            Ui.Radio("mech", "Priority (1 highest, 2 medium, 3 lowest, assigned randomly)", false, () => { s.Priority = true; Refresh(); })), preRow));

        // 2. model
        rbMM = Ui.Radio("model", "M/M/c", true, () => { s.Model = "MM"; BuildParams(); Refresh(); });
        root.Children.Add(Ui.Card("2. Queue model",
            Ui.Wrap(rbMM,
                Ui.Radio("model", "M/G/c", false, () => { s.Model = "MG"; BuildParams(); Refresh(); }),
                Ui.Radio("model", "G/G/c", false, () => { s.Model = "GG"; BuildParams(); Refresh(); }),
                Ui.Btn("Hospital example", Example, true)),
            paramPanel, source));

        // utilization + run button
        root.Children.Add(Ui.Card("Utilization and basic metrics", metrics, stability, Ui.Btn("Run simulation", Run)));
        root.Children.Add(outPanel);

        BuildParams();
        Refresh();
    }

    // ---------- input fields (they change with the model) ----------
    void BuildParams()
    {
        paramPanel.Children.Clear();
        void Add(UIElement e) => paramPanel.Children.Add(e);
        Add(Ui.Num("Servers (number of servers)", s.Servers, v => { s.Servers = (int)v; Refresh(); }));
        Add(Ui.Num("Servers start at (min, 0 = from the start)", s.ServerStart, v => { s.ServerStart = v; Refresh(); }));

        if (s.Model == "GG")
        {
            Add(Ui.Combo("Arrival distribution", new[] { "Uniform", "Normal" }, s.ArrivalDist == "U" ? 0 : 1,
                i => { s.ArrivalDist = i == 0 ? "U" : "N"; BuildParams(); Refresh(); }));
            if (s.ArrivalDist == "U") { Add(Ui.Num("Arrival minimum (a)", s.ArrivalMin, v => { s.ArrivalMin = v; Refresh(); })); Add(Ui.Num("Arrival maximum (b)", s.ArrivalMax, v => { s.ArrivalMax = v; Refresh(); })); }
            else { Add(Ui.Num("Arrival mean", s.ArrivalMean, v => { s.ArrivalMean = v; Refresh(); })); Add(Ui.Num("Arrival std deviation", s.ArrivalStd, v => { s.ArrivalStd = v; Refresh(); })); }
        }
        else Add(Ui.Num("Arrival rate λ (customers/min)", s.ArrivalRate, v => { s.ArrivalRate = v; Refresh(); }));

        if (s.Model == "MM") Add(Ui.Num("Service rate μ (customers/min)", s.ServiceRate, v => { s.ServiceRate = v; Refresh(); }));
        else
        {
            Add(Ui.Combo("Service distribution", new[] { "Uniform", "Normal" }, s.ServiceDist == "U" ? 0 : 1,
                i => { s.ServiceDist = i == 0 ? "U" : "N"; BuildParams(); Refresh(); }));
            if (s.ServiceDist == "U") { Add(Ui.Num("Service minimum (a)", s.ServiceMin, v => { s.ServiceMin = v; Refresh(); })); Add(Ui.Num("Service maximum (b)", s.ServiceMax, v => { s.ServiceMax = v; Refresh(); })); }
            else { Add(Ui.Num("Service mean", s.ServiceMean, v => { s.ServiceMean = v; Refresh(); })); Add(Ui.Num("Service std deviation", s.ServiceStd, v => { s.ServiceStd = v; Refresh(); })); }
        }
        if (s.Model == "GG") Add(Ui.Num("Customers to generate.", s.Customers, v => { s.Customers = (int)v; Refresh(); }));
    }

    void Example()
    {
        rbMM.IsChecked = true; rbFifo.IsChecked = true;
        s.Model = "MM"; s.Priority = false; s.Servers = 1; s.ServerStart = 120; s.ArrivalRate = 0.4558; s.ServiceRate = 0.4906;
        BuildParams(); Refresh();
    }

    // ---------- preview (utilization, stability) ----------
    void Refresh()
    {
        outPanel.Visibility = Visibility.Collapsed;
        preRow.Visibility = s.Priority ? Visibility.Visible : Visibility.Collapsed;
        metrics.Children.Clear();
        var errors = Validator.Check(s);
        if (errors.Count > 0) { stability.Text = "Please fix: " + string.Join(" ", errors); stability.Foreground = Ui.Bad; source.Text = ""; return; }

        var p = Simulator.GetPreview(s);
        foreach (var (value, label) in new (string, string)[]
        {
            (F(p.ArrivalRate, 4) + "/min", "Arrival rate λ"), (F(p.ServiceRate, 4) + "/min", "Service rate μ per server"),
            (F(p.MeanService) + " min", "Mean service time"), (p.Servers.ToString(), "Servers c"),
            (p.ServerStart + " min", "Servers start at"), (F(p.Utilization * 100, 1) + "%", "Utilization = utilized server time ÷ total service time"),
            (p.Customers.ToString(), "Customers generated")
        }) metrics.Children.Add(Ui.Kpi(value, label, 175));

        (stability.Text, stability.Foreground) = p.Stability switch
        {
            "ok" => ("Stable: ρ < 1, the queue stays under control.", Ui.Good),
            "warn" => ("Stable but congested: ρ is close to 1, long waits are expected.", Ui.Warn),
            _ => ("Unstable: ρ ≥ 1, the queue keeps growing while customers arrive.", Ui.Bad)
        };

        string k1 = ModelInfo.ArrivalKind(s), k2 = ModelInfo.ServiceKind(s);
        string Fm(string k) => k == "U" ? "Uniform, x = a + (b−a)·R" : "Normal, z = Φ⁻¹(R) and x = mean + σ·z";
        source.Text = (k1 == "M"
            ? $"Arrivals: Poisson cumulative table, P(x) = e^−λ·λ^x / x! with λ = {F(s.ArrivalRate, 4)}. Lookup = previous cumulative probability + 0.00001 (first row 0). A random number is searched in the lookup column to give the minutes between arrivals, and customer 1 arrives at time 0. Generation stops when the cumulative probability reaches 1, giving {p.Customers} rows, so {p.Customers} customers are generated and then their service times are generated."
            : $"Arrivals: {Fm(k1)}. You choose how many customers to generate.")
            + "\n" + (k2 == "M" ? "Service: x = ROUNDUP((−μ)·ln(R)), where μ is the service rate." : $"Service: {Fm(k2)}.");
    }

    // ---------- run ----------
    void Run()
    {
        var errors = Validator.Check(s);
        if (errors.Count > 0) { MessageBox.Show("Please fix: " + string.Join(" ", errors)); return; }
        ShowResults(Simulator.Run(s));
    }

    UIElement Legend(bool pri) => pri
        ? Ui.Wrap(Enumerable.Range(1, 3).Select(p => (UIElement)LegendItem(Col[p], "Priority " + p)).ToArray())
        : Ui.Wrap(LegendItem(Col[0], "Standard (no priority)"));
    static UIElement LegendItem(Brush c, string text) => new StackPanel
    {
        Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 14, 4),
        Children = { new Border { Width = 11, Height = 11, Background = c, CornerRadius = new CornerRadius(2), Margin = new Thickness(0, 0, 4, 0) }, Ui.Note(text) }
    };

    void ShowResults(RunResult r)
    {
        bool pri = s.Priority, pre = s.Priority && s.Preemptive;
        var C = r.Customers; int n = C.Count; var m = r.Summary;
        var o = outPanel.Children; o.Clear();

        // summary cards
        o.Add(Ui.Card("Simulation summary", Ui.Wrap(
            Ui.Kpi(m.TotalCustomers.ToString(), "Total customers"), Ui.Kpi(F(m.AvgInterArrival, 2), "Avg inter-arrival"),
            Ui.Kpi(F(m.AvgService, 2), "Avg service"), Ui.Kpi(F(m.AvgWait, 2), "Avg wait in queue"),
            Ui.Kpi(F(m.AvgTurnaround, 2), "Avg turnaround"), Ui.Kpi(F(m.AvgResponse, 2), "Avg response"),
            Ui.Kpi(m.MaxWait.ToString(), "Max wait"), Ui.Kpi(m.PeakQueue.ToString(), "Peak queue length"),
            Ui.Kpi(F(m.AvgQueueLength, 2), "Avg queue length"), Ui.Kpi(F(m.SystemUtilization * 100, 1) + "%", "System utilization"),
            Ui.Kpi($"{m.CustomersWaited} ({F(m.PercentWaited, 0)}%)", "Customers who waited"), Ui.Kpi(r.Span + " min", "Simulation ends at"))));

        // server-wise table
        var head = new List<string> { "Server", "Customers served" };
        if (pri) head.AddRange(new[] { "Priority 1", "Priority 2", "Priority 3" });
        head.AddRange(new[] { "Busy (min)", "Idle (min)", "Utilization", "" });
        object[] SrvRow(ServerRow x, string name, bool bar)
        {
            var cells = new List<object> { name, x.Served };
            if (pri) cells.AddRange(new object[] { x.Priority1, x.Priority2, x.Priority3 });
            cells.Add(x.Busy); cells.Add(F(x.Idle, 0)); cells.Add(F(x.Utilization * 100, 1) + "%");
            cells.Add(bar ? new ProgressBar { Width = 110, Height = 8, Maximum = 100, Value = x.Utilization * 100, Foreground = Ui.Accent } : "");
            return cells.ToArray();
        }
        var srvRows = r.ServerRows.Select((x, i) => SrvRow(x, "Server " + (i + 1), true)).ToList();
        srvRows.Add(SrvRow(r.Total, "All servers", false));
        o.Add(Ui.Card("Server-wise performance", Ui.Table(head.ToArray(), srvRows, true)));

        // Gantt chart + preemption log
        var gantt = Ui.Card("Server Gantt chart", Legend(pri), Ui.ScrollGraph(Charts.Gantt(r, pri, Col)));
        //var gantt = Ui.Card("Server Gantt chart", Legend(pri), Ui.Scroll(Charts.Gantt(r, pri, Col)));
        if (pre) Ui.Body(gantt).Children.Add(Ui.Note("↻ = resumed after preemption (dashed outline)"));
        if (pre)
            Ui.Body(gantt).Children.Add(Ui.Note(r.PreemptionLog.Count == 0 ? "No preemption happened in this run."
                : "Preemption log\n" + string.Join("\n", r.PreemptionLog.Take(40)) + (r.PreemptionLog.Count > 40 ? $"\n... and {r.PreemptionLog.Count - 40} more" : "")));
        o.Add(gantt);

        // Poisson table (only when arrivals are M)
        if (r.PoissonTable != null)
            o.Add(Ui.Card("Poisson cumulative probability table (arrival lookup)", Ui.Table(
                new[] { "No. of mins between arrivals (x)", "P(x) = e^−λ·λ^x / x!", "Cumulative probability = Σ P(x)", "Cumulative probability LOOKUP" },
                r.PoissonTable.Select(w => new object[] { w.X, F(w.P, 5), F(w.Cumulative, 5), F(w.Lookup, 5) }))));

        // result table
        var th = new List<string> { "Customer", "Ran# (interarrival)", "Interarrival time", "Arrival" };
        if (pri) th.Add("Priority");
        th.AddRange(new[] { "Ran# (service)", "Service", "Start", "End", "Wait", "Turnaround", "Response", "Server" });
        var rows = C.Select(u =>
        {
            var c = new List<object> { u.Id, F(u.RanArrival, 2), u.InterArrival, u.Arrival };
            if (pri) c.Add(u.Priority);
            c.AddRange(new object[] { F(u.RanService, 2), u.Service, u.Start, u.End, u.Wait, u.Turnaround, u.Response, string.Join(", ", u.ServersUsed.Select(x => x + 1)) });
            return c.ToArray();
        }).ToList();
        var a = r.Averages;
        var avg = new List<object> { "Average", "", F(a.InterArrival, 2), F(a.Arrival, 2) };
        if (pri) avg.Add("");
        avg.AddRange(new object[] { "", F(a.Service, 2), F(a.Start, 2), F(a.End, 2), F(a.Wait, 2), F(a.Turnaround, 2), F(a.Response, 2), "" });
        rows.Add(avg.ToArray());
        o.Add(Ui.Card($"Result table ({n} customers)", Ui.Table(th.ToArray(), rows, true)));

        // charts
        /*List<Series> BySeries(Func<Customer, double> pick) => pri
            ? Enumerable.Range(1, 3).Select(p => new Series(Col[p], C.Where(u => u.Priority == p).Select(u => ((double)u.Id, pick(u))).ToList())).ToList()
            : new List<Series> { new Series(Col[0], C.Select(u => ((double)u.Id, pick(u))).ToList()) };

        o.Add(Ui.Card("Time vs number of arrivals", Charts.Plot(new List<Series> { new Series(Col[0], C.Select((u, i) => ((double)i + 1, (double)u.Arrival)).ToList()) }, "Number of arrivals", "Time (min)", false)));
        o.Add(Ui.Card("Waiting time in queue vs customer number", Legend(pri), Charts.Plot(BySeries(u => u.Wait), "Customer number", "Wait in queue (min)", false)));
        o.Add(Ui.Card("Turnaround time (departure minus arrival) vs customer number", Legend(pri), Charts.Plot(BySeries(u => u.Turnaround), "Customer number", "Departure minus arrival (min)", false)));
        o.Add(Ui.Card("Queue length over time", Charts.Plot(new List<Series> { new Series(Col[0], r.Queue.Select(q => ((double)q[0], (double)q[1])).ToList()) }, "Time (min)", "Customers waiting", true)));
        o.Add(Ui.Card("Waiting time vs number of servers",
            Ui.Note("Same customers and same random numbers, only the number of servers changes, so you can see how much each extra server helps."),
            Charts.Plot(new List<Series> { new Series(Col[0], r.Sweep.Select(x => ((double)x.Servers, x.Wait)).ToList()) }, "Number of servers", "Avg wait in queue (min)", false, r.Sweep.Select(x => (double)x.Servers).ToArray())));
*/

List<Series> BySeries(Func<Customer, double> pick) => pri
    ? Enumerable.Range(1, 3).Select(p => new Series(Col[p], C.Where(u => u.Priority == p).Select(u => ((double)u.Id, pick(u))).ToList())).ToList()
    : new List<Series> { new Series(Col[0], C.Select(u => ((double)u.Id, pick(u))).ToList()) };

// 1. Time vs number of arrivals
o.Add(Ui.Card("Time vs number of arrivals",
    Ui.ScrollGraph(Charts.Plot(
        new List<Series> {
            new Series(Col[0], C.Select((u, i) => ((double)i + 1, (double)u.Arrival)).ToList())
        },
        "Number of arrivals", "Time (min)", false
    ))
));

// 2. Waiting time
o.Add(Ui.Card("Waiting time in queue vs customer number", Legend(pri),
    Ui.ScrollGraph(Charts.Plot(
        BySeries(u => u.Wait),
        "Customer number", "Wait in queue (min)", false
    ))
));

// 3. Turnaround time
o.Add(Ui.Card("Turnaround time (departure minus arrival) vs customer number", Legend(pri),
    Ui.ScrollGraph(Charts.Plot(
        BySeries(u => u.Turnaround),
        "Customer number", "Turnaround time (min)", false
    ))
));

// 4. Queue length over time
o.Add(Ui.Card("Queue length over time",
    Ui.ScrollGraph(Charts.Plot(
        new List<Series> {
            new Series(Col[0], r.Queue.Select(q => ((double)q[0], (double)q[1])).ToList())
        },
        "Time (min)", "Customers waiting", true
    ))
));

// 5. Waiting time vs number of servers
o.Add(Ui.Card("Waiting time vs number of servers",
    Ui.Note("Same customers and same random numbers, only the number of servers changes, so you can see how much each extra server helps."),
    Ui.ScrollGraph(Charts.Plot(
        new List<Series> {
            new Series(Col[0], r.Sweep.Select(x => ((double)x.Servers, x.Wait)).ToList())
        },
        "Number of servers", "Avg wait in queue (min)", false,
        r.Sweep.Select(x => (double)x.Servers).ToArray()
    ))
));

        // recommendations
        var rec = Ui.Wrap(r.Recommendations.Select(x => (UIElement)new Border
        {
            Background = Ui.PageBg, CornerRadius = new CornerRadius(8), Padding = new Thickness(10), Margin = new Thickness(0, 0, 8, 8), Width = 270,
            Child = new StackPanel { Children = { Ui.Text(x.Title, 13, true), Ui.Text(x.Text, 12.5) } }
        }).ToArray());
        o.Add(Ui.Card("Recommendations", rec));

        outPanel.Visibility = Visibility.Visible;
    }
}

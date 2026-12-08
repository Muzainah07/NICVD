// CalculatorView.cs - the Calculator tool screen. Pick M/M/c, M/G/c or G/G/c, type the inputs, press Calculate.
// The formulas live in Calc/QueueCalculator.cs; this file only builds the input fields and shows the answer.
using System.Windows;
using System.Windows.Controls;
using QueueTools.Calc;
using static QueueTools.Services.Fmt;
namespace QueueTools.Views;

public class CalculatorView : ScrollViewer
{
    CalcModel model = CalcModel.MMc;
    bool minutes = true;
    int servers = 1;
    double lambda = 0.4558, mu = 0.4906;
    readonly TimeDist arrival = new() { Kind = DistKind.Normal, P1 = 2.2, P2 = 1.7 };
    readonly TimeDist service = new() { Kind = DistKind.Normal, P1 = 2, P2 = 0.5 };
    readonly StackPanel inputs = new();     // the input fields (rebuilt when the model or unit changes)
    readonly StackPanel results = new();    // the answer

    string Unit => minutes ? "min" : "hour";

    public CalculatorView()
    {
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
        var root = new StackPanel { Margin = new Thickness(16) };
        Content = root;
        root.Children.Add(Ui.Text("Queue Calculator", 21, true));
        root.Children.Add(Ui.Note("Choose a model, type the inputs and press Calculate. Formulas are the ones from the formula sheet."));

        root.Children.Add(Ui.Card("1. Model", Ui.Wrap(
            Ui.Radio("calcmodel", "M/M/c", true, () => Pick(CalcModel.MMc)),
            Ui.Radio("calcmodel", "M/G/c", false, () => Pick(CalcModel.MGc)),
            Ui.Radio("calcmodel", "G/G/c", false, () => Pick(CalcModel.GGc)))));
        root.Children.Add(Ui.Card("2. Inputs", inputs));
        root.Children.Add(results);
        BuildInputs();
    }

    void Pick(CalcModel m) { model = m; results.Children.Clear(); BuildInputs(); }

    // ---------- input fields for the chosen model ----------
    void BuildInputs()
    {
        inputs.Children.Clear();
        var top = new WrapPanel();
        top.Children.Add(Ui.Combo("Time unit of the inputs", new[] { "Minutes", "Hours" }, minutes ? 0 : 1, i => { minutes = i == 0; BuildInputs(); }));
        top.Children.Add(Ui.Num("Servers (c)", servers, v => servers = (int)v));
        if (model != CalcModel.GGc) top.Children.Add(Ui.Num($"Arrival rate λ (customers / {Unit})", lambda, v => lambda = v));
        if (model == CalcModel.MMc) top.Children.Add(Ui.Num($"Service rate μ per server (customers / {Unit})", mu, v => mu = v));
        inputs.Children.Add(top);

        if (model == CalcModel.GGc) inputs.Children.Add(DistBlock("Arrival (time between arrivals)", arrival));
        if (model != CalcModel.MMc) inputs.Children.Add(DistBlock("Service time", service));
        inputs.Children.Add(Ui.Btn("Calculate", Calculate));
    }

    // dropdown Normal / Uniform + its two numbers
    UIElement DistBlock(string title, TimeDist d)
    {
        var w = new WrapPanel();
        w.Children.Add(Ui.Combo(title + " distribution", new[] { "Normal", "Uniform" }, d.Kind == DistKind.Normal ? 0 : 1, i =>
        {
            d.Kind = i == 0 ? DistKind.Normal : DistKind.Uniform;
            if (d.Kind == DistKind.Normal) { d.P1 = 2; d.P2 = 0.5; } else { d.P1 = 1; d.P2 = 3; }   // new start values
            BuildInputs();
        }));
        if (d.Kind == DistKind.Normal)
        {
            w.Children.Add(Ui.Num($"Mean ({Unit})", d.P1, v => d.P1 = v));
            w.Children.Add(Ui.Num($"Std deviation ({Unit})", d.P2, v => d.P2 = v));
        }
        else
        {
            w.Children.Add(Ui.Num($"Minimum a ({Unit})", d.P1, v => d.P1 = v));
            w.Children.Add(Ui.Num($"Maximum b ({Unit})", d.P2, v => d.P2 = v));
        }
        return w;
    }

    // ---------- calculate and show ----------
    void Calculate()
    {
        var r = model switch
        {
            CalcModel.MMc => QueueCalculator.MMc(servers, lambda, mu),
            CalcModel.MGc => QueueCalculator.MGc(servers, lambda, service),
            _ => QueueCalculator.GGc(servers, arrival, service)
        };
        results.Children.Clear();
        string name = model == CalcModel.MMc ? "M/M/c" : model == CalcModel.MGc ? "M/G/c" : "G/G/c";

        if (r.Error != "")
        {
            results.Children.Add(Ui.Card($"3. Results ({name})", Ui.Text(r.Error, 13, true, Ui.Bad)));
            return;
        }
        string other = minutes ? "hour" : "min";
        double toOther = minutes ? 1.0 / 60 : 60;     // minutes -> hours, or hours -> minutes
        var card = Ui.Card($"3. Results ({name})", Ui.Table(new[] { "Measure", "Value", "Other unit (" + other + ")" }, new[]
        {
            new object[] { "Utilization ρ", F(r.Rho * 100, 2) + " %", "" },
            new object[] { "Idle time (1 − ρ)", F(r.Idle * 100, 2) + " %", "" },
            new object[] { "Queue length Lq (customers waiting)", F(r.Lq), "" },
            new object[] { "Customers in system L", F(r.L), "" },
            new object[] { "Waiting time in queue Wq", F(r.Wq) + " " + Unit, F(r.Wq * toOther) + " " + other },
            new object[] { "Time in system W", F(r.W) + " " + Unit, F(r.W * toOther) + " " + other },
        }));
        var body = Ui.Body(card);
        if (r.Servers > 1)
        {
            body.Children.Add(Ui.Text("Utilization of each server", 13, true));
            body.Children.Add(Ui.Table(new[] { "Server", "Utilization", "Idle" },
                r.ServerUtilization.Select((u, i) => new object[] { "Server " + (i + 1), F(u * 100, 2) + " %", F((1 - u) * 100, 2) + " %" })));
            body.Children.Add(Ui.Note("Customers go to whichever server is free, so in the formulas every server carries the same load ρ."));
        }
        body.Children.Add(Ui.Text("Working", 13, true));
        foreach (var st in r.Steps) body.Children.Add(Ui.Text("• " + st, 12.5));
        results.Children.Add(card);
    }
}

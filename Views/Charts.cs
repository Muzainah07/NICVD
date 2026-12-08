// Charts.cs - draws the line charts and the Gantt chart on a Canvas (same drawing rules as the old web page).
// It only draws numbers it is given; it does no queue calculation.
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using QueueSim.Logic;
using static QueueTools.Services.Fmt;
namespace QueueTools.Views;

public record Series(Brush Color, List<(double X, double Y)> Pts);

public static class Charts
{
    static void Put(Canvas cv, UIElement e, double x, double y) { Canvas.SetLeft(e, x); Canvas.SetTop(e, y); cv.Children.Add(e); }
    static TextBlock Label(string t, double w, TextAlignment al) =>
        new TextBlock { Text = t, Width = w, TextAlignment = al, FontSize = 10, Foreground = Ui.Muted };
    static Line Seg(double x1, double y1, double x2, double y2) =>
        new Line { X1 = x1, Y1 = y1, X2 = x2, Y2 = y2, Stroke = Ui.Grey, StrokeThickness = 1 };

    // ---------- line / step chart ----------
    public static UIElement Plot(List<Series> series, string xLabel, string yLabel, bool step, double[]? xTicks = null)
    {
        const double W = 720, H = 240, L = 48, R = 14, T = 10, B = 34;
        var cv = new Canvas { Width = W, Height = H, HorizontalAlignment = HorizontalAlignment.Left };
        var all = series.SelectMany(s => s.Pts).ToList();
        double x1 = Math.Max(1, all.Count == 0 ? 1 : all.Max(p => p.X));
        double y1 = Math.Max(1, all.Count == 0 ? 1 : all.Max(p => p.Y));
        double SX(double x) => L + x / x1 * (W - L - R);
        double SY(double y) => H - B - y / y1 * (H - T - B);

        // grid lines and tick numbers
        foreach (double xv in xTicks ?? Enumerable.Range(0, 5).Select(i => x1 * i / 4).ToArray())
        {
            cv.Children.Add(Seg(SX(xv), T, SX(xv), H - B));
            Put(cv, Label(F(xv, 0), 40, TextAlignment.Center), SX(xv) - 20, H - B + 3);
        }
        for (int i = 0; i <= 4; i++)
        {
            double yv = y1 * i / 4;
            cv.Children.Add(Seg(L, SY(yv), W - R, SY(yv)));
            Put(cv, Label(F(yv, y1 < 10 ? 1 : 0), 40, TextAlignment.Right), L - 45, SY(yv) - 7);
        }
        // axis titles (the y title is turned by 90 degrees)
        Put(cv, Label(xLabel, W, TextAlignment.Center), 0, H - 14);
        var yt = Label(yLabel, H, TextAlignment.Center);
        yt.RenderTransformOrigin = new Point(0.5, 0.5);
        yt.RenderTransform = new RotateTransform(-90);
        Put(cv, yt, 11 - H / 2, H / 2 - 7);

        // the lines (and dots for normal charts)
        foreach (var s in series)
        {
            if (s.Pts.Count == 0) continue;
            var line = new Polyline { Stroke = s.Color, StrokeThickness = 1.6 };
            for (int i = 0; i < s.Pts.Count; i++)
            {
                var (x, y) = s.Pts[i];
                if (step && i > 0) line.Points.Add(new Point(SX(x), SY(s.Pts[i - 1].Y)));   // flat, then jump
                line.Points.Add(new Point(SX(x), SY(y)));
            }
            cv.Children.Add(line);
            if (!step && s.Pts.Count <= 150)
                foreach (var (x, y) in s.Pts)
                    Put(cv, new Ellipse { Width = 4.4, Height = 4.4, Fill = s.Color }, SX(x) - 2.2, SY(y) - 2.2);
        }
        return cv;
    }

    // ---------- Gantt chart: one row per server ----------
    public static UIElement Gantt(RunResult r, bool priority, Brush[] colors)
    {
        int c = r.Servers, span = Math.Max(1, r.Span);
        double pm = Math.Max(900.0 / span, 4), L = 70, W = L + span * pm + 20, H = c * 36 + 30;
        int tick = 1;
        foreach (int s in new[] { 1, 2, 5, 10, 20, 50, 100, 200, 500, 1000, 2000 }) { tick = s; if (span / (double)tick <= 22) break; }

        var cv = new Canvas { Width = W, Height = H };
        for (int s = 0; s < c; s++)
        {
            Put(cv, Label("Server " + (s + 1), 60, TextAlignment.Left), 4, s * 36 + 12);
            cv.Children.Add(Seg(L, s * 36 + 30, W - 10, s * 36 + 30));
        }
        if (r.ServerStart > 0)   // grey area before the servers start
        {
            Put(cv, new Rectangle { Width = r.ServerStart * pm, Height = c * 36, Fill = Ui.Grey, Opacity = 0.6 }, L, 0);
            Put(cv, Label("Servers not started", 120, TextAlignment.Left), L + 4, 1);
        }
        for (int v = 0; v <= span; v += tick)
        {
            cv.Children.Add(Seg(L + v * pm, 0, L + v * pm, c * 36));
            Put(cv, Label(v + "m", 40, TextAlignment.Center), L + v * pm - 20, H - 16);
        }
        foreach (var g in r.Segments)
        {
            var u = g.Customer;
            double x = L + g.Start * pm, w = (g.End - g.Start) * pm;
            bool resumed = g.Start > u.Start;       // a later piece of a stopped customer
            var rect = new Rectangle
            {
                Width = Math.Max(1, w - 1), Height = 24, RadiusX = 3, RadiusY = 3, Fill = colors[priority ? u.Priority : 0],
                Stroke = resumed ? Brushes.Black : null, StrokeThickness = 1.5, StrokeDashArray = new DoubleCollection { 3, 2 },
                ToolTip = $"C{u.Id}: {g.Start} to {g.End} min" + (priority ? $", priority {u.Priority}" : "") + (resumed ? ", resumed" : "")
            };
            Put(cv, rect, x, g.Server * 36 + 6);
            if (w > 20)
                Put(cv, new TextBlock { Text = "C" + u.Id + (resumed ? "↻" : ""), Width = w, TextAlignment = TextAlignment.Center, FontSize = 10, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White, IsHitTestVisible = false }, x, g.Server * 36 + 11);
        }
        return cv;
    }
}

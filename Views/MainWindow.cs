// MainWindow.cs - the window: dark top bar, side panel (Tools + Data upload) and the tool shown on the right.
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using QueueTools.Services;
namespace QueueTools.Views;

public class MainWindow : Window
{
    readonly DataState data = new();
    readonly ContentControl host = new();
    readonly List<Button> toolButtons = new();
    readonly UIElement[] views;

    public MainWindow()
    {
        Title = "NICVD OPD";
        Width = 1300; Height = 820; Background = Ui.PageBg;
        views = new UIElement[] { new SimulationView(), new CalculatorView(), new AnalysisView(data) };

        // top bar
        
var top = new Border
{
    Background = Ui.Dark,
    Padding = new Thickness(20, 10, 20, 10),
    Child = new StackPanel
    {
        Orientation = Orientation.Horizontal,
        Children =
        {
            Ui.Text("NICVD OPD", 18, true, Brushes.White),
            Ui.Text("   Group 1   ", 13, true, Brushes.LightGray),
            Ui.Text("Queue Simulator Dashboard", 12, false, Brushes.LightGray)
        }
    }
};

        // side panel: tools
        var side = new StackPanel { Margin = new Thickness(14) };
        side.Children.Add(Ui.Note("TOOLS"));
        string[] names = { "▷   Simulation", "▦   Calculator", "▤   Analysis" };
        for (int i = 0; i < names.Length; i++)
        {
            int index = i;
            var b = new Button { Content = names[i], HorizontalContentAlignment = HorizontalAlignment.Left, Padding = new Thickness(10, 8, 10, 8), Margin = new Thickness(0, 0, 0, 4), BorderThickness = new Thickness(0) };
            b.Click += (_, _) => Show(index);
            toolButtons.Add(b); side.Children.Add(b);
        }

        // side panel: data upload
        var usingText = Ui.Text("Using: " + data.Name, 12, true);
        side.Children.Add(new TextBlock { Height = 10 });
        side.Children.Add(Ui.Note("DATA"));
        side.Children.Add(new Border
        {
            BorderBrush = Ui.Grey, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Padding = new Thickness(10),
            Child = new StackPanel
            {
                Children =
                {
                    Ui.Text("Upload Customer Data", 13, true),
                    Ui.Note("CSV with Arrival, Service Start and Service End (min) columns. The Analysis tool tests it."),
                    Ui.Btn("Choose CSV file", Upload), usingText,
                    Ui.Btn("Use sample data", () => { data.UseSample(); Show(2); }, true)
                }
            }
        });
        data.Changed += () => usingText.Text = "Using: " + data.Name;

        var dock = new DockPanel();
        DockPanel.SetDock(top, Dock.Top);
        var sideBox = new Border { Width = 240, Background = Brushes.White, BorderBrush = Ui.Grey, BorderThickness = new Thickness(0, 0, 1, 0), Child = side };
        DockPanel.SetDock(sideBox, Dock.Left);
        dock.Children.Add(top); dock.Children.Add(sideBox); dock.Children.Add(host);
        Content = dock;
        Show(0);
    }

    // show one tool and highlight its button
    void Show(int index)
    {
        host.Content = views[index];
        for (int i = 0; i < toolButtons.Count; i++)
        {
            bool on = i == index;
            toolButtons[i].Background = on ? Ui.Accent : Brushes.Transparent;
            toolButtons[i].Foreground = on ? Brushes.White : Brushes.Black;
        }
    }

    // pick a CSV file, then open the Analysis tool (it tests the file at once)
    void Upload()
    {
        var dlg = new Microsoft.Win32.OpenFileDialog { Filter = "CSV files (*.csv)|*.csv|All files (*.*)|*.*" };
        if (dlg.ShowDialog() != true) return;
        Show(2);
        data.Use(System.IO.Path.GetFileName(dlg.FileName), dlg.FileName);
    }
}

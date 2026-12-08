// Ui.cs - small reusable pieces (text, cards, input boxes, tables) used by every screen.
// All screens are built in C# code with these helpers, so there is no XAML and no HTML.
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
namespace QueueTools.Views;

public static class Ui
{
    public static Brush Hex(string hex) => (Brush)new BrushConverter().ConvertFromString(hex)!;
    public static readonly Brush Accent = Hex("#0f766e"), Muted = Hex("#667085"), Grey = Hex("#e1e5ea"),
        PageBg = Hex("#f4f6f9"), Good = Hex("#15803d"), Bad = Hex("#dc2626"), Warn = Hex("#d97706"), Dark = Hex("#2c3e50");

    // ---------- text ----------
    public static TextBlock Text(string t, double size = 13, bool bold = false, Brush? fg = null) => new TextBlock
    {
        Text = t, FontSize = size, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
        Foreground = fg ?? Brushes.Black, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 2)
    };
    public static TextBlock Note(string t) => Text(t, 12, false, Muted);

    // ---------- containers ----------
    public static Border Card(string? title, params UIElement[] kids)
    {
        var sp = new StackPanel();
        if (title != null) sp.Children.Add(Text(title, 15, true));
        foreach (var k in kids) sp.Children.Add(k);
        return new Border
        {
            Background = Brushes.White, BorderBrush = Grey, BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10), Padding = new Thickness(14), Margin = new Thickness(0, 0, 0, 12), Child = sp
        };
    }
    public static StackPanel Body(Border card) => (StackPanel)card.Child;

    public static WrapPanel Wrap(params UIElement[] kids)
    {
        var w = new WrapPanel();
        foreach (var k in kids) w.Children.Add(k);
        return w;
    }

    // ---------- inputs ----------
    static StackPanel Field(string label, UIElement input) =>
        new StackPanel { Margin = new Thickness(0, 0, 12, 8), Children = { Note(label), input } };

    /// <summary>Number box. The setter is called every time the text changes.</summary>
    public static StackPanel Num(string label, double value, Action<double> set, double width = 190)
    {
        var tb = new TextBox { Text = value.ToString(CultureInfo.InvariantCulture), Width = width, Padding = new Thickness(4) };
        tb.TextChanged += (_, _) =>
            set(double.TryParse(tb.Text.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? v : 0);
        return Field(label, tb);
    }

    public static StackPanel Combo(string label, string[] items, int selected, Action<int> changed, double width = 190)
    {
        var cb = new ComboBox { Width = width, Padding = new Thickness(4) };
        foreach (var i in items) cb.Items.Add(i);
        cb.SelectedIndex = selected;                       // set first, so no event fires at start
        cb.SelectionChanged += (_, _) => changed(cb.SelectedIndex);
        return Field(label, cb);
    }

    public static RadioButton Radio(string group, string text, bool on, Action picked)
    {
        var rb = new RadioButton { GroupName = group, Content = text, IsChecked = on, Margin = new Thickness(0, 0, 18, 6) };
        rb.Checked += (_, _) => picked();
        return rb;
    }

    public static Button Btn(string text, Action click, bool secondary = false)
    {
        var b = new Button
        {
            Content = text, Padding = new Thickness(18, 8, 18, 8), Margin = new Thickness(0, 6, 8, 0),
            Background = secondary ? Brushes.White : Accent, Foreground = secondary ? Brushes.Black : Brushes.White,
            BorderBrush = secondary ? Grey : Accent, HorizontalAlignment = HorizontalAlignment.Left
        };
        b.Click += (_, _) => click();
        return b;
    }

    // ---------- results ----------
    /// <summary>A small box with a big value and a small label.</summary>
    public static Border Kpi(string value, string label, double width = 160) => new Border
    {
        Background = PageBg, CornerRadius = new CornerRadius(8), Padding = new Thickness(9), Margin = new Thickness(0, 0, 8, 8), Width = width,
        Child = new StackPanel { Children = { Text(value, 17, true), Text(label, 11, false, Muted) } }
    };

    /// <summary>Simple table. A cell is text, or any UI element (for example a progress bar).</summary>
    public static UIElement Table(string[] headers, IEnumerable<object[]> rows, bool boldLastRow = false)
    {
        var g = new Grid { Margin = new Thickness(0, 4, 0, 4) };
        foreach (var _ in headers) g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        int r = 0;
        void AddRow(object[] cells, bool head, bool bold)
        {
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            for (int c = 0; c < headers.Length && c < cells.Length; c++)
            {
                UIElement el = cells[c] as UIElement ?? new TextBlock
                {
                    Text = cells[c]?.ToString() ?? "", FontSize = 12.5, FontWeight = head || bold ? FontWeights.SemiBold : FontWeights.Normal,
                    Foreground = head ? Muted : Brushes.Black, Margin = new Thickness(8, 3, 8, 3),
                    HorizontalAlignment = c == 0 ? HorizontalAlignment.Left : HorizontalAlignment.Right
                };
                var cell = new Border { BorderBrush = Grey, BorderThickness = new Thickness(0, 0, 0, 1), Child = el };
                Grid.SetRow(cell, r); Grid.SetColumn(cell, c); g.Children.Add(cell);
            }
            r++;
        }
        AddRow(headers.Cast<object>().ToArray(), true, false);
        var list = rows.ToList();
        for (int i = 0; i < list.Count; i++) AddRow(list[i], false, boldLastRow && i == list.Count - 1);

        var sv = new ScrollViewer { HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled, Content = g };
        PassWheel(sv);
        return sv;
    }

    /// <summary>Lets the mouse wheel scroll the page even when the mouse is over a wide table or chart.</summary>
    /*public static void PassWheel(ScrollViewer sv) => sv.PreviewMouseWheel += (s, e) =>
    {
        if (sv.Parent is UIElement parent)
        {
            e.Handled = true;
            parent.RaiseEvent(new MouseWheelEventArgs(e.MouseDevice, e.Timestamp, e.Delta) { RoutedEvent = UIElement.MouseWheelEvent, Source = sv });
        }
    };*/

public static void PassWheel(ScrollViewer sv, double scrollSpeed = 30)
{
    sv.PreviewMouseWheel += (_, e) =>
    {
        DependencyObject? parent = VisualTreeHelper.GetParent(sv);

        while (parent != null && parent is not ScrollViewer)
        {
            parent = VisualTreeHelper.GetParent(parent);
        }

        if (parent is ScrollViewer outer)
        {
            e.Handled = true;

            double movement = (e.Delta / 120.0) * scrollSpeed;

            outer.ScrollToVerticalOffset(
                outer.VerticalOffset - movement
            );
        }
    };
}

    /// <summary>Wide drawings (Gantt chart) get a horizontal scroll bar.</summary>
   /* public static ScrollViewer Scroll(UIElement content)
    {
        var sv = new ScrollViewer { HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled, Content = content };
        PassWheel(sv);
        return sv;
    }
}*/
public static ScrollViewer ScrollGraph(UIElement content)
{
    var sv = new ScrollViewer
    {
        HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
        VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
        Content = content
    };

    PassWheel(sv, 20);
    return sv;
}}

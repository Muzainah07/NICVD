// Program.cs - starts the desktop window. Nothing else happens here.
using System.Windows;
using QueueTools.Views;

namespace QueueTools;

public static class Program
{
    [STAThread]
    public static void Main()
    {
        var app = new Application();
        app.Run(new MainWindow());
    }
}

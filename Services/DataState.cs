// DataState.cs - remembers which CSV file the Analysis tool should use (sample or uploaded).
namespace QueueTools.Services;

public class DataState
{
    public static readonly string SamplePath = System.IO.Path.Combine(AppContext.BaseDirectory, "Data", "patients_130.csv");

    public string Name { get; private set; } = "patients_130.csv (sample)";
    public string Path { get; private set; } = SamplePath;
    public bool IsSample { get; private set; } = true;

    // the Analysis tool listens to this and runs the test again on the new file
    public event Action? Changed;

    public void Use(string name, string path) { Name = name; Path = path; IsSample = false; Changed?.Invoke(); }
    public void UseSample() { Name = "patients_130.csv (sample)"; Path = SamplePath; IsSample = true; Changed?.Invoke(); }
}

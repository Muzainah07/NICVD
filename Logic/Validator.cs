// Validator.cs - checks the user's numbers BEFORE the simulation runs.
// Wrong input now gives a clear message instead of a silent change, a frozen page or an error.
namespace QueueSim.Logic;

public static class Validator
{
    // Returns a list of problems. An empty list means everything is fine.
    public static List<string> Check(Settings s)
    {
        var errors = new List<string>();

        if (s.Model != "MM" && s.Model != "MG" && s.Model != "GG") { errors.Add("Model must be M/M/c, M/G/c or G/G/c."); return errors; }
        if (s.Servers < 1)
            errors.Add("Servers must be at least 1.");

        string arrival = ModelInfo.ArrivalKind(s);
        CheckTimes(errors, "Arrival", arrival, s.ArrivalRate, s.ArrivalMin, s.ArrivalMax, s.ArrivalMean, s.ArrivalStd);
        CheckTimes(errors, "Service", ModelInfo.ServiceKind(s), s.ServiceRate, s.ServiceMin, s.ServiceMax, s.ServiceMean, s.ServiceStd);

        // the number of customers is only typed in when arrivals come from a formula
        if (arrival != "M" && s.Customers < 1)
            errors.Add("Customers to generate must be at least 1.");

        return errors;
    }

    // Checks the numbers of one side (arrival or service) for the distribution that is in use.
    private static void CheckTimes(List<string> errors, string name, string kind,
                                   double rate, double min, double max, double mean, double std)
    {
        if (kind == "M")
        {
            if (!(rate > 0))
                errors.Add($"{name} rate must be more than 0.");
        }
        else if (kind == "U")
        {
            if (min < 0 || max < 0) errors.Add($"{name} Uniform: minimum and maximum cannot be negative.");
            else if (min >= max) errors.Add($"{name} Uniform: minimum must be smaller than maximum.");
        }
        else if (kind == "N")
        {
            if (!(mean > 0)) errors.Add($"{name} Normal: mean must be more than 0.");
            if (!(std >= 0)) errors.Add($"{name} Normal: standard deviation cannot be negative.");
        }
        else errors.Add($"{name} distribution must be Uniform or Normal.");
    }
}

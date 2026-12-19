namespace ClassySentinel;

internal static class HubSummary
{
    // Only the game sheet's current job code and total are allowed across IPC.
    internal static string Format(string? job, int count)
    {
        var status = job is { Length: >= 2 and <= 5 } && job.All(char.IsAsciiLetterUpper)
            ? $"Current job · {job}"
            : "Job unavailable";
        return $"{status}\n{Math.Max(0, count)} gear {(count == 1 ? "set" : "sets")}";
    }
}

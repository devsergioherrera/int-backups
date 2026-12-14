using System.Text.Json;
using System.Text.Json.Serialization;
using IntBackups.Domain;
using IntBackups.Presentation;

namespace IntBackups.Desktop;

/// <summary>T14: one manual backup through the real composition root, without any window.
/// Usage: --smoke-test &lt;dataDir&gt; &lt;sourceDir&gt; &lt;dest1&gt; &lt;dest2&gt;</summary>
internal static class SmokeTest
{
    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    public static async Task<int> RunAsync(string[] args)
    {
        if (args is not [var data, var source, var dest1, var dest2])
        {
            Console.Error.WriteLine("Usage: --smoke-test <dataDir> <sourceDir> <dest1> <dest2>");
            return 2;
        }

        try
        {
            var services = new Composition(data, new BannerNotifier((t, m) => Console.Error.WriteLine($"{t}: {m}")));
            var task = new BackupTask(Guid.NewGuid(), "Smoke", [source], [dest1, dest2], new TimeOnly(18, 0));
            var issues = await services.SaveTask.ExecuteAsync(task, CancellationToken.None);
            if (issues.Count > 0)
            {
                Console.Error.WriteLine(string.Join("; ", issues.Select(i => i.Message)));
                return 1;
            }

            var execution = await services.RunBackup.ExecuteAsync(task.Id, RunType.Manual, CancellationToken.None);
            Console.WriteLine(JsonSerializer.Serialize(execution, Json));

            var zip = $"Smoke_{execution.StartedAt:yyyy-MM-dd}_manual.zip";
            var copied = new[] { dest1, dest2 }.All(d => File.Exists(Path.Combine(d, "Smoke", zip)));
            return execution.Outcome == RunOutcome.Success && copied ? 0 : 1;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex);
            return 1;
        }
    }
}

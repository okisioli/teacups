using System.Diagnostics;
using System.Text;

namespace Okisioli.Teacups.Media;

internal static class MediaProcess
{
    public static Task RunAsync(string executable, string workingDirectory, string arguments)
    {
        var startInfo = CreateStartInfo(executable, workingDirectory);
        startInfo.Arguments = arguments;
        return RunAsync(startInfo, null, null);
    }

    public static Task RunAsync(string executable, string workingDirectory, string[] arguments,
        Action<string>? onOutput = null, Action<string>? onError = null)
    {
        var startInfo = CreateStartInfo(executable, workingDirectory);
        foreach (string argument in arguments)
            startInfo.ArgumentList.Add(argument);

        return RunAsync(startInfo, onOutput, onError);
    }

    private static ProcessStartInfo CreateStartInfo(string executable, string workingDirectory) => new()
    {
        FileName = executable,
        WorkingDirectory = workingDirectory,
        RedirectStandardOutput = true,
        RedirectStandardError = true,
        UseShellExecute = false,
        CreateNoWindow = true
    };

    private static async Task RunAsync(ProcessStartInfo startInfo,
        Action<string>? onOutput, Action<string>? onError)
    {
        using var process = new Process { StartInfo = startInfo };
        var errorOutput = new StringBuilder();

        process.OutputDataReceived += (_, args) =>
        {
            if (args.Data is { } line)
                onOutput?.Invoke(line);
        };
        process.ErrorDataReceived += (_, args) =>
        {
            if (args.Data is { } line)
            {
                errorOutput.AppendLine(line);
                onError?.Invoke(line);
            }
        };

        process.Start();
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        await process.WaitForExitAsync();

        if (process.ExitCode != 0)
            throw new InvalidOperationException(
                $"Process {startInfo.FileName} failed with exit code {process.ExitCode}. Error output:\n{errorOutput}");
    }
}

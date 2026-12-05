using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;

namespace Okisioli.Teacups.Connect.GitHub;

/// <summary>Uses the installed GitHub CLI session to authenticate a desktop application with GitHub.com.</summary>
public sealed partial class GitHubCliAuthentication
{
    private const string Host = "github.com";

    /// <summary>Gets the GitHub device verification page to open when a sign-in code is reported.</summary>
    public static Uri DeviceVerificationUrl { get; } = new("https://github.com/login/device");

    /// <summary>Gets the active user's login, or null when the user needs to sign in.</summary>
    public async Task<string?> GetLoginAsync(CancellationToken cancellationToken = default)
    {
        var result = await RunAsync(["api", "--hostname", Host, "user", "--jq", ".login"], null, cancellationToken)
            .ConfigureAwait(false);
        if (result.ExitCode == 4 || result.Error.Contains("(HTTP 401)", StringComparison.Ordinal))
            return null;

        return GetOutput(result, "GitHub CLI could not look up the signed-in account.");
    }

    /// <summary>Starts browser sign-in and reports the one-time code to display alongside the verification page.</summary>
    /// <remarks>GitHub CLI manages credential storage. The caller opens <see cref="DeviceVerificationUrl"/> when it receives the code.</remarks>
    public async Task SignInAsync(IProgress<string> oneTimeCode, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(oneTimeCode);
        var result = await RunAsync(["auth", "login", "--web", "--hostname", Host, "--skip-ssh-key"], line =>
        {
            if (!line.Contains("one-time code", StringComparison.OrdinalIgnoreCase))
                return;

            var code = DeviceCode().Match(line);
            if (code.Success)
                oneTimeCode.Report(code.Value);
        }, cancellationToken).ConfigureAwait(false);

        if (result.ExitCode != 0)
            throw new GitHubCliException("GitHub CLI sign-in did not complete.");
    }

    /// <summary>Gets the current access token for in-memory use with the GitHub API.</summary>
    /// <remarks>Keep this token out of logs and settings. GitHub CLI owns its persistent storage.</remarks>
    public async Task<string> GetAccessTokenAsync(CancellationToken cancellationToken = default)
    {
        var result = await RunAsync(["auth", "token", "--hostname", Host], null, cancellationToken).ConfigureAwait(false);
        return GetOutput(result, "GitHub CLI has no active access token. Sign in to GitHub first.");
    }

    private static string GetOutput(CommandResult result, string failureMessage)
    {
        var value = result.Output.Trim();
        return result.ExitCode == 0 && value.Length > 0 ? value : throw new GitHubCliException(failureMessage);
    }

    private static async Task<CommandResult> RunAsync(
        string[] arguments, Action<string>? onErrorLine, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var startInfo = new ProcessStartInfo("gh")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        startInfo.Environment["GH_PROMPT_DISABLED"] = "1";
        startInfo.Environment["NO_COLOR"] = "1";
        foreach (var argument in arguments)
            startInfo.ArgumentList.Add(argument);

        using Process process = Start(startInfo);
        process.StandardInput.Close();
        var output = process.StandardOutput.ReadToEndAsync(cancellationToken);
        var error = ReadErrorAsync(process.StandardError, onErrorLine, cancellationToken);
        try
        {
            await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
            return new CommandResult(process.ExitCode,
                await output.ConfigureAwait(false), await error.ConfigureAwait(false));
        }
        finally
        {
            if (!process.HasExited)
            {
                try { process.Kill(); }
                catch (InvalidOperationException) { }
            }
        }
    }

    private static Process Start(ProcessStartInfo startInfo)
    {
        try
        {
            return Process.Start(startInfo) ?? throw new GitHubCliException("GitHub CLI could not start.");
        }
        catch (Win32Exception error) when (error.NativeErrorCode is 2 or 3)
        {
            throw new GitHubCliException("GitHub CLI (gh) was not found on PATH.", isMissing: true, inner: error);
        }
        catch (Win32Exception error)
        {
            throw new GitHubCliException("GitHub CLI could not start.", inner: error);
        }
    }

    private static async Task<string> ReadErrorAsync(
        StreamReader reader, Action<string>? onLine, CancellationToken cancellationToken)
    {
        var output = new StringBuilder();
        while (await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false) is { } line)
        {
            output.AppendLine(line);
            onLine?.Invoke(line);
        }
        return output.ToString();
    }

    [GeneratedRegex(@"\b[A-Z0-9]{4}-[A-Z0-9]{4}\b", RegexOptions.CultureInvariant)]
    private static partial Regex DeviceCode();

    private sealed class CommandResult(int exitCode, string output, string error)
    {
        public int ExitCode { get; } = exitCode;
        public string Output { get; } = output;
        public string Error { get; } = error;
    }
}

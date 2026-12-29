namespace Okisioli.Internals.Git;

/// <summary>Reads local repository information using the Git executable on PATH.</summary>
/// <remarks>Commands ignore ambient GIT_ environment variables. Git command failures are reported
/// as <see cref="InvalidOperationException"/> with Git's diagnostic.</remarks>
public static class RepositoryQueries
{
    /// <summary>Gets the absolute root of the working tree containing the given directory.</summary>
    public static string GetWorkingTreeRoot(string directory, CancellationToken cancellationToken = default) =>
        ReadPath(directory, "--show-toplevel", cancellationToken);

    /// <summary>Gets the absolute Git metadata directory for the given checkout.</summary>
    public static string GetGitDirectory(string directory, CancellationToken cancellationToken = default) =>
        ReadPath(directory, "--absolute-git-dir", cancellationToken);

    /// <summary>Gets the absolute Git metadata directory shared by all worktrees of the repository.</summary>
    public static string GetCommonGitDirectory(string directory, CancellationToken cancellationToken = default) =>
        ReadPath(directory, "--git-common-dir", cancellationToken);

    /// <summary>Lists absolute paths of ignored untracked entries in the working tree.</summary>
    /// <param name="repositoryRoot">The working-tree root.</param>
    /// <param name="includeDirectories">Whether Git may report a directory in place of its individual entries.</param>
    /// <param name="scope">An optional path within the working tree. Relative paths are based on the root.</param>
    /// <param name="cancellationToken">A token that cancels the Git query.</param>
    /// <exception cref="ArgumentException">The scope is outside the working-tree root.</exception>
    public static IReadOnlyList<string> ListIgnoredPaths(string repositoryRoot, bool includeDirectories = false,
        string? scope = null, CancellationToken cancellationToken = default)
    {
        var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(repositoryRoot));
        var arguments = new List<string>
        {
            "--literal-pathspecs", "ls-files", "--others", "--ignored", "--exclude-standard", "-z"
        };
        if (includeDirectories)
            arguments.Add("--directory");
        if (scope is not null)
        {
            var relativePath = Path.GetRelativePath(root, Path.GetFullPath(scope, root));
            if (Path.IsPathRooted(relativePath) || relativePath == ".."
                || relativePath.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal))
                throw new ArgumentException("The scope must be within the working tree.", nameof(scope));

            if (relativePath != ".")
            {
                arguments.Add("--");
                arguments.Add(relativePath);
            }
        }

        return GitProcess.Read(root, cancellationToken, arguments)
            .Split('\0', StringSplitOptions.RemoveEmptyEntries)
            .Select(path => Path.TrimEndingDirectorySeparator(Path.GetFullPath(path, root)))
            .ToArray();
    }

    private static string ReadPath(string directory, string option, CancellationToken cancellationToken)
    {
        var workingDirectory = Path.GetFullPath(directory);
        var path = GitProcess.Read(workingDirectory, cancellationToken, ["rev-parse", "--path-format=absolute", option]);
        if (path.EndsWith('\n'))
        {
            path = path[..^1];
            if (OperatingSystem.IsWindows() && path.EndsWith('\r'))
                path = path[..^1];
        }
        return Path.TrimEndingDirectorySeparator(Path.GetFullPath(path, workingDirectory));
    }
}

namespace Okisioli.Internals.Git;

/// <summary>Finds candidate Git checkouts using only the filesystem.</summary>
public static class RepositoryDiscovery
{
    /// <summary>Finds the nearest directory at or above the starting path with a .git file or directory.</summary>
    /// <returns>The absolute candidate path, or null if no marker is found or the search reaches a link or junction.</returns>
    public static string? FindContainingRepository(string directory)
    {
        for (DirectoryInfo? folder = new(directory); folder is not null; folder = folder.Parent)
        {
            if ((folder.Attributes & FileAttributes.ReparsePoint) != 0)
                return null;

            var marker = Path.Combine(folder.FullName, ".git");
            if (File.Exists(marker) || Directory.Exists(marker))
                return folder.FullName;
        }

        return null;
    }

    /// <summary>Scans the root and its descendants for candidate checkouts and Git metadata directories.</summary>
    /// <remarks>Each visited directory is reported before inspection. The scan stops descending at a
    /// checkout, skips links and junctions, and records standalone metadata directories without entering them.</remarks>
    /// <exception cref="DirectoryNotFoundException">The root directory does not exist.</exception>
    /// <exception cref="ArgumentException">The root directory is a link or junction.</exception>
    public static RepositoryScan Scan(string rootPath, Action<string>? onScanning = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(rootPath));
        if (!Directory.Exists(root))
            throw new DirectoryNotFoundException(root);
        if (IsLink(root))
            throw new ArgumentException("The scan root must not be a symbolic link or junction.", nameof(rootPath));

        var repositories = new List<string>();
        var metadata = new List<string>();
        var errors = new List<string>();
        Visit(root);
        return new RepositoryScan(root, repositories.AsReadOnly(), metadata.AsReadOnly(), errors.AsReadOnly());

        void Visit(string directory)
        {
            cancellationToken.ThrowIfCancellationRequested();
            onScanning?.Invoke(directory);
            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                if (HasGitMarker(directory))
                {
                    repositories.Add(directory);
                    return;
                }
                if (IsGitMetadataDirectory(directory))
                {
                    metadata.Add(directory);
                    return;
                }

                foreach (var child in Directory.EnumerateDirectories(directory))
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (!Path.GetFileName(child).Equals(".git", StringComparison.OrdinalIgnoreCase) && !IsLink(child))
                        Visit(child);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                errors.Add($"{directory}: {ex.Message}");
            }
        }
    }

    /// <summary>Checks for a .git marker, including the file used by linked worktrees and submodules.</summary>
    /// <remarks>A marker can exist even if Git cannot open the checkout.</remarks>
    public static bool HasGitMarker(string directory)
    {
        try
        {
            File.GetAttributes(Path.Combine(directory, ".git"));
            return true;
        }
        catch (FileNotFoundException)
        {
            return false;
        }
    }

    /// <summary>Checks whether the directory has the structure of bare or worktree Git metadata.</summary>
    public static bool IsGitMetadataDirectory(string directory) =>
        File.Exists(Path.Combine(directory, "HEAD"))
        && ((Directory.Exists(Path.Combine(directory, "objects")) && Directory.Exists(Path.Combine(directory, "refs")))
            || File.Exists(Path.Combine(directory, "commondir")));

    private static bool IsLink(string path) => (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0;
}

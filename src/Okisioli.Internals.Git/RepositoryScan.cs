namespace Okisioli.Internals.Git;

/// <summary>The filesystem results of a repository scan.</summary>
public sealed class RepositoryScan
{
    internal RepositoryScan(string rootPath, IReadOnlyList<string> repositoryRoots,
        IReadOnlyList<string> metadataDirectories, IReadOnlyList<string> errors)
    {
        RootPath = rootPath;
        RepositoryRoots = repositoryRoots;
        MetadataDirectories = metadataDirectories;
        Errors = errors;
    }

    /// <summary>The absolute path used as the scan root.</summary>
    public string RootPath { get; }

    /// <summary>Absolute paths of candidate checkouts. Use Git to validate a candidate before relying on it.</summary>
    public IReadOnlyList<string> RepositoryRoots { get; }

    /// <summary>Absolute paths of bare repositories and standalone Git metadata directories found during the scan.</summary>
    public IReadOnlyList<string> MetadataDirectories { get; }

    /// <summary>Filesystem errors encountered while scanning, with their affected paths.</summary>
    public IReadOnlyList<string> Errors { get; }
}

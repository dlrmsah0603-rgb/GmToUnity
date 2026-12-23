namespace GmToUnity.Core.Security;

/// <summary>
/// Centralizes path containment, single-segment validation, and symlink/reparse-point
/// escape checks for GMS2 metadata-derived input and output paths.
/// </summary>
public static class PathSafety
{
    private static readonly char[] InvalidFileNameChars = Path.GetInvalidFileNameChars();
    private static readonly char[] PathSeparators = ['/', '\\'];

    private static StringComparison PathComparison =>
        OperatingSystem.IsWindows() || OperatingSystem.IsMacOS()
            ? StringComparison.OrdinalIgnoreCase
            : StringComparison.Ordinal;

    /// <summary>
    /// Validates that a metadata token (e.g. sprite name, frame ID, instance name, event filename)
    /// represents a single safe path segment with no directory traversal, drive specifiers, or invalid characters.
    /// </summary>
    public static bool TryValidateSingleSegment(string? segment, out string validSegment)
    {
        validSegment = string.Empty;
        if (string.IsNullOrWhiteSpace(segment))
        {
            return false;
        }

        if (segment is "." or "..")
        {
            return false;
        }

        if (segment.Contains('\0') ||
            segment.IndexOfAny(PathSeparators) >= 0 ||
            segment.Contains(':') ||
            segment.IndexOfAny(InvalidFileNameChars) >= 0)
        {
            return false;
        }

        validSegment = segment;
        return true;
    }

    /// <summary>
    /// Resolves a relative path beneath <paramref name="rootDir"/> and verifies both
    /// <see cref="Path.GetFullPath(string)"/> root containment and symlink/reparse-point safety.
    /// </summary>
    public static bool TryResolveInsideRoot(
        string rootDir,
        string? relativePath,
        out string resolvedPath,
        bool checkReparsePoints = true)
    {
        resolvedPath = string.Empty;
        if (string.IsNullOrWhiteSpace(rootDir) || string.IsNullOrWhiteSpace(relativePath))
        {
            return false;
        }

        if (relativePath.Contains('\0'))
        {
            return false;
        }

        // Reject rooted paths, UNC paths, and Windows drive-relative paths (e.g. "C:foo").
        if (relativePath[0] is '/' or '\\' ||
            (relativePath.Length >= 2 && relativePath[1] == ':') ||
            Path.IsPathRooted(relativePath))
        {
            return false;
        }

        string normalizedRoot;
        string candidate;
        try
        {
            normalizedRoot = Path.GetFullPath(rootDir);
            var osRelative = relativePath
                .Replace('/', Path.DirectorySeparatorChar)
                .Replace('\\', Path.DirectorySeparatorChar);
            candidate = Path.GetFullPath(Path.Combine(normalizedRoot, osRelative));
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return false;
        }

        if (!IsPathInsideRoot(candidate, normalizedRoot))
        {
            return false;
        }

        if (checkReparsePoints && HasEscapingReparsePoint(candidate, normalizedRoot))
        {
            return false;
        }

        resolvedPath = candidate;
        return true;
    }

    /// <summary>
    /// Validates a single metadata segment and resolves it directly beneath <paramref name="rootDir"/>.
    /// </summary>
    public static bool TryResolveSingleSegmentInsideRoot(
        string rootDir,
        string? segment,
        out string resolvedPath,
        bool checkReparsePoints = true)
    {
        resolvedPath = string.Empty;
        if (!TryValidateSingleSegment(segment, out var validSegment))
        {
            return false;
        }

        return TryResolveInsideRoot(rootDir, validSegment, out resolvedPath, checkReparsePoints);
    }

    /// <summary>
    /// Verifies that an already-resolved path is strictly inside <paramref name="rootDir"/>
    /// and does not traverse any symlink/reparse point escaping <paramref name="rootDir"/>.
    /// </summary>
    public static bool IsExistingPathSafeInsideRoot(string fullPath, string rootDir)
    {
        if (string.IsNullOrWhiteSpace(fullPath) || string.IsNullOrWhiteSpace(rootDir))
        {
            return false;
        }

        string normalizedRoot;
        string normalizedFull;
        try
        {
            normalizedRoot = Path.GetFullPath(rootDir);
            normalizedFull = Path.GetFullPath(fullPath);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return false;
        }

        return IsPathInsideRoot(normalizedFull, normalizedRoot) &&
               !HasEscapingReparsePoint(normalizedFull, normalizedRoot);
    }

    /// <summary>
    /// Returns true if <paramref name="fullPath"/> is strictly contained within <paramref name="rootDir"/>.
    /// </summary>
    public static bool IsPathInsideRoot(string fullPath, string rootDir)
    {
        var normalizedRoot = NormalizeRootWithTrailingSeparator(rootDir);
        var normalizedFull = Path.GetFullPath(fullPath);
        return normalizedFull.StartsWith(normalizedRoot, PathComparison);
    }

    /// <summary>
    /// Returns true if the given path is a symlink, junction, or other reparse point (including dangling links).
    /// </summary>
    public static bool IsReparsePoint(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return false;
        }

        try
        {
            if (File.Exists(path) || Directory.Exists(path))
            {
                return (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0;
            }

            // Detect dangling symlinks where Exists() is false.
            var fileInfo = new FileInfo(path);
            if (fileInfo.LinkTarget is not null)
            {
                return true;
            }

            var dirInfo = new DirectoryInfo(path);
            return dirInfo.LinkTarget is not null;
        }
        catch (IOException)
        {
            return true;
        }
        catch (UnauthorizedAccessException)
        {
            return true;
        }
    }

    private static bool HasEscapingReparsePoint(string normalizedCandidate, string normalizedRoot)
    {
        var realRoot = ResolveRealDirectoryPath(normalizedRoot);
        var relative = Path.GetRelativePath(normalizedRoot, normalizedCandidate);
        if (string.IsNullOrEmpty(relative) || relative == ".")
        {
            return false;
        }

        var parts = relative.Split(PathSeparators, StringSplitOptions.RemoveEmptyEntries);
        var current = normalizedRoot;
        foreach (var part in parts)
        {
            current = Path.Combine(current, part);
            if (!IsReparsePoint(current))
            {
                continue;
            }

            try
            {
                FileSystemInfo? target = Directory.Exists(current)
                    ? Directory.ResolveLinkTarget(current, returnFinalTarget: true)
                    : File.Exists(current)
                        ? File.ResolveLinkTarget(current, returnFinalTarget: true)
                        : null;

                if (target is null)
                {
                    // Dangling or unresolvable symlink — treat as unsafe.
                    return true;
                }

                var targetFull = Path.GetFullPath(target.FullName);
                if (!IsPathInsideRootOrEqual(targetFull, normalizedRoot) &&
                    !IsPathInsideRootOrEqual(targetFull, realRoot))
                {
                    return true;
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
            {
                return true;
            }
        }

        return false;
    }

    private static string ResolveRealDirectoryPath(string normalizedRoot)
    {
        try
        {
            if (Directory.Exists(normalizedRoot))
            {
                var target = Directory.ResolveLinkTarget(normalizedRoot, returnFinalTarget: true);
                if (target is not null)
                {
                    return Path.GetFullPath(target.FullName);
                }
            }
        }
        catch
        {
            // Fall back to lexical normalized root if link resolution is unavailable.
        }

        return normalizedRoot;
    }

    private static bool IsPathInsideRootOrEqual(string fullPath, string rootDir)
    {
        var normalizedRootTrimmed = Path.GetFullPath(rootDir)
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var normalizedFullTrimmed = Path.GetFullPath(fullPath)
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

        if (normalizedFullTrimmed.Equals(normalizedRootTrimmed, PathComparison))
        {
            return true;
        }

        return IsPathInsideRoot(fullPath, rootDir);
    }

    private static string NormalizeRootWithTrailingSeparator(string rootDir) =>
        Path.GetFullPath(rootDir)
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
        + Path.DirectorySeparatorChar;
}

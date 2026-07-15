namespace AVIFToJPG;

/// <summary>One folder that directly contains at least one AVIF file.</summary>
public sealed class AvifGroup
{
    public required string Folder { get; init; }
    public required List<string> Files { get; init; }
}

public static class AvifScanner
{
    public const string ConvertedFolderName = "Converted";

    private static readonly HashSet<string> Extensions =
        new(StringComparer.OrdinalIgnoreCase) { ".avif", ".avifs" };

    public static bool IsAvifFile(string path)
        => Extensions.Contains(Path.GetExtension(path));

    /// <summary>
    /// Walks <paramref name="root"/> and every subfolder (skipping any folder named
    /// "Converted" and any reparse point / symlink), returning one group per folder
    /// that directly holds AVIF files.
    /// </summary>
    public static List<AvifGroup> Scan(string root, Action<string> log)
    {
        var groups = new List<AvifGroup>();
        var stack = new Stack<string>();
        stack.Push(root);

        while (stack.Count > 0)
        {
            string dir = stack.Pop();

            string[] files;
            try
            {
                files = Directory.GetFiles(dir);
            }
            catch (Exception ex)
            {
                log($"  [SKIP] Không đọc được file trong '{Rel(root, dir)}': {ex.Message}");
                continue;
            }

            var avif = files.Where(IsAvifFile)
                            .OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
                            .ToList();
            if (avif.Count > 0)
                groups.Add(new AvifGroup { Folder = dir, Files = avif });

            string[] subs;
            try
            {
                subs = Directory.GetDirectories(dir);
            }
            catch (Exception ex)
            {
                log($"  [SKIP] Không đọc được subfolder của '{Rel(root, dir)}': {ex.Message}");
                continue;
            }

            foreach (string sub in subs)
            {
                string name = Path.GetFileName(sub);

                if (string.Equals(name, ConvertedFolderName, StringComparison.OrdinalIgnoreCase))
                    continue;

                try
                {
                    var info = new DirectoryInfo(sub);
                    // Avoid symlink / junction loops.
                    if (info.Attributes.HasFlag(FileAttributes.ReparsePoint))
                        continue;
                }
                catch
                {
                    continue;
                }

                stack.Push(sub);
            }
        }

        groups.Sort((a, b) => string.Compare(a.Folder, b.Folder, StringComparison.OrdinalIgnoreCase));
        return groups;
    }

    /// <summary>Path relative to root, for tidy logging. Falls back to full path.</summary>
    public static string Rel(string root, string path)
    {
        try
        {
            if (string.Equals(root.TrimEnd(Path.DirectorySeparatorChar),
                              path.TrimEnd(Path.DirectorySeparatorChar),
                              StringComparison.OrdinalIgnoreCase))
                return ".\\";

            string r = Path.GetRelativePath(root, path);
            return r.StartsWith("..") ? path : ".\\" + r;
        }
        catch
        {
            return path;
        }
    }
}

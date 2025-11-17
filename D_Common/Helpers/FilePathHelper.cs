namespace D_Common.Helpers;

public static class FilePathHelper
{
    public static string GetPathFromProjectRoot(string relativePath)
    {
        string baseDir = AppContext.BaseDirectory;

        // Gå upp 4 nivåer från bin/Debug/netX till projektroten
        string projectRoot = Path.GetFullPath(Path.Combine(baseDir, "..", "..", "..", ".."));

        return Path.Combine(projectRoot, relativePath);
    }
}

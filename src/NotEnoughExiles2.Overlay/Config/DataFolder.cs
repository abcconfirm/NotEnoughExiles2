namespace NotEnoughExiles2.Overlay.Config;

/// <summary>Where settings, icons and logs live. Releases use Documents, so moving, deleting or
/// downloading the executable again keeps them. Local builds stay next to their executable, so
/// checkouts never share settings.</summary>
public static class DataFolder
{
    private const string Name = "NotEnoughExiles2";

#if AUTO_UPDATE
    public static string Root { get; } = Prepare(
        Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), AppContext.BaseDirectory);
    /// <summary>Disposable browser cache. It stays out of Documents, which OneDrive may sync.</summary>
    public static string WebView { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Name, "webview");
#else
    public static string Root { get; } = AppContext.BaseDirectory;
    public static string WebView => Path.Combine(RadarSettings.ConfigDirectory, "webview"); // not in the initializer: RadarSettings needs Root first
#endif

    /// <summary>Creates the folder on first use and copies the settings that older versions kept next to
    /// the executable. The originals stay. Falls back to the executable's folder if Documents is blocked.</summary>
    public static string Prepare(string documents, string exeDirectory)
    {
        if (string.IsNullOrEmpty(documents)) return exeDirectory;
        var root = Path.Combine(documents, Name);
        if (Directory.Exists(root)) return root;
        var staged = $"{root}.{Guid.NewGuid():N}.tmp";
        try
        {
            Directory.CreateDirectory(staged);
            // Only a folder with our settings file is ours. The executable may sit in Downloads.
            if (File.Exists(Path.Combine(exeDirectory, "config", "radar_settings.json")))
            {
                Copy("config", "*.json");
                Copy("icons", "*.svg");
            }
            // A complete rename means an interrupted copy is retried instead of leaving half the settings.
            Directory.Move(staged, root);
            return root;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            try { Directory.Delete(staged, true); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
            if (Directory.Exists(root)) return root; // another instance finished first
            Console.Error.WriteLine($"Cannot use {root} ({ex.Message}). Settings stay next to the executable.");
            return exeDirectory;
        }

        void Copy(string folder, string pattern)
        {
            var source = Path.Combine(exeDirectory, folder);
            if (!Directory.Exists(source)) return;
            var target = Directory.CreateDirectory(Path.Combine(staged, folder)).FullName;
            foreach (var file in Directory.EnumerateFiles(source, pattern))
                File.Copy(file, Path.Combine(target, Path.GetFileName(file)));
        }
    }
}

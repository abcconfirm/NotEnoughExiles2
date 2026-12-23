using NotEnoughExiles2.Overlay.Config;

internal static class DataFolderTests
{
    public static void Run(Action<bool, string> check)
    {
        var temp = Directory.CreateTempSubdirectory("notenoughexiles2-data-").FullName;
        try
        {
            string Dir(string name) => Directory.CreateDirectory(Path.Combine(temp, name)).FullName;
            var exe = Dir("exe");
            var settings = Path.Combine(Dir("exe/config"), "radar_settings.json");
            File.WriteAllText(settings, "mine");
            Dir("exe/config/webview");
            File.WriteAllText(Path.Combine(Dir("exe/icons"), "Own.svg"), "icon");
            var documents = Dir("documents");

            var root = DataFolder.Prepare(documents, exe);
            var moved = Path.Combine(root, "config", "radar_settings.json");
            check(root == Path.Combine(documents, "NotEnoughExiles2") && File.ReadAllText(moved) == "mine" &&
                File.Exists(Path.Combine(root, "icons", "Own.svg")) && !Directory.Exists(Path.Combine(root, "config", "webview")) &&
                File.Exists(settings) && Directory.GetDirectories(documents).Length == 1,
                "Old settings and icons are copied to Documents without the browser cache");

            File.WriteAllText(moved, "newer");
            check(DataFolder.Prepare(documents, exe) == root && File.ReadAllText(moved) == "newer",
                "A later start or another download keeps the current settings");

            var downloads = Dir("downloads");
            File.WriteAllText(Path.Combine(Dir("downloads/icons"), "Foreign.svg"), "x");
            check(Directory.GetFileSystemEntries(DataFolder.Prepare(Dir("documents2"), downloads)).Length == 0,
                "Unrelated folders next to the executable are ignored");

            var blocked = Path.Combine(temp, "blocked");
            File.WriteAllText(blocked, "");
            check(DataFolder.Prepare(blocked, exe) == exe && DataFolder.Prepare("", exe) == exe,
                "Blocked Documents falls back to the executable's folder");
        }
        finally { Directory.Delete(temp, true); }
    }
}

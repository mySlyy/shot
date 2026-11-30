using System;
using System.IO;
using SlyyShot.Core;

namespace SlyyShot;

/// <summary>App-wide settings (spec 001): one SettingsData, saved after every change.</summary>
internal static class Settings
{
    public static readonly string Dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SlyyShot");
    public static readonly string FilePath = Path.Combine(Dir, "settings.json");

    /// <summary>True when no settings file existed at start: a new install (OPT-05, ALR-02).</summary>
    public static bool IsNewInstall { get; private set; }

    public static SettingsData Data { get; private set; } = new();

    public static void Load()
    {
        IsNewInstall = !File.Exists(FilePath);
        Data = SettingsData.Load(FilePath);
    }

    public static void Save()
    {
        try { Data.Save(FilePath); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Log.Error("settings save", e); }
    }

    /// <summary>Change and save in one step.</summary>
    public static void Change(Action<SettingsData> change)
    {
        change(Data);
        Save();
    }

    /// <summary>Shots folder (CAP-06); default Pictures\Slyy Shot.</summary>
    public static string Folder =>
        string.IsNullOrWhiteSpace(Data.Folder)
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Slyy Shot")
            : Data.Folder!;
}

/// <summary>Minimal log file (%APPDATA%\SlyyShot\log.txt, capped at 256 KB) for problems a tray app cannot show.</summary>
internal static class Log
{
    private static readonly string FilePath = Path.Combine(Settings.Dir, "log.txt");

    public static void Error(string what, Exception? e = null) => Write($"ERROR {what}: {e?.GetType().Name} {e?.Message}");
    public static void Info(string what) => Write("INFO " + what);

    private static void Write(string line)
    {
        try
        {
            Directory.CreateDirectory(Settings.Dir);
            if (File.Exists(FilePath) && new FileInfo(FilePath).Length > 256 * 1024) File.Delete(FilePath);
            File.AppendAllText(FilePath, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {line}{Environment.NewLine}");
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}

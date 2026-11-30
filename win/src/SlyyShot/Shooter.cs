using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;
using SlyyShot.Capture;
using SlyyShot.Core;
using SlyyShot.Editor;

namespace SlyyShot;

public enum CaptureMode { Area, Window, Screen }

/// <summary>Captures, saves as slyy-NNNNN.png, then clipboard / sound / editor or thumbnail (spec 002).</summary>
internal sealed class Shooter
{
    private bool busy;

    /// <summary>"Last shot" for MENU-04/08/09; follows renames, forgets trashed shots (CAP-14).</summary>
    public string? LastShot { get; private set; }

    /// <summary>`delayMs`: from the tray menu, let the menu fade out first so it is not in the shot.</summary>
    public async void Capture(CaptureMode mode, int delayMs = 0)
    {
        if (busy) return; // CAP-04
        busy = true;
        try
        {
            if (delayMs > 0) await Task.Delay(delayMs);
            var folder = Settings.Folder;
            try { Directory.CreateDirectory(folder); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
            {
                Alert.Info("Cannot create shot folder", $"{folder}\n\n{e.Message}");
                return;
            }
            var image = await Grab(mode);
            if (image is null) return; // CAP-08: cancelled, nothing happens
            var (path, number) = ShotNaming.NextIn(folder, Settings.Data.LastShotNumber);
            var png = Images.Png(image);
            try { Images.WriteAtomic(path, png); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                Alert.Info("Cannot save the shot", $"{path}\n\n{e.Message}");
                return;
            }
            Settings.Change(s => s.LastShotNumber = Math.Max(s.LastShotNumber, number)); // CAP-09
            LastShot = path;
            if (Settings.Data.CopyToClipboard) ClipboardWriter.Copy(image, png, path); // CAP-10
            Sounds.Capture(); // CAP-11
            if (Settings.Data.OpenEditor) EditorWindow.Open(path); else ShotPreview.Show(path); // CAP-12
        }
        catch (Exception e)
        {
            Log.Error("capture", e);
            Alert.Info("Capture failed", e.Message);
        }
        finally { busy = false; }
    }

    private static Task<BitmapSource?> Grab(CaptureMode mode)
    {
        switch (mode)
        {
            case CaptureMode.Screen: // CAP-03: the monitor with the mouse cursor
                var (bounds, _, dpi) = Placement.CursorMonitor();
                return Task.FromResult<BitmapSource?>(ScreenGrabber.Screen(bounds, dpi));
            case CaptureMode.Window:
                return CaptureSession.Run(CaptureSession.Kind.Window);
            default:
                return CaptureSession.Run(CaptureSession.Kind.Area);
        }
    }

    public void CopyLast()
    {
        if (LastShot is null) return;
        ClipboardWriter.CopyFile(LastShot);
        Sounds.Copy();
    }

    public void EditLast() { if (LastShot is not null) EditorWindow.Open(LastShot); }
    public void RevealLast() { if (LastShot is not null) Shell.ShowInExplorer(LastShot); }

    public void FileRenamed(string oldPath, string newPath)
    {
        if (string.Equals(LastShot, oldPath, StringComparison.OrdinalIgnoreCase)) LastShot = newPath;
    }

    public void FileDeleted(string path)
    {
        if (string.Equals(LastShot, path, StringComparison.OrdinalIgnoreCase)) LastShot = null;
    }

    public static void OpenFolder()
    {
        var f = Settings.Folder;
        try { Directory.CreateDirectory(f); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        Shell.OpenFolder(f);
    }

    /// <summary>MENU-11: folder picker that can create folders.</summary>
    public static void ChooseFolder()
    {
        var dialog = new Microsoft.Win32.OpenFolderDialog { Title = "Save shots to", InitialDirectory = Settings.Folder };
        if (dialog.ShowDialog() == true) Settings.Change(s => s.Folder = dialog.FolderName);
    }
}

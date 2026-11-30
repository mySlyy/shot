using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Interop;

namespace SlyyShot;

/// <summary>
/// Entry point: single instance (spec APP-01). A second start (e.g. "Open with" from Explorer) hands its
/// image paths to the running instance via WM_COPYDATA and exits.
/// </summary>
public static class Program
{
    /// <summary>Also the installer's AppMutex / process identity.</summary>
    public const string InstanceName = "ai.slyy.shot";

    [STAThread]
    public static int Main(string[] args)
    {
        using var mutex = new Mutex(true, InstanceName, out var first);
        var files = args.Where(a => !a.StartsWith("--", StringComparison.Ordinal)).ToArray();
        if (!first)
        {
            MessageWindow.SendToRunningInstance(files);
            return 0;
        }
        System.Windows.Forms.Application.EnableVisualStyles();
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        app.DispatcherUnhandledException += (_, e) =>
        {
            Log.Error("unhandled", e.Exception);
            e.Handled = true; // a tray app must not vanish on one bad click
        };
        app.Startup += (_, _) => AppController.Start(files);
        app.Exit += (_, _) => AppController.Stop();
        return app.Run();
    }
}

/// <summary>
/// Hidden message-only window: receives WM_HOTKEY (global shortcuts) and WM_COPYDATA (files from a second start).
/// </summary>
internal sealed class MessageWindow : IDisposable
{
    private const string Title = "SlyyShot.MessageWindow";
    private readonly HwndSource source;

    public event Action<int>? HotKey;
    public event Action<string[]>? FilesReceived;

    public IntPtr Handle => source.Handle;

    public MessageWindow()
    {
        var p = new HwndSourceParameters(Title) { ParentWindow = Native.HWND_MESSAGE, Width = 0, Height = 0, WindowStyle = 0 };
        source = new HwndSource(p);
        source.AddHook(WndProc);
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == Native.WM_HOTKEY)
        {
            HotKey?.Invoke(wParam.ToInt32());
            handled = true;
        }
        else if (msg == Native.WM_COPYDATA)
        {
            var cds = Marshal.PtrToStructure<Native.COPYDATASTRUCT>(lParam);
            var text = Marshal.PtrToStringUni(cds.lpData, cds.cbData / 2) ?? "";
            var files = text.Split('\n', StringSplitOptions.RemoveEmptyEntries);
            // Paths only: anything else in the message is ignored (no commands over this channel).
            if (files.Length > 0) FilesReceived?.Invoke(files);
            handled = true;
            return new IntPtr(1);
        }
        return IntPtr.Zero;
    }

    /// <summary>Second instance: pass the files (or just bring nothing) to the first one.</summary>
    public static void SendToRunningInstance(string[] files)
    {
        var target = Native.FindWindowEx(Native.HWND_MESSAGE, IntPtr.Zero, null, Title);
        if (target == IntPtr.Zero || files.Length == 0) return;
        var text = string.Join("\n", files);
        var ptr = Marshal.StringToHGlobalUni(text);
        try
        {
            var cds = new Native.COPYDATASTRUCT { dwData = IntPtr.Zero, cbData = (text.Length + 1) * 2, lpData = ptr };
            Native.SendMessage(target, Native.WM_COPYDATA, IntPtr.Zero, ref cds);
        }
        finally { Marshal.FreeHGlobal(ptr); }
    }

    public void Dispose() => source.Dispose();
}

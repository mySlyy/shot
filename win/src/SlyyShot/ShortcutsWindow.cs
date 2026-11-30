using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using SlyyShot.Core;

namespace SlyyShot;

/// <summary>Options > Keyboard Shortcuts… (spec SC-08..SC-15): one recorder + "Default" per mappable action.</summary>
internal sealed class ShortcutsWindow : Window
{
    private static ShortcutsWindow? current;
    private const string Hint = "Click a shortcut, then press the new keys (with Ctrl or Alt). Backspace removes it, Esc cancels.\n"
        + "Win+Shift+S and PrintScreen belong to the Snipping Tool; Slyy Shot uses its own keys.";

    private readonly TextBlock message = new() { Text = Hint, TextWrapping = TextWrapping.Wrap, Foreground = Brand.B(Brand.Muted), FontSize = 11, Margin = new Thickness(0, 14, 0, 0), MaxWidth = 440 };
    private readonly Dictionary<ShortcutAction, Button> recorders = new();
    private ShortcutAction? recording;

    public static void ShowWindow()
    {
        current ??= new ShortcutsWindow();
        Placement.Front(current);
    }

    private ShortcutsWindow()
    {
        Title = "Keyboard Shortcuts";
        SizeToContent = SizeToContent.WidthAndHeight;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var row = 0;
        foreach (var a in ShortcutDefaults.Mappable)
        {
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var label = new TextBlock { Text = ShortcutDefaults.Title(a) + ":", VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 5, 10, 5) };
            // SC-16: square key cap, keys in mono; blue 2 px frame while recording, red after a rejected shortcut.
            var rec = new Button { Width = 170, Height = 30, Margin = new Thickness(0, 5, 12, 5), Style = Brand.PlainStyle, Background = Brushes.White, FontFamily = Brand.Mono, FontSize = 12 };
            var action = a;
            rec.Click += (_, _) => StartRecording(action);
            recorders[a] = rec;
            var reset = Brand.Link("Default", "Back to " + ShortcutDefaults.Default(a).Display, () => { StopRecording(); Report(ShortcutRegistry.Reset(action), ShortcutDefaults.Default(action), action); });
            reset.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetRow(label, row); Grid.SetColumn(label, 0);
            Grid.SetRow(rec, row); Grid.SetColumn(rec, 1);
            Grid.SetRow(reset, row); Grid.SetColumn(reset, 2);
            grid.Children.Add(label);
            grid.Children.Add(rec);
            grid.Children.Add(reset);
            row++;
        }
        var stack = new StackPanel { Margin = new Thickness(20) };
        TextElement.SetFontFamily(stack, Brand.Ui);
        stack.Children.Add(grid);
        stack.Children.Add(message);
        Content = stack;
        Refresh();
        PreviewKeyDown += OnKey;
        Deactivated += (_, _) => StopRecording();
        Closed += (_, _) => { StopRecording(); current = null; }; // never leave the hotkeys suspended
    }

    private ShortcutAction? failed;

    private void Refresh()
    {
        foreach (var (a, b) in recorders)
        {
            var on = recording == a;
            var none = Settings.Data.ShortcutFor(a) is null;
            b.Content = on ? "Type shortcut…" : Settings.Data.ShortcutFor(a)?.Display ?? "None";
            b.FontFamily = on ? Brand.Ui : Brand.Mono;
            b.Foreground = Brand.B(on ? Brand.Accent : none ? Brand.Muted : Brand.Ink);
            b.BorderBrush = Brand.B(on ? Brand.Accent : failed == a ? Brand.Error : Brand.Rule);
            b.BorderThickness = new Thickness(on || failed == a ? 2 : 1);
        }
    }

    private void StartRecording(ShortcutAction a)
    {
        recording = a;
        failed = null;
        ShortcutRegistry.Keys?.Suspend(); // SC-11
        Refresh();
    }

    private void StopRecording()
    {
        if (recording is null) return;
        recording = null;
        ShortcutRegistry.Keys?.Resume();
        Refresh();
    }

    private void OnKey(object sender, KeyEventArgs e)
    {
        if (recording is not { } a) return;
        e.Handled = true;
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin)
            return; // wait for the actual key
        var mods = Keyboard.Modifiers;
        if (mods == ModifierKeys.None && key == Key.Escape) { StopRecording(); return; } // SC-09
        if (mods == ModifierKeys.None && key is Key.Back or Key.Delete) // SC-09: remove
        {
            StopRecording();
            Report(ShortcutRegistry.Change(a, null), null, a);
            return;
        }
        var m = Mods.None;
        if (mods.HasFlag(ModifierKeys.Control)) m |= Mods.Ctrl;
        if (mods.HasFlag(ModifierKeys.Alt)) m |= Mods.Alt;
        if (mods.HasFlag(ModifierKeys.Shift)) m |= Mods.Shift;
        if (mods.HasFlag(ModifierKeys.Windows)) m |= Mods.Win;
        var s = new Shortcut(KeyInterop.VirtualKeyFromKey(key), m);
        if (!s.IsValid || m.HasFlag(Mods.Win)) // SC-10: keep recording
        {
            Say("Add Ctrl or Alt to the key (or use an F-key).", error: true);
            return;
        }
        StopRecording();
        Report(ShortcutRegistry.Change(a, s), s, a);
    }

    private void Report((ShortcutRegistry.Result Result, string? Other) r, Shortcut? s, ShortcutAction a)
    {
        failed = r.Result == ShortcutRegistry.Result.Saved ? null : a; // SC-16: red frame on the row that failed
        Refresh();
        switch (r.Result)
        {
            case ShortcutRegistry.Result.Saved: Say(Hint, error: false); break;
            case ShortcutRegistry.Result.Conflict: Say($"{s?.Display} is already used for {r.Other}.", error: true); break; // SC-12
            case ShortcutRegistry.Result.Taken: Say($"{s?.Display} is taken by another app; pick other keys.", error: true); break; // SC-13
        }
    }

    private void Say(string text, bool error) // SC-14
    {
        message.Text = text;
        message.Foreground = Brand.B(error ? Brand.Error : Brand.Muted);
        if (error) Sounds.Beep();
    }
}

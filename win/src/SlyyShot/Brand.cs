using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Markup;
using System.Windows.Media;

namespace SlyyShot;

/// <summary>
/// Slyy CI in the app (spec 007, ED-34, PRE-07, SC-16): tokens from slyy.ai tokens.css, OS fonts only
/// (Segoe UI for labels, Cascadia Mono / Consolas for machine facts: file names, px sizes, shortcuts), no bundled fonts.
/// Blue only for action and selection; square controls; windows keep the OS corner radius.
/// Mac twin: mac/Sources/SlyyShot/Brand.swift (same values).
/// </summary>
internal static class Brand
{
    public static readonly Color Accent = Color.FromRgb(0x2B, 0x3B, 0xFF);        // action, selection, focus, recording
    public static readonly Color AccentPressed = Color.FromRgb(0x1F, 0x2E, 0xD0);
    public static readonly Color Ink = Color.FromRgb(0x0A, 0x0A, 0x0A);           // thumbnail panel, status line
    public static readonly Color Muted = Color.FromRgb(0x5C, 0x5C, 0x5C);         // secondary text on white, 6.7:1
    public static readonly Color Rule = Color.FromRgb(0xE2, 0xE2, 0xE2);
    public static readonly Color OnInk = Color.FromRgb(0xD4, 0xD4, 0xD4);         // text on ink, 13.4:1
    public static readonly Color OnInkMuted = Color.FromRgb(0xA3, 0xA3, 0xA3);    // secondary text on ink, 7.8:1
    public static readonly Color Error = Color.FromRgb(0xC0, 0x26, 0x1B);         // error frame + line, 5.9:1 on white
    public static readonly Color Backdrop = Color.FromRgb(0x3A, 0x3A, 0x3C);      // editor stage (solid on Windows, ED-04)

    public static SolidColorBrush B(Color c) => Colours.Brush(c);

    public static readonly FontFamily Ui = new("Segoe UI Variable Text, Segoe UI");
    public static readonly FontFamily Mono = new("Cascadia Mono, Consolas");

    /// <summary>Button and toggle templates. Parsed once; plain WPF, no third-party theme.</summary>
    private static readonly ResourceDictionary Styles = (ResourceDictionary)XamlReader.Parse(@"
<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
                    xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
  <Style x:Key='Primary' TargetType='Button'>
    <Setter Property='Foreground' Value='White'/>
    <Setter Property='Background' Value='#2B3BFF'/>
    <Setter Property='FontWeight' Value='SemiBold'/>
    <Setter Property='FontSize' Value='13'/>
    <Setter Property='Padding' Value='16,7'/>
    <Setter Property='Cursor' Value='Hand'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='Button'>
          <Border x:Name='bg' Background='{TemplateBinding Background}' Padding='{TemplateBinding Padding}'>
            <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property='IsPressed' Value='True'><Setter TargetName='bg' Property='Background' Value='#1F2ED0'/></Trigger>
            <Trigger Property='IsEnabled' Value='False'><Setter TargetName='bg' Property='Opacity' Value='0.5'/></Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>
  <Style x:Key='Link' TargetType='Button'>
    <Setter Property='Foreground' Value='#0A0A0A'/>
    <Setter Property='FontWeight' Value='SemiBold'/>
    <Setter Property='FontSize' Value='13'/>
    <Setter Property='Cursor' Value='Hand'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='Button'>
          <Border Background='Transparent' Padding='0,4'>
            <Border x:Name='line' BorderBrush='{TemplateBinding Foreground}' BorderThickness='0,0,0,2' Padding='0,0,0,1'>
              <ContentPresenter VerticalAlignment='Center'/>
            </Border>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property='IsPressed' Value='True'><Setter TargetName='line' Property='Opacity' Value='0.6'/></Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>
  <Style x:Key='Tool' TargetType='ToggleButton'>
    <Setter Property='Foreground' Value='#0A0A0A'/>
    <Setter Property='Background' Value='Transparent'/>
    <Setter Property='Width' Value='40'/>
    <Setter Property='Height' Value='40'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='ToggleButton'>
          <Border x:Name='bg' Background='{TemplateBinding Background}'>
            <ContentPresenter HorizontalAlignment='Stretch' VerticalAlignment='Stretch'/>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='bg' Property='Background' Value='#E2E2E2'/></Trigger>
            <Trigger Property='IsChecked' Value='True'>
              <Setter TargetName='bg' Property='Background' Value='#2B3BFF'/>
              <Setter Property='Foreground' Value='White'/>
            </Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>
  <Style x:Key='Width' TargetType='ToggleButton'>
    <Setter Property='Foreground' Value='#0A0A0A'/>
    <Setter Property='Background' Value='White'/>
    <Setter Property='Width' Value='34'/>
    <Setter Property='Height' Value='30'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='ToggleButton'>
          <Border x:Name='bg' Background='{TemplateBinding Background}'>
            <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property='IsChecked' Value='True'>
              <Setter TargetName='bg' Property='Background' Value='#0A0A0A'/>
              <Setter Property='Foreground' Value='White'/>
            </Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>
  <Style x:Key='Plain' TargetType='Button'>
    <Setter Property='Foreground' Value='#0A0A0A'/>
    <Setter Property='Background' Value='Transparent'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='Button'>
          <Border x:Name='bg' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}'
                  BorderThickness='{TemplateBinding BorderThickness}' Padding='{TemplateBinding Padding}'>
            <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='bg' Property='Opacity' Value='0.75'/></Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>
</ResourceDictionary>");

    private static Style S(string key) => (Style)Styles[key];
    public static Style PlainStyle => S("Plain");

    /// <summary>The one filled (blue) action of a surface.</summary>
    public static Button Primary(string text, string tip, Action click)
    {
        var b = new Button { Content = text, ToolTip = tip, Style = S("Primary"), FontFamily = Ui };
        b.Click += (_, _) => click();
        return b;
    }

    /// <summary>Text action with a 2 px underline (ink on white, white on the ink thumbnail).</summary>
    public static Button Link(string text, string tip, Action click, Color? color = null)
    {
        var b = new Button { Content = text, ToolTip = tip, Style = S("Link"), FontFamily = Ui };
        if (color is { } c) b.Foreground = B(c);
        b.Click += (_, _) => click();
        return b;
    }

    /// <summary>Borderless button around any content (icons, key caps); hover dims it.</summary>
    public static Button Plain(object content, string tip, Action click)
    {
        var b = new Button { Content = content, ToolTip = tip, Style = S("Plain"), Focusable = false };
        AutomationName(b, tip);
        b.Click += (_, _) => click();
        return b;
    }

    /// <summary>Square 40 px tool toggle (ED-34): icon, key letter bottom right in mono; checked = blue, white icon.</summary>
    public static ToggleButton Tool(UIElement icon, string key, string tip)
    {
        var keyText = new TextBlock { Text = key.ToUpperInvariant(), FontFamily = Mono, FontSize = 8, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 3, 1), Opacity = 0.75 };
        if (icon is FrameworkElement fe) { fe.HorizontalAlignment = HorizontalAlignment.Center; fe.VerticalAlignment = VerticalAlignment.Center; }
        var grid = new Grid { Children = { icon, keyText } };
        var b = new ToggleButton { Content = grid, ToolTip = tip, Style = S("Tool"), Focusable = false };
        AutomationName(b, tip);
        return b;
    }

    /// <summary>One of Thin / Medium / Thick: a bar of `barHeight` px; checked = ink with a white bar.</summary>
    public static ToggleButton WidthToggle(double barHeight, string tip)
    {
        var bar = new System.Windows.Shapes.Rectangle { Width = 18, Height = barHeight };
        var b = new ToggleButton { Content = bar, ToolTip = tip, Style = S("Width"), Focusable = false };
        bar.SetBinding(System.Windows.Shapes.Shape.FillProperty, new System.Windows.Data.Binding(nameof(Control.Foreground)) { Source = b });
        AutomationName(b, tip);
        return b;
    }

    /// <summary>Label in the mono font (file names, sizes, shortcuts).</summary>
    public static TextBlock MonoText(string text, double size, Color color) =>
        new() { Text = text, FontFamily = Mono, FontSize = size, Foreground = B(color), VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };

    /// <summary>The Slyy mark: a blue dot.</summary>
    public static System.Windows.Shapes.Ellipse Dot(double d = 8) =>
        new() { Width = d, Height = d, Fill = B(Accent), VerticalAlignment = VerticalAlignment.Center };

    private static void AutomationName(DependencyObject o, string name) =>
        System.Windows.Automation.AutomationProperties.SetName(o, name);
}

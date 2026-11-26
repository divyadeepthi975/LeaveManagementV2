using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Brush = Microsoft.UI.Xaml.Media.SolidColorBrush;
using XCornerRadius = Microsoft.UI.Xaml.CornerRadius;
using XVAlign = Microsoft.UI.Xaml.VerticalAlignment;
using WinBorder = Microsoft.UI.Xaml.Controls.Border;
using WinColor = Windows.UI.Color;

namespace LeaveManagement.Mobile.Helpers;

/// <summary>
/// Windows only: puts a refresh button and a minimal profile circle at the right end of the
/// top tab row (the native NavigationView that shows Dashboard / Users / Leave Types).
/// </summary>
public static class TopNavProfileButton
{
    public static void Attach(Shell shell, string letter, Func<Task> onRefresh, Func<Task> onProfile)
    {
        shell.Loaded += (_, _) => TryAttach(shell, letter, onRefresh, onProfile, attemptsLeft: 20);
    }

    private static void TryAttach(Shell shell, string letter, Func<Task> onRefresh, Func<Task> onProfile, int attemptsLeft)
    {
        if (shell.Handler?.PlatformView is DependencyObject root && FindTopNav(root) is { } nav)
        {
            // Use the app's Open Sans in the native tab row too, so it matches every page.
            // (Control.FontFamily inherits down to the tab items.)
            if (shell.Handler.MauiContext?.Services.GetService<Microsoft.Maui.IFontManager>() is { } fonts)
            {
                nav.FontFamily = fonts.GetFontFamily(Microsoft.Maui.Font.OfSize("OpenSansRegular", 14));
            }

            var group = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 10,
                VerticalAlignment = XVAlign.Center,
                Margin = new Microsoft.UI.Xaml.Thickness(0, 0, 16, 0)
            };
            group.Children.Add(CreateRefresh(onRefresh));
            group.Children.Add(CreateCircle(letter, onProfile));
            nav.PaneFooter = group;
            return;
        }

        // The tab row is created a moment after the shell loads; retry briefly.
        if (attemptsLeft > 0)
        {
            shell.Dispatcher.DispatchDelayed(TimeSpan.FromMilliseconds(100),
                () => TryAttach(shell, letter, onRefresh, onProfile, attemptsLeft - 1));
        }
    }

    private static WinBorder CreateRefresh(Func<Task> onClick)
    {
        var button = new WinBorder
        {
            Width = 28,
            Height = 28,
            CornerRadius = new XCornerRadius(6),
            Background = new Brush(WinColor.FromArgb(255, 0x2D, 0x2D, 0x2D)),
            VerticalAlignment = XVAlign.Center,
            Child = new FontIcon
            {
                Glyph = "", // Refresh (Segoe MDL2 / Fluent icons)
                FontSize = 14,
                Foreground = new Brush(WinColor.FromArgb(255, 0xE0, 0xE0, 0xE0)),
                HorizontalAlignment = Microsoft.UI.Xaml.HorizontalAlignment.Center,
                VerticalAlignment = XVAlign.Center
            }
        };

        ToolTipService.SetToolTip(button, "Refresh");
        button.Tapped += async (_, _) => await onClick();
        return button;
    }

    private static NavigationView? FindTopNav(DependencyObject parent)
    {
        if (parent is NavigationView nv && nv.PaneDisplayMode == NavigationViewPaneDisplayMode.Top)
            return nv;

        var count = VisualTreeHelper.GetChildrenCount(parent);
        for (var i = 0; i < count; i++)
        {
            if (FindTopNav(VisualTreeHelper.GetChild(parent, i)) is { } found)
                return found;
        }
        return null;
    }

    private static WinBorder CreateCircle(string letter, Func<Task> onClick)
    {
        // Muted purple: dark subtle fill, soft purple ring and letter (no glow on the dark nav bar).
        var fill = new Brush(WinColor.FromArgb(255, 0x2A, 0x21, 0x40));
        var ring = new Brush(WinColor.FromArgb(255, 0x7C, 0x6B, 0xC4));
        var letterBrush = new Brush(WinColor.FromArgb(255, 0xB9, 0xAE, 0xE8));

        var circle = new WinBorder
        {
            Width = 35,
            Height = 35,
            CornerRadius = new XCornerRadius(17),
            BorderThickness = new Microsoft.UI.Xaml.Thickness(2),
            BorderBrush = ring,
            Background = fill,
            VerticalAlignment = XVAlign.Center,
            Child = new TextBlock
            {
                Text = letter,
                FontSize = 13,
                Foreground = letterBrush,
                HorizontalAlignment = Microsoft.UI.Xaml.HorizontalAlignment.Center,
                VerticalAlignment = XVAlign.Center
            }
        };

        ToolTipService.SetToolTip(circle, "Profile");
        circle.Tapped += async (_, _) => await onClick();
        return circle;
    }
}

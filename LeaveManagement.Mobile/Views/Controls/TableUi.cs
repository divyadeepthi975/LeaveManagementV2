namespace LeaveManagement.Mobile.Views.Controls;

/// <summary>
/// Shared look for the admin tables (Users, Leave Types): cells, tags,
/// search box, filter dropdowns and icons — so every table looks the same.
/// </summary>
public static class TableUi
{
    public static Label Cell(string text, bool header = false) => new()
    {
        Text = text,
        FontSize = header ? 13 : 14,
        FontFamily = header ? "OpenSansSemibold" : "OpenSansRegular",
        TextColor = header ? Color.FromArgb("#B9AEE8") : Color.FromArgb("#E0E0E0"),
        VerticalOptions = LayoutOptions.Center,
        Padding = new Thickness(10, 0),
        LineBreakMode = LineBreakMode.TailTruncation
    };

    public static View Badge(string text, string hex)
    {
        var color = Color.FromArgb(hex);
        return new Border
        {
            Padding = new Thickness(10, 3),
            Margin = new Thickness(10, 0),
            HorizontalOptions = LayoutOptions.Start,
            VerticalOptions = LayoutOptions.Center,
            BackgroundColor = color.WithAlpha(0.15f),
            Stroke = color.WithAlpha(0.5f),
            StrokeThickness = 1,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 10 },
            Content = new Label { Text = text, FontSize = 12, TextColor = color }
        };
    }

    public const string AllOption = "All";

    public const double ToolbarHeight = 40;

    /// <summary>A dropdown whose first item means "all" (e.g. "All roles").</summary>
    public static Picker CreateFilter(IList<string> options, string selected) => new()
    {
        ItemsSource = options.ToList(),
        SelectedIndex = selected == AllOption ? 0 : Math.Max(0, options.IndexOf(selected)),
        FontSize = 14,
        MinimumHeightRequest = ToolbarHeight,
        WidthRequest = 170,
        VerticalOptions = LayoutOptions.Center
    };

    public static string FilterValue(Picker picker) =>
        picker.SelectedIndex <= 0 ? AllOption : (string)picker.SelectedItem;

    /// <summary>Small icon: Windows icon font glyph, plain symbol elsewhere.</summary>
    public static Label Icon(string windowsGlyph, string fallback)
    {
        var onWindows = DeviceInfo.Platform == DevicePlatform.WinUI;
        return new Label
        {
            Text = onWindows ? windowsGlyph : fallback,
            FontFamily = onWindows ? "Segoe MDL2 Assets" : null,
            FontSize = 16,
            TextColor = Color.FromArgb("#B9AEE8"),
            VerticalOptions = LayoutOptions.Center
        };
    }

    /// <summary>Rounded box holding an icon and an input, same height as the filters.</summary>
    public static Border ToolbarBox(View icon, View input)
    {
        var grid = new Grid
        {
            ColumnSpacing = 8,
            ColumnDefinitions = { new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star) }
        };
        grid.Add(icon, 0);
        grid.Add(input, 1);
        return new Border
        {
            HeightRequest = ToolbarHeight,
            Padding = new Thickness(12, 0, 4, 0),
            BackgroundColor = Color.FromArgb("#252525"),
            Stroke = Color.FromArgb("#3A3A3A"),
            StrokeThickness = 1,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 8 },
            VerticalOptions = LayoutOptions.Center,
            Content = grid
        };
    }

    /// <summary>A grid with fixed column widths; header and rows share it so columns line up.</summary>
    public static Grid CreateRowGrid(IEnumerable<double> widths)
    {
        var grid = new Grid { ColumnSpacing = 0, MinimumHeightRequest = 48 };
        foreach (var width in widths)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition(width));
        }
        return grid;
    }

    /// <summary>Round purple "+" button.</summary>
    public static Button AddButton(string tooltip)
    {
        var add = new Button
        {
            Text = "+",
            FontSize = 22,
            WidthRequest = 40,
            HeightRequest = 40,
            CornerRadius = 20,
            Padding = 0,
            BorderWidth = 0,
            BackgroundColor = Color.FromArgb("#512BD4"),
            TextColor = Colors.White,
            VerticalOptions = LayoutOptions.Center
        };
        ToolTipProperties.SetText(add, tooltip);
        SemanticProperties.SetDescription(add, tooltip);
        return add;
    }

    /// <summary>Outlined Activate (green) / Deactivate (red) button.</summary>
    public static Button StatusToggleButton(bool isActive, string name)
    {
        var hex = isActive ? "#E57373" : "#34C38F";
        var toggle = new Button
        {
            Text = isActive ? "Deactivate" : "Activate",
            FontSize = 12,
            HeightRequest = 30,
            Padding = new Thickness(10, 0),
            Margin = new Thickness(10, 0),
            HorizontalOptions = LayoutOptions.Start,
            VerticalOptions = LayoutOptions.Center,
            BackgroundColor = Colors.Transparent,
            TextColor = Color.FromArgb(hex),
            BorderColor = Color.FromArgb(hex),
            BorderWidth = 1
        };
        ToolTipProperties.SetText(toggle, isActive ? $"Deactivate {name}" : $"Activate {name}");
        return toggle;
    }

    /// <summary>Rounded outline around the table.</summary>
    public static Border TableFrame(View table, double width) => new()
    {
        WidthRequest = width,
        HorizontalOptions = LayoutOptions.Start,
        Stroke = Color.FromArgb("#333333"),
        StrokeThickness = 1,
        StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 10 },
        Content = table
    };
}

namespace LeaveManagement.Mobile.Views.Controls;

/// <summary>
/// Small rounded-square refresh button with a circular-arrows icon.
/// Used at the top-left of every page, next to the page heading.
/// </summary>
public class RefreshIconButton : Button
{
    public RefreshIconButton()
    {
        WidthRequest = 36;
        HeightRequest = 36;
        Padding = 0;
        CornerRadius = 8;
        BorderWidth = 0;
        BackgroundColor = Color.FromArgb("#2D2D2D");
        TextColor = Color.FromArgb("#E0E0E0");
        VerticalOptions = LayoutOptions.Center;

        if (DeviceInfo.Platform == DevicePlatform.WinUI)
        {
            FontFamily = "Segoe MDL2 Assets"; // built into Windows 10/11
            Text = "";                  // Refresh glyph
            FontSize = 16;
        }
        else
        {
            Text = "⟳";
            FontSize = 20;
        }

        ToolTipProperties.SetText(this, "Refresh");
        SemanticProperties.SetDescription(this, "Refresh");
    }
}

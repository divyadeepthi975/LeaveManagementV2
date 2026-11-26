using LeaveManagement.Mobile.Models;
using LeaveManagement.Mobile.Services;

namespace LeaveManagement.Mobile.Views;

/// <summary>
/// Opens when a Home-page card is tapped and lists the people or leave requests
/// behind that card's number. Back arrow returns to Home.
/// </summary>
public class DashboardDetailPage : ContentPage
{
    private readonly ApiService _api;
    private readonly string _cardKey;
    private readonly Color _accent;

    private readonly Label _heading;
    private readonly Label _status;
    private readonly Entry _search;
    private readonly VerticalStackLayout _list;
    private List<DashboardDetailDto> _rows = new();

    public static Task OpenAsync(string cardKey, string caption, string accentHex) =>
        Shell.Current.Navigation.PushAsync(new DashboardDetailPage(cardKey, caption, accentHex));

    private DashboardDetailPage(string cardKey, string caption, string accentHex)
    {
        _api = App.Services.GetRequiredService<ApiService>();
        _cardKey = cardKey;
        _accent = Color.FromArgb(accentHex);
        Shell.SetTabBarIsVisible(this, false);

        _heading = new Label { Text = caption, FontSize = 24, FontFamily = "OpenSansSemibold" };
        _status = new Label { TextColor = Colors.Gray, FontSize = 14 };
        _search = new Entry
        {
            Placeholder = "Search by name, code, department…",
            FontSize = 15,
            HeightRequest = 44,
            IsVisible = false,
            Margin = new Thickness(0, 4, 0, 4)
        };
        _search.TextChanged += (_, _) => Render();
        _list = new VerticalStackLayout { Spacing = 10 };

        var refresh = new Controls.RefreshIconButton();
        refresh.Clicked += async (_, _) => await LoadAsync();

        var header = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) } };
        header.Add(_heading, 0);
        header.Add(refresh, 1);

        Content = new ScrollView
        {
            Content = new VerticalStackLayout
            {
                Padding = new Thickness(24, 18),
                Spacing = 8,
                MaximumWidthRequest = 900,
                HorizontalOptions = LayoutOptions.Start,
                Children = { header, _status, _search, _list }
            }
        };
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (_rows.Count == 0)
        {
            await LoadAsync();
        }
    }

    private async Task LoadAsync()
    {
        _status.Text = "Loading…";
        _list.Clear();

        var result = await _api.GetDashboardDetailsAsync(_cardKey);
        if (!result.Success)
        {
            _status.Text = string.IsNullOrWhiteSpace(result.Message)
                ? "Couldn't load the details. Please try again."
                : result.Message;
            return;
        }

        _rows = result.Value ?? new();
        _search.IsVisible = _rows.Count > 5; // only worth searching longer lists
        Render();
    }

    private void Render()
    {
        _list.Clear();

        var term = _search.Text?.Trim() ?? string.Empty;
        var visible = string.IsNullOrEmpty(term)
            ? _rows
            : _rows.Where(r =>
                r.Title.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                r.Subtitle.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                (r.Detail?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false)).ToList();

        if (_rows.Count == 0)
        {
            _status.Text = "Nothing to show here right now.";
            return;
        }

        _status.Text = visible.Count == _rows.Count
            ? $"{_rows.Count} {(_rows.Count == 1 ? "item" : "items")}"
            : $"Showing {visible.Count} of {_rows.Count}";

        foreach (var row in visible)
        {
            _list.Add(CreateRow(row));
        }
    }

    private View CreateRow(DashboardDetailDto row)
    {
        var text = new VerticalStackLayout { Spacing = 3, VerticalOptions = LayoutOptions.Center };
        text.Add(new Label { Text = row.Title, FontSize = 16, FontFamily = "OpenSansSemibold" });
        text.Add(new Label { Text = row.Subtitle, FontSize = 13, TextColor = Color.FromArgb("#C8C8C8") });
        if (!string.IsNullOrWhiteSpace(row.Detail))
        {
            text.Add(new Label { Text = row.Detail, FontSize = 13, TextColor = Colors.Gray, LineBreakMode = LineBreakMode.WordWrap });
        }

        var grid = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition(4),
                new ColumnDefinition(GridLength.Star),
                new ColumnDefinition(GridLength.Auto)
            },
            ColumnSpacing = 14
        };
        grid.Add(new BoxView { Color = _accent, CornerRadius = 2 }, 0);
        grid.Add(text, 1);
        if (!string.IsNullOrWhiteSpace(row.Badge))
        {
            grid.Add(CreateBadge(row.Badge), 2);
        }

        return new Border
        {
            Padding = new Thickness(12, 12, 14, 12),
            BackgroundColor = Color.FromArgb("#262626"),
            Stroke = Color.FromArgb("#333333"),
            StrokeThickness = 1,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 10 },
            Content = grid
        };
    }

    private static View CreateBadge(string badge)
    {
        var color = Color.FromArgb(badge.ToLowerInvariant() switch
        {
            "active" or "approved" => "#34C38F",
            "inactive" => "#8A8F98",
            "pending" => "#F5A524",
            "rejected" => "#F46A6A",
            "manager" => "#7C6BEA",
            "employee" => "#4F8EF7",
            _ => "#9B7BEA"
        });

        return new Border
        {
            Padding = new Thickness(10, 3),
            VerticalOptions = LayoutOptions.Center,
            BackgroundColor = color.WithAlpha(0.15f),
            Stroke = color.WithAlpha(0.5f),
            StrokeThickness = 1,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 10 },
            Content = new Label { Text = badge, FontSize = 12, TextColor = color }
        };
    }
}

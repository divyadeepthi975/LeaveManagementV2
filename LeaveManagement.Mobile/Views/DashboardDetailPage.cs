using LeaveManagement.Mobile.Models;
using LeaveManagement.Mobile.Services;
using LeaveManagement.Mobile.Views.Controls;

namespace LeaveManagement.Mobile.Views;

/// <summary>
/// Opens when a Home-page card is tapped and lists the people or leave requests
/// behind that card's number. Back arrow returns to Home.
/// </summary>
public class DashboardDetailPage : ContentPage, IRefreshable
{
    private readonly ApiService _api;
    private readonly string _cardKey;
    private readonly Color _accent;

    private readonly Label _heading;
    private readonly Label _status;
    private readonly SearchFilterBar _filterBar = new("Search…", "Search by name, code, department, leave type or reason");
    private readonly VerticalStackLayout _list;
    private List<DashboardDetailDto> _rows = new();

    public static Task OpenAsync(string cardKey, string caption, string accentHex) =>
        Shell.Current.Navigation.PushAsync(new DashboardDetailPage(cardKey, caption, accentHex));

    private DashboardDetailPage(string cardKey, string caption, string accentHex)
    {
        _api = App.Services.GetRequiredService<ApiService>();
        _cardKey = cardKey;
        _accent = Color.FromArgb(accentHex);
        // The top row stays visible so the global refresh + profile buttons are available here too.

        _heading = new Label { Text = caption, FontSize = 24, FontFamily = "OpenSansSemibold" };
        _status = new Label { TextColor = Colors.Gray, FontSize = 14 };
        _filterBar.IsVisible = false;
        _filterBar.Changed += (_, _) => Render();

        _list = new VerticalStackLayout { Spacing = 10 };

        Content = new ScrollView
        {
            Content = new VerticalStackLayout
            {
                Padding = new Thickness(24, 18),
                Spacing = 8,
                MaximumWidthRequest = 900,
                HorizontalOptions = LayoutOptions.Start,
                Children = { _heading, _filterBar, _status, _list }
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

    /// <summary>Called by the global refresh button in the top nav bar.</summary>
    public Task RefreshAsync() => LoadAsync();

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
        BuildFilters();
        _filterBar.IsVisible = _rows.Count > 0;
        Render();
    }

    /// <summary>
    /// Builds only the dropdowns that make sense for this list: people get
    /// Department / Role / Status, leave requests get Leave type / Status.
    /// A dropdown is skipped when every row has the same value.
    /// </summary>
    private void BuildFilters()
    {
        // HideWhenSingle: no point offering a dropdown where every row has the same value.
        if (_rows.Any(r => r.Kind == "Leave"))
        {
            // "On leave today" is already one day, so a date filter there makes no sense.
            if (_cardKey != "on-leave-today")
            {
                _filterBar.EnableDateFilter("Any dates", includeFuture: true, tooltip: "Show leave that falls in these dates");
            }
            _filterBar.SetFilters(
                new FilterSpec("type", "All leave types", _rows.Select(r => r.Category), HideWhenSingle: true),
                new FilterSpec("status", "All statuses", _rows.Select(r => r.Status ?? r.Badge), HideWhenSingle: true));
        }
        else
        {
            // Joining-date filter only when the API sends the dates.
            if (_rows.Any(r => r.FromDate is not null))
            {
                _filterBar.EnableDateFilter("Joined any time", includeFuture: false, tooltip: "Filter by joining date");
            }
            _filterBar.SetFilters(
                new FilterSpec("department", "All departments", _rows.Select(r => r.Category), HideWhenSingle: true),
                new FilterSpec("role", "All roles", _rows.Select(r => r.Role), HideWhenSingle: true),
                new FilterSpec("status", "All statuses", _rows.Select(r => r.Status), HideWhenSingle: true));
        }
    }

    private bool MatchesFilters(DashboardDetailDto r) =>
        (r.FromDate is not { } start || _filterBar.MatchesDates(start, r.ToDate)) &&
        _filterBar.Matches("type", r.Category) && _filterBar.Matches("department", r.Category) &&
        _filterBar.Matches("role", r.Role) && _filterBar.Matches("status", r.Status ?? r.Badge);

    private void Render()
    {
        _list.Clear();

        if (_rows.Count == 0)
        {
            _status.Text = "Nothing to show here right now.";
            return;
        }

        var visible = _rows
            .Where(r => _filterBar.MatchesSearch(r.Title, r.Subtitle, r.Detail))
            .Where(MatchesFilters)
            .ToList();

        var isLeave = _rows.Any(r => r.Kind == "Leave");
        var isUser = _rows.Any(r => r.Kind == "User");
        var singular = isLeave ? "leave request" : isUser ? "person" : "item";
        var plural = isLeave ? "leave requests" : isUser ? "people" : "items";
        _status.Text = visible.Count == _rows.Count
            ? $"{_rows.Count} {(_rows.Count == 1 ? singular : plural)}"
            : $"Showing {visible.Count} of {_rows.Count} {plural}";

        if (visible.Count == 0)
        {
            _list.Add(new Label
            {
                Text = "No results match your search or filters.",
                TextColor = Colors.Gray,
                Padding = new Thickness(4, 10)
            });
            return;
        }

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
            "inactive" or "withdrawn" => "#8A8F98",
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

using LeaveManagement.Mobile.Models;
using LeaveManagement.Mobile.Services;
using LeaveManagement.Mobile.Views.Controls;
using static LeaveManagement.Mobile.Views.Controls.TableUi;

namespace LeaveManagement.Mobile.Views;

/// <summary>
/// Employee's "My Team" tab: their manager at the top, then a searchable table
/// of the other active employees under the same manager.
/// </summary>
public class MyTeamPage : ContentPage, IRefreshable
{
    private readonly ApiService _api;
    private readonly Label _status;
    private readonly VerticalStackLayout _managerHost;
    private readonly Label _teamHeading;
    private readonly VerticalStackLayout _tableHost;
    private readonly SearchFilterBar _filterBar =
        new("Search teammates…", "Search by name, code, email or department", 300);
    private Action? _fill;

    private static readonly Color Muted = Color.FromArgb("#9E9E9E");
    private static readonly Color ValueText = Color.FromArgb("#ECECEC");

    private static readonly (string Header, double Width)[] Columns =
    {
        ("Code", 100), ("Name", 190), ("Email", 270), ("Department", 150), ("Joining date", 130)
    };

    public MyTeamPage()
    {
        _api = App.Services.GetRequiredService<ApiService>();
        Title = "My Team";

        _status = new Label { FontSize = 14, TextColor = Muted };
        _managerHost = new VerticalStackLayout();
        _teamHeading = new Label { Text = "Teammates", FontSize = 18, FontFamily = "OpenSansSemibold", Margin = new Thickness(0, 14, 0, 0), IsVisible = false };
        _tableHost = new VerticalStackLayout();

        var root = new VerticalStackLayout
        {
            Padding = 18,
            Spacing = 10,
            HorizontalOptions = LayoutOptions.Start,
            Children =
            {
                new Label { Text = "My Team", FontSize = 24, FontFamily = "OpenSansSemibold" },
                _status,
                _managerHost,
                _teamHeading,
                _tableHost
            }
        };

        _filterBar.Changed += (_, _) => _fill?.Invoke();
        _filterBar.PlaceAbove(_tableHost); // placed once; reloads only rebuild the table

        Content = new ScrollView { Content = root };
    }

    // Reload each time the tab is shown, so changes by the admin show up.
    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await LoadAsync();
    }

    /// <summary>Called by the refresh button in the top nav bar.</summary>
    public Task RefreshAsync() => LoadAsync();

    private async Task LoadAsync()
    {
        _status.Text = "Loading...";
        _managerHost.Clear();
        _tableHost.Clear();

        var result = await _api.GetMyTeamAsync();
        if (!result.Success || result.Value is null)
        {
            _status.Text = string.IsNullOrWhiteSpace(result.Message) ? "Couldn't load your team. Please try again." : result.Message;
            _teamHeading.IsVisible = false;
            _filterBar.IsVisible = false;
            return;
        }

        var team = result.Value;
        if (team.Manager is null)
        {
            // Manager deactivated (or not assigned): no team until the admin assigns one.
            _status.Text = string.Empty;
            _managerHost.Add(new Label
            {
                Text = "Your manager is inactive. Please wait for the admin to assign you to another manager.",
                FontSize = 13,
                TextColor = Color.FromArgb("#F5A524"),
                LineBreakMode = LineBreakMode.WordWrap
            });
            _teamHeading.IsVisible = false;
            _filterBar.IsVisible = false;
            return;
        }

        _status.Text = "The people you work with and who you report to.";
        _managerHost.Add(CreateManagerCard(team.Manager));
        _teamHeading.IsVisible = true;
        RenderTable(team.Members);
    }

    // ---------------- Manager ----------------

    /// <summary>Manager details as plain text (no card): caption, name, then label/value lines.</summary>
    private static View CreateManagerCard(EmployeeDto manager)
    {
        var block = new VerticalStackLayout { Spacing = 4 };
        block.Add(new Label { Text = "Your manager", FontSize = 13, TextColor = Muted });
        block.Add(new Label { Text = manager.Name, FontSize = 18, FontFamily = "OpenSansSemibold", TextColor = ValueText });

        void AddDetail(string caption, string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return;
            }
            var text = new FormattedString();
            text.Spans.Add(new Span { Text = $"{caption}   ", FontSize = 14, TextColor = Muted });
            text.Spans.Add(new Span { Text = value, FontSize = 14, TextColor = ValueText });
            block.Add(new Label { FormattedText = text });
        }

        AddDetail("Email", manager.Email);
        AddDetail("Employee code", manager.EmployeeCode);
        AddDetail("Department", manager.Department);
        return block;
    }

    // ---------------- Teammates table ----------------

    private void RenderTable(List<EmployeeDto> members)
    {
        var widths = Columns.Select(c => c.Width).ToArray();
        var tableWidth = widths.Sum() + 2; // + border

        _filterBar.SetFilters(
            new FilterSpec("department", "All departments", members.Select(m => m.Department), HideWhenSingle: true));
        _filterBar.WidthRequest = tableWidth;
        _filterBar.IsVisible = members.Count > 0;

        var table = new VerticalStackLayout { Spacing = 0 };
        var count = new Label { FontSize = 13, TextColor = Colors.Gray };

        void Fill()
        {
            table.Clear();

            var header = CreateRowGrid(widths);
            header.BackgroundColor = Color.FromArgb("#2A2140");
            for (var i = 0; i < Columns.Length; i++)
            {
                header.Add(Cell(Columns[i].Header, header: true), i);
            }
            table.Add(header);

            var visible = members
                .Where(m => _filterBar.MatchesSearch(m.Name, m.EmployeeCode, m.Email, m.Department))
                .Where(m => _filterBar.Matches("department", m.Department))
                .ToList();

            count.Text = visible.Count == members.Count
                ? $"{members.Count} {(members.Count == 1 ? "teammate" : "teammates")}"
                : $"Showing {visible.Count} of {members.Count} teammates";

            for (var r = 0; r < visible.Count; r++)
            {
                var m = visible[r];
                var row = CreateRowGrid(widths);
                row.BackgroundColor = r % 2 == 1 ? Color.FromArgb("#252525") : Color.FromArgb("#1F1F1F");
                row.Add(Cell(m.EmployeeCode), 0);
                row.Add(Cell(m.Name), 1);
                row.Add(Cell(m.Email), 2);
                row.Add(Cell(m.Department), 3);
                row.Add(Cell(m.JoiningDate == default ? "—" : m.JoiningDate.ToString("dd MMM yyyy")), 4);
                table.Add(row);
            }

            if (visible.Count == 0)
            {
                table.Add(new Label
                {
                    Text = members.Count == 0
                        ? "You're the only one in this team right now."
                        : "No teammates match your search or filters.",
                    TextColor = Colors.Gray,
                    Padding = new Thickness(10, 14)
                });
            }
        }

        _fill = Fill;
        Fill();

        _tableHost.Add(new ScrollView
        {
            Orientation = ScrollOrientation.Horizontal,
            Content = new VerticalStackLayout
            {
                Spacing = 8,
                HorizontalOptions = LayoutOptions.Start,
                Children = { count, TableFrame(table, tableWidth) }
            }
        });
    }
}

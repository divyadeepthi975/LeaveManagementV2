using LeaveManagement.Mobile.Models;
using LeaveManagement.Mobile.Services;

namespace LeaveManagement.Mobile.Views;

public partial class DashboardPage : ContentPage, IRefreshable
{
    private readonly SessionService _session;
    private readonly ApiService _api;
    private bool _hasLoaded;

    public DashboardPage()
    {
        InitializeComponent();
        _session = App.Services.GetRequiredService<SessionService>();
        _api = App.Services.GetRequiredService<ApiService>();
        WelcomeLabel.Text = $"Hello, {FriendlyName(_session.Username)}";
    }

    /// <summary>"divya.paruchuri@techwave.com" → "Divya". Used until the real name loads.</summary>
    private static string FriendlyName(string username)
    {
        var first = username.Split('@')[0].Split('.', '_', '-', ' ')[0];
        return string.IsNullOrWhiteSpace(first)
            ? "there"
            : char.ToUpperInvariant(first[0]) + first[1..];
    }

    /// <summary>Replaces the placeholder greeting with the employee's real name, if available.</summary>
    private async Task LoadWelcomeNameAsync()
    {
        var me = await _api.GetMyDetailsAsync();
        if (me.Success && !string.IsNullOrWhiteSpace(me.Value?.Name))
        {
            WelcomeLabel.Text = $"Hello, {me.Value.Name.Trim()}";
        }
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (!_hasLoaded)
        {
            _hasLoaded = true;
            await Task.WhenAll(LoadWelcomeNameAsync(), LoadAsync());
        }
    }

    /// <summary>Called by the refresh button in the top nav bar.</summary>
    public Task RefreshAsync() => LoadAsync();


    private async Task LoadAsync()
    {
        StatusLabel.Text = "Loading dashboard...";
        DashboardContent.Clear();

        var result = await _api.GetDashboardSummaryAsync();
        if (!result.Success || result.Value is null)
        {
            StatusLabel.Text = result.Message;
            return;
        }

        StatusLabel.Text = string.Empty;
        var summary = result.Value;
        var isManager = _session.Role.Equals("Manager", StringComparison.OrdinalIgnoreCase);

        if (_session.Role.Equals("Admin", StringComparison.OrdinalIgnoreCase))
        {
            // Admin: people cards open the Users tab already filtered.
            AddUsersCard("Total Managers", summary.TotalManagers, "#7C6BEA", "role", "Manager");
            AddUsersCard("Total Employees", summary.TotalStaff, "#4F8EF7", "role", "Employee");
            AddUsersCard("Active Users", summary.ActiveUsers, "#34C38F", "status", "Active");
            AddUsersCard("Inactive Users", summary.InactiveUsers, "#8A8F98", "status", "Inactive");
            // Admin has no leave page, so this one keeps its own list.
            AddCard("On Leave Today", summary.OnLeaveToday, "#22B8CF", "on-leave-today");

            // Forgot-password requests waiting for the admin. If this call fails the
            // rest of the dashboard still shows; the card is simply left out.
            var requests = await _api.GetPendingPasswordRequestsAsync();
            if (requests.Success && requests.Value is not null)
            {
                AddTappableCard("Pending Password Requests", requests.Value.Count, "#F5A524", () =>
                {
                    PasswordRequestsPage.RequestedSection = PasswordRequestsPage.Section.Pending;
                    Helpers.RoleShellFactory.GoToTab("Password Requests");
                    return Task.CompletedTask;
                });
            }
            return;
        }

        // Manager. Colour reflects meaning: blue = people, green = active, amber = needs attention,
        // teal = approved, red = rejected, purple = leave days.
        // Each card opens the matching tab already filtered.
        AddTabCard(isManager ? "Team Employees" : "Total Employees", summary.TotalEmployees, "#4F8EF7", "Employees", "status", Controls.TableUi.AllOption);
        AddTabCard(isManager ? "Active Team Employees" : "Active Employees", summary.ActiveEmployees, "#34C38F", "Employees", "status", "Active");
        AddTabCard(isManager ? "Team Pending Requests" : "Pending Requests", summary.PendingRequests, "#F5A524", "Leave Requests", "status", "Pending");
        AddTabCard(isManager ? "Approved by You" : "Approved Requests", summary.ApprovedRequests, "#22B8CF", "Leave Requests", "status", "Approved");
        AddTabCard(isManager ? "Rejected by You" : "Rejected Requests", summary.RejectedRequests, "#F46A6A", "Leave Requests", "status", "Rejected");
        // Team members on approved leave today; opens the list of who they are.
        AddCard(isManager ? "Team On Leave Today" : "On Leave Today", summary.OnLeaveToday, "#9B7BEA", "on-leave-today");
    }

    /// <summary>Adds a stat card that opens the list behind it when tapped.</summary>
    private void AddCard(string caption, int value, string accentHex, string cardKey) =>
        AddTappableCard(caption, value, accentHex, () => DashboardDetailPage.OpenAsync(cardKey, caption, accentHex));

    /// <summary>Adds a stat card that switches to the Users tab with one filter applied.</summary>
    private void AddUsersCard(string caption, int value, string accentHex, string filterKey, string filterValue) =>
        AddTabCard(caption, value, accentHex, "Users", filterKey, filterValue);

    /// <summary>Adds a stat card that switches to another tab (Users, Employees, Leave Requests) with one filter applied.</summary>
    private void AddTabCard(string caption, int value, string accentHex, string tab, string filterKey, string filterValue) =>
        AddTappableCard(caption, value, accentHex, () =>
        {
            var filter = (filterKey, filterValue);
            switch (tab)
            {
                case "Users": UsersPage.RequestedFilter = filter; break;
                case "Employees": EmployeesPage.RequestedFilter = filter; break;
                case "Leave Requests": ApprovalsPage.RequestedFilter = filter; break;
            }
            Helpers.RoleShellFactory.GoToTab(tab);
            return Task.CompletedTask;
        });

    private void AddTappableCard(string caption, int value, string accentHex, Func<Task> onTap)
    {
        var card = CreateStatCard(caption, value, accentHex);
        var tap = new TapGestureRecognizer();
        tap.Tapped += async (_, _) => await onTap();
        card.GestureRecognizers.Add(tap);
        ToolTipProperties.SetText(card, $"View {caption.ToLowerInvariant()}");
        DashboardContent.Add(card);
    }

    /// <summary>A rounded card: coloured accent bar on the left, big number, caption underneath.</summary>
    private static Border CreateStatCard(string caption, int value, string accentHex)
    {
        var accent = Color.FromArgb(accentHex);

        var body = new Grid
        {
            ColumnDefinitions = { new ColumnDefinition(4), new ColumnDefinition(GridLength.Star) },
            ColumnSpacing = 14
        };
        body.Add(new BoxView { Color = accent, CornerRadius = 2 }, 0);
        body.Add(new VerticalStackLayout
        {
            Spacing = 4,
            VerticalOptions = LayoutOptions.Center,
            Children =
            {
                new Label { Text = value.ToString(), FontSize = 30, FontFamily = "OpenSansSemibold", TextColor = accent },
                new Label { Text = caption, FontSize = 14, TextColor = Color.FromArgb("#C8C8C8") }
            }
        }, 1);
        // Small chevron so the card reads as tappable.
        body.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
        body.Add(new Label { Text = "›", FontSize = 22, TextColor = accent.WithAlpha(0.8f), VerticalOptions = LayoutOptions.Center }, 2);

        var card = new Border
        {
            WidthRequest = 230,
            HeightRequest = 104,
            Margin = new Thickness(0, 0, 14, 14),
            Padding = new Thickness(14, 14, 16, 14),
            BackgroundColor = accent.WithAlpha(0.10f),
            Stroke = accent.WithAlpha(0.35f),
            StrokeThickness = 1,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 12 },
            Content = body
        };
        SemanticProperties.SetDescription(card, $"{caption}: {value}");
        return card;
    }
}

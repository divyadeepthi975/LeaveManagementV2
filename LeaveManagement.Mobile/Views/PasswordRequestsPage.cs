using LeaveManagement.Mobile.Models;
using LeaveManagement.Mobile.Services;
using LeaveManagement.Mobile.Views.Controls;
using static LeaveManagement.Mobile.Views.Controls.TableUi;

namespace LeaveManagement.Mobile.Views;

/// <summary>
/// Admin tab: employees and managers who selected "Forgot password?".
/// Two sub-tabs: Pending (set a new password or reject) and History (handled requests,
/// with search and filters).
/// </summary>
public class PasswordRequestsPage : ContentPage, IRefreshable
{
    public enum Section { Pending, History }

    /// <summary>Set by the admin Home card: which sub-tab to show when this tab opens.</summary>
    public static Section? RequestedSection { get; set; }

    private readonly ApiService _api;
    private readonly Label _status;
    private readonly Button _pendingTab;
    private readonly Button _historyTab;
    private readonly VerticalStackLayout _pendingSection;
    private readonly VerticalStackLayout _historySection;
    private readonly VerticalStackLayout _pendingHost;
    private readonly VerticalStackLayout _historyHost;
    private readonly SearchFilterBar _filterBar =
        new("Search history…", "Search by name, code or email", 300);
    private Action? _fillHistory;
    private bool _hasLoaded;

    private static readonly Color Muted = Colors.Gray;
    private static readonly Color Accent = Color.FromArgb("#512BD4");
    private static readonly Color AccentText = Color.FromArgb("#B9AEE8");
    private static readonly Color AccentBorder = Color.FromArgb("#7C6BC4");

    private static readonly (string Header, double Width)[] PendingColumns =
    {
        ("Requested", 150), ("Code", 90), ("Name", 160), ("Email", 230), ("Role", 100), ("Action", 230)
    };

    private static readonly (string Header, double Width)[] HistoryColumns =
    {
        ("Requested", 150), ("Code", 90), ("Name", 160), ("Email", 230), ("Role", 100),
        ("Status", 110), ("Handled on", 150), ("Handled by", 140), ("Remarks", 220)
    };

    public PasswordRequestsPage()
    {
        _api = App.Services.GetRequiredService<ApiService>();
        Title = "Password Requests";

        _status = new Label { FontSize = 14, IsVisible = false };
        _status.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(Label.Text))
            {
                _status.IsVisible = !string.IsNullOrWhiteSpace(_status.Text);
            }
        };

        _pendingTab = SubTabButton("Pending");
        _pendingTab.Clicked += (_, _) => ShowSection(Section.Pending);
        _historyTab = SubTabButton("History");
        _historyTab.Clicked += (_, _) => ShowSection(Section.History);

        _pendingHost = new VerticalStackLayout { Spacing = 8 };
        _historyHost = new VerticalStackLayout { Spacing = 8 };
        _pendingSection = new VerticalStackLayout { Spacing = 8, Children = { _pendingHost } };
        _historySection = new VerticalStackLayout { Spacing = 8, Children = { _historyHost } };

        var root = new VerticalStackLayout
        {
            Padding = 18,
            Spacing = 10,
            Children =
            {
                new Label { Text = "Password Requests", FontSize = 24, FontFamily = "OpenSansSemibold" },
                new Label
                {
                    Text = "Employees and managers who forgot their password. Set a new password and share it with them directly.",
                    FontSize = 14,
                    TextColor = Muted
                },
                new HorizontalStackLayout
                {
                    Spacing = 8,
                    Margin = new Thickness(0, 6, 0, 4),
                    Children = { _pendingTab, _historyTab }
                },
                _status,
                _pendingSection,
                _historySection
            }
        };

        // Search and filters sit directly above the history table; placed once.
        _filterBar.Changed += (_, _) => _fillHistory?.Invoke();
        _filterBar.PlaceAbove(_historyHost);
        _filterBar.EnableDateFilter("Requested any time", includeFuture: false, tooltip: "Filter by request date");

        ShowSection(Section.Pending);
        Content = new ScrollView { Content = root };
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();

        var requested = RequestedSection;
        RequestedSection = null;
        if (requested is { } section)
        {
            ShowSection(section);
        }

        // Coming from the Home card: reload so the list matches the card's number.
        if (!_hasLoaded || requested is not null)
        {
            _hasLoaded = true;
            await LoadAsync();
        }
    }

    public Task RefreshAsync() => LoadAsync();

    // ---------------- Sub-tabs ----------------

    private static Button SubTabButton(string text) => new()
    {
        Text = text,
        FontSize = 13,
        HeightRequest = 34,
        Padding = new Thickness(18, 0),
        CornerRadius = 17,
        BorderWidth = 1
    };

    private void ShowSection(Section section)
    {
        _pendingSection.IsVisible = section == Section.Pending;
        _historySection.IsVisible = section == Section.History;
        StyleTab(_pendingTab, section == Section.Pending);
        StyleTab(_historyTab, section == Section.History);
    }

    private static void StyleTab(Button tab, bool selected)
    {
        tab.BackgroundColor = selected ? Accent : Colors.Transparent;
        tab.TextColor = selected ? Colors.White : AccentText;
        tab.BorderColor = selected ? Accent : AccentBorder;
    }

    // ---------------- Loading ----------------

    private async Task LoadAsync(string? message = null)
    {
        _status.Text = "Loading requests...";
        _pendingHost.Clear();
        _historyHost.Clear();

        var result = await _api.GetAllPasswordRequestsAsync();
        if (!result.Success || result.Value is null)
        {
            _status.Text = result.Message;
            return;
        }

        _status.Text = message ?? string.Empty;

        var pending = result.Value
            .Where(r => r.Status.Equals("Pending", StringComparison.OrdinalIgnoreCase))
            .OrderBy(r => r.RequestedAt)
            .ToList();
        var history = result.Value
            .Where(r => !r.Status.Equals("Pending", StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(r => r.HandledAt ?? r.RequestedAt)
            .ToList();

        _pendingTab.Text = pending.Count == 0 ? "Pending" : $"Pending ({pending.Count})";
        RenderPending(pending);
        RenderHistory(history);
    }

    // ---------------- Pending ----------------

    private void RenderPending(List<PasswordRequestDto> pending)
    {
        var tableWidth = PendingColumns.Sum(c => c.Width) + 2;
        var table = new VerticalStackLayout { Spacing = 0 };
        table.Add(HeaderRow(PendingColumns));

        for (var r = 0; r < pending.Count; r++)
        {
            table.Add(CreatePendingRow(pending[r], striped: r % 2 == 1));
        }

        if (pending.Count == 0)
        {
            table.Add(EmptyRow("No pending password requests."));
        }

        _pendingHost.Add(HorizontalScroll(TableFrame(table, tableWidth)));
    }

    private View CreatePendingRow(PasswordRequestDto request, bool striped)
    {
        var row = DataRow(PendingColumns, striped);

        row.Add(Cell(FormatTime(request.RequestedAt)), 0);
        row.Add(Cell(request.EmployeeCode), 1);
        row.Add(Cell(request.Name), 2);
        row.Add(Cell(request.Email), 3);
        row.Add(RoleBadge(request.Role), 4);

        var setPassword = ActionButton("Set password", "#34C38F", $"Set a new password for {request.Name}");
        setPassword.Clicked += async (_, _) => await SetPasswordPage.OpenAsync(request, message => LoadAsync(message));

        var reject = ActionButton("Reject", "#E57373", $"Reject the request from {request.Name}");
        reject.Clicked += async (_, _) => await RejectAsync(request);

        row.Add(new HorizontalStackLayout
        {
            Spacing = 8,
            Margin = new Thickness(10, 0),
            VerticalOptions = LayoutOptions.Center,
            Children = { setPassword, reject }
        }, 5);

        return row;
    }

    // ---------------- History ----------------

    private void RenderHistory(List<PasswordRequestDto> history)
    {
        var tableWidth = HistoryColumns.Sum(c => c.Width) + 2;

        _filterBar.SetFilters(
            new FilterSpec("status", "All statuses", new[] { "Approved", "Rejected" }, Sort: false),
            new FilterSpec("role", "All roles", new[] { "Manager", "Employee" }, Sort: false));
        _filterBar.WidthRequest = tableWidth;

        var count = new Label { FontSize = 13, TextColor = Muted, Margin = new Thickness(0, 0, 0, 8) };
        var table = new VerticalStackLayout { Spacing = 0 };

        void Fill()
        {
            table.Clear();
            table.Add(HeaderRow(HistoryColumns));

            var visible = history
                .Where(r => _filterBar.MatchesSearch(r.Name, r.EmployeeCode, r.Email))
                .Where(r => _filterBar.Matches("status", r.Status))
                .Where(r => _filterBar.Matches("role", r.Role))
                .Where(r => _filterBar.MatchesDates(ToLocal(r.RequestedAt)))
                .ToList();

            count.Text = visible.Count == history.Count
                ? (history.Count == 1 ? "1 handled request" : $"{history.Count} handled requests")
                : $"Showing {visible.Count} of {history.Count} handled requests";

            for (var r = 0; r < visible.Count; r++)
            {
                table.Add(CreateHistoryRow(visible[r], striped: r % 2 == 1));
            }

            if (visible.Count == 0)
            {
                table.Add(EmptyRow(history.Count == 0
                    ? "No handled requests yet."
                    : "No requests match your search or filters."));
            }
        }

        _fillHistory = Fill;
        Fill();

        _historyHost.Add(HorizontalScroll(new VerticalStackLayout
        {
            HorizontalOptions = LayoutOptions.Start,
            Children = { count, TableFrame(table, tableWidth) }
        }));
    }

    private static View CreateHistoryRow(PasswordRequestDto request, bool striped)
    {
        var row = DataRow(HistoryColumns, striped);

        row.Add(Cell(FormatTime(request.RequestedAt)), 0);
        row.Add(Cell(request.EmployeeCode), 1);
        row.Add(Cell(request.Name), 2);
        row.Add(Cell(request.Email), 3);
        row.Add(RoleBadge(request.Role), 4);
        row.Add(StatusBadge(request.Status), 5);
        row.Add(Cell(request.HandledAt is DateTime handled ? FormatTime(handled) : "—"), 6);
        row.Add(Cell(string.IsNullOrWhiteSpace(request.HandledByName) ? "—" : request.HandledByName), 7);

        var remarks = Cell(string.IsNullOrWhiteSpace(request.Remarks) ? "—" : request.Remarks);
        if (!string.IsNullOrWhiteSpace(request.Remarks))
        {
            ToolTipProperties.SetText(remarks, request.Remarks); // full text when truncated
        }
        row.Add(remarks, 8);

        return row;
    }

    // ---------------- Actions ----------------

    private async Task RejectAsync(PasswordRequestDto request)
    {
        // Null means Cancel; an empty string means Reject without a reason.
        var reason = await DisplayPromptAsync(
            $"Reject request from {request.Name}?",
            "Their password will not be changed. You can add a reason (optional).",
            "Reject",
            "Cancel",
            "Reason",
            250);

        if (reason is null)
        {
            return;
        }

        var result = await _api.RejectPasswordRequestAsync(request.Id, string.IsNullOrWhiteSpace(reason) ? null : reason.Trim());
        if (!result.Success)
        {
            _status.Text = string.IsNullOrWhiteSpace(result.Message) ? "Could not reject the request." : result.Message;
            return;
        }

        await LoadAsync($"Request from {request.Name} rejected.");
    }

    // ---------------- Helpers ----------------

    private static Grid HeaderRow((string Header, double Width)[] columns)
    {
        var header = CreateRowGrid(columns.Select(c => c.Width));
        header.BackgroundColor = Color.FromArgb("#2A2140");
        for (var i = 0; i < columns.Length; i++)
        {
            header.Add(Cell(columns[i].Header, header: true), i);
        }
        return header;
    }

    private static Grid DataRow((string Header, double Width)[] columns, bool striped)
    {
        var row = CreateRowGrid(columns.Select(c => c.Width));
        row.BackgroundColor = striped ? Color.FromArgb("#252525") : Color.FromArgb("#1F1F1F");
        return row;
    }

    private static Label EmptyRow(string text) =>
        new() { Text = text, TextColor = Muted, Padding = new Thickness(10, 14) };

    private static ScrollView HorizontalScroll(View content) => new()
    {
        Orientation = ScrollOrientation.Horizontal,
        Content = content
    };

    private static View RoleBadge(string role) =>
        Badge(role, role.Equals("Manager", StringComparison.OrdinalIgnoreCase) ? "#7C6BEA" : "#4F8EF7");

    private static View StatusBadge(string status) => status.ToLowerInvariant() switch
    {
        "approved" => Badge("Approved", "#34C38F"),
        "rejected" => Badge("Rejected", "#E57373"),
        _ => Badge(status, "#8A8F98")
    };

    private static Button ActionButton(string text, string hex, string tooltip)
    {
        var button = new Button
        {
            Text = text,
            FontSize = 12,
            HeightRequest = 30,
            Padding = new Thickness(10, 0),
            VerticalOptions = LayoutOptions.Center,
            BackgroundColor = Colors.Transparent,
            TextColor = Color.FromArgb(hex),
            BorderColor = Color.FromArgb(hex),
            BorderWidth = 1
        };
        ToolTipProperties.SetText(button, tooltip);
        return button;
    }

    /// <summary>The API stores UTC; convert to the device's local time.</summary>
    private static DateTime ToLocal(DateTime value) =>
        (value.Kind == DateTimeKind.Unspecified ? DateTime.SpecifyKind(value, DateTimeKind.Utc) : value).ToLocalTime();

    private static string FormatTime(DateTime value) => ToLocal(value).ToString("dd MMM yyyy, HH:mm");
}

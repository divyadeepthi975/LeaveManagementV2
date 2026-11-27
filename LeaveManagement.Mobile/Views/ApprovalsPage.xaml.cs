using LeaveManagement.Mobile.Models;
using LeaveManagement.Mobile.Services;
using LeaveManagement.Mobile.Views.Controls;
using static LeaveManagement.Mobile.Views.Controls.TableUi;

namespace LeaveManagement.Mobile.Views;

/// <summary>
/// "Leave Requests" tab for managers: the team's leave requests as a table
/// (same look as the Users page) with search, filters and Approve / Reject on pending rows.
/// </summary>
public partial class ApprovalsPage : ContentPage, IRefreshable
{
    private readonly SessionService _session;
    private readonly ApiService _api;
    private readonly SearchFilterBar _filterBar =
        new("Search leave requests…", "Search by employee, leave type or reason", 320);
    private Action? _fill;
    private bool _hasLoaded;

    private static readonly (string Header, double Width)[] Columns =
    {
        ("ID", 50), ("Employee", 160), ("Leave type", 130), ("From", 105), ("To", 105), ("Days", 60),
        ("Reason", 200), ("Applied on", 105), ("Status", 105), ("Comments", 170), ("Action", 190)
    };

    /// <summary>A leave request with the names filled in for display.</summary>
    private sealed record Row(LeaveRequestDto Leave, string Employee, string LeaveType, int Days);

    public ApprovalsPage()
    {
        InitializeComponent();
        _session = App.Services.GetRequiredService<SessionService>();
        _api = App.Services.GetRequiredService<ApiService>();
        _filterBar.Changed += (_, _) => _fill?.Invoke();
        _filterBar.PlaceAbove(ApprovalsContent); // placed once; reloads only rebuild the table
        _filterBar.EnableDateFilter("Any dates", includeFuture: true, tooltip: "Show leave that falls in these dates");

        // Only show the status line when it has something to say.
        StatusLabel.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(Label.Text))
            {
                StatusLabel.IsVisible = !string.IsNullOrWhiteSpace(StatusLabel.Text);
            }
        };
    }

    /// <summary>Set by the manager Home cards: the filter to show when this tab opens, e.g. ("status", "Pending").</summary>
    public static (string Key, string Value)? RequestedFilter { get; set; }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        var requested = RequestedFilter;
        RequestedFilter = null;

        // Coming from a Home card: reload so the table matches the card's (fresh) number.
        if (!_hasLoaded || requested is not null)
        {
            _hasLoaded = true;
            await LoadAsync();
        }

        if (requested is { } filter)
        {
            _filterBar.Reset(); // only the card's filter applies
            _filterBar.Select(filter.Key, filter.Value);
        }
    }

    /// <summary>Called by the refresh button in the top nav bar.</summary>
    public Task RefreshAsync() => LoadAsync();

    private async Task LoadAsync()
    {
        StatusLabel.Text = "Loading leave requests...";
        ApprovalsContent.Clear();

        // Leaves only carry IDs, so load the team and leave types to show names.
        var leavesTask = _api.GetLeavesAsync();
        var employeesTask = _api.GetEmployeesAsync();
        var typesTask = _api.GetLeaveTypesAsync();
        await Task.WhenAll(leavesTask, employeesTask, typesTask);

        var leaves = leavesTask.Result;
        if (!leaves.Success || leaves.Value is null)
        {
            StatusLabel.Text = leaves.Message;
            return;
        }

        var names = (employeesTask.Result.Value ?? new()).ToDictionary(e => e.EmployeeId, e => e.Name);
        var types = (typesTask.Result.Value ?? new()).ToDictionary(t => t.Leavetypeid, t => t.Leavetypename);

        var rows = leaves.Value.Select(l => new Row(
            l,
            names.TryGetValue(l.Employeeid, out var n) ? n : $"Employee #{l.Employeeid}",
            types.TryGetValue(l.Leavetypeid, out var t) ? t : $"Type #{l.Leavetypeid}",
            (l.Todate.Date - l.Fromdate.Date).Days + 1)).ToList();

        StatusLabel.Text = string.Empty;
        RenderTable(rows);
    }

    // ---------------- Table ----------------

    private void RenderTable(List<Row> rows)
    {
        var widths = Columns.Select(c => c.Width).ToArray();
        var tableWidth = widths.Sum() + 2; // + border

        _filterBar.SetFilters(
            new FilterSpec("status", "All statuses", new[] { "Pending", "Approved", "Rejected", "Withdrawn" }, Sort: false),
            new FilterSpec("type", "All leave types", rows.Select(r => r.LeaveType)),
            new FilterSpec("employee", "All employees", rows.Select(r => r.Employee)));
        _filterBar.WidthRequest = tableWidth;

        var table = new VerticalStackLayout { Spacing = 0 };
        var count = new Label { FontSize = 13, TextColor = Colors.Gray, VerticalOptions = LayoutOptions.Center };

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

            var visible = rows
                .Where(r => _filterBar.MatchesSearch(r.Employee, r.LeaveType, r.Leave.Reason, r.Leave.Comments))
                .Where(r => _filterBar.Matches("status", r.Leave.Status))
                .Where(r => _filterBar.Matches("type", r.LeaveType))
                .Where(r => _filterBar.Matches("employee", r.Employee))
                .Where(r => _filterBar.MatchesDates(r.Leave.Fromdate, r.Leave.Todate))
                // Pending first (they need action), newest first within each group.
                .OrderBy(r => r.Leave.Status.Equals("Pending", StringComparison.OrdinalIgnoreCase) ? 0 : 1)
                .ThenByDescending(r => r.Leave.Fromdate)
                .ToList();

            var pending = rows.Count(r => r.Leave.Status.Equals("Pending", StringComparison.OrdinalIgnoreCase));
            count.Text = visible.Count == rows.Count
                ? $"{rows.Count} leave requests · {pending} pending"
                : $"Showing {visible.Count} of {rows.Count} leave requests";

            for (var r = 0; r < visible.Count; r++)
            {
                table.Add(CreateRow(visible[r], widths, striped: r % 2 == 1));
            }

            if (visible.Count == 0)
            {
                table.Add(new Label
                {
                    Text = rows.Count == 0 ? "No leave requests yet." : "No leave requests match your search or filters.",
                    TextColor = Colors.Gray,
                    Padding = new Thickness(10, 14)
                });
            }
        }

        _fill = Fill;
        Fill();

        var tableHeader = new Grid
        {
            WidthRequest = tableWidth,
            HorizontalOptions = LayoutOptions.Start,
            Margin = new Thickness(0, 0, 0, 8),
            ColumnDefinitions = { new ColumnDefinition(GridLength.Star) }
        };
        tableHeader.Add(count, 0);

        ApprovalsContent.Add(new ScrollView
        {
            Orientation = ScrollOrientation.Horizontal,
            Content = new VerticalStackLayout
            {
                HorizontalOptions = LayoutOptions.Start,
                Children = { tableHeader, TableFrame(table, tableWidth) }
            }
        });
    }

    private View CreateRow(Row row, double[] widths, bool striped)
    {
        var leave = row.Leave;
        var grid = CreateRowGrid(widths);
        grid.BackgroundColor = striped ? Color.FromArgb("#252525") : Color.FromArgb("#1F1F1F");

        grid.Add(Cell(leave.Leaverequestid.ToString()), 0);
        grid.Add(Cell(row.Employee), 1);
        grid.Add(Cell(row.LeaveType), 2);
        grid.Add(Cell(leave.Fromdate.ToString("dd MMM yyyy")), 3);
        grid.Add(Cell(leave.Todate.ToString("dd MMM yyyy")), 4);
        grid.Add(Cell(row.Days.ToString()), 5);
        grid.Add(WithTooltip(Cell(Dash(leave.Reason)), leave.Reason), 6);
        grid.Add(Cell(leave.Applieddate == default ? "—" : leave.Applieddate.ToString("dd MMM yyyy")), 7);
        grid.Add(StatusBadge(leave.Status), 8);
        grid.Add(WithTooltip(Cell(Dash(leave.Comments)), leave.Comments), 9);

        if (leave.Status.Equals("Pending", StringComparison.OrdinalIgnoreCase))
        {
            var approve = ActionButton("Approve", "#34C38F");
            approve.Clicked += async (_, _) => await DecideAsync(row, approve: true);
            var reject = ActionButton("Reject", "#E57373");
            reject.Clicked += async (_, _) => await DecideAsync(row, approve: false);

            grid.Add(new HorizontalStackLayout
            {
                Spacing = 8,
                Margin = new Thickness(10, 0),
                VerticalOptions = LayoutOptions.Center,
                Children = { approve, reject }
            }, 10);
        }
        else
        {
            grid.Add(Cell(leave.Status.Equals("Withdrawn", StringComparison.OrdinalIgnoreCase)
                ? "Withdrawn by employee"
                : string.IsNullOrWhiteSpace(leave.Approvedby) ? "—" : $"by {leave.Approvedby}"), 10);
        }

        return grid;
    }

    private static string Dash(string? text) => string.IsNullOrWhiteSpace(text) ? "—" : text;

    /// <summary>Long text is cut off in the cell; hovering shows all of it.</summary>
    private static View WithTooltip(View view, string? text)
    {
        if (!string.IsNullOrWhiteSpace(text))
        {
            ToolTipProperties.SetText(view, text);
        }
        return view;
    }

    private static View StatusBadge(string status) => status.ToLowerInvariant() switch
    {
        "approved" => Badge("Approved", "#34C38F"),
        "rejected" => Badge("Rejected", "#E57373"),
        "pending" => Badge("Pending", "#F5A524"),
        "withdrawn" => Badge("Withdrawn", "#8A8F98"),
        _ => Badge(status, "#8A8F98")
    };

    private static Button ActionButton(string text, string hex) => new()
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

    private async Task DecideAsync(Row row, bool approve)
    {
        var verb = approve ? "Approve" : "Reject";
        var comments = await DisplayPromptAsync(
            $"{verb} leave?",
            $"{row.Employee} · {row.LeaveType} · {row.Leave.Fromdate:dd MMM} – {row.Leave.Todate:dd MMM yyyy} ({row.Days} day{(row.Days == 1 ? "" : "s")})\n\n" +
            (approve ? "Comments (optional)" : "Reason for rejecting (optional)"),
            accept: verb,
            cancel: "Cancel");

        if (comments is null)
        {
            return; // cancelled
        }

        var action = new LeaveActionRequest
        {
            Id = row.Leave.Leaverequestid,
            Approvedby = _session.Username,
            Comments = comments
        };

        var response = approve
            ? await _api.ApproveLeaveAsync(action)
            : await _api.RejectLeaveAsync(action);

        if (!response.Success)
        {
            StatusLabel.Text = response.Message;
            return;
        }

        await LoadAsync();
        StatusLabel.Text = $"{row.Employee}'s leave {(approve ? "approved" : "rejected")}.";
    }
}

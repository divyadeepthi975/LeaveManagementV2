using LeaveManagement.Mobile.Models;
using LeaveManagement.Mobile.Services;
using LeaveManagement.Mobile.Views.Controls;
using static LeaveManagement.Mobile.Views.Controls.TableUi;

namespace LeaveManagement.Mobile.Views;

/// <summary>
/// Employee's own leave requests as a table (same look as the other pages),
/// with search and Status / Leave type filters.
/// </summary>
public partial class MyLeavesPage : ContentPage, IRefreshable
{
    private readonly SessionService _session;
    private readonly ApiService _api;
    private readonly SearchFilterBar _filterBar =
        new("Search my leave requests…", "Search by leave type, reason or comments", 320);
    private Action? _fill;

    /// <summary>Set by the Home page cards: the status to show when this tab opens.</summary>
    public static string? RequestedStatus { get; set; }

    private static readonly (string Header, double Width)[] Columns =
    {
        ("ID", 50), ("Leave type", 140), ("From", 110), ("To", 110), ("Days", 60),
        ("Reason", 230), ("Applied on", 110), ("Status", 110), ("Decided by", 140), ("Comments", 200), ("Action", 120)
    };

    /// <summary>A leave request with the leave type name filled in.</summary>
    private sealed record Row(LeaveRequestDto Leave, string LeaveType, int Days);

    public MyLeavesPage()
    {
        InitializeComponent();
        _session = App.Services.GetRequiredService<SessionService>();
        _api = App.Services.GetRequiredService<ApiService>();
        _filterBar.Changed += (_, _) => _fill?.Invoke();
        _filterBar.PlaceAbove(LeavesContent); // placed once; reloads only rebuild the table
        _filterBar.EnableDateFilter("Any dates", includeFuture: true, tooltip: "Show leave that falls in these dates");

        StatusLabel.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(Label.Text))
            {
                StatusLabel.IsVisible = !string.IsNullOrWhiteSpace(StatusLabel.Text);
            }
        };
    }

    // Reload each time the tab is shown, so a just-applied leave appears straight away.
    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await LoadAsync();

        if (RequestedStatus is { } status)
        {
            RequestedStatus = null;
            _filterBar.Select("status", status);
        }
    }

    /// <summary>Called by the refresh button in the top nav bar.</summary>
    public Task RefreshAsync() => LoadAsync();

    private async Task LoadAsync()
    {
        StatusLabel.TextColor = Colors.Gray;
        StatusLabel.Text = "Loading...";
        LeavesContent.Clear();

        var leavesTask = _api.GetLeavesAsync(_session.EmployeeId);
        var typesTask = _api.GetLeaveTypesAsync();
        await Task.WhenAll(leavesTask, typesTask);

        var result = leavesTask.Result;
        if (!result.Success || result.Value is null)
        {
            StatusLabel.Text = result.Message;
            return;
        }

        var types = (typesTask.Result.Value ?? new()).ToDictionary(t => t.Leavetypeid, t => t.Leavetypename);
        var rows = result.Value.Select(l => new Row(
            l,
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
            new FilterSpec("type", "All leave types", rows.Select(r => r.LeaveType)));
        _filterBar.WidthRequest = tableWidth;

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

            var visible = rows
                .Where(r => _filterBar.MatchesSearch(r.LeaveType, r.Leave.Reason, r.Leave.Comments, r.Leave.Approvedby))
                .Where(r => _filterBar.Matches("status", r.Leave.Status))
                .Where(r => _filterBar.Matches("type", r.LeaveType))
                .Where(r => _filterBar.MatchesDates(r.Leave.Fromdate, r.Leave.Todate))
                .OrderByDescending(r => r.Leave.Applieddate == default ? r.Leave.Fromdate : r.Leave.Applieddate)
                .ThenByDescending(r => r.Leave.Leaverequestid)
                .ToList();

            count.Text = visible.Count == rows.Count
                ? $"{rows.Count} leave {(rows.Count == 1 ? "request" : "requests")}"
                : $"Showing {visible.Count} of {rows.Count} leave requests";

            for (var r = 0; r < visible.Count; r++)
            {
                table.Add(CreateRow(visible[r], widths, striped: r % 2 == 1));
            }

            if (visible.Count == 0)
            {
                table.Add(new Label
                {
                    Text = rows.Count == 0
                        ? "You haven't applied for any leave yet."
                        : "No leave requests match your search or filters.",
                    TextColor = Colors.Gray,
                    Padding = new Thickness(10, 14)
                });
            }
        }

        _fill = Fill;
        Fill();

        LeavesContent.Add(new ScrollView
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

    private View CreateRow(Row row, double[] widths, bool striped)
    {
        var leave = row.Leave;
        var grid = CreateRowGrid(widths);
        grid.BackgroundColor = striped ? Color.FromArgb("#252525") : Color.FromArgb("#1F1F1F");

        grid.Add(Cell(leave.Leaverequestid.ToString()), 0);
        grid.Add(Cell(row.LeaveType), 1);
        grid.Add(Cell(leave.Fromdate.ToString("dd MMM yyyy")), 2);
        grid.Add(Cell(leave.Todate.ToString("dd MMM yyyy")), 3);
        grid.Add(Cell(row.Days.ToString()), 4);
        grid.Add(WithTooltip(Cell(Dash(leave.Reason)), leave.Reason), 5);
        grid.Add(Cell(leave.Applieddate == default ? "—" : leave.Applieddate.ToString("dd MMM yyyy")), 6);
        grid.Add(StatusBadge(leave.Status), 7);

        var pending = leave.Status.Equals("Pending", StringComparison.OrdinalIgnoreCase);
        var withdrawn = leave.Status.Equals("Withdrawn", StringComparison.OrdinalIgnoreCase);
        grid.Add(Cell(pending ? "Awaiting decision" : withdrawn ? "You" : Dash(leave.Approvedby)), 8);
        grid.Add(WithTooltip(Cell(Dash(leave.Comments)), leave.Comments), 9);

        if (CanWithdraw(leave))
        {
            var withdraw = new Button
            {
                Text = "Withdraw",
                FontSize = 12,
                HeightRequest = 30,
                Padding = new Thickness(10, 0),
                Margin = new Thickness(10, 0),
                HorizontalOptions = LayoutOptions.Start,
                VerticalOptions = LayoutOptions.Center,
                BackgroundColor = Colors.Transparent,
                TextColor = Color.FromArgb("#E57373"),
                BorderColor = Color.FromArgb("#E57373"),
                BorderWidth = 1
            };
            ToolTipProperties.SetText(withdraw, "Cancel this leave request");
            withdraw.Clicked += async (_, _) => await WithdrawAsync(row);
            grid.Add(withdraw, 10);
        }
        else
        {
            var none = Cell("—");
            ToolTipProperties.SetText(none, leave.Status.Equals("Approved", StringComparison.OrdinalIgnoreCase)
                ? "This leave has started, so it can't be withdrawn. Please contact your manager."
                : "Only pending or upcoming approved leave can be withdrawn.");
            grid.Add(none, 10);
        }

        return grid;
    }

    /// <summary>Pending requests, or approved leave that hasn't started yet (same rule as the API).</summary>
    private static bool CanWithdraw(LeaveRequestDto leave) =>
        leave.Status.Equals("Pending", StringComparison.OrdinalIgnoreCase) ||
        (leave.Status.Equals("Approved", StringComparison.OrdinalIgnoreCase) && leave.Fromdate.Date > DateTime.Today);

    private async Task WithdrawAsync(Row row)
    {
        var leave = row.Leave;
        var approved = leave.Status.Equals("Approved", StringComparison.OrdinalIgnoreCase);
        var dates = $"{row.LeaveType} · {leave.Fromdate:dd MMM} – {leave.Todate:dd MMM yyyy} ({row.Days} day{(row.Days == 1 ? "" : "s")})";

        if (!await DisplayAlertAsync("Withdraw this leave request?",
                dates + "\n\n" + (approved
                    ? "It's already approved. Withdrawing cancels the leave and gives the days back to your balance."
                    : "Your manager won't need to review it any more."),
                "Withdraw", "Keep it"))
        {
            return;
        }

        var response = await _api.WithdrawLeaveAsync(leave.Leaverequestid);
        if (!response.Success)
        {
            StatusLabel.TextColor = Color.FromArgb("#F46A6A");
            StatusLabel.Text = response.Message;
            return;
        }

        await LoadAsync();
        StatusLabel.TextColor = Colors.Gray;
        StatusLabel.Text = approved
            ? $"Leave withdrawn. {row.Days} day{(row.Days == 1 ? "" : "s")} returned to your {row.LeaveType} balance."
            : "Leave request withdrawn.";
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
}

using LeaveManagement.Mobile.Models;
using LeaveManagement.Mobile.Services;
using static LeaveManagement.Mobile.Views.Controls.TableUi;

namespace LeaveManagement.Mobile.Views;

/// <summary>
/// Employee's Home: greeting, who their manager is, counts of pending / approved / rejected
/// requests, days left, and their most recent leave requests.
/// </summary>
public class EmployeeHomePage : ContentPage, IRefreshable
{
    private readonly SessionService _session;
    private readonly ApiService _api;
    private readonly Label _welcome;
    private readonly Label _status;
    private readonly VerticalStackLayout _content;

    private static readonly Color CardBackground = Color.FromArgb("#252525");
    private static readonly Color CardBorder = Color.FromArgb("#333333");
    private static readonly Color Muted = Color.FromArgb("#9E9E9E");
    private static readonly Color ValueText = Color.FromArgb("#ECECEC");

    public EmployeeHomePage()
    {
        _session = App.Services.GetRequiredService<SessionService>();
        _api = App.Services.GetRequiredService<ApiService>();
        Title = "Home";

        _welcome = new Label { Text = $"Hello, {FriendlyName(_session.Username)}", FontSize = 28, FontFamily = "OpenSansSemibold" };
        _status = new Label { FontSize = 14, TextColor = Muted };
        _content = new VerticalStackLayout { Spacing = 22, Margin = new Thickness(0, 6, 0, 0) };

        var root = new VerticalStackLayout
        {
            Padding = 18,
            Spacing = 10,
            HorizontalOptions = LayoutOptions.Start,
            Children = { _welcome, _status, _content }
        };
        SizeChanged += (_, _) =>
        {
            if (Width > 0)
            {
                root.WidthRequest = Math.Min(1000, Width);
            }
        };

        Content = new ScrollView { Content = root };
    }

    // Reload each time the tab is shown, so counts are current after applying for leave.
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
        _content.Clear();

        var meTask = _api.GetMyDetailsAsync();
        var leavesTask = _api.GetLeavesAsync(_session.EmployeeId);
        var typesTask = _api.GetLeaveTypesAsync();
        await Task.WhenAll(meTask, leavesTask, typesTask);

        var me = meTask.Result.Value;
        if (!string.IsNullOrWhiteSpace(me?.Name))
        {
            _welcome.Text = $"Hello, {me.Name.Trim()}";
        }

        if (!leavesTask.Result.Success)
        {
            _status.Text = leavesTask.Result.Message;
        }
        else
        {
            _status.Text = "Here's a quick look at your leave.";
        }

        var leaves = leavesTask.Result.Value ?? new();
        var types = (typesTask.Result.Value ?? new()).ToDictionary(t => t.Leavetypeid, t => t.Leavetypename);

        // Manager inactive: small note right under the manager line.
        // Deactivating a manager clears the team's ManagerId, so "no manager" means the same thing.
        var managerDeactivated = me?.NeedsManager == true;
        var managerBlock = new VerticalStackLayout { Spacing = 4, Children = { CreateManagerCard(me) } };
        if (managerDeactivated)
        {
            managerBlock.Add(CreateManagerDeactivatedBanner());
        }
        _content.Add(managerBlock);
        _content.Add(CreateStats(leaves));
        // Pending notes shouldn't say "Waiting for <deactivated manager>'s approval".
        _content.Add(CreateRecent(leaves, types, me is { NeedsManager: false } ? me.ManagerName : null, managerDeactivated));
    }

    // ---------------- Manager ----------------

    /// <summary>Small one-line notice shown while the employee's manager is inactive.</summary>
    private static View CreateManagerDeactivatedBanner() => new Label
    {
        Text = "Your manager is inactive. Please wait for the admin to assign you to another manager.",
        FontSize = 13,
        TextColor = Color.FromArgb("#F5A524"),
        LineBreakMode = LineBreakMode.WordWrap
    };

    /// <summary>One light line: "Your manager  Bala Krishna".</summary>
    private static View CreateManagerCard(EmployeeDto? me)
    {
        var name = me is null || me.NeedsManager || string.IsNullOrWhiteSpace(me.ManagerName)
            ? "Yet to be assigned"
            : me.ManagerName;
        return new Label
        {
            FormattedText = new FormattedString
            {
                Spans =
                {
                    new Span { Text = "Your manager   ", FontSize = 15, TextColor = Muted },
                    new Span { Text = name, FontSize = 16, FontFamily = "OpenSansSemibold", TextColor = ValueText }
                }
            }
        };
    }

    // ---------------- Counts ----------------

    private static View CreateStats(List<LeaveRequestDto> leaves)
    {
        int Count(string status) => leaves.Count(l => l.Status.Equals(status, StringComparison.OrdinalIgnoreCase));

        var flex = new FlexLayout { Wrap = Microsoft.Maui.Layouts.FlexWrap.Wrap, Direction = Microsoft.Maui.Layouts.FlexDirection.Row };
        flex.Add(StatCard("Pending", Count("Pending"), "#F5A524", "Waiting for approval"));
        flex.Add(StatCard("Approved", Count("Approved"), "#34C38F", "Leave requests approved"));
        flex.Add(StatCard("Rejected", Count("Rejected"), "#F46A6A", "Leave requests rejected"));
        return flex;
    }

    /// <summary>Coloured card with a big number; tapping it opens the related tab.</summary>
    private static View StatCard(string caption, int value, string hex, string hint)
    {
        var accent = Color.FromArgb(hex);
        var body = new Grid
        {
            ColumnSpacing = 14,
            ColumnDefinitions = { new ColumnDefinition(4), new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) }
        };
        body.Add(new BoxView { Color = accent, CornerRadius = 2 }, 0);
        body.Add(new VerticalStackLayout
        {
            Spacing = 2,
            VerticalOptions = LayoutOptions.Center,
            Children =
            {
                new Label { Text = value.ToString(), FontSize = 30, FontFamily = "OpenSansSemibold", TextColor = accent },
                new Label { Text = caption, FontSize = 15, TextColor = ValueText },
                new Label { Text = hint, FontSize = 12, TextColor = Muted }
            }
        }, 1);
        body.Add(new Label { Text = "›", FontSize = 22, TextColor = accent.WithAlpha(0.8f), VerticalOptions = LayoutOptions.Center }, 2);

        var card = new Border
        {
            WidthRequest = 220,
            Margin = new Thickness(0, 0, 14, 14),
            Padding = new Thickness(14, 14, 16, 14),
            BackgroundColor = accent.WithAlpha(0.10f),
            Stroke = accent.WithAlpha(0.35f),
            StrokeThickness = 1,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 12 },
            Content = body
        };
        var tap = new TapGestureRecognizer();
        tap.Tapped += (_, _) =>
        {
            // Open My Leaves already filtered to this status.
            MyLeavesPage.RequestedStatus = caption;
            GoToTab("My Leaves");
        };
        card.GestureRecognizers.Add(tap);
        ToolTipProperties.SetText(card, $"View {caption.ToLowerInvariant()} requests");
        SemanticProperties.SetDescription(card, $"{caption}: {value}");
        return card;
    }

    // ---------------- Recent requests ----------------

    private View CreateRecent(List<LeaveRequestDto> leaves, Dictionary<int, string> types, string? managerName, bool waitingForManager)
    {
        var section = new VerticalStackLayout { Spacing = 6 };

        var header = new Grid();
        var today = DateTime.Today;
        header.Add(new VerticalStackLayout
        {
            Spacing = 2,
            VerticalOptions = LayoutOptions.Center,
            Children =
            {
                new Label { Text = "Recent leave requests", FontSize = 18, FontFamily = "OpenSansSemibold" },
                new Label { Text = $"Applied in {today:MMMM yyyy}", FontSize = 13, TextColor = Muted }
            }
        }, 0);
        section.Add(header);

        // Only requests applied this month, newest first.
        static DateTime AppliedOn(LeaveRequestDto l) => l.Applieddate == default ? l.Fromdate : l.Applieddate;
        var recent = leaves
            .Where(l => AppliedOn(l).Year == today.Year && AppliedOn(l).Month == today.Month)
            .OrderByDescending(AppliedOn)
            .ThenByDescending(l => l.Leaverequestid)
            .ToList();

        if (recent.Count == 0)
        {
            section.Add(Card(new Label
            {
                Text = leaves.Count == 0
                    ? "You haven't applied for any leave yet. Use the Apply Leave tab when you need time off."
                    : $"You haven't applied for any leave in {today:MMMM}.",
                FontSize = 15,
                TextColor = Muted
            }, new Thickness(20, 18)));
        }

        foreach (var leave in recent)
        {
            section.Add(RecentRow(leave, types.TryGetValue(leave.Leavetypeid, out var t) ? t : "Leave", managerName, waitingForManager));
        }

        // Older requests live on the My Leaves tab.
        // if (leaves.Count > recent.Count)
        // {
        //     var viewAll = new Button
        //     {
        //         Text = $"View all {leaves.Count} requests  ›",
        //         FontSize = 14,
        //         BackgroundColor = Colors.Transparent,
        //         TextColor = Color.FromArgb("#B9AEE8"),
        //         BorderWidth = 0,
        //         HorizontalOptions = LayoutOptions.Start,
        //         Padding = new Thickness(4, 0)
        //     };
        //     viewAll.Clicked += (_, _) => GoToTab("My Leaves");
        //     section.Add(viewAll);
        // }

        return section;
    }

    private static View RecentRow(LeaveRequestDto leave, string typeName, string? managerName, bool waitingForManager)
    {
        var days = (leave.Todate.Date - leave.Fromdate.Date).Days + 1;
        var (hex, note) = leave.Status.ToLowerInvariant() switch
        {
            "approved" => ("#34C38F", Decision("Approved", leave)),
            "rejected" => ("#F46A6A", Decision("Rejected", leave)),
            "withdrawn" => ("#8A8F98", "You withdrew this request"),
            _ => ("#F5A524", waitingForManager
                ? "Your new manager can approve this once they are assigned"
                : string.IsNullOrWhiteSpace(managerName)
                    ? "Waiting for approval"
                    : $"Waiting for {managerName}'s approval")
        };
        // Minimal one-line card: "Casual Leave  12 Nov – 13 Nov 2026 · 2 days   [Approved]".
        // The longer note (who decided, comments) shows on hover.
        var text = new FormattedString();
        text.Spans.Add(new Span { Text = typeName, FontSize = 14, FontFamily = "OpenSansSemibold", TextColor = ValueText });
        text.Spans.Add(new Span
        {
            Text = $"   {leave.Fromdate:dd MMM} – {leave.Todate:dd MMM yyyy} · {days} day{(days == 1 ? "" : "s")}",
            FontSize = 13,
            TextColor = Muted
        });

        var grid = new Grid
        {
            ColumnSpacing = 10,
            ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) }
        };
        grid.Add(new Label { FormattedText = text, VerticalOptions = LayoutOptions.Center, LineBreakMode = LineBreakMode.TailTruncation }, 0);
        grid.Add(Badge(Capitalize(leave.Status), hex), 1);

        var card = Card(grid, new Thickness(12, 6, 0, 6));
        card.HorizontalOptions = LayoutOptions.Start;
        card.WidthRequest = 640;
        ToolTipProperties.SetText(card, note);
        return card;
    }

    private static string Decision(string verb, LeaveRequestDto leave)
    {
        var by = string.IsNullOrWhiteSpace(leave.Approvedby) ? verb : $"{verb} by {leave.Approvedby}";
        return string.IsNullOrWhiteSpace(leave.Comments) ? by : $"{by} · \"{leave.Comments}\"";
    }

    // ---------------- Helpers ----------------

    private static void GoToTab(string title) => Helpers.RoleShellFactory.GoToTab(title);

    private static Border Card(View content, Thickness padding) => new()
    {
        Padding = padding,
        BackgroundColor = CardBackground,
        Stroke = CardBorder,
        StrokeThickness = 1,
        StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 12 },
        Content = content
    };

    private static string Capitalize(string s) =>
        string.IsNullOrEmpty(s) ? s : char.ToUpperInvariant(s[0]) + s[1..].ToLowerInvariant();

    /// <summary>"ravi.kumar@techwave.com" → "Ravi". Used until the real name loads.</summary>
    private static string FriendlyName(string username)
    {
        var first = username.Split('@')[0].Split('.', '_', '-', ' ')[0];
        return string.IsNullOrWhiteSpace(first) ? "there" : char.ToUpperInvariant(first[0]) + first[1..];
    }
}

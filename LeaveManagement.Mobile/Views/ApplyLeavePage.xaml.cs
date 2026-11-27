using LeaveManagement.Mobile.Models;
using LeaveManagement.Mobile.Services;

namespace LeaveManagement.Mobile.Views;

/// <summary>
/// Apply for leave: leave type (with days left), From = today and To = tomorrow by default,
/// a live "You're applying for N days" line under the dates, reason, Submit / Clear.
/// </summary>
public partial class ApplyLeavePage : ContentPage, IRefreshable
{
    private const double MaxFormWidth = 640;
    private const double InputHeight = 48;
    private const double InputFontSize = 16;

    private static readonly Color Muted = Color.FromArgb("#9E9E9E");
    private static readonly Color Warn = Color.FromArgb("#F5A524");
    private static readonly Color Bad = Color.FromArgb("#F46A6A");

    private readonly SessionService _session;
    private readonly ApiService _api;

    private List<LeaveTypeDto> _types = new();
    private Dictionary<string, LeaveBalanceDto> _balance = new(StringComparer.OrdinalIgnoreCase);
    private string? _managerName;

    // Days already asked for in pending requests, per leave type id. They're reserved,
    // so the same days can't be requested twice (the API applies the same rule).
    private Dictionary<int, int> _pendingDays = new();

    private Picker? _type;
    private Label? _typeHint;
    private DatePicker? _from;
    private DatePicker? _to;
    private Label? _daysSummary;
    private Editor? _reason;
    private Label? _error;
    private Button? _submit;

    public ApplyLeavePage()
    {
        InitializeComponent();
        _session = App.Services.GetRequiredService<SessionService>();
        _api = App.Services.GetRequiredService<ApiService>();

        StatusLabel.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(Label.Text))
            {
                StatusLabel.IsVisible = !string.IsNullOrWhiteSpace(StatusLabel.Text);
            }
        };

        // Form stretches with the window up to a comfortable width.
        SizeChanged += (_, _) =>
        {
            if (Width > 0)
            {
                ApplyLeaveContent.WidthRequest = Math.Min(MaxFormWidth, Width - 36);
            }
        };
    }

    private bool _hasLoaded;

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (!_hasLoaded)
        {
            _hasLoaded = true;
            await LoadAsync();
        }
        else
        {
            await LoadPendingAsync();
            UpdateSummary();
        }
    }

    private async Task LoadPendingAsync()
    {
        var leaves = await _api.GetLeavesAsync(_session.EmployeeId);
        _pendingDays = (leaves.Value ?? new())
            .Where(l => l.Status.Equals("Pending", StringComparison.OrdinalIgnoreCase))
            .GroupBy(l => l.Leavetypeid)
            .ToDictionary(g => g.Key, g => g.Sum(l => (l.Todate.Date - l.Fromdate.Date).Days + 1));
    }

    /// <summary>Called by the refresh button in the top nav bar.</summary>
    public Task RefreshAsync() => LoadAsync();

    private async Task LoadAsync()
    {
        StatusLabel.TextColor = Muted;
        StatusLabel.Text = "Loading...";
        ApplyLeaveContent.Clear();

        var typesTask = _api.GetLeaveTypesAsync();
        var balanceTask = _api.GetLeaveBalanceAsync(_session.EmployeeId);
        var meTask = _api.GetMyDetailsAsync();
        var pendingTask = LoadPendingAsync();
        await Task.WhenAll(typesTask, balanceTask, meTask, pendingTask);

        if (!typesTask.Result.Success || typesTask.Result.Value is null)
        {
            StatusLabel.Text = typesTask.Result.Message;
            return;
        }

        _types = typesTask.Result.Value.Where(t => t.IsActive).OrderBy(t => t.Leavetypename).ToList();
        _balance = (balanceTask.Result.Value ?? new())
            .GroupBy(b => b.LeaveType, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
        // Don't promise the request goes to a manager who has been deactivated.
        var me = meTask.Result.Value;
        _managerName = me is { NeedsManager: false } ? me.ManagerName : null;

        if (_types.Count == 0)
        {
            StatusLabel.Text = "No leave types are available right now. Please contact your admin.";
            return;
        }

        StatusLabel.Text = me?.NeedsManager == true
            ? "Your manager has been deactivated. You can still apply; your new manager will review it once the admin assigns one."
            : string.IsNullOrWhiteSpace(_managerName)
            ? "Fill in the details below to request time off."
            : $"Your request will be sent to {_managerName} for approval.";
        BuildForm();
    }

    // ---------------- Form ----------------

    private void BuildForm()
    {
        _type = new Picker
        {
            ItemsSource = _types.Select(t => t.Leavetypename).ToList(),
            FontSize = InputFontSize,
            MinimumHeightRequest = InputHeight,
            HorizontalOptions = LayoutOptions.Fill
        };
        _typeHint = new Label { FontSize = 13, TextColor = Muted, Text = "Choose the kind of leave you need." };
        _type.SelectedIndexChanged += (_, _) => UpdateSummary();

        // Defaults: from today to tomorrow. Leave can't start in the past.
        _from = new DatePicker
        {
            Date = DateTime.Today,
            MinimumDate = DateTime.Today,
            Format = "ddd, dd MMM yyyy",
            FontSize = InputFontSize,
            HeightRequest = InputHeight,
            HorizontalOptions = LayoutOptions.Fill
        };
        _to = new DatePicker
        {
            Date = DateTime.Today.AddDays(1),
            MinimumDate = DateTime.Today,
            Format = "ddd, dd MMM yyyy",
            FontSize = InputFontSize,
            HeightRequest = InputHeight,
            HorizontalOptions = LayoutOptions.Fill
        };
        _from.DateSelected += (_, _) =>
        {
            // "To" can't be before "From": move it along if needed.
            var from = _from.Date ?? DateTime.Today;
            _to.MinimumDate = from;
            if ((_to.Date ?? from) < from)
            {
                _to.Date = from;
            }
            UpdateSummary();
        };
        _to.DateSelected += (_, _) => UpdateSummary();

        _daysSummary = new Label { FontSize = 15, Margin = new Thickness(0, 6, 0, 0), LineBreakMode = LineBreakMode.WordWrap };

        _reason = new Editor
        {
            Placeholder = "write your reason",
            FontSize = InputFontSize,
            HeightRequest = 110,
            MaxLength = 250,
            HorizontalOptions = LayoutOptions.Fill
        };

        _error = new Label { TextColor = Bad, FontSize = 14, IsVisible = false, Margin = new Thickness(0, 8, 0, 0) };

        _submit = new Button
        {
            Text = "Submit request",
            FontSize = 15,
            HeightRequest = 44,
            Padding = new Thickness(24, 0),
            BackgroundColor = Color.FromArgb("#512BD4"),
            TextColor = Colors.White,
            BorderWidth = 0
        };
        _submit.Clicked += async (_, _) => await SubmitAsync();

        var clear = new Button
        {
            Text = "Clear",
            FontSize = 15,
            HeightRequest = 44,
            Padding = new Thickness(24, 0),
            BackgroundColor = Colors.Transparent,
            TextColor = Color.FromArgb("#B9AEE8"),
            BorderColor = Color.FromArgb("#7C6BC4"),
            BorderWidth = 1
        };
        clear.Clicked += (_, _) => ResetForm();

        // Layout
        AddField("Leave type", _type, _typeHint);

        var dates = new Grid
        {
            ColumnSpacing = 16,
            ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Star) }
        };
        dates.Add(Field("From", _from), 0);
        dates.Add(Field("To", _to), 1);
        ApplyLeaveContent.Add(dates);
        ApplyLeaveContent.Add(_daysSummary);

        AddField("Reason", _reason, new Label { Text = "Required. Your manager will see this.", FontSize = 13, TextColor = Muted });
        ApplyLeaveContent.Add(_error);
        ApplyLeaveContent.Add(new HorizontalStackLayout
        {
            Spacing = 12,
            Margin = new Thickness(0, 18, 0, 0),
            Children = { _submit, clear }
        });

        UpdateSummary();
    }

    private void AddField(string caption, View input, View? hint = null) =>
        ApplyLeaveContent.Add(Field(caption, input, hint));

    private static View Field(string caption, View input, View? hint = null)
    {
        var stack = new VerticalStackLayout { Spacing = 4, Margin = new Thickness(0, 12, 0, 0) };
        stack.Add(new Label { Text = caption, FontSize = 14, FontFamily = "OpenSansSemibold" });
        stack.Add(input);
        if (hint is not null)
        {
            stack.Add(hint);
        }
        return stack;
    }

    private LeaveTypeDto? SelectedType =>
        _type is { SelectedIndex: >= 0 } ? _types[_type.SelectedIndex] : null;

    private int SelectedDays()
    {
        var from = (_from?.Date ?? DateTime.Today).Date;
        var to = (_to?.Date ?? from).Date;
        return to < from ? 0 : (to - from).Days + 1;
    }

    private int PendingDays(LeaveTypeDto type) =>
        _pendingDays.TryGetValue(type.Leavetypeid, out var d) ? d : 0;

    /// <summary>Days that can still be requested: left in the balance minus days in pending requests.</summary>
    private int? DaysLeft(LeaveTypeDto type) =>
        _balance.TryGetValue(type.Leavetypename, out var b) ? Math.Max(0, b.RemainingDays - PendingDays(type)) : null;

    /// <summary>Updates the "days left" hint and the "You're applying for N days" line.</summary>
    private void UpdateSummary()
    {
        if (_typeHint is null || _daysSummary is null)
        {
            return;
        }

        var type = SelectedType;
        var left = type is null ? null : DaysLeft(type);
        if (type is null)
        {
            _typeHint.Text = "Choose the kind of leave you need.";
            _typeHint.TextColor = Muted;
        }
        else if (left is int l && _balance.TryGetValue(type.Leavetypename, out var b))
        {
            var pending = PendingDays(type);
            _typeHint.Text = pending == 0
                ? $"{b.RemainingDays} of {b.TotalDays} days left for {type.Leavetypename}."
                : $"{b.RemainingDays} of {b.TotalDays} days left · {pending} already in pending requests → {l} available to request.";
            _typeHint.TextColor = l == 0 ? Bad : Muted;
        }
        else
        {
            _typeHint.Text = $"Up to {type.Maximumdays} days a year.";
            _typeHint.TextColor = Muted;
        }

        var days = SelectedDays();
        var from = _from?.Date ?? DateTime.Today;
        var to = _to?.Date ?? from;
        var range = days == 1 ? $"{from:ddd, dd MMM}" : $"{from:ddd, dd MMM} – {to:ddd, dd MMM}";

        _daysSummary.FormattedText = new FormattedString
        {
            Spans =
            {
                new Span { Text = "You're applying for ", TextColor = Muted },
                new Span { Text = $"{days} day{(days == 1 ? "" : "s")}", FontFamily = "OpenSansSemibold", TextColor = Color.FromArgb("#C9BFF5") },
                new Span { Text = $"  ·  {range}", TextColor = Muted }
            }
        };

        if (left is int remaining && days > remaining)
        {
            _daysSummary.FormattedText.Spans.Add(new Span
            {
                Text = $"\nOnly {remaining} day{(remaining == 1 ? "" : "s")} of {type!.Leavetypename} available to request.",
                TextColor = Warn
            });
        }
    }

    private void ShowError(string message)
    {
        if (_error is null) return;
        _error.Text = message;
        _error.IsVisible = true;
    }

    private void ResetForm()
    {
        if (_type is null || _from is null || _to is null || _reason is null || _error is null) return;
        _type.SelectedIndex = -1;
        _from.Date = DateTime.Today;
        _to.MinimumDate = DateTime.Today;
        _to.Date = DateTime.Today.AddDays(1);
        _reason.Text = string.Empty;
        _error.IsVisible = false;
        UpdateSummary();
    }

    private async Task SubmitAsync()
    {
        if (_error is null || _submit is null) return;
        _error.IsVisible = false;

        var type = SelectedType;
        if (type is null)
        {
            ShowError("Please choose a leave type.");
            return;
        }

        var days = SelectedDays();
        if (days <= 0)
        {
            ShowError("The To date can't be before the From date.");
            return;
        }

        if (DaysLeft(type) is int left && days > left)
        {
            var pending = PendingDays(type);
            ShowError(pending == 0
                ? $"You only have {left} day{(left == 1 ? "" : "s")} of {type.Leavetypename} left. Shorten the dates or choose another leave type."
                : $"You can request only {left} more day{(left == 1 ? "" : "s")} of {type.Leavetypename}: {pending} day{(pending == 1 ? " is" : "s are")} already in pending requests. " +
                  "Withdraw a pending request on My Leaves, shorten the dates, or choose another leave type.");
            return;
        }

        var reason = _reason?.Text?.Trim() ?? string.Empty;
        if (reason.Length == 0)
        {
            ShowError("Please add a reason for your leave.");
            return;
        }

        var from = (_from?.Date ?? DateTime.Today).Date;
        var to = (_to?.Date ?? from).Date;

        _submit.IsEnabled = false;
        _submit.Text = "Submitting…";
        try
        {
            var response = await _api.ApplyLeaveAsync(new ApplyLeaveRequest
            {
                Employeeid = _session.EmployeeId,
                Leavetypeid = type.Leavetypeid,
                Fromdate = from,
                Todate = to,
                Reason = reason
            });

            if (!response.Success)
            {
                ShowError(string.IsNullOrWhiteSpace(response.Message) ? "Couldn't submit your request. Please try again." : response.Message);
                return;
            }

            await DisplayAlertAsync("Leave request submitted",
                $"{days} day{(days == 1 ? "" : "s")} of {type.Leavetypename} ({from:dd MMM} – {to:dd MMM yyyy}) " +
                (string.IsNullOrWhiteSpace(_managerName) ? "is waiting for approval." : $"was sent to {_managerName} for approval."),
                "OK");
            await LoadPendingAsync(); // these days are now reserved
            ResetForm();
        }
        finally
        {
            _submit.IsEnabled = true;
            _submit.Text = "Submit request";
        }
    }
}

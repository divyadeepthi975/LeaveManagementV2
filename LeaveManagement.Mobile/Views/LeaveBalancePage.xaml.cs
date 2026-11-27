using LeaveManagement.Mobile.Models;
using LeaveManagement.Mobile.Services;

namespace LeaveManagement.Mobile.Views;

/// <summary>
/// Leave Balance: total days left at the top, then one card per leave type
/// with a progress bar (used vs. total).
/// </summary>
public partial class LeaveBalancePage : ContentPage, IRefreshable
{
    private static readonly string[] Palette = { "#4F8EF7", "#34C38F", "#9B7BEA", "#F5A524", "#22B8CF", "#F46A6A" };
    private static readonly Color Muted = Color.FromArgb("#9E9E9E");
    private static readonly Color ValueText = Color.FromArgb("#ECECEC");

    private readonly SessionService _session;
    private readonly ApiService _api;

    public LeaveBalancePage()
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
    }

    // Reload each time the tab is shown: balances change when a manager approves leave.
    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await LoadAsync();
    }

    /// <summary>Called by the refresh button in the top nav bar.</summary>
    public Task RefreshAsync() => LoadAsync();

    private async Task LoadAsync()
    {
        StatusLabel.TextColor = Muted;
        StatusLabel.Text = "Loading leave balance...";
        BalanceContent.Clear();

        var result = await _api.GetLeaveBalanceAsync(_session.EmployeeId);
        if (!result.Success || result.Value is null)
        {
            StatusLabel.Text = result.Message;
            return;
        }

        if (result.Value.Count == 0)
        {
            StatusLabel.Text = "Your leave balance isn't set up yet. Please contact your admin.";
            return;
        }

        var items = result.Value.OrderBy(b => b.LeaveType).ToList();
        var left = items.Sum(b => b.RemainingDays);
        var total = items.Sum(b => b.TotalDays);

        StatusLabel.Text = string.Empty;
        BalanceContent.Add(new Label
        {
            FormattedText = new FormattedString
            {
                Spans =
                {
                    new Span { Text = $"{left}", FontSize = 34, FontFamily = "OpenSansSemibold", TextColor = ValueText },
                    new Span { Text = $"  of {total} days left this year", FontSize = 16, TextColor = Muted }
                }
            },
            Margin = new Thickness(0, 0, 0, 6)
        });

        var cards = new FlexLayout
        {
            Wrap = Microsoft.Maui.Layouts.FlexWrap.Wrap,
            Direction = Microsoft.Maui.Layouts.FlexDirection.Row
        };
        for (var i = 0; i < items.Count; i++)
        {
            cards.Add(BalanceCard(items[i], Palette[i % Palette.Length]));
        }
        BalanceContent.Add(cards);
    }

    private static View BalanceCard(LeaveBalanceDto item, string hex)
    {
        var accent = Color.FromArgb(hex);
        var progress = item.TotalDays <= 0 ? 0 : Math.Clamp((double)item.UsedDays / item.TotalDays, 0, 1);

        var body = new VerticalStackLayout
        {
            Spacing = 8,
            Children =
            {
                new Label { Text = item.LeaveType, FontSize = 16, FontFamily = "OpenSansSemibold", TextColor = ValueText },
                new Label
                {
                    FormattedText = new FormattedString
                    {
                        Spans =
                        {
                            new Span { Text = $"{item.RemainingDays}", FontSize = 30, FontFamily = "OpenSansSemibold", TextColor = accent },
                            new Span { Text = $"  / {item.TotalDays} days left", FontSize = 14, TextColor = Muted }
                        }
                    }
                },
                new ProgressBar { Progress = progress, ProgressColor = accent, HeightRequest = 6 },
                new Label
                {
                    Text = item.UsedDays == 0 ? "Not used yet" : $"{item.UsedDays} day{(item.UsedDays == 1 ? "" : "s")} used",
                    FontSize = 13,
                    TextColor = Muted
                }
            }
        };

        var card = new Border
        {
            WidthRequest = 240,
            Margin = new Thickness(0, 0, 14, 14),
            Padding = new Thickness(18, 16),
            BackgroundColor = accent.WithAlpha(0.08f),
            Stroke = accent.WithAlpha(0.35f),
            StrokeThickness = 1,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 12 },
            Content = body
        };
        SemanticProperties.SetDescription(card, $"{item.LeaveType}: {item.RemainingDays} of {item.TotalDays} days left");
        return card;
    }
}

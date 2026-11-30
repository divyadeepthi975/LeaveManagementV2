using LeaveManagement.Mobile.Models;
using LeaveManagement.Mobile.Services;
using static LeaveManagement.Mobile.Views.Controls.TableUi;

namespace LeaveManagement.Mobile.Views;

/// <summary>
/// Admin tab: employees and managers who selected "Forgot password?".
/// The admin sets a new password (and shares it in person) or rejects the request.
/// </summary>
public class PasswordRequestsPage : ContentPage, IRefreshable
{
    private readonly ApiService _api;
    private readonly Label _status;
    private readonly VerticalStackLayout _content;
    private bool _hasLoaded;

    private static readonly (string Header, double Width)[] Columns =
    {
        ("Requested", 150), ("Code", 90), ("Name", 160), ("Email", 230), ("Role", 100), ("Action", 230)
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
        _content = new VerticalStackLayout { Spacing = 8 };

        Content = new ScrollView
        {
            Content = new VerticalStackLayout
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
                        TextColor = Colors.Gray
                    },
                    _status,
                    _content
                }
            }
        };
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (!_hasLoaded)
        {
            _hasLoaded = true;
            await LoadAsync();
        }
    }

    public Task RefreshAsync() => LoadAsync();

    private async Task LoadAsync(string? message = null)
    {
        _status.Text = "Loading requests...";
        _content.Clear();

        var result = await _api.GetPendingPasswordRequestsAsync();
        if (!result.Success || result.Value is null)
        {
            _status.Text = result.Message;
            return;
        }

        _status.Text = message ?? string.Empty;
        Render(result.Value);
    }

    private void Render(List<PasswordRequestDto> requests)
    {
        var tableWidth = Columns.Sum(c => c.Width) + 2;

        var count = new Label
        {
            FontSize = 13,
            TextColor = Colors.Gray,
            Margin = new Thickness(0, 0, 0, 8),
            Text = requests.Count == 1 ? "1 pending request" : $"{requests.Count} pending requests"
        };

        var table = new VerticalStackLayout { Spacing = 0 };

        var header = CreateRowGrid(Columns.Select(c => c.Width));
        header.BackgroundColor = Color.FromArgb("#2A2140");
        for (var i = 0; i < Columns.Length; i++)
        {
            header.Add(Cell(Columns[i].Header, header: true), i);
        }
        table.Add(header);

        var ordered = requests.OrderBy(r => r.RequestedAt).ToList();
        for (var r = 0; r < ordered.Count; r++)
        {
            table.Add(CreateRow(ordered[r], striped: r % 2 == 1));
        }

        if (ordered.Count == 0)
        {
            table.Add(new Label { Text = "No pending password requests.", TextColor = Colors.Gray, Padding = new Thickness(10, 14) });
        }

        _content.Add(new ScrollView
        {
            Orientation = ScrollOrientation.Horizontal,
            Content = new VerticalStackLayout
            {
                HorizontalOptions = LayoutOptions.Start,
                Children = { count, TableFrame(table, tableWidth) }
            }
        });
    }

    private View CreateRow(PasswordRequestDto request, bool striped)
    {
        var row = CreateRowGrid(Columns.Select(c => c.Width));
        row.BackgroundColor = striped ? Color.FromArgb("#252525") : Color.FromArgb("#1F1F1F");

        row.Add(Cell(FormatTime(request.RequestedAt)), 0);
        row.Add(Cell(request.EmployeeCode), 1);
        row.Add(Cell(request.Name), 2);
        row.Add(Cell(request.Email), 3);
        row.Add(Badge(request.Role, request.Role.Equals("Manager", StringComparison.OrdinalIgnoreCase) ? "#7C6BEA" : "#4F8EF7"), 4);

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

    /// <summary>The API stores UTC; show it in the device's local time.</summary>
    private static string FormatTime(DateTime value)
    {
        var utc = value.Kind == DateTimeKind.Unspecified ? DateTime.SpecifyKind(value, DateTimeKind.Utc) : value;
        return utc.ToLocalTime().ToString("dd MMM yyyy, HH:mm");
    }
}

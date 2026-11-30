using LeaveManagement.Mobile.Models;
using LeaveManagement.Mobile.Services;

namespace LeaveManagement.Mobile.Views;

public partial class ProfilePage : ContentPage
{
    private readonly SessionService _session;
    private readonly ApiService _api;
    // Shown once when the page reloads after an edit, e.g. "Profile updated."
    private string? _savedMessage;

    public ProfilePage()
    {
        InitializeComponent();
        _session = App.Services.GetRequiredService<SessionService>();
        _api = App.Services.GetRequiredService<ApiService>();

        // Cards stretch with the window up to a comfortable 960px.
        SizeChanged += (_, _) =>
        {
            if (Width > 0)
            {
                PageRoot.WidthRequest = Math.Min(960, Width);
            }
        };
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await LoadProfileAsync();
    }

  
    private async Task LoadProfileAsync()
    {
        StatusLabel.Text = "Loading profile...";
        ProfileContent.Clear();

        var result = await _api.GetMyDetailsAsync();
        if (!result.Success || result.Value is null)
        {
            StatusLabel.Text = result.Message;
            return;
        }

        var current = result.Value;
        StatusLabel.Text = _savedMessage ?? string.Empty;
        _savedMessage = null;
        RenderProfile(current);
    }

    // ---------------- Layout ----------------

    private static readonly Color Accent = Color.FromArgb("#7C6BEA");
    private static readonly Color CardBackground = Color.FromArgb("#252525");
    private static readonly Color CardBorder = Color.FromArgb("#333333");
    private static readonly Color Muted = Color.FromArgb("#9E9E9E");
    private static readonly Color ValueText = Color.FromArgb("#ECECEC");

    private void RenderProfile(EmployeeDto current)
    {
        ProfileContent.Clear();
        ProfileContent.Add(CreateHeaderCard(current));
        ProfileContent.Add(CreateDetailsCard(current));
    }

    /// <summary>Top card: big avatar, name, role tag, department and email, Edit profile button.</summary>
    private View CreateHeaderCard(EmployeeDto me)
    {
        var avatar = new Border
        {
            WidthRequest = 96,
            HeightRequest = 96,
            BackgroundColor = Color.FromArgb("#2A2140"),
            Stroke = Accent,
            StrokeThickness = 2,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 48 },
            VerticalOptions = LayoutOptions.Center,
            Content = new Label
            {
                Text = Initials(me.Name),
                FontSize = 34,
                FontFamily = "OpenSansSemibold",
                TextColor = Color.FromArgb("#C9BFF5"),
                HorizontalOptions = LayoutOptions.Center,
                VerticalOptions = LayoutOptions.Center
            }
        };

        var identity = new VerticalStackLayout
        {
            Spacing = 6,
            VerticalOptions = LayoutOptions.Center,
            Children =
            {
                // Just name and role here; department, email etc. are in the details card below.
                new Label { Text = me.Name, FontSize = 30, FontFamily = "OpenSansSemibold", TextColor = ValueText },
                RoleBadge(me.Role)
            }
        };

        var grid = new Grid
        {
            ColumnSpacing = 24,
            ColumnDefinitions =
            {
                new ColumnDefinition(GridLength.Auto),
                new ColumnDefinition(GridLength.Star),
                new ColumnDefinition(GridLength.Auto)
            }
        };
        grid.Add(avatar, 0);
        grid.Add(identity, 1);

        // Buttons on the right: Edit profile (employees and managers) and Change password (everyone).
        var actions = new VerticalStackLayout { Spacing = 8, VerticalOptions = LayoutOptions.Start };
        grid.Add(actions, 2);

        // Employees and managers can edit their own details; admin details are fixed.
        if (_session.Role.Equals("Employee", StringComparison.OrdinalIgnoreCase) ||
            _session.Role.Equals("Manager", StringComparison.OrdinalIgnoreCase))
        {
            var edit = new Button
            {
                Text = "✎  Edit profile",
                FontSize = 14,
                HeightRequest = 38,
                Padding = new Thickness(16, 0),
                VerticalOptions = LayoutOptions.Start,
                BackgroundColor = Colors.Transparent,
                TextColor = Color.FromArgb("#C9BFF5"),
                BorderColor = Accent,
                BorderWidth = 1
            };
            ToolTipProperties.SetText(edit, "Edit profile");
            edit.Clicked += async (_, _) => await EmployeeFormPage.OpenAsync(me, new EmployeeFormOptions
            {
                Title = "Edit profile",
                CanEditCode = false,
                CanEditManagerId = false,
                SaveAsync = async edited => await _api.UpdateEmployeeAsync(_session.EmployeeId, edited),
                // The page reloads itself when it reappears; just flag the success message.
                OnSaved = () =>
                {
                    _savedMessage = "Profile updated.";
                    return Task.CompletedTask;
                }
            });
            actions.Add(edit);
        }

        var changePassword = new Button
        {
            Text = "Change password",
            FontSize = 14,
            HeightRequest = 38,
            Padding = new Thickness(16, 0),
            BackgroundColor = Colors.Transparent,
            TextColor = Color.FromArgb("#C9BFF5"),
            BorderColor = Accent,
            BorderWidth = 1
        };
        ToolTipProperties.SetText(changePassword, "Change your password");
        changePassword.Clicked += async (_, _) => await ChangePasswordPage.OpenAsync(() =>
        {
            _savedMessage = "Password changed. Use the new password the next time you sign in.";
            return Task.CompletedTask;
        });
        actions.Add(changePassword);

        return Card(grid, new Thickness(28, 24));
    }

    /// <summary>Details card: two-column grid of label / value pairs.</summary>
    private static View CreateDetailsCard(EmployeeDto me)
    {
        var reportsTo = me.NeedsManager ? "Yet to be assigned"
            : string.IsNullOrWhiteSpace(me.ManagerName)
            ? "—"
            : me.ManagerId is int id ? $"{me.ManagerName} (ID {id})" : me.ManagerName;

        var fields = new (string Label, View Value)[]
        {
            ("Full name", Value(me.Name)),
            ("Email", Value(me.Email)),
            ("Employee code", Value(me.EmployeeCode)),
            ("Employee ID", Value(me.EmployeeId.ToString())),
            ("Department", Value(me.Department)),
            ("Role", Value(me.Role)),
            ("Joining date", Value(me.JoiningDate == default ? "—" : me.JoiningDate.ToString("dd MMM yyyy"))),
            ("Reports to", Value(reportsTo)),
            ("Status", StatusBadge(me.IsActive))
        };

        var grid = new Grid
        {
            ColumnSpacing = 40,
            RowSpacing = 22,
            ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Star) }
        };
        for (var i = 0; i < fields.Length; i++)
        {
            var row = i / 2;
            if (grid.RowDefinitions.Count <= row)
            {
                grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            }

            grid.Add(new VerticalStackLayout
            {
                Spacing = 4,
                Children =
                {
                    new Label { Text = fields[i].Label, FontSize = 13, TextColor = Muted },
                    fields[i].Value
                }
            }, i % 2, row);
        }

        var body = new VerticalStackLayout
        {
            Spacing = 18,
            Children =
            {
                new Label { Text = "Personal details", FontSize = 18, FontFamily = "OpenSansSemibold", TextColor = ValueText },
                new BoxView { HeightRequest = 1, Color = CardBorder },
                grid
            }
        };

        return Card(body, new Thickness(28, 22));
    }

    private static Label Value(string text) => new()
    {
        Text = string.IsNullOrWhiteSpace(text) ? "—" : text,
        FontSize = 17,
        TextColor = ValueText,
        LineBreakMode = LineBreakMode.WordWrap
    };

    private static Border Card(View content, Thickness padding) => new()
    {
        Padding = padding,
        BackgroundColor = CardBackground,
        Stroke = CardBorder,
        StrokeThickness = 1,
        StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 14 },
        Content = content
    };

    private static View Pill(string text, string hex)
    {
        var color = Color.FromArgb(hex);
        return new Border
        {
            Padding = new Thickness(12, 4),
            HorizontalOptions = LayoutOptions.Start,
            VerticalOptions = LayoutOptions.Center,
            BackgroundColor = color.WithAlpha(0.15f),
            Stroke = color.WithAlpha(0.5f),
            StrokeThickness = 1,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 12 },
            Content = new Label { Text = text, FontSize = 13, TextColor = color }
        };
    }

    private static View RoleBadge(string role) => Pill(role, role.ToLowerInvariant() switch
    {
        "admin" => "#E57373",
        "manager" => "#7C6BEA",
        _ => "#4F8EF7"
    });

    private static View StatusBadge(bool isActive) =>
        isActive ? Pill("Active", "#34C38F") : Pill("Inactive", "#8A8F98");

    /// <summary>"Bala Krishna" → "BK", "Admin" → "A".</summary>
    private static string Initials(string name)
    {
        var parts = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length switch
        {
            0 => "?",
            1 => parts[0][..1].ToUpperInvariant(),
            _ => string.Concat(parts[0][..1], parts[^1][..1]).ToUpperInvariant()
        };
    }

    private async void OnSignOutClicked(object? sender, EventArgs e)
    {
        if (!await DisplayAlertAsync("Sign out?", "You will need to sign in again to continue.", "Sign out", "Cancel"))
        {
            return;
        }

        _session.Clear();
        App.GoToLogin();
    }
}

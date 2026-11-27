using LeaveManagement.Mobile.Models;
using LeaveManagement.Mobile.Services;

namespace LeaveManagement.Mobile.Views;

/// <summary>
/// Admin form for adding a new employee or manager. Opened from the "+" button on the Users page.
/// </summary>
public class CreateUserPage : ContentPage
{
    private const double MaxFormWidth = 640;
    private const double InputHeight = 48;
    private const double InputFontSize = 16;

    private readonly ApiService _api;
    private readonly SessionService _session;
    private readonly List<EmployeeDto> _managers;
    private readonly Func<string, Task> _onCreated;

    private bool _isManager;
    private readonly bool _managerMode; // opened by a manager: adds an employee who reports to them
    private readonly Button _employeeOption;
    private readonly Button _managerOption;
    private readonly Entry _code;
    private readonly Entry _name;
    private readonly Entry _email;
    private readonly Entry _password;
    private readonly Entry _department;
    private readonly Picker _manager;
    private readonly View _managerField;
    private readonly DatePicker _joiningDate;
    private readonly Label _status;
    private readonly Button _create;

    /// <param name="allUsers">Used to offer active managers in the "Reports to" list.</param>
    /// <param name="onCreated">Runs after the user is created (receives a success message).</param>
    public static Task OpenAsync(IEnumerable<EmployeeDto> allUsers, Func<string, Task> onCreated) =>
        Shell.Current.Navigation.PushAsync(new CreateUserPage(allUsers, onCreated, managerMode: false));

    /// <summary>Manager version: adds an employee to the signed-in manager's team (no role or manager choice).</summary>
    public static Task OpenForManagerAsync(Func<string, Task> onCreated) =>
        Shell.Current.Navigation.PushAsync(new CreateUserPage(Array.Empty<EmployeeDto>(), onCreated, managerMode: true));

    private CreateUserPage(IEnumerable<EmployeeDto> allUsers, Func<string, Task> onCreated, bool managerMode)
    {
        _api = App.Services.GetRequiredService<ApiService>();
        _session = App.Services.GetRequiredService<SessionService>();
        _onCreated = onCreated;
        _managerMode = managerMode;
        _managers = allUsers
            .Where(u => u.IsActive && u.Role.Equals("Manager", StringComparison.OrdinalIgnoreCase))
            .OrderBy(u => u.Name)
            .ToList();
        Shell.SetTabBarIsVisible(this, false);

        _employeeOption = CreateRoleOption("Employee", () => SetRole(false));
        _managerOption = CreateRoleOption("Manager", () => SetRole(true));

        _code = CreateEntry("e.g. EMP006");
        _name = CreateEntry("Full name");
        _email = CreateEntry("name@techwave.com", Keyboard.Email);
        _password = CreateEntry("Enter your password");
        _password.IsPassword = true;
        _department = CreateEntry("e.g. Digital");
        // No Title/fixed height: on Windows the Title renders as a header and squashes the box.
        _manager = new Picker
        {
            ItemsSource = _managers.Select(m => $"{m.Name} ({m.EmployeeCode})").ToList(),
            FontSize = InputFontSize,
            MinimumHeightRequest = InputHeight,
            HorizontalOptions = LayoutOptions.Fill
        };
        _joiningDate = new DatePicker
        {
            Date = DateTime.Today,
            FontSize = InputFontSize,
            HeightRequest = InputHeight,
            HorizontalOptions = LayoutOptions.Fill
        };
        _status = new Label { TextColor = Colors.IndianRed, FontSize = 14, IsVisible = false, Margin = new Thickness(0, 8, 0, 0) };

        _create = new Button
        {
            Text = "Create user",
            FontSize = 15,
            HeightRequest = 44,
            Padding = new Thickness(24, 0),
            BackgroundColor = Color.FromArgb("#512BD4"),
            TextColor = Colors.White,
            BorderWidth = 0
        };
        _create.Clicked += async (_, _) => await CreateAsync();

        var discard = new Button
        {
            Text = "Discard",
            FontSize = 15,
            HeightRequest = 44,
            Padding = new Thickness(24, 0),
            BackgroundColor = Colors.Transparent,
            TextColor = Color.FromArgb("#B9AEE8"),
            BorderColor = Color.FromArgb("#7C6BC4"),
            BorderWidth = 1
        };
        discard.Clicked += async (_, _) => await DiscardAsync();

        var form = new VerticalStackLayout { Padding = new Thickness(24, 18), Spacing = 4, HorizontalOptions = LayoutOptions.Start };
        form.Add(new Label { Text = managerMode ? "Add employee" : "Add user", FontSize = 24, FontFamily = "OpenSansSemibold" });
        form.Add(new Label
        {
            Text = managerMode
                ? "Create a login for a new employee. They will report to you."
                : "Create a login for a new employee or manager.",
            FontSize = 14,
            TextColor = Colors.Gray,
            Margin = new Thickness(0, 0, 0, 10)
        });

        if (!managerMode)
        {
            AddField(form, "Role", new HorizontalStackLayout { Spacing = 8, Children = { _employeeOption, _managerOption } });
        }
        AddField(form, "Employee code", _code);
        AddField(form, "Name", _name);
        AddField(form, "Email", _email, "Must be a @techwave.com address.");
        AddField(form, "Password", _password, "Share this with the user so they can sign in.");
        AddField(form, "Department", _department);

        _managerField = new VerticalStackLayout();
        AddField((Layout)_managerField, "Reports to", _manager,
            _managers.Count == 0
                ? "No active managers yet — create a manager first."
                : "Choose the manager this employee reports to.");
        form.Add(_managerField);

        AddField(form, "Joining date", _joiningDate);
        form.Add(_status);
        form.Add(new HorizontalStackLayout
        {
            Spacing = 12,
            Margin = new Thickness(0, 18, 0, 0),
            Children = { _create, discard }
        });

        SizeChanged += (_, _) =>
        {
            if (Width > 0)
            {
                form.WidthRequest = Math.Min(MaxFormWidth, Width);
            }
        };

        Content = new ScrollView { Content = form };
        SetRole(false);
    }

    private static Button CreateRoleOption(string text, Action onClick)
    {
        var button = new Button
        {
            Text = text,
            FontSize = 14,
            HeightRequest = 38,
            Padding = new Thickness(18, 0),
            BorderColor = Color.FromArgb("#7254D8"),
            BorderWidth = 1
        };
        button.Clicked += (_, _) => onClick();
        return button;
    }

    /// <summary>Managers report to the admin automatically, so "Reports to" only shows for employees.</summary>
    private void SetRole(bool isManager)
    {
        _isManager = isManager;
        Style(_employeeOption, !isManager);
        Style(_managerOption, isManager);
        _managerField.IsVisible = !isManager && !_managerMode;
        _create.Text = isManager ? "Create manager" : "Create employee";

        static void Style(Button b, bool selected)
        {
            b.BackgroundColor = selected ? Color.FromArgb("#7254D8") : Colors.Transparent;
            b.TextColor = selected ? Colors.White : Color.FromArgb("#B9AEE8");
        }
    }

    private static Entry CreateEntry(string placeholder, Keyboard? keyboard = null) => new()
    {
        Placeholder = placeholder,
        Keyboard = keyboard ?? Keyboard.Default,
        FontSize = InputFontSize,
        HeightRequest = InputHeight,
        HorizontalOptions = LayoutOptions.Fill
    };

    private static void AddField(Layout form, string caption, View input, string? hint = null)
    {
        form.Add(new Label { Text = caption, FontSize = 14, FontFamily = "OpenSansSemibold", Margin = new Thickness(0, 12, 0, 2) });
        form.Add(input);
        if (hint is not null)
        {
            form.Add(new Label { Text = hint, FontSize = 12, TextColor = Colors.Gray });
        }
    }

    private void ShowError(string message)
    {
        _status.Text = message;
        _status.IsVisible = true;
    }

    private bool HasInput() =>
        new[] { _code.Text, _name.Text, _email.Text, _password.Text, _department.Text }
            .Any(t => !string.IsNullOrWhiteSpace(t)) || _manager.SelectedIndex >= 0;

    private async Task DiscardAsync()
    {
        if (HasInput() &&
            !await DisplayAlertAsync("Discard new user?", "The details you entered will be lost.", "Discard", "Keep editing"))
        {
            return;
        }

        await Navigation.PopAsync();
    }

    private async Task CreateAsync()
    {
        _status.IsVisible = false;

        if (string.IsNullOrWhiteSpace(_code.Text) || string.IsNullOrWhiteSpace(_name.Text) ||
            string.IsNullOrWhiteSpace(_email.Text) || string.IsNullOrWhiteSpace(_password.Text) ||
            string.IsNullOrWhiteSpace(_department.Text))
        {
            ShowError("Please fill in all fields.");
            return;
        }

        if (!_email.Text.Trim().EndsWith("@techwave.com", StringComparison.OrdinalIgnoreCase))
        {
            ShowError("Email must be a @techwave.com address.");
            return;
        }

        int managerId;
        if (_isManager || _managerMode)
        {
            // Managers report to the admin; a manager's new employee reports to that manager.
            managerId = _session.EmployeeId;
        }
        else if (_manager.SelectedIndex < 0)
        {
            ShowError(_managers.Count == 0
                ? "Create a manager first — every employee needs someone to report to."
                : "Please choose who this employee reports to.");
            return;
        }
        else
        {
            managerId = _managers[_manager.SelectedIndex].EmployeeId;
        }

        var request = new CreateUserRequest
        {
            EmployeeCode = _code.Text.Trim(),
            Name = _name.Text.Trim(),
            Email = _email.Text.Trim(),
            Password = _password.Text,
            Department = _department.Text.Trim(),
            JoiningDate = _joiningDate.Date ?? DateTime.Today,
            ManagerId = managerId
        };

        _create.IsEnabled = false;
        var originalText = _create.Text;
        _create.Text = "Creating…";
        try
        {
            var response = _managerMode
                ? await _api.CreateEmployeeByManagerAsync(request)
                : _isManager
                    ? await _api.CreateManagerAsync(request)
                    : await _api.CreateAdminEmployeeAsync(request);

            if (!response.Success)
            {
                ShowError(string.IsNullOrWhiteSpace(response.Message) ? "Could not create the user." : response.Message);
                return;
            }

            // Saved: go back to the table first, then refresh it with the new person.
            var message = _managerMode
                ? $"{request.Name} was added to your team."
                : $"{request.Name} was added as {(_isManager ? "a manager" : "an employee")}.";
            await Navigation.PopAsync();
            try
            {
                await _onCreated(message);
            }
            catch (Exception ex)
            {
                // The user was created; only the table refresh failed. Don't crash.
                CrashLog.Report(ex);
            }

            // Clear confirmation, shown over the refreshed table.
            var what = _isManager ? "Manager" : "Employee";
            if (Shell.Current?.CurrentPage is Page tablePage)
            {
                await tablePage.DisplayAlertAsync($"{what} created successfully",
                    $"{request.Name} can now sign in with {request.Email}.", "OK");
            }
        }
        catch (Exception ex)
        {
            ShowError("Something went wrong. Please try again.");
            CrashLog.Report(ex);
        }
        finally
        {
            _create.IsEnabled = true;
            _create.Text = originalText;
        }
    }
}

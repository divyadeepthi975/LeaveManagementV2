using LeaveManagement.Mobile.Models;

namespace LeaveManagement.Mobile.Views;

/// <summary>Which fields the shared employee update form allows, and how it saves.</summary>
public sealed class EmployeeFormOptions
{
    public string Title { get; init; } = "Edit details";
    public bool CanEditCode { get; init; }
    public bool CanEditManagerId { get; init; }

    /// <summary>False hides the manager row entirely (e.g. when editing a manager, who reports to the admin).</summary>
    public bool ShowManager { get; init; } = true;
    public bool CanEditJoiningDate { get; init; } = true;

    /// <summary>Sends the edited employee to the API.</summary>
    public required Func<EmployeeDto, Task<ApiResult>> SaveAsync { get; init; }

    /// <summary>Runs after a successful save, once the form has closed (e.g. reload the list).</summary>
    public Func<Task>? OnSaved { get; init; }
}

/// <summary>
/// One update form used everywhere an employee's details are edited
/// (Profile, manager's Employees screen, admin's Users screen).
/// Opens as its own page with a back arrow.
/// </summary>
public class EmployeeFormPage : ContentPage
{
    private readonly EmployeeDto _original;
    private readonly EmployeeFormOptions _options;

    private readonly Entry _code;
    private readonly Entry _name;
    private readonly Entry _email;
    private readonly Entry _department;
    private readonly Entry _managerId;
    private readonly DatePicker _joiningDate;
    private readonly Label _status;
    private readonly Button _save;

    /// <summary>Opens the shared update form on top of the current screen.</summary>
    public static Task OpenAsync(EmployeeDto employee, EmployeeFormOptions options) =>
        Shell.Current.Navigation.PushAsync(new EmployeeFormPage(employee, options));

    private EmployeeFormPage(EmployeeDto employee, EmployeeFormOptions options)
    {
        _original = employee;
        _options = options;
        // No nav-bar title: the page shows its own heading, so the title would appear twice.
        Shell.SetTabBarIsVisible(this, false);

        _code = CreateEntry(employee.EmployeeCode, "e.g. EMP001");
        _code.IsEnabled = options.CanEditCode;
        _name = CreateEntry(employee.Name, "Full name");
        _email = CreateEntry(employee.Email, "name@company.com", Keyboard.Email);
        _department = CreateEntry(employee.Department, "e.g. Digital");
        _managerId = CreateEntry(OriginalManagerIdText, "Manager's employee ID", Keyboard.Numeric);
        _joiningDate = new DatePicker
        {
            Date = employee.JoiningDate == default ? DateTime.Today : employee.JoiningDate,
            IsEnabled = options.CanEditJoiningDate,
            FontSize = InputFontSize,
            HeightRequest = InputHeight,
            HorizontalOptions = LayoutOptions.Fill
        };
        _status = new Label { TextColor = Colors.IndianRed, FontSize = 14, IsVisible = false, Margin = new Thickness(0, 8, 0, 0) };

        // Primary action: filled purple. Secondary action: outlined.
        _save = new Button
        {
            Text = "Save changes",
            FontSize = 12,
            HeightRequest = 40,
            Padding = new Thickness(24, 0),
            BackgroundColor = Color.FromArgb("#512BD4"),
            TextColor = Colors.White,
            BorderWidth = 0
        };
        _save.Clicked += async (_, _) => await SaveAsync();

        var discard = new Button
        {
            Text = "Discard",
            FontSize = 12,
            HeightRequest = 40,
            Padding = new Thickness(24, 0),
            BackgroundColor = Colors.Transparent,
            TextColor = Color.FromArgb("#B9AEE8"),
            BorderColor = Color.FromArgb("#7C6BC4"),
            BorderWidth = 1
        };
        discard.Clicked += async (_, _) => await DiscardAsync();

        var form = new VerticalStackLayout { Padding = new Thickness(24, 18), Spacing = 4, HorizontalOptions = LayoutOptions.Start };
        form.Add(new Label { Text = options.Title, FontSize = 24, FontFamily = "OpenSansSemibold" });
        form.Add(new Label
        {
            Text = "Update the details below and select Save changes.",
            FontSize = 14,
            TextColor = Colors.Gray,
            Margin = new Thickness(0, 0, 0, 10)
        });

        AddField(form, "Employee code", _code, options.CanEditCode ? null : "Employee code can't be changed.");
        AddField(form, "Name", _name);
        AddField(form, "Email", _email);
        AddField(form, "Department", _department);

        if (options.CanEditManagerId)
        {
            AddField(form, "Manager ID", _managerId);
        }
        else if (options.ShowManager)
        {
            // Deactivated manager: leave the value empty.
            var manager = employee.NeedsManager ? string.Empty
                : string.IsNullOrWhiteSpace(employee.ManagerName)
                ? (employee.ManagerId?.ToString() ?? "Not assigned")
                : $"{employee.ManagerName} (ID {employee.ManagerId})";
            AddField(form, "Manager", new Label { Text = manager, FontSize = InputFontSize, Margin = new Thickness(0, 3, 0, 0) }
                );
        }

        AddField(form, "Joining date", _joiningDate);
        form.Add(_status);
        form.Add(new HorizontalStackLayout
        {
            Spacing = 12,
            Margin = new Thickness(0, 18, 0, 0),
            Children = { _save, discard }
        });

        // Fields stretch with the window but stay at a comfortable reading width (max 640).
        SizeChanged += (_, _) =>
        {
            if (Width > 0)
            {
                form.WidthRequest = Math.Min(MaxFormWidth, Width);
            }
        };

        Content = new ScrollView { Content = form };
    }

    /// <summary>Starting Manager ID text; empty when the current manager is deactivated.</summary>
    private string OriginalManagerIdText =>
        _original.NeedsManager ? string.Empty : _original.ManagerId?.ToString() ?? string.Empty;

    private const double MaxFormWidth = 620;
    private const double InputHeight = 42;
    private const double InputFontSize = 12;

    private static Entry CreateEntry(string? text, string placeholder, Keyboard? keyboard = null) => new()
    {
        Text = text,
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

    private bool HasChanges()
    {
        static string Norm(string? value) => (value ?? string.Empty).Trim();
        var originalDate = _original.JoiningDate == default ? DateTime.Today : _original.JoiningDate;

        return Norm(_code.Text) != Norm(_original.EmployeeCode)
            || Norm(_name.Text) != Norm(_original.Name)
            || Norm(_email.Text) != Norm(_original.Email)
            || Norm(_department.Text) != Norm(_original.Department)
            || Norm(_managerId.Text) != OriginalManagerIdText
            || (_joiningDate.Date ?? DateTime.Today).Date != originalDate.Date;
    }

    /// <summary>Throws away edits and returns to the previous screen (asks first if anything changed).</summary>
    private async Task DiscardAsync()
    {
        if (HasChanges() &&
            !await DisplayAlertAsync("Discard changes?", "Your edits will be lost.", "Discard", "Keep editing"))
        {
            return;
        }

        await Navigation.PopAsync();
    }

    private void ShowError(string message)
    {
        _status.Text = message;
        _status.IsVisible = true;
    }

    private async Task SaveAsync()
    {
        _status.IsVisible = false;

        if (string.IsNullOrWhiteSpace(_code.Text) || string.IsNullOrWhiteSpace(_name.Text) ||
            string.IsNullOrWhiteSpace(_email.Text) || string.IsNullOrWhiteSpace(_department.Text))
        {
            ShowError("Please fill in employee code, name, email and department.");
            return;
        }

        if (!_email.Text.Contains('@'))
        {
            ShowError("Please enter a valid email address.");
            return;
        }

        var managerId = _original.ManagerId;
        if (_options.CanEditManagerId)
        {
            if (!int.TryParse(_managerId.Text, out var parsed))
            {
                ShowError("Please enter a valid manager ID.");
                return;
            }
            managerId = parsed;
        }

        var edited = new EmployeeDto
        {
            EmployeeId = _original.EmployeeId,
            EmployeeCode = _code.Text.Trim(),
            Name = _name.Text.Trim(),
            Email = _email.Text.Trim(),
            Department = _department.Text.Trim(),
            JoiningDate = _joiningDate.Date ?? DateTime.Today,
            IsActive = _original.IsActive,
            ManagerId = managerId,
            ManagerName = _original.ManagerName,
            Role = _original.Role
        };

        _save.IsEnabled = false;
        _save.Text = "Saving...";
        try
        {
            var result = await _options.SaveAsync(edited);
            if (!result.Success)
            {
                ShowError(string.IsNullOrWhiteSpace(result.Message) ? "Could not save changes." : result.Message);
                return;
            }

            await Navigation.PopAsync();
            if (_options.OnSaved is not null)
            {
                await _options.OnSaved();
            }
        }
        finally
        {
            _save.IsEnabled = true;
            _save.Text = "Save changes";
        }
    }
}

/// <summary>Minimal pencil button used to open the shared update form.</summary>
public static class EditIcon
{
    public static Button Create(Func<Task> onClick, string tooltip = "Edit")
    {
        var button = new Button
        {
            Text = "✎",
            FontSize = 24,
            Padding = 0,
            WidthRequest = 42,
            HeightRequest = 42,
            CornerRadius = 21,
            BorderWidth = 0,
            BackgroundColor = Colors.Transparent,
            TextColor = Color.FromArgb("#7C6BC4"),
            VerticalOptions = LayoutOptions.Center
        };
        ToolTipProperties.SetText(button, tooltip);
        SemanticProperties.SetDescription(button, tooltip);
        button.Clicked += async (_, _) => await onClick();
        return button;
    }
}

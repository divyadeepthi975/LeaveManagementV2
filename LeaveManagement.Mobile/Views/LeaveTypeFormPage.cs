using LeaveManagement.Mobile.Models;
using LeaveManagement.Mobile.Services;

namespace LeaveManagement.Mobile.Views;

/// <summary>
/// Add or edit a leave type (name + maximum days). Opened from the "+" button
/// or a row's pencil on the Leave Types page. Back arrow / Discard return to the table.
/// </summary>
public class LeaveTypeFormPage : ContentPage
{
    private const int MaxNameLength = 20; // matches the database column

    private readonly ApiService _api;
    private readonly LeaveTypeDto? _existing;
    private readonly Func<string, Task> _onSaved;

    private readonly Entry _name;
    private readonly Entry _maxDays;
    private readonly Label _status;
    private readonly Button _save;

    /// <param name="existing">The leave type to edit, or null to add a new one.</param>
    /// <param name="onSaved">Runs after saving (receives a success message).</param>
    public static Task OpenAsync(LeaveTypeDto? existing, Func<string, Task> onSaved) =>
        Shell.Current.Navigation.PushAsync(new LeaveTypeFormPage(existing, onSaved));

    private LeaveTypeFormPage(LeaveTypeDto? existing, Func<string, Task> onSaved)
    {
        _api = App.Services.GetRequiredService<ApiService>();
        _existing = existing;
        _onSaved = onSaved;
        Shell.SetTabBarIsVisible(this, false);

        var isEdit = existing is not null;

        _name = new Entry
        {
            Text = existing?.Leavetypename,
            Placeholder = "e.g. Sick Leave",
            MaxLength = MaxNameLength,
            FontSize = 16,
            HeightRequest = 48
        };
        _maxDays = new Entry
        {
            Text = existing?.Maximumdays.ToString(),
            Placeholder = "e.g. 12",
            Keyboard = Keyboard.Numeric,
            FontSize = 16,
            HeightRequest = 48
        };
        _status = new Label { TextColor = Colors.IndianRed, FontSize = 14, IsVisible = false, Margin = new Thickness(0, 8, 0, 0) };

        _save = new Button
        {
            Text = isEdit ? "Save changes" : "Create leave type",
            FontSize = 15,
            HeightRequest = 44,
            Padding = new Thickness(24, 0),
            BackgroundColor = Color.FromArgb("#512BD4"),
            TextColor = Colors.White,
            BorderWidth = 0
        };
        _save.Clicked += async (_, _) => await SaveAsync();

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

        var form = new VerticalStackLayout
        {
            Padding = new Thickness(24, 18),
            Spacing = 4,
            WidthRequest = 520,
            HorizontalOptions = LayoutOptions.Start
        };
        form.Add(new Label { Text = isEdit ? "Edit leave type" : "Add leave type", FontSize = 24, FontFamily = "OpenSansSemibold" });
        form.Add(new Label
        {
            Text = isEdit
                ? "Change the name or the number of days allowed per year."
                : "Employees can choose active leave types when they apply for leave.",
            FontSize = 14,
            TextColor = Colors.Gray,
            Margin = new Thickness(0, 0, 0, 10)
        });

        AddField(form, "Leave type name", _name, $"Up to {MaxNameLength} characters.");
        AddField(form, "Maximum days", _maxDays, "Number of days an employee can take.");
        form.Add(_status);
        form.Add(new HorizontalStackLayout
        {
            Spacing = 12,
            Margin = new Thickness(0, 18, 0, 0),
            Children = { _save, discard }
        });

        Content = new ScrollView { Content = form };
    }

    private static void AddField(Layout form, string caption, View input, string hint)
    {
        form.Add(new Label { Text = caption, FontSize = 14, FontFamily = "OpenSansSemibold", Margin = new Thickness(0, 12, 0, 2) });
        form.Add(input);
        form.Add(new Label { Text = hint, FontSize = 12, TextColor = Colors.Gray });
    }

    private void ShowError(string message)
    {
        _status.Text = message;
        _status.IsVisible = true;
    }

    private bool HasChanges() =>
        (_name.Text ?? string.Empty).Trim() != (_existing?.Leavetypename ?? string.Empty) ||
        (_maxDays.Text ?? string.Empty).Trim() != (_existing?.Maximumdays.ToString() ?? string.Empty);

    private async Task DiscardAsync()
    {
        if (HasChanges() &&
            !await DisplayAlertAsync("Discard changes?", "Your edits will be lost.", "Discard", "Keep editing"))
        {
            return;
        }

        await Navigation.PopAsync();
    }

    private async Task SaveAsync()
    {
        _status.IsVisible = false;
        var name = (_name.Text ?? string.Empty).Trim();

        if (name.Length == 0)
        {
            ShowError("Please enter a leave type name.");
            return;
        }

        if (!int.TryParse(_maxDays.Text, out var maxDays) || maxDays <= 0)
        {
            ShowError("Maximum days must be a whole number greater than 0.");
            return;
        }

        _save.IsEnabled = false;
        var originalText = _save.Text;
        _save.Text = "Saving…";
        try
        {
            ApiResult response = _existing is null
                ? await _api.CreateLeaveTypeAsync(new CreateLeaveTypeRequest { Leavetypename = name, Maximumdays = maxDays })
                : await _api.UpdateLeaveTypeAsync(new UpdateLeaveTypeRequest
                {
                    Leavetypeid = _existing.Leavetypeid,
                    Leavetypename = name,
                    Maximumdays = maxDays,
                    IsActive = _existing.IsActive
                });

            if (!response.Success)
            {
                ShowError(string.IsNullOrWhiteSpace(response.Message) ? "Could not save the leave type." : response.Message);
                return;
            }

            await Navigation.PopAsync();
            await _onSaved(_existing is null ? $"{name} was added." : $"{name} updated.");
        }
        finally
        {
            _save.IsEnabled = true;
            _save.Text = originalText;
        }
    }
}

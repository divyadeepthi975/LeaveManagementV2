using LeaveManagement.Mobile.Models;
using LeaveManagement.Mobile.Services;

namespace LeaveManagement.Mobile.Views;

/// <summary>
/// Signed-in user changes their own password (current + new + confirm).
/// Opens from Profile; the change takes effect immediately.
/// </summary>
public class ChangePasswordPage : ContentPage
{
    private readonly ApiService _api;
    private readonly Func<Task>? _onChanged;

    private readonly Entry _current;
    private readonly Entry _new;
    private readonly Entry _confirm;
    private readonly Label _status;
    private readonly Button _save;

    private const int MinLength = 6;
    private const double MaxFormWidth = 620;
    private const double InputHeight = 42;
    private const double InputFontSize = 12;

    public static Task OpenAsync(Func<Task>? onChanged = null) =>
        Shell.Current.Navigation.PushAsync(new ChangePasswordPage(onChanged));

    private ChangePasswordPage(Func<Task>? onChanged)
    {
        _api = App.Services.GetRequiredService<ApiService>();
        _onChanged = onChanged;
        Shell.SetTabBarIsVisible(this, false);

        _current = CreatePasswordEntry("Current password");
        _new = CreatePasswordEntry($"At least {MinLength} characters");
        _confirm = CreatePasswordEntry("Re-enter the new password");
        _confirm.ReturnType = ReturnType.Done;
        _confirm.Completed += async (_, _) => await SaveAsync();

        _status = new Label { TextColor = Colors.IndianRed, FontSize = 14, IsVisible = false, Margin = new Thickness(0, 8, 0, 0) };

        var show = new CheckBox { VerticalOptions = LayoutOptions.Center };
        show.CheckedChanged += (_, e) =>
        {
            _current.IsPassword = !e.Value;
            _new.IsPassword = !e.Value;
            _confirm.IsPassword = !e.Value;
        };
        var showRow = new HorizontalStackLayout
        {
            Spacing = 4,
            Margin = new Thickness(0, 8, 0, 0),
            Children = { show, new Label { Text = "Show passwords", FontSize = 13, VerticalOptions = LayoutOptions.Center } }
        };

        _save = new Button
        {
            Text = "Change password",
            FontSize = 12,
            HeightRequest = 40,
            Padding = new Thickness(24, 0),
            BackgroundColor = Color.FromArgb("#512BD4"),
            TextColor = Colors.White,
            BorderWidth = 0
        };
        _save.Clicked += async (_, _) => await SaveAsync();

        var cancel = new Button
        {
            Text = "Cancel",
            FontSize = 12,
            HeightRequest = 40,
            Padding = new Thickness(24, 0),
            BackgroundColor = Colors.Transparent,
            TextColor = Color.FromArgb("#B9AEE8"),
            BorderColor = Color.FromArgb("#7C6BC4"),
            BorderWidth = 1
        };
        cancel.Clicked += async (_, _) => await Navigation.PopAsync();

        var form = new VerticalStackLayout { Padding = new Thickness(24, 18), Spacing = 4, HorizontalOptions = LayoutOptions.Start };
        form.Add(new Label { Text = "Change password", FontSize = 24, FontFamily = "OpenSansSemibold" });
        form.Add(new Label
        {
            Text = "Enter your current password and choose a new one. You will use the new password the next time you sign in.",
            FontSize = 14,
            TextColor = Colors.Gray,
            Margin = new Thickness(0, 0, 0, 10)
        });

        AddField(form, "Current password", _current, "If the administrator reset your password, enter the password they gave you.");
        AddField(form, "New password", _new);
        AddField(form, "Confirm new password", _confirm);
        form.Add(showRow);
        form.Add(_status);
        form.Add(new HorizontalStackLayout
        {
            Spacing = 12,
            Margin = new Thickness(0, 18, 0, 0),
            Children = { _save, cancel }
        });

        SizeChanged += (_, _) =>
        {
            if (Width > 0)
            {
                form.WidthRequest = Math.Min(MaxFormWidth, Width);
            }
        };

        Content = new ScrollView { Content = form };
    }

    private static Entry CreatePasswordEntry(string placeholder) => new()
    {
        Placeholder = placeholder,
        IsPassword = true,
        IsSpellCheckEnabled = false,
        IsTextPredictionEnabled = false,
        ReturnType = ReturnType.Next,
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

    private async Task SaveAsync()
    {
        if (!_save.IsEnabled)
        {
            return;
        }

        _status.IsVisible = false;

        var current = _current.Text ?? string.Empty;
        var next = _new.Text ?? string.Empty;
        var confirm = _confirm.Text ?? string.Empty;

        if (current.Length == 0 || next.Length == 0 || confirm.Length == 0)
        {
            ShowError("Please fill in all three fields.");
            return;
        }

        if (next.Length < MinLength)
        {
            ShowError($"The new password must be at least {MinLength} characters.");
            return;
        }

        if (next != confirm)
        {
            ShowError("The new password and confirmation do not match.");
            return;
        }

        if (next == current)
        {
            ShowError("The new password must be different from the current password.");
            return;
        }

        _save.IsEnabled = false;
        _save.Text = "Saving...";
        try
        {
            var result = await _api.ChangePasswordAsync(new ChangePasswordRequest
            {
                CurrentPassword = current,
                NewPassword = next,
                ConfirmPassword = confirm
            });

            if (!result.Success)
            {
                ShowError(string.IsNullOrWhiteSpace(result.Message) ? "Could not change the password." : result.Message);
                return;
            }

            await Navigation.PopAsync();
            if (_onChanged is not null)
            {
                await _onChanged();
            }
        }
        finally
        {
            _save.IsEnabled = true;
            _save.Text = "Change password";
        }
    }
}

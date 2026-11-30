using System.Security.Cryptography;
using LeaveManagement.Mobile.Models;
using LeaveManagement.Mobile.Services;

namespace LeaveManagement.Mobile.Views;

/// <summary>
/// Admin sets a new password for a user who sent a forgot-password request.
/// The password is shown in plain text because the admin hands it to the user.
/// </summary>
public class SetPasswordPage : ContentPage
{
    private readonly ApiService _api;
    private readonly PasswordRequestDto _request;
    private readonly Func<string, Task>? _onDone;

    private readonly Entry _password;
    private readonly Label _status;
    private readonly Button _save;

    private const int MinLength = 6;
    private const double MaxFormWidth = 620;

    public static Task OpenAsync(PasswordRequestDto request, Func<string, Task>? onDone = null) =>
        Shell.Current.Navigation.PushAsync(new SetPasswordPage(request, onDone));

    private SetPasswordPage(PasswordRequestDto request, Func<string, Task>? onDone)
    {
        _api = App.Services.GetRequiredService<ApiService>();
        _request = request;
        _onDone = onDone;
        Shell.SetTabBarIsVisible(this, false);

        _password = new Entry
        {
            Placeholder = $"At least {MinLength} characters",
            IsSpellCheckEnabled = false,
            IsTextPredictionEnabled = false,
            ReturnType = ReturnType.Done,
            FontSize = 12,
            HeightRequest = 42,
            HorizontalOptions = LayoutOptions.Fill
        };
        _password.Completed += async (_, _) => await SaveAsync();

        var generate = new Button
        {
            Text = "Generate",
            FontSize = 12,
            HeightRequest = 42,
            Padding = new Thickness(16, 0),
            BackgroundColor = Colors.Transparent,
            TextColor = Color.FromArgb("#B9AEE8"),
            BorderColor = Color.FromArgb("#7C6BC4"),
            BorderWidth = 1
        };
        ToolTipProperties.SetText(generate, "Create a random password");
        generate.Clicked += (_, _) => _password.Text = GeneratePassword();

        var passwordRow = new Grid
        {
            ColumnSpacing = 10,
            ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) }
        };
        passwordRow.Add(_password, 0);
        passwordRow.Add(generate, 1);

        _status = new Label { TextColor = Colors.IndianRed, FontSize = 14, IsVisible = false, Margin = new Thickness(0, 8, 0, 0) };

        _save = new Button
        {
            Text = "Set password",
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
        form.Add(new Label { Text = "Set new password", FontSize = 24, FontFamily = "OpenSansSemibold" });
        form.Add(new Label
        {
            Text = $"For {request.Name} ({request.Email}). After saving, share the new password with them directly.",
            FontSize = 14,
            TextColor = Colors.Gray,
            Margin = new Thickness(0, 0, 0, 10)
        });
        form.Add(new Label { Text = "New password", FontSize = 14, FontFamily = "OpenSansSemibold", Margin = new Thickness(0, 12, 0, 2) });
        form.Add(passwordRow);
        form.Add(new Label
        {
            Text = "They can change it themselves from Profile after signing in.",
            FontSize = 12,
            TextColor = Colors.Gray
        });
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

    /// <summary>10 characters, letters and digits, without look-alikes (0/O, 1/l/I).</summary>
    private static string GeneratePassword()
    {
        const string letters = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghjkmnpqrstuvwxyz";
        const string digits = "23456789";
        const string all = letters + digits;

        var chars = new char[10];
        chars[0] = letters[RandomNumberGenerator.GetInt32(letters.Length)];
        chars[1] = digits[RandomNumberGenerator.GetInt32(digits.Length)];
        for (var i = 2; i < chars.Length; i++)
        {
            chars[i] = all[RandomNumberGenerator.GetInt32(all.Length)];
        }

        // Shuffle so the letter and digit are not always first.
        for (var i = chars.Length - 1; i > 0; i--)
        {
            var j = RandomNumberGenerator.GetInt32(i + 1);
            (chars[i], chars[j]) = (chars[j], chars[i]);
        }

        return new string(chars);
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
        var password = _password.Text ?? string.Empty;

        if (password.Length < MinLength)
        {
            ShowError($"The password must be at least {MinLength} characters.");
            return;
        }

        // Spaces at the ends are easy to miss when reading the password out to someone.
        if (password != password.Trim())
        {
            ShowError("The password can't start or end with a space.");
            return;
        }

        _save.IsEnabled = false;
        _save.Text = "Saving...";
        try
        {
            var result = await _api.SetPasswordForRequestAsync(_request.Id, password);
            if (!result.Success)
            {
                ShowError(string.IsNullOrWhiteSpace(result.Message) ? "Could not set the password." : result.Message);
                return;
            }

            await Navigation.PopAsync();
            if (_onDone is not null)
            {
                await _onDone($"New password set for {_request.Name}. Share it with them directly.");
            }
        }
        finally
        {
            _save.IsEnabled = true;
            _save.Text = "Set password";
        }
    }
}

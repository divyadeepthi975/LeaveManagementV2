using LeaveManagement.Mobile.ViewModels;

namespace LeaveManagement.Mobile.Views;

public partial class LoginPage : ContentPage
{
    private readonly LoginViewModel _viewModel;

    public LoginPage(LoginViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = _viewModel = viewModel;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _viewModel.TryRestoreSessionAsync();
    }

    /// <summary>Shows or hides the typed password.</summary>
    private void OnTogglePasswordTapped(object? sender, TappedEventArgs e)
    {
        var show = PasswordEntry.IsPassword;
        PasswordEntry.IsPassword = !show;
        PasswordSlash.IsVisible = show;

        var tip = show ? "Hide password" : "Show password";
        ToolTipProperties.SetText(PasswordToggle, tip);
        SemanticProperties.SetDescription(PasswordToggle, tip);
    }

    private async void OnForgotPasswordTapped(object? sender, TappedEventArgs e)
    {
        if (_viewModel.IsBusy)
            return;

        var email = _viewModel.Username.Trim();
        if (string.IsNullOrWhiteSpace(email) || !email.Contains('@'))
        {
            _viewModel.ShowError("Enter your email address above, then select Forgot password.");
            return;
        }

        var confirmed = await DisplayAlertAsync(
            "Reset your password?",
            $"A request will be sent to the administrator to set a new password for {email}. " +
            "The administrator will share the new password with you directly.",
            "Send request",
            "Cancel");

        if (confirmed)
            await _viewModel.RequestPasswordResetAsync();
    }
}
namespace LeaveManagement.Mobile.Views;

/// <summary>A page that can reload its data when the nav-bar refresh button is pressed.</summary>
public interface IRefreshable
{
    Task RefreshAsync();
}

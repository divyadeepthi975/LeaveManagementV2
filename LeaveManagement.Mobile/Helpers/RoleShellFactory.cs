using LeaveManagement.Mobile.Services;
using LeaveManagement.Mobile.Views;
using Microsoft.Maui.Controls.Shapes;

namespace LeaveManagement.Mobile.Helpers;

public static class RoleShellFactory
{
    private const string ProfileRoute = "profile";
    private static bool _profileRouteRegistered;

    private static string GetLetter()
    {
        var session = App.Services.GetRequiredService<SessionService>();
        return string.IsNullOrWhiteSpace(session.Username)
            ? "?"
            : session.Username.Trim()[..1].ToUpperInvariant();
    }

    /// <summary>Switches to another tab by its title (e.g. "Users", "My Leaves").</summary>
    public static void GoToTab(string title)
    {
        var tabBar = Shell.Current?.CurrentItem;
        var target = tabBar?.Items.FirstOrDefault(s => s.Title == title || s.CurrentItem?.Title == title);
        if (tabBar is not null && target is not null)
        {
            tabBar.CurrentItem = target;
        }
    }

    /// <summary>Reloads whichever tab page the user is currently looking at.</summary>
    private static Task RefreshCurrentPageAsync() =>
        Shell.Current?.CurrentPage is IRefreshable page ? page.RefreshAsync() : Task.CompletedTask;

    // Non-Windows: minimal round avatar (first letter) overlaid at the page's top-right corner.
    private static Border CreateAvatar()
    {
        var letter = GetLetter();

        var avatar = new Border
        {
            WidthRequest = 28,
            HeightRequest = 28,
            Padding = 0,
            VerticalOptions = LayoutOptions.Center,
            BackgroundColor = Color.FromArgb("#2A2140"),
            Stroke = Color.FromArgb("#7C6BC4"),
            StrokeThickness = 1,
            StrokeShape = new RoundRectangle { CornerRadius = 14 },
            Content = new Label
            {
                Text = letter,
                TextColor = Color.FromArgb("#B9AEE8"),
                FontSize = 13,
                HorizontalOptions = LayoutOptions.Center,
                VerticalOptions = LayoutOptions.Center
            }
        };
        ToolTipProperties.SetText(avatar, "Profile");
        SemanticProperties.SetDescription(avatar, "Profile");

        var tap = new TapGestureRecognizer();
        tap.Tapped += async (_, _) => await Shell.Current.GoToAsync(ProfileRoute);
        avatar.GestureRecognizers.Add(tap);
        return avatar;
    }

    public static Shell Create(string role)
    {
        // Profile is no longer a tab: it opens from the top-right button on every screen
        // and is pushed on top, so the back arrow returns to where the user left off.
        if (!_profileRouteRegistered)
        {
            Routing.RegisterRoute(ProfileRoute, typeof(ProfilePage));
            _profileRouteRegistered = true;
        }

        var tabs = role.ToLowerInvariant() switch
        {
            "admin" => new[] { "Home", "Users", "Leave Types", "Password Requests" },
            "manager" => new[] { "Home", "Employees", "Leave Requests", "Leave Types" },
            _ => new[] { "Home", "Leave Balance", "Apply Leave", "My Leaves", "My Team" }
        };

        var tabBar = new TabBar();
        foreach (var title in tabs)
        {
            var content = title switch
            {
                "Leave Types" => (Page)new LeaveTypesPage(),
                "Leave Balance" => new LeaveBalancePage(),
                // Employees get their own Home (manager + their leave); managers/admins get the stats dashboard.
                "Home" => role.Equals("Employee", StringComparison.OrdinalIgnoreCase) ? new EmployeeHomePage() : new DashboardPage(),
                "Apply Leave" => new ApplyLeavePage(),
                "My Leaves" => new MyLeavesPage(),
                "My Team" => new MyTeamPage(),
                "Leave Requests" => new ApprovalsPage(),
                "Employees" => new EmployeesPage(),
                "Users" => new UsersPage(),
                "Leaves" => new LeavesPage(),
                "Password Requests" => new PasswordRequestsPage(),
                _ => new ContentPage { Title = title, Content = new Label { Text = "Screen not available." } }
            };

#if !WINDOWS
            // Phones: overlay the avatar at the page's top-right (no extra row, so no gap).
            if (content is ContentPage page && page.Content is not null)
            {
                var original = page.Content;
                page.Content = null;
                var layout = new Grid();
                layout.Add(original);
                // Refresh button followed by the profile avatar, top-right, lined up with the heading.
                var refresh = new Views.Controls.RefreshIconButton { WidthRequest = 28, HeightRequest = 28, CornerRadius = 6 };
                refresh.Clicked += async (_, _) => await RefreshCurrentPageAsync();
                layout.Add(new HorizontalStackLayout
                {
                    Spacing = 10,
                    Margin = new Thickness(0, 18, 18, 0),
                    HorizontalOptions = LayoutOptions.End,
                    VerticalOptions = LayoutOptions.Start,
                    Children = { refresh, CreateAvatar() }
                });
                page.Content = layout;
                Shell.SetNavBarIsVisible(page, false);
            }
#else
            // Windows: the avatar lives in the top tab row instead (see TopNavProfileButton).
            Shell.SetNavBarIsVisible(content, false);
#endif

            tabBar.Items.Add(new ShellContent
            {
                Title = title,
                Content = content
            });
        }

        var shell = new Shell { FlyoutBehavior = FlyoutBehavior.Disabled };
        shell.Items.Add(tabBar);
#if WINDOWS
        TopNavProfileButton.Attach(shell, GetLetter(), RefreshCurrentPageAsync, () => Shell.Current.GoToAsync(ProfileRoute));
#endif
        return shell;
    }
}

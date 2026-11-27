using LeaveManagement.Mobile.Models;
using LeaveManagement.Mobile.Services;
using static LeaveManagement.Mobile.Views.Controls.TableUi;

namespace LeaveManagement.Mobile.Views;

public partial class UsersPage : ContentPage, IRefreshable
{
    private readonly SessionService _session;
    private readonly ApiService _api;
    private readonly Controls.SearchFilterBar _filterBar =
        new("Search users…", "Search by name, code, email or department", 320);
    private Action? _fill;
    private bool _hasLoaded;

    public UsersPage()
    {
        InitializeComponent();
        _session = App.Services.GetRequiredService<SessionService>();
        _api = App.Services.GetRequiredService<ApiService>();
        _filterBar.Changed += (_, _) => _fill?.Invoke();
        _filterBar.PlaceAbove(UsersContent); // placed once; reloads only rebuild the table
        _filterBar.EnableDateFilter("Joined any time", includeFuture: false, tooltip: "Filter by joining date");
        StatusLabel.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(Label.Text))
            {
                StatusLabel.IsVisible = !string.IsNullOrWhiteSpace(StatusLabel.Text);
            }
        };
    }

    /// <summary>Set by the admin Home cards: the filter to show when this tab opens, e.g. ("role", "Manager").</summary>
    public static (string Key, string Value)? RequestedFilter { get; set; }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        var requested = RequestedFilter;
        RequestedFilter = null;

        // Coming from a Home card: reload so the table matches the card's (fresh) number.
        if (!_hasLoaded || requested is not null)
        {
            _hasLoaded = true;
            await LoadAsync();
        }

        if (requested is { } filter)
        {
            _filterBar.Reset(); // start clean so only the card's filter applies
            _filterBar.Select(filter.Key, filter.Value);
        }
    }

    /// <summary>Called by the refresh button in the top nav bar.</summary>
    public Task RefreshAsync() => LoadAsync();


    private async Task LoadAsync()
    {
        StatusLabel.Text = "Loading users...";
        UsersContent.Clear();

        if (!_session.Role.Equals("Admin", StringComparison.OrdinalIgnoreCase))
        {
            StatusLabel.Text = "Users screen is available for Admin only.";
            return;
        }

        var result = await _api.GetAllUsersAsync();
        if (!result.Success || result.Value is null)
        {
            StatusLabel.Text = result.Message;
            return;
        }

        StatusLabel.Text = string.Empty;
        RenderUsersList(result.Value);
    }

    // ---------------- All users: table ----------------

    // Column widths shared by the header and every row so the columns line up.
    private static readonly (string Header, double Width)[] UserColumns =
    {
        ("ID", 50), ("Code", 90), ("Name", 160), ("Email", 230), ("Department", 120),
        ("Role", 100), ("Manager", 140), ("Status", 100), ("Edit", 60), ("Action", 120)
    };

    private static Grid CreateTableGrid()
    {
        var grid = new Grid { ColumnSpacing = 0, MinimumHeightRequest = 48 };
        foreach (var column in UserColumns)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition(column.Width));
        }
        return grid;
    }

    private void RenderUsersList(List<EmployeeDto> users)
    {
        var tableWidth = UserColumns.Sum(c => c.Width) + 2; // + border

        // "+" opens the Add user form.
        var add = AddButton("Add employee or manager");
        add.Clicked += async (_, _) => await CreateUserPage.OpenAsync(users, async message =>
        {
            await LoadAsync();
            StatusLabel.Text = message;
        });

        // Shared search + filter bar, same width as the table.
        _users = users;
        _filterBar.SetFilters(
            new Controls.FilterSpec("role", "All roles", new[] { "Admin", "Manager", "Employee" }, Sort: false),
            new Controls.FilterSpec("status", "All statuses", new[] { "Active", "Inactive" }, Sort: false),
            new Controls.FilterSpec("department", "All departments", users.Select(u => u.Department)),
            // "Yet to be assigned" first so the admin can find employees waiting for a manager quickly.
            new Controls.FilterSpec("manager", "All managers",
                new[] { YetToBeAssigned }.Concat(users.Where(u => !u.NeedsManager && !string.IsNullOrWhiteSpace(u.ManagerName))
                    .Select(u => u.ManagerName!).Distinct().OrderBy(n => n)),
                Sort: false));
        var waiting = users.Count(u => u.IsActive && u.NeedsManager);
        _filterBar.WidthRequest = tableWidth;

        var table = new VerticalStackLayout { Spacing = 0 };
        var count = new Label { FontSize = 13, TextColor = Colors.Gray };

        void Fill()
        {
            table.Clear();

            // Header row
            var header = CreateTableGrid();
            header.BackgroundColor = Color.FromArgb("#2A2140");
            for (var i = 0; i < UserColumns.Length; i++)
            {
                header.Add(Cell(UserColumns[i].Header, header: true), i);
            }
            table.Add(header);

            var visible = users
                .Where(u => _filterBar.MatchesSearch(u.Name, u.EmployeeCode, u.Email, u.Department))
                .Where(u => _filterBar.Matches("role", u.Role))
                .Where(u => _filterBar.Matches("status", u.IsActive ? "Active" : "Inactive"))
                .Where(u => _filterBar.Matches("department", u.Department))
                .Where(u => _filterBar.MatchesDates(u.JoiningDate))
                .Where(u => _filterBar.Matches("manager", ManagerText(u)))
                .OrderBy(u => u.Role.Equals("Admin", StringComparison.OrdinalIgnoreCase) ? 0 : 1)
                .ThenBy(u => u.Name)
                .ToList();

            count.Text = (visible.Count == users.Count
                ? $"{users.Count} users"
                : $"Showing {visible.Count} of {users.Count} users")
                + (waiting > 0 ? $"  ·  {waiting} waiting for a manager" : string.Empty);

            for (var r = 0; r < visible.Count; r++)
            {
                table.Add(CreateUserRow(visible[r], striped: r % 2 == 1));
            }

            if (visible.Count == 0)
            {
                table.Add(new Label { Text = "No users match your search or filters.", TextColor = Colors.Gray, Padding = new Thickness(10, 14) });
            }
        }

        _fill = Fill;
        Fill();

        // Above the table: user count on the left, "+" at the table's top-right corner.
        var tableHeader = new Grid
        {
            WidthRequest = tableWidth,
            HorizontalOptions = LayoutOptions.Start,
            Margin = new Thickness(0, 0, 0, 8),
            ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) }
        };
        count.VerticalOptions = LayoutOptions.Center;
        tableHeader.Add(count, 0);
        tableHeader.Add(add, 1);

        // Scrolls sideways on narrow windows instead of squashing the columns.
        UsersContent.Add(new ScrollView
        {
            Orientation = ScrollOrientation.Horizontal,
            Content = new VerticalStackLayout
            {
                HorizontalOptions = LayoutOptions.Start,
                Children = { tableHeader, TableFrame(table, tableWidth) }
            }
        });
    }

    private View CreateUserRow(EmployeeDto user, bool striped)
    {
        var row = CreateTableGrid();
        row.BackgroundColor = striped ? Color.FromArgb("#252525") : Color.FromArgb("#1F1F1F");

        var isAdmin = user.Role.Equals("Admin", StringComparison.OrdinalIgnoreCase);
        var isSelf = user.EmployeeId == _session.EmployeeId;
        row.Add(Cell(user.EmployeeId.ToString()), 0);
        row.Add(Cell(user.EmployeeCode), 1);
        row.Add(Cell(user.Name), 2);
        row.Add(Cell(user.Email), 3);
        row.Add(Cell(user.Department), 4);
        row.Add(Badge(user.Role, user.Role.ToLowerInvariant() switch
        {
            "admin" => "#E57373",
            "manager" => "#7C6BEA",
            _ => "#4F8EF7"
        }), 5);
        // Active employee without an active manager: amber "Yet to be assigned" that opens the manager picker.
        row.Add(user.IsActive && user.NeedsManager ? AssignManagerButton(user) : Cell(ManagerText(user)), 6);
        row.Add(user.IsActive ? Badge("Active", "#34C38F") : Badge("Inactive", "#8A8F98"), 7);

        // Admin accounts can't be edited or deactivated from here.
        if (isAdmin || isSelf)
        {
            row.Add(Cell("—"), 8);
            row.Add(Cell("—"), 9);
            return row;
        }

        var edit = EditIcon.Create(() => OpenEditFormAsync(user), $"Edit {user.Name}");
        edit.HorizontalOptions = LayoutOptions.Start;
        edit.Margin = new Thickness(6, 0, 0, 0);
        row.Add(edit, 8);

        var actionHex = user.IsActive ? "#E57373" : "#34C38F";
        var toggle = new Button
        {
            Text = user.IsActive ? "Deactivate" : "Activate",
            FontSize = 12,
            HeightRequest = 30,
            Padding = new Thickness(10, 0),
            Margin = new Thickness(10, 0),
            HorizontalOptions = LayoutOptions.Start,
            VerticalOptions = LayoutOptions.Center,
            BackgroundColor = Colors.Transparent,
            TextColor = Color.FromArgb(actionHex),
            BorderColor = Color.FromArgb(actionHex),
            BorderWidth = 1
        };
        ToolTipProperties.SetText(toggle, user.IsActive ? $"Deactivate {user.Name}" : $"Activate {user.Name}");
        toggle.Clicked += async (_, _) => await ConfirmAndChangeStatusAsync(user);
        row.Add(toggle, 9);

        return row;
    }

    /// <summary>Opens the shared update form for a manager or employee.</summary>
    private Task OpenEditFormAsync(EmployeeDto user)
    {
        var isManager = user.Role.Equals("Manager", StringComparison.OrdinalIgnoreCase);
        return EmployeeFormPage.OpenAsync(user, new EmployeeFormOptions
        {
            Title = isManager ? "Edit manager" : "Edit employee",
            CanEditCode = true,
            // Managers report directly to the admin, so only employees need a manager assigned.
            CanEditManagerId = !isManager,
            ShowManager = !isManager,
            SaveAsync = async edited => await _api.UpdateAdminEmployeeAsync(edited.EmployeeId, edited),
            OnSaved = async () =>
            {
                await LoadAsync();
                StatusLabel.Text = $"{user.Name} updated.";
            }
        });
    }

    private const string YetToBeAssigned = "Yet to be assigned";
    private List<EmployeeDto> _users = new();

    private static string ManagerText(EmployeeDto user) =>
        user.NeedsManager ? YetToBeAssigned
        : string.IsNullOrWhiteSpace(user.ManagerName) ? "—"
        : user.ManagerName;

    /// <summary>Badge-style button in the Manager column; tapping it lets the admin pick a new manager.</summary>
    private View AssignManagerButton(EmployeeDto user)
    {
        var amber = Color.FromArgb("#F5A524");
        var button = new Button
        {
            Text = YetToBeAssigned,
            FontSize = 11,
            HeightRequest = 26,
            Padding = new Thickness(8, 0),
            Margin = new Thickness(6, 0),
            CornerRadius = 10,
            HorizontalOptions = LayoutOptions.Start,
            VerticalOptions = LayoutOptions.Center,
            BackgroundColor = amber.WithAlpha(0.15f),
            TextColor = amber,
            BorderColor = amber.WithAlpha(0.6f),
            BorderWidth = 1
        };
        ToolTipProperties.SetText(button, $"Assign a manager to {user.Name}");
        button.Clicked += async (_, _) => await AssignManagerAsync(user);
        return button;
    }

    private async Task AssignManagerAsync(EmployeeDto user)
    {
        var managers = _users
            .Where(u => u.IsActive && u.Role.Equals("Manager", StringComparison.OrdinalIgnoreCase))
            .OrderBy(u => u.Name)
            .ToList();
        if (managers.Count == 0)
        {
            await DisplayAlertAsync("No active managers",
                "There is no active manager to assign yet. Add or activate a manager first.", "OK");
            return;
        }

        var options = managers.Select(m => $"{m.Name}  ·  {m.Department}").ToArray();
        var choice = await DisplayActionSheetAsync($"Assign a manager to {user.Name}", "Cancel", null, options);
        var index = Array.IndexOf(options, choice);
        if (index < 0)
        {
            return; // cancelled
        }

        var manager = managers[index];
        var updated = new EmployeeDto
        {
            EmployeeId = user.EmployeeId,
            EmployeeCode = user.EmployeeCode,
            Name = user.Name,
            Email = user.Email,
            Department = user.Department,
            JoiningDate = user.JoiningDate,
            IsActive = user.IsActive,
            ManagerId = manager.EmployeeId,
            ManagerName = manager.Name,
            Role = user.Role
        };

        var result = await _api.UpdateAdminEmployeeAsync(user.EmployeeId, updated);
        if (!result.Success)
        {
            StatusLabel.Text = string.IsNullOrWhiteSpace(result.Message) ? "Couldn't assign the manager." : result.Message;
            return;
        }

        await LoadAsync();
        StatusLabel.Text = $"{user.Name} now reports to {manager.Name}.";
    }

    private async Task ConfirmAndChangeStatusAsync(EmployeeDto user)
    {
        // Deactivating a manager leaves their team waiting for a new one; say so before confirming.
        var team = user.Role.Equals("Manager", StringComparison.OrdinalIgnoreCase)
            ? _users.Count(u => u.IsActive && u.ManagerId == user.EmployeeId &&
                                u.Role.Equals("Employee", StringComparison.OrdinalIgnoreCase))
            : 0;
        var message = team > 0
            ? $"They won't be able to sign in until they are activated again.\n\n" +
              $"Their {team} employee{(team == 1 ? "" : "s")} will show as \"{YetToBeAssigned}\" until you assign a new manager. " +
              $"Activating {user.Name} again later won't move them back automatically."
            : "They won't be able to sign in until they are activated again.";

        if (user.IsActive &&
            !await DisplayAlertAsync($"Deactivate {user.Name}?", message, "Deactivate", "Cancel"))
        {
            return;
        }

        await ChangeStatusAsync(user.EmployeeId, !user.IsActive);
    }

    private async Task ChangeStatusAsync(int userId, bool isActive)
    {
        var response = await _api.ChangeUserStatusAsync(userId, isActive);
        if (!response.Success)
        {
            StatusLabel.Text = response.Message;
            return;
        }

        await LoadAsync();
        StatusLabel.Text = isActive ? "User activated." : "User deactivated.";
    }
}

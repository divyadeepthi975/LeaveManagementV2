using LeaveManagement.Mobile.Models;
using LeaveManagement.Mobile.Services;
using static LeaveManagement.Mobile.Views.Controls.TableUi;

namespace LeaveManagement.Mobile.Views;

public partial class UsersPage : ContentPage, IRefreshable
{
    private readonly SessionService _session;
    private readonly ApiService _api;
    private string _search = string.Empty;
    private string _roleFilter = "All";
    private string _statusFilter = "All";
    private string _departmentFilter = "All";
    private bool _hasLoaded;

    public UsersPage()
    {
        InitializeComponent();
        _session = App.Services.GetRequiredService<SessionService>();
        _api = App.Services.GetRequiredService<ApiService>();
        StatusLabel.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(Label.Text))
            {
                StatusLabel.IsVisible = !string.IsNullOrWhiteSpace(StatusLabel.Text);
            }
        };
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (!_hasLoaded)
        {
            _hasLoaded = true;
            await LoadAsync();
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

        // Search box: magnifier icon + borderless entry in one rounded box.
        var search = new Entry
        {
            Placeholder = "Search users…",
            Text = _search,
            FontSize = 14,
            BackgroundColor = Colors.Transparent,
            VerticalOptions = LayoutOptions.Center
        };
        var searchBox = ToolbarBox(Icon("\uE721", "🔍"), search);
        searchBox.WidthRequest = 320;
        ToolTipProperties.SetText(searchBox, "Search by name, code, email or department");

        // "+" opens the Add user form.
        var add = new Button
        {
            Text = "+",
            FontSize = 22,
            WidthRequest = 40,
            HeightRequest = 40,
            CornerRadius = 20,
            Padding = 0,
            BorderWidth = 0,
            BackgroundColor = Color.FromArgb("#512BD4"),
            TextColor = Colors.White,
            VerticalOptions = LayoutOptions.Center
        };
        ToolTipProperties.SetText(add, "Add employee or manager");
        SemanticProperties.SetDescription(add, "Add employee or manager");
        add.Clicked += async (_, _) => await CreateUserPage.OpenAsync(users, async message =>
        {
            await LoadAsync();
            StatusLabel.Text = message;
        });

        // ---- Filters: role, status, department (first option means "all") ----
        var departments = users.Select(u => u.Department)
            .Where(d => !string.IsNullOrWhiteSpace(d))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(d => d)
            .ToList();

        var roleFilter = CreateFilter(new[] { "All roles", "Admin", "Manager", "Employee" }, _roleFilter);
        var statusFilter = CreateFilter(new[] { "All statuses", "Active", "Inactive" }, _statusFilter);
        var departmentFilter = CreateFilter(new[] { "All departments" }.Concat(departments).ToList(), _departmentFilter);
        var clear = new Button
        {
            Text = "Clear",
            FontSize = 13,
            HeightRequest = ToolbarHeight,
            Padding = new Thickness(12, 0),
            BackgroundColor = Colors.Transparent,
            TextColor = Color.FromArgb("#B9AEE8"),
            BorderWidth = 0,
            VerticalOptions = LayoutOptions.Center
        };
        ToolTipProperties.SetText(clear, "Clear search and filters");

        // Funnel icon marks the filter group.
        var filterIcon = Icon("\uE71C", "⏷");
        ToolTipProperties.SetText(filterIcon, "Filters");

        var filters = new HorizontalStackLayout
        {
            Spacing = 10,
            VerticalOptions = LayoutOptions.Center,
            Children = { filterIcon, roleFilter, statusFilter, departmentFilter, clear }
        };

        // One row, same width as the table: search on the left, filters on the right.
        var toolbar = new Grid
        {
            WidthRequest = tableWidth,
            ColumnSpacing = 16,
            Margin = new Thickness(0, 4, 0, 4),
            HorizontalOptions = LayoutOptions.Start,
            ColumnDefinitions = { new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star) }
        };
        toolbar.Add(searchBox, 0);
        filters.HorizontalOptions = LayoutOptions.End;
        toolbar.Add(filters, 1);
        UsersContent.Add(new ScrollView { Orientation = ScrollOrientation.Horizontal, Content = toolbar });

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

            var term = _search.Trim();
            var visible = users
                .Where(u => term.Length == 0 ||
                            u.Name.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                            u.EmployeeCode.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                            u.Email.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                            u.Department.Contains(term, StringComparison.OrdinalIgnoreCase))
                .Where(u => _roleFilter == AllOption || u.Role.Equals(_roleFilter, StringComparison.OrdinalIgnoreCase))
                .Where(u => _statusFilter == AllOption || u.IsActive == (_statusFilter == "Active"))
                .Where(u => _departmentFilter == AllOption || u.Department.Equals(_departmentFilter, StringComparison.OrdinalIgnoreCase))
                .OrderBy(u => u.Role.Equals("Admin", StringComparison.OrdinalIgnoreCase) ? 0 : 1)
                .ThenBy(u => u.Name)
                .ToList();

            count.Text = visible.Count == users.Count
                ? $"{users.Count} users"
                : $"Showing {visible.Count} of {users.Count} users";

            for (var r = 0; r < visible.Count; r++)
            {
                table.Add(CreateUserRow(visible[r], striped: r % 2 == 1));
            }

            if (visible.Count == 0)
            {
                table.Add(new Label { Text = "No users match your search or filters.", TextColor = Colors.Gray, Padding = new Thickness(10, 14) });
            }

            clear.IsVisible = _roleFilter != AllOption || _statusFilter != AllOption ||
                              _departmentFilter != AllOption || _search.Length > 0;
        }

        search.TextChanged += (_, e) =>
        {
            _search = e.NewTextValue ?? string.Empty;
            Fill();
        };
        roleFilter.SelectedIndexChanged += (_, _) => { _roleFilter = FilterValue(roleFilter); Fill(); };
        statusFilter.SelectedIndexChanged += (_, _) => { _statusFilter = FilterValue(statusFilter); Fill(); };
        departmentFilter.SelectedIndexChanged += (_, _) => { _departmentFilter = FilterValue(departmentFilter); Fill(); };
        clear.Clicked += (_, _) =>
        {
            _roleFilter = _statusFilter = _departmentFilter = AllOption;
            _search = string.Empty;
            search.Text = string.Empty;
            roleFilter.SelectedIndex = statusFilter.SelectedIndex = departmentFilter.SelectedIndex = 0;
            Fill();
        };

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
                Children =
                {
                    tableHeader,
                    new Border
                    {
                        WidthRequest = tableWidth,
                        HorizontalOptions = LayoutOptions.Start,
                        Stroke = Color.FromArgb("#333333"),
                        StrokeThickness = 1,
                        StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 10 },
                        Content = table
                    }
                }
            }
        });
    }

    private View CreateUserRow(EmployeeDto user, bool striped)
    {
        var row = CreateTableGrid();
        row.BackgroundColor = striped ? Color.FromArgb("#252525") : Color.FromArgb("#1F1F1F");

        var isAdmin = user.Role.Equals("Admin", StringComparison.OrdinalIgnoreCase);
        var isSelf = user.EmployeeId == _session.EmployeeId;
        var manager = string.IsNullOrWhiteSpace(user.ManagerName) ? "—" : user.ManagerName;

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
        row.Add(Cell(manager), 6);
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

    private async Task ConfirmAndChangeStatusAsync(EmployeeDto user)
    {
        if (user.IsActive &&
            !await DisplayAlertAsync($"Deactivate {user.Name}?",
                "They won't be able to sign in until they are activated again.", "Deactivate", "Cancel"))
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

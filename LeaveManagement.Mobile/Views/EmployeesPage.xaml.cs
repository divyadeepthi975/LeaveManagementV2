using LeaveManagement.Mobile.Models;
using LeaveManagement.Mobile.Services;
using LeaveManagement.Mobile.Views.Controls;
using static LeaveManagement.Mobile.Views.Controls.TableUi;

namespace LeaveManagement.Mobile.Views;

/// <summary>
/// Manager's team as a table (same look as the admin Users page):
/// search + filters, "+" to add an employee, pencil to edit, Activate/Deactivate per row.
/// </summary>
public partial class EmployeesPage : ContentPage, IRefreshable
{
    private readonly ApiService _api;
    private readonly SearchFilterBar _filterBar =
        new("Search employees…", "Search by name, code, email or department", 320);
    private Action? _fill;
    private bool _hasLoaded;

    private static readonly (string Header, double Width)[] Columns =
    {
        ("ID", 50), ("Code", 90), ("Name", 170), ("Email", 240), ("Department", 130),
        ("Joining date", 120), ("Status", 100), ("Edit", 60), ("Action", 120)
    };

    public EmployeesPage()
    {
        InitializeComponent();
        _api = App.Services.GetRequiredService<ApiService>();
        _filterBar.Changed += (_, _) => _fill?.Invoke();
        _filterBar.PlaceAbove(EmployeesContent); // placed once; reloads only rebuild the table
        _filterBar.EnableDateFilter("Joined any time", includeFuture: false, tooltip: "Filter by joining date");

        // Only show the status line when it has something to say.
        StatusLabel.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(Label.Text))
            {
                StatusLabel.IsVisible = !string.IsNullOrWhiteSpace(StatusLabel.Text);
            }
        };
    }

    /// <summary>Set by the manager Home cards: the filter to show when this tab opens, e.g. ("status", "Active").</summary>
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
            _filterBar.Reset(); // only the card's filter applies
            _filterBar.Select(filter.Key, filter.Value);
        }
    }

    /// <summary>Called by the refresh button in the top nav bar.</summary>
    public Task RefreshAsync() => LoadAsync();

    private async Task LoadAsync()
    {
        StatusLabel.Text = "Loading employees...";
        EmployeesContent.Clear();

        var result = await _api.GetEmployeesAsync();
        if (!result.Success || result.Value is null)
        {
            StatusLabel.Text = result.Message;
            return;
        }

        StatusLabel.Text = string.Empty;
        RenderTable(result.Value);
    }

    // ---------------- Table ----------------

    private void RenderTable(List<EmployeeDto> employees)
    {
        var widths = Columns.Select(c => c.Width).ToArray();
        var tableWidth = widths.Sum() + 2; // + border

        // Shared search + filter bar, same width as the table.
        _filterBar.SetFilters(
            new FilterSpec("status", "All statuses", new[] { "Active", "Inactive" }, Sort: false),
            new FilterSpec("department", "All departments", employees.Select(e => e.Department)));
        _filterBar.WidthRequest = tableWidth;

        var table = new VerticalStackLayout { Spacing = 0 };
        var count = new Label { FontSize = 13, TextColor = Colors.Gray, VerticalOptions = LayoutOptions.Center };

        void Fill()
        {
            table.Clear();

            var header = CreateRowGrid(widths);
            header.BackgroundColor = Color.FromArgb("#2A2140");
            for (var i = 0; i < Columns.Length; i++)
            {
                header.Add(Cell(Columns[i].Header, header: true), i);
            }
            table.Add(header);

            var visible = employees
                .Where(e => _filterBar.MatchesSearch(e.Name, e.EmployeeCode, e.Email, e.Department))
                .Where(e => _filterBar.Matches("status", e.IsActive ? "Active" : "Inactive"))
                .Where(e => _filterBar.Matches("department", e.Department))
                .Where(e => _filterBar.MatchesDates(e.JoiningDate))
                .OrderByDescending(e => e.IsActive)
                .ThenBy(e => e.Name)
                .ToList();

            count.Text = visible.Count == employees.Count
                ? $"{employees.Count} {(employees.Count == 1 ? "employee" : "employees")} in your team"
                : $"Showing {visible.Count} of {employees.Count} employees";

            for (var r = 0; r < visible.Count; r++)
            {
                table.Add(CreateRow(visible[r], widths, striped: r % 2 == 1));
            }

            if (visible.Count == 0)
            {
                table.Add(new Label
                {
                    Text = employees.Count == 0
                        ? "No employees in your team yet. Use + to add one."
                        : "No employees match your search or filters.",
                    TextColor = Colors.Gray,
                    Padding = new Thickness(10, 14)
                });
            }
        }

        _fill = Fill;
        Fill();

        // Above the table: count (left), "+" at the table's top-right corner.
        var add = AddButton("Add employee");
        add.Clicked += async (_, _) => await CreateUserPage.OpenForManagerAsync(AfterSaveAsync);

        var tableHeader = new Grid
        {
            WidthRequest = tableWidth,
            HorizontalOptions = LayoutOptions.Start,
            Margin = new Thickness(0, 0, 0, 8),
            ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) }
        };
        tableHeader.Add(count, 0);
        tableHeader.Add(add, 1);

        // Scrolls sideways on narrow windows instead of squashing the columns.
        EmployeesContent.Add(new ScrollView
        {
            Orientation = ScrollOrientation.Horizontal,
            Content = new VerticalStackLayout
            {
                HorizontalOptions = LayoutOptions.Start,
                Children = { tableHeader, TableFrame(table, tableWidth) }
            }
        });
    }

    private View CreateRow(EmployeeDto employee, double[] widths, bool striped)
    {
        var row = CreateRowGrid(widths);
        row.BackgroundColor = striped ? Color.FromArgb("#252525") : Color.FromArgb("#1F1F1F");

        row.Add(Cell(employee.EmployeeId.ToString()), 0);
        row.Add(Cell(employee.EmployeeCode), 1);
        row.Add(Cell(employee.Name), 2);
        row.Add(Cell(employee.Email), 3);
        row.Add(Cell(employee.Department), 4);
        row.Add(Cell(employee.JoiningDate == default ? "—" : employee.JoiningDate.ToString("dd MMM yyyy")), 5);
        row.Add(employee.IsActive ? Badge("Active", "#34C38F") : Badge("Inactive", "#8A8F98"), 6);

        var edit = EditIcon.Create(() => EmployeeFormPage.OpenAsync(employee, new EmployeeFormOptions
        {
            Title = "Edit employee",
            CanEditCode = true,
            CanEditManagerId = false,
            SaveAsync = async edited => await _api.UpdateEmployeeAsync(edited.EmployeeId, edited),
            OnSaved = () => AfterSaveAsync($"{employee.Name} updated.")
        }), $"Edit {employee.Name}");
        edit.HorizontalOptions = LayoutOptions.Start;
        edit.Margin = new Thickness(6, 0, 0, 0);
        row.Add(edit, 7);

        var toggle = StatusToggleButton(employee.IsActive, employee.Name);
        toggle.Clicked += async (_, _) => await ConfirmAndChangeStatusAsync(employee);
        row.Add(toggle, 8);

        return row;
    }

    private async Task AfterSaveAsync(string message)
    {
        await LoadAsync();
        StatusLabel.Text = message;
    }

    private async Task ConfirmAndChangeStatusAsync(EmployeeDto employee)
    {
        if (employee.IsActive &&
            !await DisplayAlertAsync($"Deactivate {employee.Name}?",
                "They won't be able to sign in or apply for leave until reactivated.", "Deactivate", "Cancel"))
        {
            return;
        }

        var response = await _api.ChangeEmployeeStatusByManagerAsync(employee.EmployeeId, !employee.IsActive);
        if (!response.Success)
        {
            StatusLabel.Text = response.Message;
            return;
        }

        await AfterSaveAsync(employee.IsActive
            ? $"{employee.Name} deactivated."
            : $"{employee.Name} activated.");
    }
}

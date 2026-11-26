using LeaveManagement.Mobile.Models;
using LeaveManagement.Mobile.Services;
using static LeaveManagement.Mobile.Views.Controls.TableUi;

namespace LeaveManagement.Mobile.Views;

/// <summary>
/// Leave types as a table (same look as the Users page).
/// Admin: search, status filter, "+" to add, pencil to edit, Activate/Deactivate per row.
/// Managers and employees: the same table, read-only.
/// </summary>
public partial class LeaveTypesPage : ContentPage, IRefreshable
{
    private readonly SessionService _session;
    private readonly ApiService _api;
    private string _search = string.Empty;
    private string _statusFilter = AllOption;
    private bool _hasLoaded;

    private bool IsAdmin => _session.Role.Equals("Admin", StringComparison.OrdinalIgnoreCase);

    public LeaveTypesPage()
    {
        InitializeComponent();
        _session = App.Services.GetRequiredService<SessionService>();
        _api = App.Services.GetRequiredService<ApiService>();

        // Only show the status line when it has something to say.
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
        StatusLabel.Text = "Loading leave types...";
        LeaveTypesContent.Clear();

        var result = await _api.GetLeaveTypesAsync();
        if (!result.Success || result.Value is null)
        {
            StatusLabel.Text = result.Message;
            return;
        }

        StatusLabel.Text = IsAdmin ? string.Empty : "Active leave types can be selected when applying for leave.";
        RenderTable(result.Value);
    }

    // ---------------- Table ----------------

    private (string Header, double Width)[] Columns => IsAdmin
        ? new[] { ("ID", 60d), ("Leave type", 260d), ("Maximum days", 140d), ("Status", 120d), ("Edit", 70d), ("Action", 130d) }
        : new[] { ("ID", 60d), ("Leave type", 260d), ("Maximum days", 140d), ("Status", 120d) };

    private void RenderTable(List<LeaveTypeDto> leaveTypes)
    {
        var columns = Columns;
        var widths = columns.Select(c => c.Width).ToArray();
        var tableWidth = widths.Sum() + 2; // + border

        // ---- Toolbar: search (left), funnel + status filter (right) ----
        var search = new Entry
        {
            Placeholder = "Search leave types…",
            Text = _search,
            FontSize = 14,
            BackgroundColor = Colors.Transparent,
            VerticalOptions = LayoutOptions.Center
        };
        var searchBox = ToolbarBox(Icon("", "🔍"), search);
        searchBox.WidthRequest = 300;

        var statusFilter = CreateFilter(new[] { "All statuses", "Active", "Inactive" }, _statusFilter);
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

        var filterIcon = Icon("", "⏷");
        ToolTipProperties.SetText(filterIcon, "Filters");

        var toolbar = new Grid
        {
            WidthRequest = tableWidth,
            ColumnSpacing = 16,
            Margin = new Thickness(0, 4, 0, 4),
            HorizontalOptions = LayoutOptions.Start,
            ColumnDefinitions = { new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star) }
        };
        toolbar.Add(searchBox, 0);
        toolbar.Add(new HorizontalStackLayout
        {
            Spacing = 10,
            HorizontalOptions = LayoutOptions.End,
            VerticalOptions = LayoutOptions.Center,
            Children = { filterIcon, statusFilter, clear }
        }, 1);
        LeaveTypesContent.Add(new ScrollView { Orientation = ScrollOrientation.Horizontal, Content = toolbar });

        // ---- Table ----
        var table = new VerticalStackLayout { Spacing = 0 };
        var count = new Label { FontSize = 13, TextColor = Colors.Gray, VerticalOptions = LayoutOptions.Center };

        void Fill()
        {
            table.Clear();

            var header = CreateRowGrid(widths);
            header.BackgroundColor = Color.FromArgb("#2A2140");
            for (var i = 0; i < columns.Length; i++)
            {
                header.Add(Cell(columns[i].Header, header: true), i);
            }
            table.Add(header);

            var term = _search.Trim();
            var visible = leaveTypes
                .Where(t => term.Length == 0 || t.Leavetypename.Contains(term, StringComparison.OrdinalIgnoreCase))
                .Where(t => _statusFilter == AllOption || t.IsActive == (_statusFilter == "Active"))
                .OrderByDescending(t => t.IsActive)
                .ThenBy(t => t.Leavetypename)
                .ToList();

            count.Text = visible.Count == leaveTypes.Count
                ? $"{leaveTypes.Count} leave types"
                : $"Showing {visible.Count} of {leaveTypes.Count} leave types";

            for (var r = 0; r < visible.Count; r++)
            {
                table.Add(CreateRow(visible[r], widths, striped: r % 2 == 1));
            }

            if (visible.Count == 0)
            {
                table.Add(new Label
                {
                    Text = leaveTypes.Count == 0 ? "No leave types yet." : "No leave types match your search or filter.",
                    TextColor = Colors.Gray,
                    Padding = new Thickness(10, 14)
                });
            }

            clear.IsVisible = _statusFilter != AllOption || _search.Length > 0;
        }

        search.TextChanged += (_, e) => { _search = e.NewTextValue ?? string.Empty; Fill(); };
        statusFilter.SelectedIndexChanged += (_, _) => { _statusFilter = FilterValue(statusFilter); Fill(); };
        clear.Clicked += (_, _) =>
        {
            _statusFilter = AllOption;
            _search = string.Empty;
            search.Text = string.Empty;
            statusFilter.SelectedIndex = 0;
            Fill();
        };

        Fill();

        // Above the table: count (left), "+" at the table's top-right corner (admin only).
        var tableHeader = new Grid
        {
            WidthRequest = tableWidth,
            HorizontalOptions = LayoutOptions.Start,
            Margin = new Thickness(0, 0, 0, 8),
            ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) }
        };
        tableHeader.Add(count, 0);
        if (IsAdmin)
        {
            var add = AddButton("Add leave type");
            add.Clicked += async (_, _) => await LeaveTypeFormPage.OpenAsync(null, AfterSaveAsync);
            tableHeader.Add(add, 1);
        }

        LeaveTypesContent.Add(new ScrollView
        {
            Orientation = ScrollOrientation.Horizontal,
            Content = new VerticalStackLayout
            {
                HorizontalOptions = LayoutOptions.Start,
                Children = { tableHeader, TableFrame(table, tableWidth) }
            }
        });
    }

    private View CreateRow(LeaveTypeDto item, double[] widths, bool striped)
    {
        var row = CreateRowGrid(widths);
        row.BackgroundColor = striped ? Color.FromArgb("#252525") : Color.FromArgb("#1F1F1F");

        row.Add(Cell(item.Leavetypeid.ToString()), 0);
        row.Add(Cell(item.Leavetypename), 1);
        row.Add(Cell($"{item.Maximumdays} {(item.Maximumdays == 1 ? "day" : "days")}"), 2);
        row.Add(item.IsActive ? Badge("Active", "#34C38F") : Badge("Inactive", "#8A8F98"), 3);

        if (!IsAdmin)
        {
            return row;
        }

        // Inactive leave types are read-only until activated again.
        if (item.IsActive)
        {
            var edit = EditIcon.Create(() => LeaveTypeFormPage.OpenAsync(item, AfterSaveAsync), $"Edit {item.Leavetypename}");
            edit.HorizontalOptions = LayoutOptions.Start;
            edit.Margin = new Thickness(6, 0, 0, 0);
            row.Add(edit, 4);
        }
        else
        {
            var locked = Cell("—");
            ToolTipProperties.SetText(locked, "Activate this leave type to edit it");
            row.Add(locked, 4);
        }

        var toggle = StatusToggleButton(item.IsActive, item.Leavetypename);
        toggle.Clicked += async (_, _) => await ConfirmAndChangeStatusAsync(item);
        row.Add(toggle, 5);

        return row;
    }

    private async Task AfterSaveAsync(string message)
    {
        await LoadAsync();
        StatusLabel.Text = message;
    }

    private async Task ConfirmAndChangeStatusAsync(LeaveTypeDto item)
    {
        if (item.IsActive &&
            !await DisplayAlertAsync($"Deactivate {item.Leavetypename}?",
                "Employees won't be able to choose it when applying for leave.", "Deactivate", "Cancel"))
        {
            return;
        }

        var response = item.IsActive
            ? await _api.DeactivateLeaveTypeAsync(item.Leavetypeid)
            : await _api.ActivateLeaveTypeAsync(item.Leavetypeid);

        if (!response.Success)
        {
            StatusLabel.Text = response.Message;
            return;
        }

        await LoadAsync();
        StatusLabel.Text = item.IsActive
            ? $"{item.Leavetypename} deactivated."
            : $"{item.Leavetypename} activated.";
    }
}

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
    private readonly Controls.SearchFilterBar _filterBar = new("Search leave types…");
    private Action? _fill;
    private bool _hasLoaded;

    private bool IsAdmin => _session.Role.Equals("Admin", StringComparison.OrdinalIgnoreCase);

    public LeaveTypesPage()
    {
        InitializeComponent();
        _session = App.Services.GetRequiredService<SessionService>();
        _api = App.Services.GetRequiredService<ApiService>();
        _filterBar.Changed += (_, _) => _fill?.Invoke();
        _filterBar.PlaceAbove(LeaveTypesContent); // placed once; reloads only rebuild the table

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

        // ---- Shared search + filter bar, same width as the table ----
        _filterBar.SetFilters(new Controls.FilterSpec("status", "All statuses", new[] { "Active", "Inactive" }, Sort: false));
        _filterBar.WidthRequest = tableWidth;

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

            var visible = leaveTypes
                .Where(t => _filterBar.MatchesSearch(t.Leavetypename))
                .Where(t => _filterBar.Matches("status", t.IsActive ? "Active" : "Inactive"))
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
        }

        _fill = Fill;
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

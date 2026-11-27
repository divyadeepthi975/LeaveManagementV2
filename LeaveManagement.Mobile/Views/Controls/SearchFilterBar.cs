using static LeaveManagement.Mobile.Views.Controls.TableUi;

namespace LeaveManagement.Mobile.Views.Controls;

/// <summary>
/// The one search + filter bar used by every list in the app
/// (Users, Leave Types, Home card details, ...).
///
/// Layout: search box on the left, funnel icon + filter dropdowns + Clear on the right.
/// Wraps onto two lines on narrow screens.
///
/// Usage:
///   var bar = new SearchFilterBar("Search users…");
///   bar.Changed += (_, _) => Fill();
///   bar.SetFilters(new FilterSpec("role", "All roles", roles), ...);
///   rows.Where(r => bar.MatchesSearch(r.Name, r.Email) && bar.Matches("role", r.Role))
///
/// Keep one instance per page: the search text and chosen filters then survive a refresh.
/// </summary>
public class SearchFilterBar : ContentView
{
    private readonly Entry _search;
    private readonly Label _funnel;
    private readonly HorizontalStackLayout _filterArea;
    private readonly Button _clear;
    private readonly Dictionary<string, string> _selected = new();
    private readonly Dictionary<string, Picker> _pickers = new();
    private readonly HorizontalStackLayout _dateArea;
    private bool _suppress;

    // Optional date filter (see EnableDateFilter).
    private const string CustomRangeLabel = "Custom range…";
    private Picker? _datePreset;
    private DatePicker? _dateFrom;
    private DatePicker? _dateTo;
    private View? _customRange;
    private List<(string Label, Func<(DateTime From, DateTime To)?> Range)> _datePresets = new();

    /// <summary>Raised whenever the search text or any filter changes.</summary>
    public event EventHandler? Changed;

    public SearchFilterBar(string placeholder, string? searchTooltip = null, double searchWidth = 300)
    {
        _search = new Entry
        {
            Placeholder = placeholder,
            FontSize = 14,
            BackgroundColor = Colors.Transparent,
            VerticalOptions = LayoutOptions.Center
        };
        _search.TextChanged += (_, _) => RaiseChanged();

        var searchBox = ToolbarBox(Icon("", "⌕"), _search);
        searchBox.WidthRequest = searchWidth;
        searchBox.Margin = new Thickness(0, 0, 16, 8);
        ToolTipProperties.SetText(searchBox, searchTooltip ?? placeholder.TrimEnd('…', '.'));

        _funnel = Icon("", "⏷");
        ToolTipProperties.SetText(_funnel, "Filters");
        _funnel.IsVisible = false;

        _filterArea = new HorizontalStackLayout { Spacing = 10, VerticalOptions = LayoutOptions.Center };
        _dateArea = new HorizontalStackLayout { Spacing = 8, VerticalOptions = LayoutOptions.Center, IsVisible = false };

        _clear = new Button
        {
            Text = "Clear",
            FontSize = 13,
            HeightRequest = ToolbarHeight,
            Padding = new Thickness(12, 0),
            BackgroundColor = Colors.Transparent,
            TextColor = Color.FromArgb("#B9AEE8"),
            BorderWidth = 0,
            IsVisible = false,
            VerticalOptions = LayoutOptions.Center
        };
        ToolTipProperties.SetText(_clear, "Clear search and filters");
        _clear.Clicked += (_, _) => Reset();

        Content = new FlexLayout
        {
            Wrap = Microsoft.Maui.Layouts.FlexWrap.Wrap,
            JustifyContent = Microsoft.Maui.Layouts.FlexJustify.SpaceBetween,
            AlignItems = Microsoft.Maui.Layouts.FlexAlignItems.Center,
            Children =
            {
                searchBox,
                new HorizontalStackLayout
                {
                    Spacing = 10,
                    Margin = new Thickness(0, 0, 0, 8),
                    Children = { _funnel, _filterArea, _dateArea, _clear }
                }
            }
        };
        Margin = new Thickness(0, 4, 0, 0);
        HorizontalOptions = LayoutOptions.Start;
    }

    // ---------------- Reading the state ----------------

    /// <summary>Trimmed search text.</summary>
    public string SearchText => _search.Text?.Trim() ?? string.Empty;

    /// <summary>True when something is typed or a filter is chosen.</summary>
    public bool IsFiltering => SearchText.Length > 0 || _selected.Values.Any(v => v != AllOption) || DateRange is not null;

    /// <summary>The chosen date range (inclusive), or null when no date filter is chosen.</summary>
    public (DateTime From, DateTime To)? DateRange =>
        _datePreset is { SelectedIndex: > 0 } p && p.SelectedIndex < _datePresets.Count
            ? _datePresets[p.SelectedIndex].Range()
            : null;

    /// <summary>
    /// True when no date range is chosen, or the item's dates overlap it.
    /// For a single date (e.g. joining date) pass only <paramref name="start"/>.
    /// </summary>
    public bool MatchesDates(DateTime start, DateTime? end = null)
    {
        if (DateRange is not { } range)
        {
            return true;
        }
        var last = (end ?? start).Date;
        return start.Date <= range.To && last >= range.From;
    }

    /// <summary>The chosen value for a filter, or <see cref="TableUi.AllOption"/>.</summary>
    public string Value(string key) => _selected.TryGetValue(key, out var v) ? v : AllOption;

    /// <summary>True when the search box is empty or any field contains the search text.</summary>
    public bool MatchesSearch(params string?[] fields)
    {
        var term = SearchText;
        return term.Length == 0 || fields.Any(f => f?.Contains(term, StringComparison.OrdinalIgnoreCase) == true);
    }

    /// <summary>True when the filter is "All" or equals the given value (case-insensitive).</summary>
    public bool Matches(string key, string? value)
    {
        var selected = Value(key);
        return selected == AllOption || string.Equals(selected, value, StringComparison.OrdinalIgnoreCase);
    }

    // ---------------- Building the filters ----------------

    /// <summary>
    /// Replaces the filter dropdowns. Previously chosen values are kept when still available.
    /// </summary>
    public void SetFilters(params FilterSpec[] filters)
    {
        _suppress = true;
        _filterArea.Clear();
        _pickers.Clear();
        var keep = new HashSet<string>();

        foreach (var spec in filters)
        {
            var options = spec.Options
                .Where(o => !string.IsNullOrWhiteSpace(o))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            if (spec.Sort)
            {
                options.Sort(StringComparer.OrdinalIgnoreCase);
            }

            // A dropdown with a single choice filters nothing.
            if (spec.HideWhenSingle && options.Count < 2)
            {
                continue;
            }

            var current = Value(spec.Key);
            var selected = options.Contains(current, StringComparer.OrdinalIgnoreCase) ? current : AllOption;
            _selected[spec.Key] = selected;
            keep.Add(spec.Key);

            var picker = CreateFilter(new[] { spec.AllLabel }.Concat(options).ToList(), selected);
            var key = spec.Key;
            picker.SelectedIndexChanged += (_, _) =>
            {
                _selected[key] = FilterValue(picker);
                RaiseChanged();
            };
            _filterArea.Add(picker);
            _pickers[key] = picker;
        }

        foreach (var stale in _selected.Keys.Where(k => !keep.Contains(k)).ToList())
        {
            _selected.Remove(stale);
        }

        _funnel.IsVisible = _filterArea.Children.Count > 0 || _datePreset is not null;
        IsVisible = true;
        _suppress = false;
        _clear.IsVisible = IsFiltering;
    }

    /// <summary>
    /// Chooses a filter value from code (e.g. open "My Leaves" showing only Pending).
    /// Clears the search box so the result isn't hidden by an old search.
    /// </summary>
    public void Select(string key, string value)
    {
        if (!_pickers.TryGetValue(key, out var picker) || picker.ItemsSource is not IList<string> items)
        {
            return;
        }

        var index = items.ToList().FindIndex(i => string.Equals(i, value, StringComparison.OrdinalIgnoreCase));
        _suppress = true;
        _search.Text = string.Empty;
        picker.SelectedIndex = Math.Max(0, index);
        _selected[key] = index > 0 ? items[index] : AllOption;
        _suppress = false;
        RaiseChanged();
    }

    // ---------------- Date filter ----------------

    /// <summary>
    /// Adds a date dropdown with quick choices (This month, Last 30 days, …) and
    /// "Custom range…", which shows From / To pickers. Call once, e.g. in the page constructor.
    /// </summary>
    /// <param name="anyLabel">First item, meaning "no date filter" (e.g. "Any dates", "Joined any time").</param>
    /// <param name="includeFuture">Offer upcoming ranges (Next month…) — useful for leave dates, not joining dates.</param>
    /// <param name="tooltip">What the dates mean, e.g. "Filter by leave dates".</param>
    public void EnableDateFilter(string anyLabel = "Any dates", bool includeFuture = true, string tooltip = "Filter by date")
    {
        if (_datePreset is not null)
        {
            return;
        }

        static DateTime Today() => DateTime.Today;
        static DateTime MonthStart(int offset) => new DateTime(Today().Year, Today().Month, 1).AddMonths(offset);

        _datePresets = new() { (anyLabel, () => null) };
        if (includeFuture)
        {
            _datePresets.Add(("Today", () => (Today(), Today())));
            _datePresets.Add(("This week", () =>
            {
                var start = Today().AddDays(-(((int)Today().DayOfWeek + 6) % 7)); // Monday
                return (start, start.AddDays(6));
            }));
        }
        _datePresets.Add(("This month", () => (MonthStart(0), MonthStart(1).AddDays(-1))));
        if (includeFuture)
        {
            _datePresets.Add(("Next month", () => (MonthStart(1), MonthStart(2).AddDays(-1))));
        }
        _datePresets.Add(("Last month", () => (MonthStart(-1), MonthStart(0).AddDays(-1))));
        _datePresets.Add(("Last 30 days", () => (Today().AddDays(-29), Today())));
        if (!includeFuture)
        {
            _datePresets.Add(("Last 3 months", () => (MonthStart(-2), MonthStart(1).AddDays(-1))));
            _datePresets.Add(("Last year", () => (new DateTime(Today().Year - 1, 1, 1), new DateTime(Today().Year - 1, 12, 31))));
        }
        _datePresets.Add(("This year", () => (new DateTime(Today().Year, 1, 1), new DateTime(Today().Year, 12, 31))));
        _datePresets.Add((CustomRangeLabel, () =>
        {
            var a = (_dateFrom?.Date ?? Today()).Date;
            var b = (_dateTo?.Date ?? a).Date;
            return a <= b ? (a, b) : (b, a); // forgive a reversed range
        }));

        _datePreset = CreateFilter(_datePresets.Select(x => x.Label).ToList(), AllOption);
        ToolTipProperties.SetText(_datePreset, tooltip);

        _dateFrom = CreateDatePicker(MonthStart(0), "From");
        _dateTo = CreateDatePicker(MonthStart(1).AddDays(-1), "To");
        _customRange = new HorizontalStackLayout
        {
            Spacing = 6,
            IsVisible = false,
            VerticalOptions = LayoutOptions.Center,
            Children =
            {
                _dateFrom,
                new Label { Text = "–", TextColor = Color.FromArgb("#9E9E9E"), VerticalOptions = LayoutOptions.Center },
                _dateTo
            }
        };

        _datePreset.SelectedIndexChanged += (_, _) =>
        {
            _customRange.IsVisible = _datePreset.SelectedItem as string == CustomRangeLabel;
            RaiseChanged();
        };
        _dateFrom.DateSelected += (_, _) => RaiseChanged();
        _dateTo.DateSelected += (_, _) => RaiseChanged();

        _dateArea.Add(_datePreset);
        _dateArea.Add(_customRange);
        _dateArea.IsVisible = true;
        _funnel.IsVisible = true;
    }

    private static DatePicker CreateDatePicker(DateTime date, string tooltip)
    {
        var picker = new DatePicker
        {
            Date = date,
            Format = "dd MMM yyyy",
            FontSize = 14,
            MinimumHeightRequest = ToolbarHeight,
            WidthRequest = 140,
            VerticalOptions = LayoutOptions.Center
        };
        ToolTipProperties.SetText(picker, tooltip);
        return picker;
    }

    /// <summary>Clears the search box and sets every filter back to "All".</summary>
    public void Reset()
    {
        _suppress = true;
        _search.Text = string.Empty;
        foreach (var picker in _filterArea.Children.OfType<Picker>())
        {
            picker.SelectedIndex = 0;
        }
        foreach (var key in _selected.Keys.ToList())
        {
            _selected[key] = AllOption;
        }
        if (_datePreset is not null)
        {
            _datePreset.SelectedIndex = 0;
            _customRange!.IsVisible = false;
        }
        _suppress = false;
        RaiseChanged();
    }

    /// <summary>
    /// Puts the bar (inside a sideways-scrolling strip) directly above <paramref name="content"/>, once.
    /// The page then only rebuilds its table: the bar is never moved between containers,
    /// which on Windows can crash ("element is already the child of another element").
    /// Hidden until <see cref="SetFilters"/> is first called, so it doesn't show while loading.
    /// </summary>
    public void PlaceAbove(View content)
    {
        if (content.Parent is not Layout parent)
        {
            throw new InvalidOperationException("SearchFilterBar.PlaceAbove needs content that sits inside a layout.");
        }

        IsVisible = false;
        parent.Insert(parent.IndexOf(content), new ScrollView
        {
            Orientation = ScrollOrientation.Horizontal,
            Content = this
        });
    }

    private void RaiseChanged()
    {
        if (_suppress)
        {
            return;
        }
        _clear.IsVisible = IsFiltering;
        Changed?.Invoke(this, EventArgs.Empty);
    }
}

/// <summary>One filter dropdown: e.g. new("role", "All roles", roles).</summary>
/// <param name="Key">Name used with <see cref="SearchFilterBar.Value"/> / <see cref="SearchFilterBar.Matches"/>.</param>
/// <param name="AllLabel">First item, meaning "no filter" (e.g. "All roles").</param>
/// <param name="Options">The choices.</param>
/// <param name="HideWhenSingle">Skip the dropdown when there are fewer than two choices.</param>
/// <param name="Sort">Sort the choices alphabetically.</param>
public record FilterSpec(string Key, string AllLabel, IEnumerable<string?> Options, bool HideWhenSingle = false, bool Sort = true);

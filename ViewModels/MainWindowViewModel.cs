using System.Collections.ObjectModel;
using System.Windows.Input;
using FleetOps.Infrastructure;
using FleetOps.Models;
using FleetOps.Services;

namespace FleetOps.ViewModels;

public sealed class MainWindowViewModel : ViewModelBase
{
    private readonly FleetOpsDataService _dataService;
    private object? _currentViewModel;
    private string _currentPageTitle = "Dashboard";
    private string _searchQuery = string.Empty;

    public MainWindowViewModel(FleetOpsDataService dataService, CsvExportService csvExportService)
    {
        _dataService = dataService;

        Dashboard = new DashboardViewModel(dataService);
        Quotes = new QuotesViewModel(dataService, csvExportService, RefreshAllAsync);
        Customers = new CustomersViewModel(dataService, csvExportService, RefreshAllAsync);
        Dispatch = new DispatchViewModel(dataService, csvExportService);
        Trips = new TripsViewModel(dataService, csvExportService, RefreshAllAsync);
        Drivers = new DriversViewModel(dataService, csvExportService, RefreshAllAsync);
        Vehicles = new VehiclesViewModel(dataService, csvExportService, RefreshAllAsync);
        Invoices = new InvoicesViewModel(dataService, csvExportService, RefreshAllAsync);
        Settings = new SettingsViewModel(dataService, RefreshAllAsync);

        NavigationItems =
        [
            new NavigationItem { Key = "Dashboard", Label = "Dashboard" },
            new NavigationItem { Key = "Quotes", Label = "Quotes" },
            new NavigationItem { Key = "Customers", Label = "Customers" },
            new NavigationItem { Key = "Dispatch", Label = "Dispatch" },
            new NavigationItem { Key = "Trips", Label = "Trips" },
            new NavigationItem { Key = "Drivers", Label = "Drivers" },
            new NavigationItem { Key = "Vehicles", Label = "Vehicles" },
            new NavigationItem { Key = "Invoices", Label = "Invoices" },
            new NavigationItem { Key = "Settings", Label = "Settings" }
        ];

        NavigateCommand = new RelayCommand(parameter => Navigate(parameter?.ToString() ?? "Dashboard"));
        SearchCommand = new AsyncRelayCommand(SearchAsync);

        Navigate("Dashboard");
    }

    public ObservableCollection<NavigationItem> NavigationItems { get; }

    public ObservableCollection<SearchResult> SearchResults { get; } = [];

    public DashboardViewModel Dashboard { get; }

    public QuotesViewModel Quotes { get; }

    public CustomersViewModel Customers { get; }

    public DispatchViewModel Dispatch { get; }

    public TripsViewModel Trips { get; }

    public DriversViewModel Drivers { get; }

    public VehiclesViewModel Vehicles { get; }

    public InvoicesViewModel Invoices { get; }

    public SettingsViewModel Settings { get; }

    public object? CurrentViewModel
    {
        get => _currentViewModel;
        set => SetProperty(ref _currentViewModel, value);
    }

    public string CurrentPageTitle
    {
        get => _currentPageTitle;
        set => SetProperty(ref _currentPageTitle, value);
    }

    public string SearchQuery
    {
        get => _searchQuery;
        set
        {
            if (SetProperty(ref _searchQuery, value) && string.IsNullOrWhiteSpace(value))
            {
                SearchResults.Clear();
                OnPropertyChanged(nameof(HasSearchResults));
            }
        }
    }

    public bool HasSearchResults => SearchResults.Count > 0;

    public string DatabaseLocation => _dataService.DatabasePath;

    public ICommand NavigateCommand { get; }

    public ICommand SearchCommand { get; }

    public async Task InitializeAsync()
    {
        IsBusy = true;
        try
        {
            await _dataService.InitializeAsync();
            await RefreshAllAsync();
            Navigate("Dashboard");
            StatusMessage = "FleetOps is ready.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task RefreshAllAsync()
    {
        await Settings.LoadAsync();
        await Dashboard.LoadAsync();
        await Customers.LoadAsync();
        await Drivers.LoadAsync();
        await Vehicles.LoadAsync();
        await Quotes.LoadAsync();
        await Trips.LoadAsync();
        await Dispatch.LoadAsync();
        await Invoices.LoadAsync();
        OnPropertyChanged(nameof(DatabaseLocation));
    }

    private void Navigate(string key)
    {
        foreach (var item in NavigationItems)
        {
            item.IsSelected = item.Key.Equals(key, StringComparison.OrdinalIgnoreCase);
        }

        CurrentPageTitle = key;
        CurrentViewModel = key switch
        {
            "Quotes" => Quotes,
            "Customers" => Customers,
            "Dispatch" => Dispatch,
            "Trips" => Trips,
            "Drivers" => Drivers,
            "Vehicles" => Vehicles,
            "Invoices" => Invoices,
            "Settings" => Settings,
            _ => Dashboard
        };
    }

    private async Task SearchAsync()
    {
        ReplaceCollection(SearchResults, await _dataService.SearchAsync(SearchQuery));
        OnPropertyChanged(nameof(HasSearchResults));
    }

    private static void ReplaceCollection<T>(ObservableCollection<T> target, IEnumerable<T> items)
    {
        target.Clear();
        foreach (var item in items)
        {
            target.Add(item);
        }
    }
}

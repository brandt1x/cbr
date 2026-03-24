using System.Collections.ObjectModel;
using System.Windows.Input;
using FleetOps.Infrastructure;
using FleetOps.Models;
using FleetOps.Services;

namespace FleetOps.ViewModels;

public sealed class TripsViewModel : ViewModelBase
{
    private readonly FleetOpsDataService _dataService;
    private readonly CsvExportService _csvExportService;
    private readonly Func<Task> _refreshApp;
    private Trip? _selectedTrip;
    private string _stopLines = string.Empty;

    public TripsViewModel(FleetOpsDataService dataService, CsvExportService csvExportService, Func<Task> refreshApp)
    {
        _dataService = dataService;
        _csvExportService = csvExportService;
        _refreshApp = refreshApp;

        NewCommand = new RelayCommand(CreateNewTrip);
        SaveCommand = new AsyncRelayCommand(SaveAsync);
        DeleteCommand = new AsyncRelayCommand(DeleteAsync, () => SelectedTrip is not null && SelectedTrip.Id > 0);
        ExportCommand = new AsyncRelayCommand(ExportAsync);
        RefreshCommand = new AsyncRelayCommand(LoadAsync);
    }

    public ObservableCollection<Trip> Trips { get; } = [];

    public ObservableCollection<Customer> Customers { get; } = [];

    public ObservableCollection<Driver> Drivers { get; } = [];

    public ObservableCollection<Vehicle> Vehicles { get; } = [];

    public ObservableCollection<string> Statuses { get; } = ["Pending", "Confirmed", "Completed"];

    public Trip? SelectedTrip
    {
        get => _selectedTrip;
        set
        {
            if (SetProperty(ref _selectedTrip, value))
            {
                ((AsyncRelayCommand)DeleteCommand).RaiseCanExecuteChanged();
                _ = LoadStopsAsync();
            }
        }
    }

    public string StopLines
    {
        get => _stopLines;
        set => SetProperty(ref _stopLines, value);
    }

    public ICommand NewCommand { get; }

    public ICommand SaveCommand { get; }

    public ICommand DeleteCommand { get; }

    public ICommand ExportCommand { get; }

    public ICommand RefreshCommand { get; }

    public async Task LoadAsync()
    {
        IsBusy = true;
        try
        {
            ReplaceCollection(Customers, await _dataService.GetCustomersAsync());
            ReplaceCollection(Drivers, await _dataService.GetDriversAsync());
            ReplaceCollection(Vehicles, await _dataService.GetVehiclesAsync());
            ReplaceCollection(Trips, await _dataService.GetTripsAsync());
            SelectedTrip ??= Trips.FirstOrDefault();
            if (SelectedTrip is null)
            {
                CreateNewTrip();
            }

            StatusMessage = "Trips loaded.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void CreateNewTrip()
    {
        var customer = Customers.FirstOrDefault();
        SelectedTrip = new Trip
        {
            CustomerId = customer?.Id ?? 0,
            CustomerName = customer?.Name ?? string.Empty,
            Title = "New Trip",
            StartTime = DateTime.Now.AddDays(1),
            EndTime = DateTime.Now.AddDays(1).AddHours(2),
            Status = "Pending"
        };
        StopLines = string.Empty;
        StatusMessage = "New trip ready.";
    }

    private async Task SaveAsync()
    {
        if (SelectedTrip is null || SelectedTrip.CustomerId == 0 || string.IsNullOrWhiteSpace(SelectedTrip.Title))
        {
            StatusMessage = "Trip title and customer are required.";
            return;
        }

        var customer = Customers.FirstOrDefault(x => x.Id == SelectedTrip.CustomerId);
        SelectedTrip.CustomerName = customer?.Name ?? string.Empty;
        SelectedTrip.DriverName = Drivers.FirstOrDefault(x => x.Id == SelectedTrip.DriverId)?.Name ?? string.Empty;
        SelectedTrip.VehicleName = Vehicles.FirstOrDefault(x => x.Id == SelectedTrip.VehicleId)?.Name ?? string.Empty;

        var stops = StopLines
            .Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select((location, index) => new TripStop
            {
                StopOrder = index + 1,
                Location = location
            })
            .ToList();

        await _dataService.SaveTripAsync(SelectedTrip, stops);
        await LoadAsync();
        await _refreshApp();
        StatusMessage = "Trip saved.";
    }

    private async Task DeleteAsync()
    {
        if (SelectedTrip is null || SelectedTrip.Id == 0)
        {
            return;
        }

        await _dataService.DeleteTripAsync(SelectedTrip.Id);
        SelectedTrip = null;
        StopLines = string.Empty;
        await LoadAsync();
        await _refreshApp();
        StatusMessage = "Trip deleted.";
    }

    private async Task LoadStopsAsync()
    {
        if (SelectedTrip is null || SelectedTrip.Id == 0)
        {
            StopLines = string.Empty;
            return;
        }

        var stops = await _dataService.GetTripStopsAsync(SelectedTrip.Id);
        StopLines = string.Join(Environment.NewLine, stops.OrderBy(x => x.StopOrder).Select(x => x.Location));
    }

    private async Task ExportAsync()
    {
        var path = await _csvExportService.ExportAsync("trips", Trips);
        StatusMessage = $"Trips exported to {path}.";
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

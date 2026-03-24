using System.Collections.ObjectModel;
using System.Windows.Input;
using FleetOps.Infrastructure;
using FleetOps.Models;
using FleetOps.Services;

namespace FleetOps.ViewModels;

public sealed class DispatchViewModel : ViewModelBase
{
    private readonly FleetOpsDataService _dataService;
    private readonly CsvExportService _csvExportService;
    private DateTime? _selectedDate = DateTime.Today;
    private Driver? _selectedDriverFilter;
    private Vehicle? _selectedVehicleFilter;
    private Trip? _selectedTrip;

    public DispatchViewModel(FleetOpsDataService dataService, CsvExportService csvExportService)
    {
        _dataService = dataService;
        _csvExportService = csvExportService;

        SaveAssignmentsCommand = new AsyncRelayCommand(SaveAssignmentsAsync, () => SelectedTrip is not null && SelectedTrip.Id > 0);
        RefreshCommand = new AsyncRelayCommand(LoadAsync);
        ExportCommand = new AsyncRelayCommand(ExportAsync);
    }

    public ObservableCollection<Trip> Trips { get; } = [];

    public ObservableCollection<Trip> FilteredTrips { get; } = [];

    public ObservableCollection<Driver> Drivers { get; } = [];

    public ObservableCollection<Vehicle> Vehicles { get; } = [];

    public ObservableCollection<ConflictItem> Conflicts { get; } = [];

    public DateTime? SelectedDate
    {
        get => _selectedDate;
        set
        {
            if (SetProperty(ref _selectedDate, value))
            {
                ApplyFilters();
            }
        }
    }

    public Driver? SelectedDriverFilter
    {
        get => _selectedDriverFilter;
        set
        {
            if (SetProperty(ref _selectedDriverFilter, value))
            {
                ApplyFilters();
            }
        }
    }

    public Vehicle? SelectedVehicleFilter
    {
        get => _selectedVehicleFilter;
        set
        {
            if (SetProperty(ref _selectedVehicleFilter, value))
            {
                ApplyFilters();
            }
        }
    }

    public Trip? SelectedTrip
    {
        get => _selectedTrip;
        set
        {
            if (SetProperty(ref _selectedTrip, value))
            {
                ((AsyncRelayCommand)SaveAssignmentsCommand).RaiseCanExecuteChanged();
            }
        }
    }

    public ICommand SaveAssignmentsCommand { get; }

    public ICommand RefreshCommand { get; }

    public ICommand ExportCommand { get; }

    public async Task LoadAsync()
    {
        IsBusy = true;
        try
        {
            ReplaceCollection(Drivers, await _dataService.GetDriversAsync());
            ReplaceCollection(Vehicles, await _dataService.GetVehiclesAsync());
            ReplaceCollection(Trips, await _dataService.GetTripsAsync());
            ApplyFilters();
            SelectedTrip ??= FilteredTrips.FirstOrDefault();
            StatusMessage = "Dispatch board updated.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void ApplyFilters()
    {
        var filtered = Trips.Where(trip =>
            (!SelectedDate.HasValue || trip.StartTime.Date == SelectedDate.Value.Date)
            && (SelectedDriverFilter is null || trip.DriverId == SelectedDriverFilter.Id)
            && (SelectedVehicleFilter is null || trip.VehicleId == SelectedVehicleFilter.Id));

        ReplaceCollection(FilteredTrips, filtered);
        DetectConflicts();
    }

    private void DetectConflicts()
    {
        Conflicts.Clear();
        var items = FilteredTrips.OrderBy(x => x.StartTime).ToList();

        for (var i = 0; i < items.Count; i++)
        {
            for (var j = i + 1; j < items.Count; j++)
            {
                var a = items[i];
                var b = items[j];
                var overlaps = a.StartTime < b.EndTime && b.StartTime < a.EndTime;
                if (!overlaps)
                {
                    continue;
                }

                if (a.DriverId.HasValue && a.DriverId == b.DriverId)
                {
                    Conflicts.Add(new ConflictItem
                    {
                        ResourceType = "Driver",
                        ResourceName = a.DriverName,
                        TripA = a.Title,
                        TripB = b.Title,
                        TimeRange = $"{a.StartTime:g} / {b.StartTime:g}"
                    });
                }

                if (a.VehicleId.HasValue && a.VehicleId == b.VehicleId)
                {
                    Conflicts.Add(new ConflictItem
                    {
                        ResourceType = "Vehicle",
                        ResourceName = a.VehicleName,
                        TripA = a.Title,
                        TripB = b.Title,
                        TimeRange = $"{a.StartTime:g} / {b.StartTime:g}"
                    });
                }
            }
        }
    }

    private async Task SaveAssignmentsAsync()
    {
        if (SelectedTrip is null)
        {
            return;
        }

        var stops = await _dataService.GetTripStopsAsync(SelectedTrip.Id);
        await _dataService.SaveTripAsync(SelectedTrip, stops);
        await LoadAsync();
        StatusMessage = "Trip assignments saved.";
    }

    private async Task ExportAsync()
    {
        var path = await _csvExportService.ExportAsync("dispatch", FilteredTrips);
        StatusMessage = $"Dispatch exported to {path}.";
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

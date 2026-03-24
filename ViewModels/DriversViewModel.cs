using System.Collections.ObjectModel;
using System.Windows.Input;
using FleetOps.Infrastructure;
using FleetOps.Models;
using FleetOps.Services;

namespace FleetOps.ViewModels;

public sealed class DriversViewModel : ViewModelBase
{
    private readonly FleetOpsDataService _dataService;
    private readonly CsvExportService _csvExportService;
    private readonly Func<Task> _refreshApp;
    private Driver? _selectedDriver;

    public DriversViewModel(FleetOpsDataService dataService, CsvExportService csvExportService, Func<Task> refreshApp)
    {
        _dataService = dataService;
        _csvExportService = csvExportService;
        _refreshApp = refreshApp;

        NewCommand = new RelayCommand(CreateNewDriver);
        SaveCommand = new AsyncRelayCommand(SaveAsync);
        DeleteCommand = new AsyncRelayCommand(DeleteAsync, () => SelectedDriver is not null && SelectedDriver.Id > 0);
        ExportCommand = new AsyncRelayCommand(ExportAsync);
        RefreshCommand = new AsyncRelayCommand(LoadAsync);
    }

    public ObservableCollection<Driver> Drivers { get; } = [];

    public ObservableCollection<Trip> DriverSchedule { get; } = [];

    public ObservableCollection<string> DriverStatuses { get; } = ["Available", "Assigned", "Off Duty"];

    public Driver? SelectedDriver
    {
        get => _selectedDriver;
        set
        {
            if (SetProperty(ref _selectedDriver, value))
            {
                ((AsyncRelayCommand)DeleteCommand).RaiseCanExecuteChanged();
                _ = LoadScheduleAsync();
            }
        }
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
            ReplaceCollection(Drivers, await _dataService.GetDriversAsync());
            SelectedDriver ??= Drivers.FirstOrDefault();
            if (SelectedDriver is null)
            {
                CreateNewDriver();
            }

            StatusMessage = "Drivers loaded.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void CreateNewDriver()
    {
        SelectedDriver = new Driver();
        StatusMessage = "New driver ready.";
    }

    private async Task SaveAsync()
    {
        if (SelectedDriver is null || string.IsNullOrWhiteSpace(SelectedDriver.Name))
        {
            StatusMessage = "Driver name is required.";
            return;
        }

        await _dataService.SaveDriverAsync(SelectedDriver);
        await LoadAsync();
        await _refreshApp();
        StatusMessage = "Driver saved.";
    }

    private async Task DeleteAsync()
    {
        if (SelectedDriver is null || SelectedDriver.Id == 0)
        {
            return;
        }

        await _dataService.DeleteDriverAsync(SelectedDriver.Id);
        SelectedDriver = null;
        DriverSchedule.Clear();
        await LoadAsync();
        await _refreshApp();
        StatusMessage = "Driver deleted.";
    }

    private async Task LoadScheduleAsync()
    {
        DriverSchedule.Clear();
        if (SelectedDriver is null || SelectedDriver.Id == 0)
        {
            return;
        }

        var trips = await _dataService.GetTripsAsync();
        ReplaceCollection(DriverSchedule, trips.Where(x => x.DriverId == SelectedDriver.Id));
    }

    private async Task ExportAsync()
    {
        var path = await _csvExportService.ExportAsync("drivers", Drivers);
        StatusMessage = $"Drivers exported to {path}.";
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

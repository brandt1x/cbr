using System.Collections.ObjectModel;
using System.Windows.Input;
using FleetOps.Infrastructure;
using FleetOps.Models;
using FleetOps.Services;

namespace FleetOps.ViewModels;

public sealed class VehiclesViewModel : ViewModelBase
{
    private readonly FleetOpsDataService _dataService;
    private readonly CsvExportService _csvExportService;
    private readonly Func<Task> _refreshApp;
    private Vehicle? _selectedVehicle;

    public VehiclesViewModel(FleetOpsDataService dataService, CsvExportService csvExportService, Func<Task> refreshApp)
    {
        _dataService = dataService;
        _csvExportService = csvExportService;
        _refreshApp = refreshApp;

        NewCommand = new RelayCommand(CreateNewVehicle);
        SaveCommand = new AsyncRelayCommand(SaveAsync);
        DeleteCommand = new AsyncRelayCommand(DeleteAsync, () => SelectedVehicle is not null && SelectedVehicle.Id > 0);
        ExportCommand = new AsyncRelayCommand(ExportAsync);
        RefreshCommand = new AsyncRelayCommand(LoadAsync);
    }

    public ObservableCollection<Vehicle> Vehicles { get; } = [];

    public ObservableCollection<string> VehicleTypes { get; } = ["Sedan", "SUV", "Van", "Mini Coach"];

    public ObservableCollection<string> VehicleStatuses { get; } = ["Available", "Assigned", "Maintenance"];

    public Vehicle? SelectedVehicle
    {
        get => _selectedVehicle;
        set
        {
            if (SetProperty(ref _selectedVehicle, value))
            {
                ((AsyncRelayCommand)DeleteCommand).RaiseCanExecuteChanged();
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
            ReplaceCollection(Vehicles, await _dataService.GetVehiclesAsync());
            SelectedVehicle ??= Vehicles.FirstOrDefault();
            if (SelectedVehicle is null)
            {
                CreateNewVehicle();
            }

            StatusMessage = "Vehicles loaded.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void CreateNewVehicle()
    {
        SelectedVehicle = new Vehicle();
        StatusMessage = "New vehicle ready.";
    }

    private async Task SaveAsync()
    {
        if (SelectedVehicle is null || string.IsNullOrWhiteSpace(SelectedVehicle.Name))
        {
            StatusMessage = "Vehicle name is required.";
            return;
        }

        await _dataService.SaveVehicleAsync(SelectedVehicle);
        await LoadAsync();
        await _refreshApp();
        StatusMessage = "Vehicle saved.";
    }

    private async Task DeleteAsync()
    {
        if (SelectedVehicle is null || SelectedVehicle.Id == 0)
        {
            return;
        }

        await _dataService.DeleteVehicleAsync(SelectedVehicle.Id);
        SelectedVehicle = null;
        await LoadAsync();
        await _refreshApp();
        StatusMessage = "Vehicle deleted.";
    }

    private async Task ExportAsync()
    {
        var path = await _csvExportService.ExportAsync("vehicles", Vehicles);
        StatusMessage = $"Vehicles exported to {path}.";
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

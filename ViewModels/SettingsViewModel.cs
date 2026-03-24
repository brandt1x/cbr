using System.Windows.Input;
using FleetOps.Infrastructure;
using FleetOps.Models;
using FleetOps.Services;

namespace FleetOps.ViewModels;

public sealed class SettingsViewModel : ViewModelBase
{
    private readonly FleetOpsDataService _dataService;
    private readonly Func<Task> _refreshApp;
    private PricingSettings _settings = new();

    public SettingsViewModel(FleetOpsDataService dataService, Func<Task> refreshApp)
    {
        _dataService = dataService;
        _refreshApp = refreshApp;

        SaveCommand = new AsyncRelayCommand(SaveAsync);
        RefreshCommand = new AsyncRelayCommand(LoadAsync);
        ResetDefaultsCommand = new RelayCommand(ResetDefaults);
    }

    public PricingSettings Settings
    {
        get => _settings;
        set => SetProperty(ref _settings, value);
    }

    public ICommand SaveCommand { get; }

    public ICommand RefreshCommand { get; }

    public ICommand ResetDefaultsCommand { get; }

    public async Task LoadAsync()
    {
        IsBusy = true;
        try
        {
            Settings = await _dataService.GetPricingSettingsAsync();
            StatusMessage = "Settings loaded.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task SaveAsync()
    {
        await _dataService.SavePricingSettingsAsync(Settings);
        await _refreshApp();
        StatusMessage = "Pricing settings saved.";
    }

    private void ResetDefaults()
    {
        Settings = new PricingSettings();
        StatusMessage = "Default pricing restored in the editor.";
    }
}

using System.Collections.ObjectModel;
using System.Windows.Input;
using FleetOps.Infrastructure;
using FleetOps.Models;
using FleetOps.Services;

namespace FleetOps.ViewModels;

public sealed class QuotesViewModel : ViewModelBase
{
    private readonly FleetOpsDataService _dataService;
    private readonly CsvExportService _csvExportService;
    private readonly Func<Task> _refreshApp;
    private Quote? _selectedQuote;
    private PricingSettings _defaults = new();

    public QuotesViewModel(FleetOpsDataService dataService, CsvExportService csvExportService, Func<Task> refreshApp)
    {
        _dataService = dataService;
        _csvExportService = csvExportService;
        _refreshApp = refreshApp;

        NewCommand = new RelayCommand(CreateNewQuote);
        SaveCommand = new AsyncRelayCommand(SaveAsync);
        DeleteCommand = new AsyncRelayCommand(DeleteAsync, () => SelectedQuote is not null);
        ConvertToBookingCommand = new AsyncRelayCommand(ConvertToBookingAsync, () => SelectedQuote is not null && SelectedQuote.Id > 0);
        ExportCommand = new AsyncRelayCommand(ExportAsync);
        RefreshCommand = new AsyncRelayCommand(LoadAsync);
    }

    public ObservableCollection<Quote> Quotes { get; } = [];

    public ObservableCollection<Customer> Customers { get; } = [];

    public ObservableCollection<string> VehicleTypes { get; } = ["Sedan", "SUV", "Van", "Mini Coach"];

    public Quote? SelectedQuote
    {
        get => _selectedQuote;
        set
        {
            if (SetProperty(ref _selectedQuote, value))
            {
                RaiseCommandState();
            }
        }
    }

    public ICommand NewCommand { get; }

    public ICommand SaveCommand { get; }

    public ICommand DeleteCommand { get; }

    public ICommand ConvertToBookingCommand { get; }

    public ICommand ExportCommand { get; }

    public ICommand RefreshCommand { get; }

    public async Task LoadAsync()
    {
        IsBusy = true;
        try
        {
            _defaults = await _dataService.GetPricingSettingsAsync();
            ReplaceCollection(Customers, await _dataService.GetCustomersAsync());
            ReplaceCollection(Quotes, await _dataService.GetQuotesAsync());
            SelectedQuote ??= Quotes.FirstOrDefault();
            if (SelectedQuote is null)
            {
                CreateNewQuote();
            }

            StatusMessage = "Quotes loaded.";
            RaiseCommandState();
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void CreateNewQuote()
    {
        var customer = Customers.FirstOrDefault();
        SelectedQuote = new Quote
        {
            CustomerId = customer?.Id ?? 0,
            CustomerName = customer?.Name ?? string.Empty,
            VehicleType = VehicleTypes.First(),
            BaseRate = _defaults.BaseRate,
            PerHourRate = _defaults.PerHourRate,
            PerMileRate = _defaults.PerMileRate,
            FuelSurchargePercent = _defaults.FuelSurchargePercent,
            GratuityPercent = _defaults.GratuityPercent,
            TaxRate = _defaults.TaxRate,
            ExtraFees = _defaults.ExtraFees,
            CreatedAt = DateTime.Now,
            Status = "Draft"
        };
        SelectedQuote.Recalculate();
        StatusMessage = "New quote ready.";
    }

    private async Task SaveAsync()
    {
        if (SelectedQuote is null || SelectedQuote.CustomerId == 0)
        {
            StatusMessage = "Select a customer before saving.";
            return;
        }

        var customer = Customers.FirstOrDefault(x => x.Id == SelectedQuote.CustomerId);
        SelectedQuote.CustomerName = customer?.Name ?? string.Empty;
        await _dataService.SaveQuoteAsync(SelectedQuote);
        await LoadAsync();
        SelectedQuote = Quotes.FirstOrDefault(x => x.Id == SelectedQuote.Id) ?? Quotes.FirstOrDefault();
        await _refreshApp();
        StatusMessage = "Quote saved.";
    }

    private async Task DeleteAsync()
    {
        if (SelectedQuote is null || SelectedQuote.Id == 0)
        {
            return;
        }

        await _dataService.DeleteQuoteAsync(SelectedQuote.Id);
        SelectedQuote = null;
        await LoadAsync();
        await _refreshApp();
        StatusMessage = "Quote deleted.";
    }

    private async Task ConvertToBookingAsync()
    {
        if (SelectedQuote is null || SelectedQuote.Id == 0)
        {
            return;
        }

        await _dataService.ConvertQuoteToBookingAsync(SelectedQuote.Id);
        await _refreshApp();
        await LoadAsync();
        StatusMessage = "Quote converted to booking and trip.";
    }

    private async Task ExportAsync()
    {
        var path = await _csvExportService.ExportAsync("quotes", Quotes);
        StatusMessage = $"Quotes exported to {path}.";
    }

    private void RaiseCommandState()
    {
        ((AsyncRelayCommand)DeleteCommand).RaiseCanExecuteChanged();
        ((AsyncRelayCommand)ConvertToBookingCommand).RaiseCanExecuteChanged();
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

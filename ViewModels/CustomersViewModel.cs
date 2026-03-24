using System.Collections.ObjectModel;
using System.Windows.Input;
using FleetOps.Infrastructure;
using FleetOps.Models;
using FleetOps.Services;

namespace FleetOps.ViewModels;

public sealed class CustomersViewModel : ViewModelBase
{
    private readonly FleetOpsDataService _dataService;
    private readonly CsvExportService _csvExportService;
    private readonly Func<Task> _refreshApp;
    private Customer? _selectedCustomer;

    public CustomersViewModel(FleetOpsDataService dataService, CsvExportService csvExportService, Func<Task> refreshApp)
    {
        _dataService = dataService;
        _csvExportService = csvExportService;
        _refreshApp = refreshApp;

        NewCommand = new RelayCommand(CreateNewCustomer);
        SaveCommand = new AsyncRelayCommand(SaveAsync);
        DeleteCommand = new AsyncRelayCommand(DeleteAsync, () => SelectedCustomer is not null && SelectedCustomer.Id > 0);
        ExportCommand = new AsyncRelayCommand(ExportAsync);
        RefreshCommand = new AsyncRelayCommand(LoadAsync);
    }

    public ObservableCollection<Customer> Customers { get; } = [];

    public ObservableCollection<Quote> QuoteHistory { get; } = [];

    public ObservableCollection<Booking> BookingHistory { get; } = [];

    public Customer? SelectedCustomer
    {
        get => _selectedCustomer;
        set
        {
            if (SetProperty(ref _selectedCustomer, value))
            {
                ((AsyncRelayCommand)DeleteCommand).RaiseCanExecuteChanged();
                _ = LoadHistoryAsync();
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
            ReplaceCollection(Customers, await _dataService.GetCustomersAsync());
            SelectedCustomer ??= Customers.FirstOrDefault();
            if (SelectedCustomer is null)
            {
                CreateNewCustomer();
            }

            StatusMessage = "Customers loaded.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void CreateNewCustomer()
    {
        SelectedCustomer = new Customer();
        StatusMessage = "New customer ready.";
    }

    private async Task SaveAsync()
    {
        if (SelectedCustomer is null || string.IsNullOrWhiteSpace(SelectedCustomer.Name))
        {
            StatusMessage = "Customer name is required.";
            return;
        }

        await _dataService.SaveCustomerAsync(SelectedCustomer);
        await LoadAsync();
        await _refreshApp();
        StatusMessage = "Customer saved.";
    }

    private async Task DeleteAsync()
    {
        if (SelectedCustomer is null || SelectedCustomer.Id == 0)
        {
            return;
        }

        await _dataService.DeleteCustomerAsync(SelectedCustomer.Id);
        SelectedCustomer = null;
        QuoteHistory.Clear();
        BookingHistory.Clear();
        await LoadAsync();
        await _refreshApp();
        StatusMessage = "Customer deleted.";
    }

    private async Task LoadHistoryAsync()
    {
        QuoteHistory.Clear();
        BookingHistory.Clear();

        if (SelectedCustomer is null || SelectedCustomer.Id == 0)
        {
            return;
        }

        var quotes = await _dataService.GetCustomerQuoteHistoryAsync(SelectedCustomer.Id);
        var bookings = await _dataService.GetCustomerBookingHistoryAsync(SelectedCustomer.Id);
        ReplaceCollection(QuoteHistory, quotes);
        ReplaceCollection(BookingHistory, bookings);
    }

    private async Task ExportAsync()
    {
        var path = await _csvExportService.ExportAsync("customers", Customers);
        StatusMessage = $"Customers exported to {path}.";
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

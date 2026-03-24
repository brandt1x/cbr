using System.Collections.ObjectModel;
using System.Windows.Input;
using FleetOps.Infrastructure;
using FleetOps.Models;
using FleetOps.Services;

namespace FleetOps.ViewModels;

public sealed class InvoicesViewModel : ViewModelBase
{
    private readonly FleetOpsDataService _dataService;
    private readonly CsvExportService _csvExportService;
    private readonly Func<Task> _refreshApp;
    private Invoice? _selectedInvoice;
    private Booking? _selectedBooking;
    private decimal _paymentAmount;
    private string _paymentMethod = "Card";
    private string _paymentNotes = string.Empty;

    public InvoicesViewModel(FleetOpsDataService dataService, CsvExportService csvExportService, Func<Task> refreshApp)
    {
        _dataService = dataService;
        _csvExportService = csvExportService;
        _refreshApp = refreshApp;

        GenerateInvoiceCommand = new AsyncRelayCommand(GenerateInvoiceAsync, () => SelectedBooking is not null && SelectedBooking.Id > 0);
        SaveCommand = new AsyncRelayCommand(SaveAsync, () => SelectedInvoice is not null && SelectedInvoice.Id > 0);
        DeleteCommand = new AsyncRelayCommand(DeleteAsync, () => SelectedInvoice is not null && SelectedInvoice.Id > 0);
        AddPaymentCommand = new AsyncRelayCommand(AddPaymentAsync, () => SelectedInvoice is not null && SelectedInvoice.Id > 0 && PaymentAmount > 0);
        ExportCommand = new AsyncRelayCommand(ExportAsync);
        RefreshCommand = new AsyncRelayCommand(LoadAsync);
    }

    public ObservableCollection<Booking> Bookings { get; } = [];

    public ObservableCollection<Invoice> Invoices { get; } = [];

    public ObservableCollection<Payment> Payments { get; } = [];

    public ObservableCollection<string> PaymentMethods { get; } = ["Card", "ACH", "Cash", "Check"];

    public Booking? SelectedBooking
    {
        get => _selectedBooking;
        set
        {
            if (SetProperty(ref _selectedBooking, value))
            {
                RaiseCommandState();
            }
        }
    }

    public Invoice? SelectedInvoice
    {
        get => _selectedInvoice;
        set
        {
            if (SetProperty(ref _selectedInvoice, value))
            {
                RaiseCommandState();
                _ = LoadPaymentsAsync();
            }
        }
    }

    public decimal PaymentAmount
    {
        get => _paymentAmount;
        set
        {
            if (SetProperty(ref _paymentAmount, value))
            {
                RaiseCommandState();
            }
        }
    }

    public string PaymentMethod
    {
        get => _paymentMethod;
        set => SetProperty(ref _paymentMethod, value);
    }

    public string PaymentNotes
    {
        get => _paymentNotes;
        set => SetProperty(ref _paymentNotes, value);
    }

    public ICommand GenerateInvoiceCommand { get; }

    public ICommand SaveCommand { get; }

    public ICommand DeleteCommand { get; }

    public ICommand AddPaymentCommand { get; }

    public ICommand ExportCommand { get; }

    public ICommand RefreshCommand { get; }

    public async Task LoadAsync()
    {
        IsBusy = true;
        try
        {
            ReplaceCollection(Bookings, await _dataService.GetBookingsAsync());
            ReplaceCollection(Invoices, await _dataService.GetInvoicesAsync());
            SelectedBooking ??= Bookings.FirstOrDefault();
            SelectedInvoice ??= Invoices.FirstOrDefault();
            StatusMessage = "Invoices loaded.";
            RaiseCommandState();
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task GenerateInvoiceAsync()
    {
        if (SelectedBooking is null)
        {
            return;
        }

        var invoiceId = await _dataService.GenerateInvoiceFromBookingAsync(SelectedBooking.Id);
        await LoadAsync();
        SelectedInvoice = Invoices.FirstOrDefault(x => x.Id == invoiceId);
        await _refreshApp();
        StatusMessage = "Invoice generated from booking.";
    }

    private async Task SaveAsync()
    {
        if (SelectedInvoice is null)
        {
            return;
        }

        await _dataService.SaveInvoiceAsync(SelectedInvoice);
        await LoadAsync();
        await _refreshApp();
        StatusMessage = "Invoice saved.";
    }

    private async Task DeleteAsync()
    {
        if (SelectedInvoice is null)
        {
            return;
        }

        await _dataService.DeleteInvoiceAsync(SelectedInvoice.Id);
        SelectedInvoice = null;
        Payments.Clear();
        await LoadAsync();
        await _refreshApp();
        StatusMessage = "Invoice deleted.";
    }

    private async Task AddPaymentAsync()
    {
        if (SelectedInvoice is null || PaymentAmount <= 0)
        {
            return;
        }

        await _dataService.AddPaymentAsync(SelectedInvoice.Id, PaymentAmount, PaymentMethod, PaymentNotes);
        PaymentAmount = 0m;
        PaymentNotes = string.Empty;
        await LoadAsync();
        await _refreshApp();
        StatusMessage = "Payment recorded.";
    }

    private async Task LoadPaymentsAsync()
    {
        Payments.Clear();
        if (SelectedInvoice is null || SelectedInvoice.Id == 0)
        {
            return;
        }

        ReplaceCollection(Payments, await _dataService.GetPaymentsAsync(SelectedInvoice.Id));
    }

    private async Task ExportAsync()
    {
        var path = await _csvExportService.ExportAsync("invoices", Invoices);
        StatusMessage = $"Invoices exported to {path}.";
    }

    private void RaiseCommandState()
    {
        ((AsyncRelayCommand)GenerateInvoiceCommand).RaiseCanExecuteChanged();
        ((AsyncRelayCommand)SaveCommand).RaiseCanExecuteChanged();
        ((AsyncRelayCommand)DeleteCommand).RaiseCanExecuteChanged();
        ((AsyncRelayCommand)AddPaymentCommand).RaiseCanExecuteChanged();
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

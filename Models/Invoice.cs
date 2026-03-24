using FleetOps.Infrastructure;

namespace FleetOps.Models;

public sealed class Invoice : ObservableObject
{
    private int _id;
    private int _bookingId;
    private string _invoiceNumber = string.Empty;
    private string _customerName = string.Empty;
    private decimal _totalAmount;
    private decimal _depositAmount;
    private decimal _amountPaid;
    private decimal _balanceAmount;
    private string _status = "Unpaid";
    private DateTime _issuedAt = DateTime.Now;
    private DateTime _dueAt = DateTime.Now.AddDays(7);
    private string _notes = string.Empty;

    public int Id
    {
        get => _id;
        set => SetProperty(ref _id, value);
    }

    public int BookingId
    {
        get => _bookingId;
        set => SetProperty(ref _bookingId, value);
    }

    public string InvoiceNumber
    {
        get => _invoiceNumber;
        set => SetProperty(ref _invoiceNumber, value);
    }

    public string CustomerName
    {
        get => _customerName;
        set => SetProperty(ref _customerName, value);
    }

    public decimal TotalAmount
    {
        get => _totalAmount;
        set => SetProperty(ref _totalAmount, value);
    }

    public decimal DepositAmount
    {
        get => _depositAmount;
        set => SetProperty(ref _depositAmount, value);
    }

    public decimal AmountPaid
    {
        get => _amountPaid;
        set => SetProperty(ref _amountPaid, value);
    }

    public decimal BalanceAmount
    {
        get => _balanceAmount;
        set => SetProperty(ref _balanceAmount, value);
    }

    public string Status
    {
        get => _status;
        set => SetProperty(ref _status, value);
    }

    public DateTime IssuedAt
    {
        get => _issuedAt;
        set => SetProperty(ref _issuedAt, value);
    }

    public DateTime DueAt
    {
        get => _dueAt;
        set => SetProperty(ref _dueAt, value);
    }

    public string Notes
    {
        get => _notes;
        set => SetProperty(ref _notes, value);
    }
}

using FleetOps.Infrastructure;

namespace FleetOps.Models;

public sealed class Booking : ObservableObject
{
    private int _id;
    private int? _quoteId;
    private int _customerId;
    private string _customerName = string.Empty;
    private int? _tripId;
    private DateTime _createdAt = DateTime.Now;
    private DateTime _startTime = DateTime.Now.AddDays(1);
    private DateTime _endTime = DateTime.Now.AddDays(1).AddHours(2);
    private decimal _amount;
    private decimal _depositAmount;
    private decimal _balanceAmount;
    private string _status = "Confirmed";
    private string _notes = string.Empty;

    public int Id
    {
        get => _id;
        set => SetProperty(ref _id, value);
    }

    public int? QuoteId
    {
        get => _quoteId;
        set => SetProperty(ref _quoteId, value);
    }

    public int CustomerId
    {
        get => _customerId;
        set => SetProperty(ref _customerId, value);
    }

    public string CustomerName
    {
        get => _customerName;
        set => SetProperty(ref _customerName, value);
    }

    public int? TripId
    {
        get => _tripId;
        set => SetProperty(ref _tripId, value);
    }

    public DateTime CreatedAt
    {
        get => _createdAt;
        set => SetProperty(ref _createdAt, value);
    }

    public DateTime StartTime
    {
        get => _startTime;
        set => SetProperty(ref _startTime, value);
    }

    public DateTime EndTime
    {
        get => _endTime;
        set => SetProperty(ref _endTime, value);
    }

    public decimal Amount
    {
        get => _amount;
        set => SetProperty(ref _amount, value);
    }

    public decimal DepositAmount
    {
        get => _depositAmount;
        set => SetProperty(ref _depositAmount, value);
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

    public string Notes
    {
        get => _notes;
        set => SetProperty(ref _notes, value);
    }
}

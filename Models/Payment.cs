using FleetOps.Infrastructure;

namespace FleetOps.Models;

public sealed class Payment : ObservableObject
{
    private int _id;
    private int _invoiceId;
    private decimal _amount;
    private DateTime _paidAt = DateTime.Now;
    private string _method = "Card";
    private string _notes = string.Empty;

    public int Id
    {
        get => _id;
        set => SetProperty(ref _id, value);
    }

    public int InvoiceId
    {
        get => _invoiceId;
        set => SetProperty(ref _invoiceId, value);
    }

    public decimal Amount
    {
        get => _amount;
        set => SetProperty(ref _amount, value);
    }

    public DateTime PaidAt
    {
        get => _paidAt;
        set => SetProperty(ref _paidAt, value);
    }

    public string Method
    {
        get => _method;
        set => SetProperty(ref _method, value);
    }

    public string Notes
    {
        get => _notes;
        set => SetProperty(ref _notes, value);
    }
}

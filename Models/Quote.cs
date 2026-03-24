using FleetOps.Infrastructure;

namespace FleetOps.Models;

public sealed class Quote : ObservableObject
{
    private int _id;
    private int _customerId;
    private string _customerName = string.Empty;
    private decimal _hours;
    private decimal _miles;
    private string _vehicleType = "Sedan";
    private decimal _baseRate;
    private decimal _perHourRate;
    private decimal _perMileRate;
    private decimal _fuelSurchargePercent;
    private decimal _gratuityPercent;
    private decimal _extraFees;
    private decimal _taxRate;
    private decimal _subTotal;
    private decimal _total;
    private string _status = "Draft";
    private DateTime _createdAt = DateTime.Now;
    private string _notes = string.Empty;

    public int Id
    {
        get => _id;
        set => SetProperty(ref _id, value);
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

    public decimal Hours
    {
        get => _hours;
        set
        {
            if (SetProperty(ref _hours, value))
            {
                Recalculate();
            }
        }
    }

    public decimal Miles
    {
        get => _miles;
        set
        {
            if (SetProperty(ref _miles, value))
            {
                Recalculate();
            }
        }
    }

    public string VehicleType
    {
        get => _vehicleType;
        set => SetProperty(ref _vehicleType, value);
    }

    public decimal BaseRate
    {
        get => _baseRate;
        set
        {
            if (SetProperty(ref _baseRate, value))
            {
                Recalculate();
            }
        }
    }

    public decimal PerHourRate
    {
        get => _perHourRate;
        set
        {
            if (SetProperty(ref _perHourRate, value))
            {
                Recalculate();
            }
        }
    }

    public decimal PerMileRate
    {
        get => _perMileRate;
        set
        {
            if (SetProperty(ref _perMileRate, value))
            {
                Recalculate();
            }
        }
    }

    public decimal FuelSurchargePercent
    {
        get => _fuelSurchargePercent;
        set
        {
            if (SetProperty(ref _fuelSurchargePercent, value))
            {
                Recalculate();
            }
        }
    }

    public decimal GratuityPercent
    {
        get => _gratuityPercent;
        set
        {
            if (SetProperty(ref _gratuityPercent, value))
            {
                Recalculate();
            }
        }
    }

    public decimal ExtraFees
    {
        get => _extraFees;
        set
        {
            if (SetProperty(ref _extraFees, value))
            {
                Recalculate();
            }
        }
    }

    public decimal TaxRate
    {
        get => _taxRate;
        set
        {
            if (SetProperty(ref _taxRate, value))
            {
                Recalculate();
            }
        }
    }

    public decimal SubTotal
    {
        get => _subTotal;
        private set => SetProperty(ref _subTotal, value);
    }

    public decimal Total
    {
        get => _total;
        private set => SetProperty(ref _total, value);
    }

    public string Status
    {
        get => _status;
        set => SetProperty(ref _status, value);
    }

    public DateTime CreatedAt
    {
        get => _createdAt;
        set => SetProperty(ref _createdAt, value);
    }

    public string Notes
    {
        get => _notes;
        set => SetProperty(ref _notes, value);
    }

    public void Recalculate()
    {
        var baseTotal = BaseRate + (Hours * PerHourRate) + (Miles * PerMileRate) + ExtraFees;
        var fuelAmount = baseTotal * (FuelSurchargePercent / 100m);
        var gratuityAmount = baseTotal * (GratuityPercent / 100m);
        var taxedAmount = (baseTotal + fuelAmount + gratuityAmount) * (TaxRate / 100m);
        SubTotal = Math.Round(baseTotal + fuelAmount + gratuityAmount, 2);
        Total = Math.Round(SubTotal + taxedAmount, 2);
    }
}

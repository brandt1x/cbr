using FleetOps.Infrastructure;

namespace FleetOps.Models;

public sealed class PricingSettings : ObservableObject
{
    private decimal _baseRate = 95m;
    private decimal _perHourRate = 65m;
    private decimal _perMileRate = 3.25m;
    private decimal _fuelSurchargePercent = 7m;
    private decimal _gratuityPercent = 18m;
    private decimal _taxRate = 8.25m;
    private decimal _extraFees = 0m;

    public decimal BaseRate
    {
        get => _baseRate;
        set => SetProperty(ref _baseRate, value);
    }

    public decimal PerHourRate
    {
        get => _perHourRate;
        set => SetProperty(ref _perHourRate, value);
    }

    public decimal PerMileRate
    {
        get => _perMileRate;
        set => SetProperty(ref _perMileRate, value);
    }

    public decimal FuelSurchargePercent
    {
        get => _fuelSurchargePercent;
        set => SetProperty(ref _fuelSurchargePercent, value);
    }

    public decimal GratuityPercent
    {
        get => _gratuityPercent;
        set => SetProperty(ref _gratuityPercent, value);
    }

    public decimal TaxRate
    {
        get => _taxRate;
        set => SetProperty(ref _taxRate, value);
    }

    public decimal ExtraFees
    {
        get => _extraFees;
        set => SetProperty(ref _extraFees, value);
    }
}

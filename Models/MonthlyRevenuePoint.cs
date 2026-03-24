namespace FleetOps.Models;

public sealed class MonthlyRevenuePoint
{
    public string Label { get; set; } = string.Empty;

    public decimal Revenue { get; set; }

    public double Height { get; set; }
}

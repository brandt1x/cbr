namespace FleetOps.Models;

public sealed class DashboardSnapshot
{
    public decimal TotalRevenue { get; set; }

    public int UpcomingTrips { get; set; }

    public int ActiveBookings { get; set; }

    public List<MonthlyRevenuePoint> RevenueByMonth { get; set; } = [];

    public List<Trip> UpcomingTripItems { get; set; } = [];

    public List<Booking> ActiveBookingItems { get; set; } = [];
}

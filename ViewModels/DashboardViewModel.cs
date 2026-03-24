using System.Collections.ObjectModel;
using System.Windows.Input;
using FleetOps.Infrastructure;
using FleetOps.Models;
using FleetOps.Services;

namespace FleetOps.ViewModels;

public sealed class DashboardViewModel : ViewModelBase
{
    private readonly FleetOpsDataService _dataService;
    private decimal _totalRevenue;
    private int _upcomingTripsCount;
    private int _activeBookingsCount;

    public DashboardViewModel(FleetOpsDataService dataService)
    {
        _dataService = dataService;
        RefreshCommand = new AsyncRelayCommand(LoadAsync);
    }

    public ObservableCollection<MonthlyRevenuePoint> RevenuePoints { get; } = [];

    public ObservableCollection<Trip> UpcomingTrips { get; } = [];

    public ObservableCollection<Booking> ActiveBookings { get; } = [];

    public decimal TotalRevenue
    {
        get => _totalRevenue;
        set => SetProperty(ref _totalRevenue, value);
    }

    public int UpcomingTripsCount
    {
        get => _upcomingTripsCount;
        set => SetProperty(ref _upcomingTripsCount, value);
    }

    public int ActiveBookingsCount
    {
        get => _activeBookingsCount;
        set => SetProperty(ref _activeBookingsCount, value);
    }

    public ICommand RefreshCommand { get; }

    public async Task LoadAsync()
    {
        IsBusy = true;
        try
        {
            var snapshot = await _dataService.GetDashboardAsync();
            TotalRevenue = snapshot.TotalRevenue;
            UpcomingTripsCount = snapshot.UpcomingTrips;
            ActiveBookingsCount = snapshot.ActiveBookings;

            ReplaceCollection(RevenuePoints, snapshot.RevenueByMonth);
            ReplaceCollection(UpcomingTrips, snapshot.UpcomingTripItems);
            ReplaceCollection(ActiveBookings, snapshot.ActiveBookingItems);
            StatusMessage = "Dashboard updated.";
        }
        finally
        {
            IsBusy = false;
        }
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

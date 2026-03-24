using FleetOps.Infrastructure;

namespace FleetOps.Models;

public sealed class TripStop : ObservableObject
{
    private int _id;
    private int _tripId;
    private int _stopOrder;
    private string _location = string.Empty;
    private string _notes = string.Empty;

    public int Id
    {
        get => _id;
        set => SetProperty(ref _id, value);
    }

    public int TripId
    {
        get => _tripId;
        set => SetProperty(ref _tripId, value);
    }

    public int StopOrder
    {
        get => _stopOrder;
        set => SetProperty(ref _stopOrder, value);
    }

    public string Location
    {
        get => _location;
        set => SetProperty(ref _location, value);
    }

    public string Notes
    {
        get => _notes;
        set => SetProperty(ref _notes, value);
    }
}

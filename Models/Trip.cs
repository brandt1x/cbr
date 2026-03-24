using FleetOps.Infrastructure;

namespace FleetOps.Models;

public sealed class Trip : ObservableObject
{
    private int _id;
    private int? _bookingId;
    private int _customerId;
    private string _customerName = string.Empty;
    private string _title = "New Trip";
    private DateTime _startTime = DateTime.Now.AddDays(1);
    private DateTime _endTime = DateTime.Now.AddDays(1).AddHours(2);
    private string _status = "Pending";
    private int? _driverId;
    private string _driverName = string.Empty;
    private int? _vehicleId;
    private string _vehicleName = string.Empty;
    private string _origin = string.Empty;
    private string _destination = string.Empty;
    private string _notes = string.Empty;

    public int Id
    {
        get => _id;
        set => SetProperty(ref _id, value);
    }

    public int? BookingId
    {
        get => _bookingId;
        set => SetProperty(ref _bookingId, value);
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

    public string Title
    {
        get => _title;
        set => SetProperty(ref _title, value);
    }

    public DateTime StartTime
    {
        get => _startTime;
        set
        {
            if (SetProperty(ref _startTime, value))
            {
                OnPropertyChanged(nameof(StartTimeText));
            }
        }
    }

    public DateTime EndTime
    {
        get => _endTime;
        set
        {
            if (SetProperty(ref _endTime, value))
            {
                OnPropertyChanged(nameof(EndTimeText));
            }
        }
    }

    public string StartTimeText
    {
        get => StartTime.ToString("yyyy-MM-dd HH:mm");
        set
        {
            if (DateTime.TryParse(value, out var parsed))
            {
                StartTime = parsed;
            }
        }
    }

    public string EndTimeText
    {
        get => EndTime.ToString("yyyy-MM-dd HH:mm");
        set
        {
            if (DateTime.TryParse(value, out var parsed))
            {
                EndTime = parsed;
            }
        }
    }

    public string Status
    {
        get => _status;
        set => SetProperty(ref _status, value);
    }

    public int? DriverId
    {
        get => _driverId;
        set => SetProperty(ref _driverId, value);
    }

    public string DriverName
    {
        get => _driverName;
        set => SetProperty(ref _driverName, value);
    }

    public int? VehicleId
    {
        get => _vehicleId;
        set => SetProperty(ref _vehicleId, value);
    }

    public string VehicleName
    {
        get => _vehicleName;
        set => SetProperty(ref _vehicleName, value);
    }

    public string Origin
    {
        get => _origin;
        set => SetProperty(ref _origin, value);
    }

    public string Destination
    {
        get => _destination;
        set => SetProperty(ref _destination, value);
    }

    public string Notes
    {
        get => _notes;
        set => SetProperty(ref _notes, value);
    }
}

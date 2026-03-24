using FleetOps.Infrastructure;

namespace FleetOps.Models;

public sealed class Vehicle : ObservableObject
{
    private int _id;
    private string _name = string.Empty;
    private string _type = "SUV";
    private int _capacity = 4;
    private string _status = "Available";
    private string _notes = string.Empty;

    public int Id
    {
        get => _id;
        set => SetProperty(ref _id, value);
    }

    public string Name
    {
        get => _name;
        set => SetProperty(ref _name, value);
    }

    public string Type
    {
        get => _type;
        set => SetProperty(ref _type, value);
    }

    public int Capacity
    {
        get => _capacity;
        set => SetProperty(ref _capacity, value);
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

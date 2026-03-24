namespace FleetOps.Models;

public sealed class ConflictItem
{
    public string ResourceType { get; set; } = string.Empty;

    public string ResourceName { get; set; } = string.Empty;

    public string TripA { get; set; } = string.Empty;

    public string TripB { get; set; } = string.Empty;

    public string TimeRange { get; set; } = string.Empty;
}

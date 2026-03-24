using FleetOps.Infrastructure;

namespace FleetOps.Models;

public sealed class NavigationItem : ObservableObject
{
    private bool _isSelected;

    public required string Key { get; init; }

    public required string Label { get; init; }

    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }
}

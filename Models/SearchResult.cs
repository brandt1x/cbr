namespace FleetOps.Models;

public sealed class SearchResult
{
    public string Module { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;

    public string Subtitle { get; set; } = string.Empty;

    public override string ToString() => $"{Module}: {Title} {Subtitle}".Trim();
}

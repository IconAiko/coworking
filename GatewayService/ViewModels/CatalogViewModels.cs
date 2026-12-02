namespace GatewayService.ViewModels;

public class CatalogViewModel
{
    public string? Search { get; set; }
    public long? ResourceTypeId { get; set; }
    public List<ResourceTypeInfo> ResourceTypes { get; set; } = [];
    public int? MinCapacity { get; set; }
    public decimal? MaxPrice { get; set; }
    public List<CoworkingCard> Items { get; set; } = [];
}

public record CoworkingCard(CoworkingInfo Coworking, int ResourceCount, decimal? MinPrice);

public class CoworkingDetailsViewModel
{
    public CoworkingInfo Coworking { get; set; } = new();
    public List<ResourceInfo> Resources { get; set; } = [];
    public DateOnly Date { get; set; }
    public TimeOnly Start { get; set; }
    public TimeOnly End { get; set; }
    public long? ResourceTypeId { get; set; }
    public List<ResourceTypeInfo> ResourceTypes { get; set; } = [];
    public int? MinCapacity { get; set; }
    public decimal? MaxPrice { get; set; }
    public bool OnlyFree { get; set; }
    public HashSet<long> BusyIds { get; set; } = [];
    public bool AvailabilityChecked { get; set; }
}

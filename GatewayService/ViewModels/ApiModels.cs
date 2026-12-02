namespace GatewayService.ViewModels;

public class CoworkingInfo
{
    public long Id { get; set; }
    public string Name { get; set; } = "";
    public string Address { get; set; } = "";
    public string ContactPhone { get; set; } = "";
    public string Description { get; set; } = "";
    public TimeOnly OpeningTime { get; set; }
    public TimeOnly ClosingTime { get; set; }
    public int ResourceCount { get; set; }
    public decimal? MinPrice { get; set; }
}

public class ResourceInfo
{
    public long Id { get; set; }
    public string Name { get; set; } = "";
    public string Type { get; set; } = "";
    public long ResourceTypeId { get; set; }
    public string Description { get; set; } = "";
    public int Capacity { get; set; }
    public decimal PricePerHour { get; set; }
    public bool IsAvailable { get; set; }
    public long CoworkingId { get; set; }
    public string CoworkingName { get; set; } = "";
    public TimeOnly OpeningTime { get; set; }
    public TimeOnly ClosingTime { get; set; }
}

public class ResourceTypeInfo
{
    public long Id { get; set; }
    public string Name { get; set; } = "";
}

public class BookingInfo
{
    public long Id { get; set; }
    public long ClientId { get; set; }
    public string ClientName { get; set; } = "";
    public long ResourceId { get; set; }
    public DateTime StartTime { get; set; }
    public DateTime EndTime { get; set; }
    public string Status { get; set; } = "";
}

public class BusyResourcesInfo
{
    public List<long> ResourceIds { get; set; } = [];
}

public record ErrorViewModel(int StatusCode, string Message);

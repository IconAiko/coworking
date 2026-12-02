using System.ComponentModel.DataAnnotations;
using GatewayService.Controllers;

namespace GatewayService.ViewModels;

public class LoginForm : LoginRequest
{
    public string? ReturnUrl { get; set; }
}

public class BookingForm
{
    public long Id { get; set; }
    [Range(1, long.MaxValue, ErrorMessage = "Выберите ресурс")]
    public long ResourceId { get; set; }
    public long CoworkingId { get; set; }
    public DateOnly Date { get; set; }
    public TimeOnly Start { get; set; }
    public TimeOnly End { get; set; }
    public string? CoworkingName { get; set; }
    public List<ResourceInfo> Resources { get; set; } = [];
}

public class CoworkingForm
{
    public long? Id { get; set; }
    [Required(ErrorMessage = "Укажите название")]
    public string Name { get; set; } = "";
    [Required(ErrorMessage = "Укажите адрес")]
    public string Address { get; set; } = "";
    public string? ContactPhone { get; set; }
    public string? Description { get; set; }
    public TimeOnly OpeningTime { get; set; } = new(9, 0);
    public TimeOnly ClosingTime { get; set; } = new(21, 0);
}

public class ResourceForm
{
    public long? Id { get; set; }
    [Required(ErrorMessage = "Укажите название")]
    public string Name { get; set; } = "";
    [Range(1, long.MaxValue, ErrorMessage = "Выберите тип ресурса")]
    public long ResourceTypeId { get; set; }
    public List<ResourceTypeInfo> ResourceTypes { get; set; } = [];
    public string? Description { get; set; }
    [Range(1, int.MaxValue, ErrorMessage = "Вместимость должна быть больше нуля")]
    public int Capacity { get; set; } = 1;
    [Range(typeof(decimal), "0", "99999999.99", ErrorMessage = "Укажите корректную стоимость")]
    public decimal PricePerHour { get; set; }
    [Range(1, long.MaxValue, ErrorMessage = "Выберите коворкинг")]
    public long CoworkingId { get; set; }
    public List<CoworkingInfo> Coworkings { get; set; } = [];
}

public class BookingsListViewModel
{
    public List<BookingInfo> Bookings { get; set; } = [];
    public Dictionary<long, ResourceInfo> Resources { get; set; } = [];
    public string? Status { get; set; }
    public long? ClientId { get; set; }
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
    public bool IsAdmin { get; set; }
}

public class ScheduleViewModel
{
    public ResourceInfo Resource { get; set; } = new();
    public DateOnly Date { get; set; }
    public bool IncludeCancelled { get; set; }
    public BookingsListViewModel List { get; set; } = new() { IsAdmin = true };
}

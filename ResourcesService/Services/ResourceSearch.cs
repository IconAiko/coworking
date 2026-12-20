using ResourcesService.Controllers;
using ResourcesService.Models;

namespace ResourcesService.Services;

public static class ResourceSearch
{
    //Применение фильтров
    public static IQueryable<Resource> ApplyFilters(
        IQueryable<Resource> query,
        ResourceFilterRequest filter)
    {
        if (!string.IsNullOrWhiteSpace(filter.Name))
        {
            var name = filter.Name.Trim();
            query = query.Where(r => r.Name.Contains(name));
        }

        if (filter.ResourceTypeId.HasValue)
            query = query.Where(r => r.ResourceTypeId == filter.ResourceTypeId.Value);

        if (filter.MinCapacity.HasValue)
            query = query.Where(r => r.Capacity >= filter.MinCapacity.Value);

        if (filter.MaxPrice.HasValue)
            query = query.Where(r => r.PricePerHour <= filter.MaxPrice.Value);

        if (filter.CoworkingId.HasValue)
            query = query.Where(r => r.CoworkingId == filter.CoworkingId.Value);

        return query;
    }

    //Проверка фильтров на валидность
    public static string? ValidateFilter(ResourceFilterRequest filter)
    {
        if (filter.ResourceTypeId <= 0)
            return "Некорректный ID типа ресурса";

        if (filter.MinCapacity.HasValue && filter.MinCapacity.Value < 1)
            return "Некорректная вместимость";

        if (filter.MaxPrice.HasValue && filter.MaxPrice.Value < 0)
            return "Некорректная стоимость";

        if (filter.CoworkingId.HasValue && filter.CoworkingId.Value <= 0)
            return "Некорректный ID коворкинга";

        return null;
    }

}

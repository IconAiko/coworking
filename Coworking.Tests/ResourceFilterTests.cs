using ResourcesService.Controllers;
using ResourcesService.Models;
using ResourcesService.Services;

namespace Coworking.Tests;

public class ResourceFilterTests
{
    private static IQueryable<Resource> Resources => new[]
    {
        new Resource { Id = 1, ResourceTypeId = 1, Capacity = 1, PricePerHour = 200, CoworkingId = 1 },
        new Resource { Id = 2, ResourceTypeId = 2, Capacity = 6, PricePerHour = 800, CoworkingId = 1 },
        new Resource { Id = 3, ResourceTypeId = 2, Capacity = 10, PricePerHour = 1200, CoworkingId = 2 },
        new Resource { Id = 4, ResourceTypeId = 3, Capacity = 4, PricePerHour = 500, CoworkingId = 2 }
    }.AsQueryable();

    [Fact]
    public void ResourceTypeFilter_ReturnsOnlyRequestedType()
    {
        var result = ResourceSearch.ApplyFilters(Resources, new() { ResourceTypeId = 2 });

        Assert.Equal(new long[] { 2, 3 }, result.Select(r => r.Id).ToArray());
    }

    [Fact]
    public void CapacityFilter_IncludesExactMinimum()
    {
        var result = ResourceSearch.ApplyFilters(Resources, new() { MinCapacity = 6 });

        Assert.Equal(new long[] { 2, 3 }, result.Select(r => r.Id).ToArray());
    }

    [Fact]
    public void PriceFilter_IncludesExactMaximum()
    {
        var result = ResourceSearch.ApplyFilters(Resources, new() { MaxPrice = 500 });

        Assert.Equal(new long[] { 1, 4 }, result.Select(r => r.Id).ToArray());
    }

    [Fact]
    public void CoworkingFilter_ReturnsOnlyItsResources()
    {
        var result = ResourceSearch.ApplyFilters(Resources, new() { CoworkingId = 2 });

        Assert.Equal(new long[] { 3, 4 }, result.Select(r => r.Id).ToArray());
    }

    [Fact]
    public void CombinedFilters_ApplyAllConditions()
    {
        var filter = new ResourceFilterRequest
        {
            ResourceTypeId = 2,
            MinCapacity = 6,
            MaxPrice = 800,
            CoworkingId = 1
        };

        var result = ResourceSearch.ApplyFilters(Resources, filter);

        Assert.Equal(2L, Assert.Single(result).Id);
    }
}

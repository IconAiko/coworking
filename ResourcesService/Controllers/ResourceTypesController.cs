using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ResourcesService.Data;

namespace ResourcesService.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ResourceTypesController(ResourcesDbContext context) : ControllerBase
{
    // GET: api/resourcetypes - справочник типов ресурсов
    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        var types = await context.ResourceTypes.AsNoTracking()
            .OrderBy(t => t.Id)
            .Select(t => new { t.Id, t.Name })
            .ToListAsync();

        return Ok(types);
    }
}

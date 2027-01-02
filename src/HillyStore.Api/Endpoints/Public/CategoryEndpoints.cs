using HillyStore.Application.Catalog;
using HillyStore.Application.Common.Interfaces;
using HillyStore.Application.DTOs;
using HillyStore.Domain.Enums;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HillyStore.Api.Endpoints.Public;

public static class CategoryEndpoints
{
    public static RouteGroupBuilder MapCategoryEndpoints(this RouteGroupBuilder group)
    {
        group.MapGet("/", GetCategories)
            .WithName("GetCategories")
            .WithSummary("Categorías activas con sus prendas disponibles; ?audience= las limita a un público")
            .Produces<IReadOnlyList<CategoryDto>>(StatusCodes.Status200OK);

        return group;
    }

    private static async Task<IResult> GetCategories(
        [FromQuery] Audience? audience,
        [FromServices] IAppDbContext context,
        CancellationToken cancellationToken)
    {
        var categories = await context.Categories
            .AsNoTracking()
            .Where(c => c.IsActive && (audience == null || c.Audience == null || c.Audience == audience))
            .OrderBy(c => c.SortOrder)
            .Select(c => new CategoryDto(
                c.Id,
                c.Name,
                c.Slug,
                c.UsesSizes,
                c.SortOrder,
                c.IsActive,
                c.ImageUrl,
                c.Audience,
                c.Products.AsQueryable().Where(ProductFilters.Sellable).Count(p => audience == null || p.Audience == audience)
            ))
            .ToListAsync(cancellationToken);

        return TypedResults.Ok(categories);
    }
}

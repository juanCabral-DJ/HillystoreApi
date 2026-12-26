using HillyStore.Application.Common.Interfaces;
using HillyStore.Application.DTOs;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HillyStore.Api.Endpoints.Public;

public static class CategoryEndpoints
{
    public static RouteGroupBuilder MapCategoryEndpoints(this RouteGroupBuilder group)
    {
        group.MapGet("/", GetCategories)
            .WithName("GetCategories")
            .WithSummary("Lista de categorías activas para el catálogo")
            .Produces<IReadOnlyList<CategoryDto>>(StatusCodes.Status200OK);

        return group;
    }

    private static async Task<IResult> GetCategories(
        [FromServices] IAppDbContext context,
        CancellationToken cancellationToken)
    {
        var categories = await context.Categories
            .AsNoTracking()
            .Where(c => c.IsActive)
            .OrderBy(c => c.SortOrder)
            .Select(c => new CategoryDto(
                c.Id,
                c.Name,
                c.Slug,
                c.UsesSizes,
                c.SortOrder,
                c.IsActive,
                c.ImageUrl,
                c.Audience
            ))
            .ToListAsync(cancellationToken);

        return TypedResults.Ok(categories);
    }
}

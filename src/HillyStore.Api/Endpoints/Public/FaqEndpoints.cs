using HillyStore.Application.Common.Interfaces;
using HillyStore.Application.DTOs;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HillyStore.Api.Endpoints.Public;

public static class FaqEndpoints
{
    public static RouteGroupBuilder MapFaqEndpoints(this RouteGroupBuilder group)
    {
        group.MapGet("/", GetFaqs)
            .WithName("GetFaqs")
            .WithSummary("Preguntas frecuentes de la tienda")
            .Produces<IReadOnlyList<FaqDto>>(StatusCodes.Status200OK);

        return group;
    }

    private static async Task<IResult> GetFaqs(
        [FromServices] IAppDbContext context,
        CancellationToken cancellationToken)
    {
        var faqs = await context.Faqs
            .AsNoTracking()
            .Where(f => f.IsActive)
            .OrderBy(f => f.SortOrder)
            .Select(f => new FaqDto(
                f.Id,
                f.Question,
                f.Answer,
                f.SortOrder,
                f.IsActive
            ))
            .ToListAsync(cancellationToken);

        return TypedResults.Ok(faqs);
    }
}

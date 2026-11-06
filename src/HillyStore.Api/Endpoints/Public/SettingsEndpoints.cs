using HillyStore.Application.Common.Interfaces;
using HillyStore.Application.DTOs;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HillyStore.Api.Endpoints.Public;

public static class SettingsEndpoints
{
    public static RouteGroupBuilder MapSettingsEndpoints(this RouteGroupBuilder group)
    {
        group.MapGet("/", GetSettings)
            .WithName("GetSettings")
            .WithSummary("Ajustes generales de la tienda en Baní (WhatsApp, horarios, dirección, anticipo)")
            .Produces<StoreSettingsDto>(StatusCodes.Status200OK);

        return group;
    }

    private static async Task<IResult> GetSettings(
        [FromServices] IAppDbContext context,
        CancellationToken cancellationToken)
    {
        var s = await context.StoreSettings
            .AsNoTracking()
            .FirstOrDefaultAsync(cancellationToken);

        if (s == null)
        {
            // Fallback por defecto si aún no se ha inicializado
            return TypedResults.Ok(new StoreSettingsDto(
                WhatsAppNumber: "8295551234",
                Address: "Calle 0001, El Llano, Baní, República Dominicana",
                OpensAt: "09:00",
                ClosesAt: "17:00",
                InstagramUrl: "https://instagram.com/hillystore",
                FacebookUrl: null,
                TikTokUrl: null,
                DepositPercentage: 50,
                SheinMinDays: 15,
                SheinMaxDays: 20
            ));
        }

        var dto = new StoreSettingsDto(
            s.WhatsAppNumber,
            s.Address,
            s.OpensAt,
            s.ClosesAt,
            s.InstagramUrl,
            s.FacebookUrl,
            s.TikTokUrl,
            s.DepositPercentage,
            s.SheinMinDays,
            s.SheinMaxDays
        );

        return TypedResults.Ok(dto);
    }
}

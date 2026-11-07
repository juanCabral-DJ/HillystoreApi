using FluentValidation;
using HillyStore.Application.Common.Exceptions;
using HillyStore.Application.Common.Interfaces;
using HillyStore.Application.DTOs;
using HillyStore.Domain.Entities;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ValidationException = HillyStore.Application.Common.Exceptions.ValidationException;

namespace HillyStore.Api.Endpoints.Admin;

public static class AdminSettingsEndpoints
{
    public static RouteGroupBuilder MapAdminSettingsEndpoints(this RouteGroupBuilder group)
    {
        var settingsGroup = group.MapGroup("/settings").WithTags("Admin - Ajustes");

        settingsGroup.MapPut("/", UpdateSettings)
            .WithName("UpdateSettings")
            .WithSummary("Actualizar ajustes generales de la tienda");

        return group;
    }

    private static async Task<IResult> UpdateSettings(
        [FromBody] UpdateStoreSettingsRequest request,
        [FromServices] IValidator<UpdateStoreSettingsRequest> validator,
        [FromServices] IAppDbContext context,
        CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            throw new ValidationException(validation.Errors);
        }

        var s = await context.StoreSettings.FirstOrDefaultAsync(cancellationToken);
        if (s == null)
        {
            s = new StoreSettings();
            context.StoreSettings.Add(s);
        }

        s.WhatsAppNumber = request.WhatsAppNumber.Trim();
        s.Address = request.Address.Trim();
        s.OpensAt = request.OpensAt.Trim();
        s.ClosesAt = request.ClosesAt.Trim();
        s.InstagramUrl = request.InstagramUrl.Trim();
        s.FacebookUrl = request.FacebookUrl?.Trim();
        s.TikTokUrl = request.TikTokUrl?.Trim();
        s.DepositPercentage = request.DepositPercentage;
        s.SheinMinDays = request.SheinMinDays;
        s.SheinMaxDays = request.SheinMaxDays;

        await context.SaveChangesAsync(cancellationToken);

        return TypedResults.Ok(new StoreSettingsDto(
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
        ));
    }
}

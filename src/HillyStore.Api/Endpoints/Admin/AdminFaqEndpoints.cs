using FluentValidation;
using HillyStore.Application.Common.Exceptions;
using HillyStore.Application.Common.Interfaces;
using HillyStore.Application.DTOs;
using HillyStore.Domain.Entities;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ValidationException = HillyStore.Application.Common.Exceptions.ValidationException;

namespace HillyStore.Api.Endpoints.Admin;

public static class AdminFaqEndpoints
{
    public static RouteGroupBuilder MapAdminFaqEndpoints(this RouteGroupBuilder group)
    {
        var faqsGroup = group.MapGroup("/faqs").WithTags("Admin - FAQs");

        faqsGroup.MapGet("/", GetAdminFaqs)
            .WithName("GetAdminFaqs")
            .WithSummary("Lista completa de preguntas frecuentes");

        faqsGroup.MapPost("/", CreateFaq)
            .WithName("CreateFaq")
            .WithSummary("Crear nueva pregunta frecuente");

        faqsGroup.MapPut("/{id:int}", UpdateFaq)
            .WithName("UpdateFaq")
            .WithSummary("Editar pregunta frecuente");

        faqsGroup.MapDelete("/{id:int}", DeleteFaq)
            .WithName("DeleteFaq")
            .WithSummary("Eliminar pregunta frecuente");

        return group;
    }

    private static async Task<IResult> GetAdminFaqs(
        [FromServices] IAppDbContext context,
        CancellationToken cancellationToken)
    {
        var faqs = await context.Faqs
            .AsNoTracking()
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

    private static async Task<IResult> CreateFaq(
        [FromBody] UpsertFaqRequest request,
        [FromServices] IValidator<UpsertFaqRequest> validator,
        [FromServices] IAppDbContext context,
        CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            throw new ValidationException(validation.Errors);
        }

        var faq = new Faq
        {
            Question = request.Question.Trim(),
            Answer = request.Answer.Trim(),
            SortOrder = request.SortOrder,
            IsActive = request.IsActive
        };

        context.Faqs.Add(faq);
        await context.SaveChangesAsync(cancellationToken);

        return TypedResults.Created($"/api/admin/faqs/{faq.Id}", new FaqDto(
            faq.Id, faq.Question, faq.Answer, faq.SortOrder, faq.IsActive
        ));
    }

    private static async Task<IResult> UpdateFaq(
        [FromRoute] int id,
        [FromBody] UpsertFaqRequest request,
        [FromServices] IValidator<UpsertFaqRequest> validator,
        [FromServices] IAppDbContext context,
        CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            throw new ValidationException(validation.Errors);
        }

        var faq = await context.Faqs.FirstOrDefaultAsync(f => f.Id == id, cancellationToken);
        if (faq == null)
        {
            throw new NotFoundException("FAQ", id);
        }

        faq.Question = request.Question.Trim();
        faq.Answer = request.Answer.Trim();
        faq.SortOrder = request.SortOrder;
        faq.IsActive = request.IsActive;

        await context.SaveChangesAsync(cancellationToken);

        return TypedResults.Ok(new FaqDto(
            faq.Id, faq.Question, faq.Answer, faq.SortOrder, faq.IsActive
        ));
    }

    private static async Task<IResult> DeleteFaq(
        [FromRoute] int id,
        [FromServices] IAppDbContext context,
        CancellationToken cancellationToken)
    {
        var faq = await context.Faqs.FirstOrDefaultAsync(f => f.Id == id, cancellationToken);
        if (faq == null)
        {
            throw new NotFoundException("FAQ", id);
        }

        context.Faqs.Remove(faq);
        await context.SaveChangesAsync(cancellationToken);

        return TypedResults.NoContent();
    }
}

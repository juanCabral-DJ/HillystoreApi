using System.Text.RegularExpressions;
using FluentValidation;
using HillyStore.Application.Common.Exceptions;
using HillyStore.Application.Common.Interfaces;
using HillyStore.Application.DTOs;
using HillyStore.Domain.Entities;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ValidationException = HillyStore.Application.Common.Exceptions.ValidationException;

namespace HillyStore.Api.Endpoints.Admin;

public static class AdminCategoryEndpoints
{
    public static RouteGroupBuilder MapAdminCategoryEndpoints(this RouteGroupBuilder group)
    {
        var categoryGroup = group.MapGroup("/categories").WithTags("Admin - Categorías");

        categoryGroup.MapGet("/", GetAdminCategories)
            .WithName("GetAdminCategories")
            .WithSummary("Lista completa de categorías con orden y estado");

        categoryGroup.MapPost("/", CreateCategory)
            .WithName("CreateCategory")
            .WithSummary("Crear nueva categoría");

        categoryGroup.MapPut("/{id:int}", UpdateCategory)
            .WithName("UpdateCategory")
            .WithSummary("Editar categoría");

        categoryGroup.MapDelete("/{id:int}", DeleteCategory)
            .WithName("DeleteCategory")
            .WithSummary("Eliminar categoría (solo si no contiene prendas)");

        return group;
    }

    private static async Task<IResult> GetAdminCategories(
        [FromServices] IAppDbContext context,
        CancellationToken cancellationToken)
    {
        var categories = await context.Categories
            .AsNoTracking()
            .OrderBy(c => c.SortOrder)
            .Select(c => new CategoryDto(
                c.Id,
                c.Name,
                c.Slug,
                c.UsesSizes,
                c.SortOrder,
                c.IsActive
            ))
            .ToListAsync(cancellationToken);

        return TypedResults.Ok(categories);
    }

    private static async Task<IResult> CreateCategory(
        [FromBody] UpsertCategoryRequest request,
        [FromServices] IValidator<UpsertCategoryRequest> validator,
        [FromServices] IAppDbContext context,
        CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            throw new ValidationException(validation.Errors);
        }

        var slug = GenerateSlug(string.IsNullOrWhiteSpace(request.Slug) ? request.Name : request.Slug);
        if (await context.Categories.AnyAsync(c => c.Slug == slug, cancellationToken))
        {
            throw new ValidationException("slug", "Ya existe una categoría con este slug.");
        }

        var category = new Category
        {
            Name = request.Name.Trim(),
            Slug = slug,
            UsesSizes = request.UsesSizes,
            SortOrder = request.SortOrder,
            IsActive = request.IsActive,
            CreatedAt = DateTime.UtcNow
        };

        context.Categories.Add(category);
        await context.SaveChangesAsync(cancellationToken);

        return TypedResults.Created($"/api/admin/categories/{category.Id}", new CategoryDto(
            category.Id, category.Name, category.Slug, category.UsesSizes, category.SortOrder, category.IsActive
        ));
    }

    private static async Task<IResult> UpdateCategory(
        [FromRoute] int id,
        [FromBody] UpsertCategoryRequest request,
        [FromServices] IValidator<UpsertCategoryRequest> validator,
        [FromServices] IAppDbContext context,
        CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            throw new ValidationException(validation.Errors);
        }

        var category = await context.Categories.FirstOrDefaultAsync(c => c.Id == id, cancellationToken);
        if (category == null)
        {
            throw new NotFoundException("Categoría", id);
        }

        var slug = GenerateSlug(string.IsNullOrWhiteSpace(request.Slug) ? request.Name : request.Slug);
        if (await context.Categories.AnyAsync(c => c.Slug == slug && c.Id != id, cancellationToken))
        {
            throw new ValidationException("slug", "Ya existe otra categoría con este slug.");
        }

        category.Name = request.Name.Trim();
        category.Slug = slug;
        category.UsesSizes = request.UsesSizes;
        category.SortOrder = request.SortOrder;
        category.IsActive = request.IsActive;

        await context.SaveChangesAsync(cancellationToken);

        return TypedResults.Ok(new CategoryDto(
            category.Id, category.Name, category.Slug, category.UsesSizes, category.SortOrder, category.IsActive
        ));
    }

    private static async Task<IResult> DeleteCategory(
        [FromRoute] int id,
        [FromServices] IAppDbContext context,
        CancellationToken cancellationToken)
    {
        var category = await context.Categories.FirstOrDefaultAsync(c => c.Id == id, cancellationToken);
        if (category == null)
        {
            throw new NotFoundException("Categoría", id);
        }

        var hasProducts = await context.Products.AnyAsync(p => p.CategoryId == id, cancellationToken);
        if (hasProducts)
        {
            throw new ValidationException("category", "No se puede eliminar la categoría porque contiene prendas asociadas en el catálogo. Reasigna o elimina las prendas primero.");
        }

        context.Categories.Remove(category);
        await context.SaveChangesAsync(cancellationToken);

        return TypedResults.NoContent();
    }

    private static string GenerateSlug(string input)
    {
        var str = input.ToLowerInvariant().Trim();
        str = Regex.Replace(str, @"\s+", "-");
        str = Regex.Replace(str, @"[^a-z0-9\-]", "");
        str = Regex.Replace(str, @"\-+", "-").Trim('-');
        return string.IsNullOrEmpty(str) ? "categoria" : str;
    }
}

using HillyStore.Application.Common.Exceptions;
using HillyStore.Application.Common.Interfaces;
using HillyStore.Application.Common.Models;
using HillyStore.Application.DTOs;
using HillyStore.Domain.Enums;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HillyStore.Api.Endpoints.Public;

public static class ProductEndpoints
{
    public static RouteGroupBuilder MapProductEndpoints(this RouteGroupBuilder group)
    {
        group.MapGet("/", GetProducts)
            .WithName("GetProducts")
            .WithSummary("Catálogo de prendas con filtros y paginación")
            .Produces<PaginatedResponse<ProductListItemDto>>(StatusCodes.Status200OK);

        group.MapGet("/featured", GetFeaturedProducts)
            .WithName("GetFeaturedProducts")
            .WithSummary("Prendas destacadas para la portada (máx. 8)")
            .Produces<IReadOnlyList<ProductListItemDto>>(StatusCodes.Status200OK);

        group.MapGet("/{slug}", GetProductBySlug)
            .WithName("GetProductBySlug")
            .WithSummary("Detalle completo de prenda por su slug")
            .Produces<ProductDetailDto>(StatusCodes.Status200OK)
            .Produces<ApiError>(StatusCodes.Status404NotFound);

        return group;
    }

    private static async Task<IResult> GetProducts(
        [AsParameters] ProductFilterParams filters,
        [FromServices] IAppDbContext context,
        CancellationToken cancellationToken)
    {
        var query = context.Products
            .AsNoTracking()
            .Include(p => p.Category)
            .Include(p => p.Sizes)
            .Include(p => p.Images)
            .Where(p => p.Category.IsActive);

        // En endpoints públicos solo mostrar disponibles por defecto
        if (filters.IsAvailable.HasValue)
        {
            query = query.Where(p => p.IsAvailable == filters.IsAvailable.Value);
        }
        else
        {
            query = query.Where(p => p.IsAvailable);
        }

        // Filtro por público objetivo (Mujeres / Hombres)
        if (filters.Audience.HasValue)
        {
            query = query.Where(p => p.Audience == filters.Audience.Value);
        }

        // Filtro por slug de categoría
        if (!string.IsNullOrWhiteSpace(filters.Category) && filters.Category != "todas")
        {
            query = query.Where(p => p.Category.Slug == filters.Category);
        }

        // Filtro por id de categoría
        if (filters.CategoryId.HasValue)
        {
            query = query.Where(p => p.CategoryId == filters.CategoryId.Value);
        }

        // Filtro por talla
        if (!string.IsNullOrWhiteSpace(filters.Size) && filters.Size != "todas")
        {
            query = query.Where(p => p.Sizes.Any(s => s.Label == filters.Size && s.InStock));
        }

        // Búsqueda por texto (nombre, categoría o descripción)
        if (!string.IsNullOrWhiteSpace(filters.Search))
        {
            var search = filters.Search.Trim().ToLower();
            query = query.Where(p => p.Name.ToLower().Contains(search) ||
                                     p.Category.Name.ToLower().Contains(search) ||
                                     (p.Description != null && p.Description.ToLower().Contains(search)));
        }

        var totalCount = await query.CountAsync(cancellationToken);

        var page = Math.Clamp(filters.Page, 1, ProductFilterParams.MaxPage);
        var pageSize = Math.Clamp(filters.PageSize, 1, ProductFilterParams.MaxPageSize);

        var products = await query
            .OrderByDescending(p => p.IsFeatured)
            .ThenByDescending(p => p.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(p => new ProductListItemDto(
                p.Id,
                p.Name,
                p.Slug,
                p.Price,
                p.Audience,
                p.IsAvailable,
                p.IsFeatured,
                p.CategoryId,
                p.Category.Name,
                p.Category.Slug,
                p.Category.UsesSizes,
                p.Images.OrderByDescending(i => i.IsPrimary).ThenBy(i => i.SortOrder).Select(i => i.Url).FirstOrDefault(),
                p.Sizes.Where(s => s.InStock).Select(s => s.Label).ToList()
            ))
            .ToListAsync(cancellationToken);

        var response = new PaginatedResponse<ProductListItemDto>(products, totalCount, page, pageSize);
        return TypedResults.Ok(response);
    }

    private static async Task<IResult> GetFeaturedProducts(
        [FromServices] IAppDbContext context,
        CancellationToken cancellationToken)
    {
        var products = await context.Products
            .AsNoTracking()
            .Where(p => p.IsFeatured && p.IsAvailable && p.Category.IsActive)
            .Include(p => p.Category)
            .Include(p => p.Sizes)
            .Include(p => p.Images)
            .OrderByDescending(p => p.UpdatedAt)
            .Take(8)
            .Select(p => new ProductListItemDto(
                p.Id,
                p.Name,
                p.Slug,
                p.Price,
                p.Audience,
                p.IsAvailable,
                p.IsFeatured,
                p.CategoryId,
                p.Category.Name,
                p.Category.Slug,
                p.Category.UsesSizes,
                p.Images.OrderByDescending(i => i.IsPrimary).ThenBy(i => i.SortOrder).Select(i => i.Url).FirstOrDefault(),
                p.Sizes.Where(s => s.InStock).Select(s => s.Label).ToList()
            ))
            .ToListAsync(cancellationToken);

        return TypedResults.Ok(products);
    }

    private static async Task<IResult> GetProductBySlug(
        [FromRoute] string slug,
        [FromServices] IAppDbContext context,
        CancellationToken cancellationToken)
    {
        var product = await context.Products
            .AsNoTracking()
            .Include(p => p.Category)
            .Include(p => p.Sizes)
            .Include(p => p.Images)
            .FirstOrDefaultAsync(p => p.Slug == slug && p.Category.IsActive, cancellationToken);

        if (product == null)
        {
            throw new NotFoundException("Prenda", slug);
        }

        var dto = new ProductDetailDto(
            product.Id,
            product.Name,
            product.Slug,
            product.Description,
            product.Price,
            product.Audience,
            product.IsAvailable,
            product.IsFeatured,
            product.CategoryId,
            product.Category.Name,
            product.Category.Slug,
            product.Category.UsesSizes,
            product.Sizes.Select(s => new ProductSizeDto(s.Id, s.Label, s.InStock)).ToList(),
            product.Images.OrderBy(i => i.SortOrder).Select(i => new ProductImageDto(i.Id, i.Url, i.SortOrder, i.IsPrimary)).ToList(),
            product.CreatedAt,
            product.UpdatedAt
        );

        return TypedResults.Ok(dto);
    }
}

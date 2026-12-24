using FluentValidation;
using HillyStore.Application.Common.Exceptions;
using HillyStore.Application.Common.Interfaces;
using HillyStore.Application.Common.Models;
using HillyStore.Application.Common.Text;
using HillyStore.Application.DTOs;
using HillyStore.Domain.Entities;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ValidationException = HillyStore.Application.Common.Exceptions.ValidationException;

namespace HillyStore.Api.Endpoints.Admin;

public static class AdminProductEndpoints
{
    private const string FallbackSlug = "prenda";

    public static RouteGroupBuilder MapAdminProductEndpoints(this RouteGroupBuilder group)
    {
        var productsGroup = group.MapGroup("/products").WithTags("Admin - Gestión de Prendas");

        productsGroup.MapGet("/", GetAdminProducts)
            .WithName("GetAdminProducts")
            .WithSummary("Lista administrativa de productos con filtros");

        productsGroup.MapGet("/{id:int}", GetAdminProductById)
            .WithName("GetAdminProductById")
            .WithSummary("Obtener detalle de producto por ID para edición");

        productsGroup.MapPost("/", CreateProduct)
            .WithName("CreateProduct")
            .WithSummary("Crear una nueva prenda en stock");

        productsGroup.MapPut("/{id:int}", UpdateProduct)
            .WithName("UpdateProduct")
            .WithSummary("Actualizar una prenda existente");

        productsGroup.MapPatch("/{id:int}/availability", UpdateAvailability)
            .WithName("UpdateProductAvailability")
            .WithSummary("Cambiar rápidamente disponibilidad de stock");

        productsGroup.MapDelete("/{id:int}", DeleteProduct)
            .WithName("DeleteProduct")
            .WithSummary("Eliminar una prenda y sus fotos");

        productsGroup.MapPost("/{productId:int}/images", UploadImage)
            .WithName("UploadProductImage")
            .WithSummary("Subir foto a la galería de la prenda (conversión a WebP)")
            .DisableAntiforgery();

        productsGroup.MapDelete("/{productId:int}/images/{imageId:int}", DeleteImage)
            .WithName("DeleteProductImage")
            .WithSummary("Eliminar foto de la prenda");

        productsGroup.MapPatch("/{productId:int}/images/{imageId:int}/primary", SetPrimaryImage)
            .WithName("SetPrimaryProductImage")
            .WithSummary("Establecer foto como principal");

        return group;
    }

    private static async Task<IResult> GetAdminProducts(
        [AsParameters] ProductFilterParams filters,
        [FromServices] IAppDbContext context,
        CancellationToken cancellationToken)
    {
        var query = context.Products
            .AsNoTracking()
            .Include(p => p.Category)
            .Include(p => p.Sizes)
            .Include(p => p.Images)
            .AsQueryable();

        if (filters.IsAvailable.HasValue)
        {
            query = query.Where(p => p.IsAvailable == filters.IsAvailable.Value);
        }

        if (filters.Audience.HasValue)
        {
            query = query.Where(p => p.Audience == filters.Audience.Value);
        }

        if (filters.CategoryId.HasValue)
        {
            query = query.Where(p => p.CategoryId == filters.CategoryId.Value);
        }

        if (!string.IsNullOrWhiteSpace(filters.Search))
        {
            var search = filters.Search.Trim().ToLower();
            query = query.Where(p => p.Name.ToLower().Contains(search) ||
                                     p.Category.Name.ToLower().Contains(search));
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var page = Math.Clamp(filters.Page, 1, ProductFilterParams.MaxPage);
        var pageSize = Math.Clamp(filters.PageSize, 1, ProductFilterParams.MaxPageSize);

        var items = await query
            .OrderByDescending(p => p.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(p => new ProductDetailDto(
                p.Id,
                p.Name,
                p.Slug,
                p.Description,
                p.Price,
                p.Audience,
                p.IsAvailable,
                p.IsFeatured,
                p.CategoryId,
                p.Category.Name,
                p.Category.Slug,
                p.Category.UsesSizes,
                p.Sizes.Select(s => new ProductSizeDto(s.Id, s.Label, s.InStock)).ToList(),
                p.Images.OrderBy(i => i.SortOrder).Select(i => new ProductImageDto(i.Id, i.Url, i.SortOrder, i.IsPrimary)).ToList(),
                p.CreatedAt,
                p.UpdatedAt
            ))
            .ToListAsync(cancellationToken);

        return TypedResults.Ok(new PaginatedResponse<ProductDetailDto>(items, totalCount, page, pageSize));
    }

    private static async Task<IResult> GetAdminProductById(
        [FromRoute] int id,
        [FromServices] IAppDbContext context,
        CancellationToken cancellationToken)
    {
        var product = await context.Products
            .AsNoTracking()
            .Include(p => p.Category)
            .Include(p => p.Sizes)
            .Include(p => p.Images)
            .FirstOrDefaultAsync(p => p.Id == id, cancellationToken);

        if (product == null)
        {
            throw new NotFoundException("Prenda", id);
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

    private static async Task<IResult> CreateProduct(
        [FromBody] CreateProductRequest request,
        [FromServices] IValidator<CreateProductRequest> validator,
        [FromServices] IAppDbContext context,
        CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            throw new ValidationException(validation.Errors);
        }

        await EnsureCategoryExistsAsync(context, request.CategoryId, cancellationToken);

        var slug = SlugGenerator.Generate(string.IsNullOrWhiteSpace(request.Slug) ? request.Name : request.Slug, FallbackSlug);

        if (await context.Products.AnyAsync(p => p.Slug == slug, cancellationToken))
        {
            slug = $"{slug}-{DateTime.UtcNow.Ticks % 10000}";
        }

        var product = new Product
        {
            CategoryId = request.CategoryId,
            Name = request.Name.Trim(),
            Slug = slug,
            Description = request.Description?.Trim(),
            Price = request.Price,
            Audience = request.Audience,
            IsAvailable = request.IsAvailable,
            IsFeatured = request.IsFeatured,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        if (request.Sizes != null && request.Sizes.Count > 0)
        {
            foreach (var size in request.Sizes)
            {
                product.Sizes.Add(new ProductSize
                {
                    Label = size.Label.Trim().ToUpperInvariant(),
                    InStock = size.InStock
                });
            }
        }

        context.Products.Add(product);
        await context.SaveChangesAsync(cancellationToken);

        var createdDto = await context.Products
            .AsNoTracking()
            .Include(p => p.Category)
            .Include(p => p.Sizes)
            .Include(p => p.Images)
            .Where(p => p.Id == product.Id)
            .Select(p => new ProductDetailDto(
                p.Id,
                p.Name,
                p.Slug,
                p.Description,
                p.Price,
                p.Audience,
                p.IsAvailable,
                p.IsFeatured,
                p.CategoryId,
                p.Category.Name,
                p.Category.Slug,
                p.Category.UsesSizes,
                p.Sizes.Select(s => new ProductSizeDto(s.Id, s.Label, s.InStock)).ToList(),
                p.Images.OrderBy(i => i.SortOrder).Select(i => new ProductImageDto(i.Id, i.Url, i.SortOrder, i.IsPrimary)).ToList(),
                p.CreatedAt,
                p.UpdatedAt
            ))
            .FirstAsync(cancellationToken);

        return TypedResults.Created($"/api/admin/products/{product.Id}", createdDto);
    }

    private static async Task<IResult> UpdateProduct(
        [FromRoute] int id,
        [FromBody] UpdateProductRequest request,
        [FromServices] IValidator<CreateProductRequest> validator,
        [FromServices] IAppDbContext context,
        CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateAsync(new CreateProductRequest(
            request.Name, request.Slug, request.Description, request.Price, request.Audience,
            request.CategoryId, request.IsAvailable, request.IsFeatured, request.Sizes
        ), cancellationToken);

        if (!validation.IsValid)
        {
            throw new ValidationException(validation.Errors);
        }

        var product = await context.Products
            .Include(p => p.Sizes)
            .FirstOrDefaultAsync(p => p.Id == id, cancellationToken);

        if (product == null)
        {
            throw new NotFoundException("Prenda", id);
        }

        await EnsureCategoryExistsAsync(context, request.CategoryId, cancellationToken);

        product.Name = request.Name.Trim();
        if (!string.IsNullOrWhiteSpace(request.Slug))
        {
            var slug = SlugGenerator.Generate(request.Slug, FallbackSlug);
            if (await context.Products.AnyAsync(p => p.Slug == slug && p.Id != id, cancellationToken))
            {
                throw new ValidationException("slug", "Ya existe otra prenda con este slug.");
            }

            product.Slug = slug;
        }
        product.Description = request.Description?.Trim();
        product.Price = request.Price;
        product.Audience = request.Audience;
        product.CategoryId = request.CategoryId;
        product.IsAvailable = request.IsAvailable;
        product.IsFeatured = request.IsFeatured;
        product.UpdatedAt = DateTime.UtcNow;

        // Actualizar tallas
        product.Sizes.Clear();
        if (request.Sizes != null && request.Sizes.Count > 0)
        {
            foreach (var size in request.Sizes)
            {
                product.Sizes.Add(new ProductSize
                {
                    Label = size.Label.Trim().ToUpperInvariant(),
                    InStock = size.InStock
                });
            }
        }

        await context.SaveChangesAsync(cancellationToken);

        var updatedDto = await context.Products
            .AsNoTracking()
            .Include(p => p.Category)
            .Include(p => p.Sizes)
            .Include(p => p.Images)
            .Where(p => p.Id == product.Id)
            .Select(p => new ProductDetailDto(
                p.Id,
                p.Name,
                p.Slug,
                p.Description,
                p.Price,
                p.Audience,
                p.IsAvailable,
                p.IsFeatured,
                p.CategoryId,
                p.Category.Name,
                p.Category.Slug,
                p.Category.UsesSizes,
                p.Sizes.Select(s => new ProductSizeDto(s.Id, s.Label, s.InStock)).ToList(),
                p.Images.OrderBy(i => i.SortOrder).Select(i => new ProductImageDto(i.Id, i.Url, i.SortOrder, i.IsPrimary)).ToList(),
                p.CreatedAt,
                p.UpdatedAt
            ))
            .FirstAsync(cancellationToken);

        return TypedResults.Ok(updatedDto);
    }

    private static async Task<IResult> UpdateAvailability(
        [FromRoute] int id,
        [FromBody] UpdateProductAvailabilityRequest request,
        [FromServices] IAppDbContext context,
        CancellationToken cancellationToken)
    {
        var product = await context.Products.FirstOrDefaultAsync(p => p.Id == id, cancellationToken);
        if (product == null)
        {
            throw new NotFoundException("Prenda", id);
        }

        product.IsAvailable = request.IsAvailable;
        product.UpdatedAt = DateTime.UtcNow;

        await context.SaveChangesAsync(cancellationToken);
        return TypedResults.Ok(new { isAvailable = product.IsAvailable });
    }

    private static async Task<IResult> DeleteProduct(
        [FromRoute] int id,
        [FromServices] IAppDbContext context,
        [FromServices] IImageStorageService storageService,
        CancellationToken cancellationToken)
    {
        var product = await context.Products
            .Include(p => p.Images)
            .FirstOrDefaultAsync(p => p.Id == id, cancellationToken);

        if (product == null)
        {
            throw new NotFoundException("Prenda", id);
        }

        foreach (var img in product.Images)
        {
            await storageService.DeleteProductImageAsync(img.Url, cancellationToken);
        }

        context.Products.Remove(product);
        await context.SaveChangesAsync(cancellationToken);

        return TypedResults.NoContent();
    }

    private static async Task<IResult> UploadImage(
        [FromRoute] int productId,
        HttpRequest request,
        [FromServices] IAppDbContext context,
        [FromServices] IImageStorageService storageService,
        CancellationToken cancellationToken)
    {
        if (!request.HasFormContentType || request.Form.Files.Count == 0)
        {
            throw new ValidationException("file", "Debe proporcionar un archivo de imagen válido.");
        }

        var file = request.Form.Files["file"] ?? request.Form.Files[0];
        var isPrimary = bool.TryParse(request.Form["isPrimary"], out var p) && p;

        var product = await context.Products
            .Include(p => p.Images)
            .FirstOrDefaultAsync(p => p.Id == productId, cancellationToken);

        if (product == null)
        {
            throw new NotFoundException("Prenda", productId);
        }

        await using var stream = file.OpenReadStream();
        var imageUrl = await storageService.SaveProductImageAsync(stream, file.FileName, cancellationToken);

        var willBePrimary = isPrimary || !product.Images.Any();
        if (willBePrimary)
        {
            foreach (var img in product.Images)
            {
                img.IsPrimary = false;
            }
        }

        var nextSortOrder = (product.Images.MaxBy(i => i.SortOrder)?.SortOrder ?? 0) + 1;

        var newImage = new ProductImage
        {
            ProductId = productId,
            Url = imageUrl,
            SortOrder = nextSortOrder,
            IsPrimary = willBePrimary
        };

        context.ProductImages.Add(newImage);
        await context.SaveChangesAsync(cancellationToken);

        return TypedResults.Created(imageUrl, new ProductImageDto(newImage.Id, newImage.Url, newImage.SortOrder, newImage.IsPrimary));
    }

    private static async Task<IResult> DeleteImage(
        [FromRoute] int productId,
        [FromRoute] int imageId,
        [FromServices] IAppDbContext context,
        [FromServices] IImageStorageService storageService,
        CancellationToken cancellationToken)
    {
        var images = await context.ProductImages
            .Where(i => i.ProductId == productId)
            .OrderBy(i => i.SortOrder)
            .ToListAsync(cancellationToken);
        var image = images.FirstOrDefault(i => i.Id == imageId);

        if (image == null)
        {
            throw new NotFoundException("Imagen", imageId);
        }

        await storageService.DeleteProductImageAsync(image.Url, cancellationToken);

        // Si se borra la principal, la siguiente de la galería ocupa su lugar
        if (image.IsPrimary && images.FirstOrDefault(i => i.Id != imageId) is { } nextPrimary)
        {
            nextPrimary.IsPrimary = true;
        }

        context.ProductImages.Remove(image);
        await context.SaveChangesAsync(cancellationToken);

        return TypedResults.NoContent();
    }

    private static async Task<IResult> SetPrimaryImage(
        [FromRoute] int productId,
        [FromRoute] int imageId,
        [FromServices] IAppDbContext context,
        CancellationToken cancellationToken)
    {
        var images = await context.ProductImages
            .Where(i => i.ProductId == productId)
            .ToListAsync(cancellationToken);

        var target = images.FirstOrDefault(i => i.Id == imageId);
        if (target == null)
        {
            throw new NotFoundException("Imagen", imageId);
        }

        foreach (var img in images)
        {
            img.IsPrimary = (img.Id == imageId);
        }

        await context.SaveChangesAsync(cancellationToken);
        return TypedResults.Ok(new { message = "Imagen establecida como principal." });
    }

    private static async Task EnsureCategoryExistsAsync(IAppDbContext context, int categoryId, CancellationToken cancellationToken)
    {
        if (!await context.Categories.AnyAsync(c => c.Id == categoryId, cancellationToken))
        {
            throw new ValidationException("categoryId", "La categoría seleccionada no existe.");
        }
    }
}

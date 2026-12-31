using FluentValidation;
using HillyStore.Application.Catalog;
using HillyStore.Application.Common;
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
            .AsSplitQuery();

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

        if (filters.OnOffer == true)
        {
            query = query.Where(ProductFilters.OnOffer(StoreClock.Today));
        }

        query = filters.Stock switch
        {
            StockFilter.SinContar => query.Where(ProductFilters.Uncounted),
            StockFilter.Bajo => query.Where(ProductFilters.LowStock),
            StockFilter.Agotado => query.Where(ProductFilters.SoldOut),
            _ => query
        };

        if (!string.IsNullOrWhiteSpace(filters.Search))
        {
            var search = filters.Search.Trim().ToLower();
            query = query.Where(p => p.Name.ToLower().Contains(search) ||
                                     p.Category.Name.ToLower().Contains(search));
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var page = Math.Clamp(filters.Page, 1, ProductFilterParams.MaxPage);
        var pageSize = Math.Clamp(filters.PageSize, 1, ProductFilterParams.MaxPageSize);

        var products = await query
            .OrderByDescending(p => p.CreatedAt)
            .ThenByDescending(p => p.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);
        var today = StoreClock.Today;
        var items = products.Select(p => ProductMapper.ToAdmin(p, today)).ToList();

        return TypedResults.Ok(new PaginatedResponse<AdminProductDto>(items, totalCount, page, pageSize));
    }

    private static async Task<IResult> GetAdminProductById(
        [FromRoute] int id,
        [FromServices] IAppDbContext context,
        CancellationToken cancellationToken)
    {
        var product = await LoadProductAsync(context, id, cancellationToken);
        return TypedResults.Ok(ProductMapper.ToAdmin(product, StoreClock.Today));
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
            Cost = request.Cost,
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

        var saved = await LoadProductAsync(context, product.Id, cancellationToken);

        return TypedResults.Created($"/api/admin/products/{product.Id}", ProductMapper.ToAdmin(saved, StoreClock.Today));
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
            request.CategoryId, request.IsAvailable, request.IsFeatured, request.Sizes, request.Cost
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
        if (product.OfferEndsOn < StoreClock.Today)
        {
            // Una oferta vencida no debe impedir cambiar el precio
            (product.OfferPrice, product.OfferStartsOn, product.OfferEndsOn) = (null, null, null);
        }

        if (product.OfferPrice >= request.Price)
        {
            throw new ValidationException("price", $"El precio debe ser mayor que el de la oferta (RD${product.OfferPrice:N2}). Quita o cambia la oferta primero.");
        }

        product.Price = request.Price;
        product.Cost = request.Cost ?? product.Cost;
        product.Audience = request.Audience;
        product.CategoryId = request.CategoryId;
        product.IsAvailable = request.IsAvailable;
        product.IsFeatured = request.IsFeatured;
        product.UpdatedAt = DateTime.UtcNow;

        SyncSizes(product, request.Sizes ?? []);

        await context.SaveChangesAsync(cancellationToken);

        var saved = await LoadProductAsync(context, product.Id, cancellationToken);

        return TypedResults.Ok(ProductMapper.ToAdmin(saved, StoreClock.Today));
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

    private static async Task<Product> LoadProductAsync(IAppDbContext context, int id, CancellationToken cancellationToken) =>
        await context.Products
            .AsNoTracking()
            .Include(p => p.Category)
            .Include(p => p.Sizes)
            .Include(p => p.Images)
            .FirstOrDefaultAsync(p => p.Id == id, cancellationToken)
        ?? throw new NotFoundException("Prenda", id);

    /// <summary>Ajusta las tallas sin tocar las existencias, que solo cambian desde el inventario.</summary>
    private static void SyncSizes(Product product, List<UpsertProductSizeInput> requested)
    {
        var labels = requested.Select(s => StockLedger.NormalizeLabel(s.Label)!).ToHashSet();
        foreach (var removed in product.Sizes.Where(s => !labels.Contains(s.Label)).ToList())
        {
            if (removed.Quantity > 0)
            {
                throw new ValidationException("sizes", $"Quedan {removed.Quantity} unidades de la talla {removed.Label}. Ajusta sus existencias a 0 antes de quitarla.");
            }

            product.Sizes.Remove(removed);
        }

        if (requested.Count > 0 && product.Quantity > 0)
        {
            throw new ValidationException("sizes", $"La prenda tiene {product.Quantity} unidades sin talla. Ajusta sus existencias a 0 antes de añadir tallas.");
        }

        foreach (var input in requested)
        {
            var label = StockLedger.NormalizeLabel(input.Label)!;
            var size = product.Sizes.FirstOrDefault(s => s.Label == label);
            if (size is null)
            {
                size = new ProductSize { Label = label };
                product.Sizes.Add(size);
            }

            size.InStock = size.Quantity is { } quantity ? quantity > 0 : input.InStock;
        }
    }

    private static async Task EnsureCategoryExistsAsync(IAppDbContext context, int categoryId, CancellationToken cancellationToken)
    {
        if (!await context.Categories.AnyAsync(c => c.Id == categoryId, cancellationToken))
        {
            throw new ValidationException("categoryId", "La categoría seleccionada no existe.");
        }
    }
}

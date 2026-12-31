using HillyStore.Application.DTOs;
using HillyStore.Domain.Entities;

namespace HillyStore.Application.Catalog;

/// <summary>Requiere cargar Category, Sizes e Images.</summary>
public static class ProductMapper
{
    public static ProductListItemDto ToListItem(Product p, DateOnly today) => new(
        p.Id,
        p.Name,
        p.Slug,
        p.CurrentPrice(today),
        p.Audience,
        p.IsAvailable && !p.IsSoldOut,
        p.IsFeatured,
        p.CategoryId,
        p.Category.Name,
        p.Category.Slug,
        p.Category.UsesSizes,
        p.Images.OrderByDescending(i => i.IsPrimary).ThenBy(i => i.SortOrder).FirstOrDefault()?.Url,
        p.Sizes.Where(s => s.InStock).OrderBy(s => s.Id).Select(s => s.Label).ToList(),
        OriginalPrice(p, today),
        OfferEndsOn(p, today));

    public static ProductDetailDto ToDetail(Product p, DateOnly today) => new(
        p.Id,
        p.Name,
        p.Slug,
        p.Description,
        p.CurrentPrice(today),
        p.Audience,
        p.IsAvailable && !p.IsSoldOut,
        p.IsFeatured,
        p.CategoryId,
        p.Category.Name,
        p.Category.Slug,
        p.Category.UsesSizes,
        p.Sizes.OrderBy(s => s.Id).Select(s => new ProductSizeDto(s.Id, s.Label, s.InStock)).ToList(),
        Images(p),
        p.CreatedAt,
        p.UpdatedAt,
        OriginalPrice(p, today),
        OfferEndsOn(p, today));

    public static AdminProductDto ToAdmin(Product p, DateOnly today) => new(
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
        p.Sizes.OrderBy(s => s.Id).Select(s => new AdminProductSizeDto(s.Id, s.Label, s.InStock, s.Quantity)).ToList(),
        Images(p),
        p.CreatedAt,
        p.UpdatedAt,
        p.Cost,
        p.Quantity,
        p.IsSoldOut,
        p.OfferPrice is { } offer ? new ProductOfferDto(offer, p.OfferStartsOn, p.OfferEndsOn, p.HasActiveOffer(today)) : null);

    private static List<ProductImageDto> Images(Product p) =>
        p.Images.OrderBy(i => i.SortOrder).Select(i => new ProductImageDto(i.Id, i.Url, i.SortOrder, i.IsPrimary)).ToList();

    private static decimal? OriginalPrice(Product p, DateOnly today) => p.HasActiveOffer(today) ? p.Price : null;

    private static DateOnly? OfferEndsOn(Product p, DateOnly today) => p.HasActiveOffer(today) ? p.OfferEndsOn : null;
}

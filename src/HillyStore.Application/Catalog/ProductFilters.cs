using System.Linq.Expressions;
using HillyStore.Domain.Entities;

namespace HillyStore.Application.Catalog;

/// <summary>Versiones para consultas de Product.IsSoldOut y Product.HasActiveOffer.</summary>
public static class ProductFilters
{
    public const int LowStockLimit = 2;

    public static readonly Expression<Func<Product, bool>> SoldOut = p =>
        p.Sizes.Any() ? p.Sizes.All(s => s.Quantity == 0) : p.Quantity == 0;

    /// <summary>Lo que ve el público como disponible.</summary>
    public static readonly Expression<Func<Product, bool>> Sellable = p =>
        p.IsAvailable && (p.Sizes.Any() ? p.Sizes.Any(s => s.Quantity == null || s.Quantity > 0) : p.Quantity == null || p.Quantity > 0);

    public static readonly Expression<Func<Product, bool>> NotSellable =
        Expression.Lambda<Func<Product, bool>>(Expression.Not(Sellable.Body), Sellable.Parameters);

    /// <summary>Alguna talla, o la prenda sin tallas, tiene 1 o 2 unidades.</summary>
    public static readonly Expression<Func<Product, bool>> LowStock = p =>
        p.Sizes.Any()
            ? p.Sizes.Any(s => s.Quantity > 0 && s.Quantity <= LowStockLimit)
            : p.Quantity > 0 && p.Quantity <= LowStockLimit;

    public static readonly Expression<Func<Product, bool>> Uncounted = p =>
        p.Sizes.Any() ? p.Sizes.Any(s => s.Quantity == null) : p.Quantity == null;

    public static Expression<Func<Product, bool>> OnOffer(DateOnly today) => p =>
        p.OfferPrice != null
        && (p.OfferStartsOn == null || p.OfferStartsOn <= today)
        && (p.OfferEndsOn == null || p.OfferEndsOn >= today);
}

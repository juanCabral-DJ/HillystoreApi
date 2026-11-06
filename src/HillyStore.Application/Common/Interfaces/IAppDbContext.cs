using HillyStore.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace HillyStore.Application.Common.Interfaces;

public interface IAppDbContext
{
    DbSet<Product> Products { get; }
    DbSet<ProductSize> ProductSizes { get; }
    DbSet<ProductImage> ProductImages { get; }
    DbSet<Category> Categories { get; }
    DbSet<StoreSettings> StoreSettings { get; }
    DbSet<Faq> Faqs { get; }
    DbSet<AdminUser> AdminUsers { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}

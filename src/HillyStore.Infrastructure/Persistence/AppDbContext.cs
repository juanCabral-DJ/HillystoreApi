using HillyStore.Application.Common.Interfaces;
using HillyStore.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace HillyStore.Infrastructure.Persistence;

public class AppDbContext : DbContext, IAppDbContext
{
    public DbSet<Product> Products => Set<Product>();
    public DbSet<ProductSize> ProductSizes => Set<ProductSize>();
    public DbSet<ProductImage> ProductImages => Set<ProductImage>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<StoreSettings> StoreSettings => Set<StoreSettings>();
    public DbSet<Faq> Faqs => Set<Faq>();
    public DbSet<AdminUser> AdminUsers => Set<AdminUser>();

    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }
}

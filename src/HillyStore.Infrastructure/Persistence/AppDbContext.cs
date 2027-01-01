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
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Sale> Sales => Set<Sale>();
    public DbSet<SalePayment> SalePayments => Set<SalePayment>();
    public DbSet<StockMovement> StockMovements => Set<StockMovement>();
    public DbSet<SaleItem> SaleItems => Set<SaleItem>();
    public DbSet<SaleRefund> SaleRefunds => Set<SaleRefund>();
    public DbSet<Expense> Expenses => Set<Expense>();
    public DbSet<RecurringExpense> RecurringExpenses => Set<RecurringExpense>();
    public DbSet<SheinOrder> SheinOrders => Set<SheinOrder>();
    public DbSet<SheinPurchase> SheinPurchases => Set<SheinPurchase>();
    public DbSet<WebOrder> WebOrders => Set<WebOrder>();
    public DbSet<CashMovement> CashMovements => Set<CashMovement>();
    public DbSet<CashClosing> CashClosings => Set<CashClosing>();

    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }
}

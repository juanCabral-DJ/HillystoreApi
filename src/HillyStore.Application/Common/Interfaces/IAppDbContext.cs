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
    DbSet<Customer> Customers { get; }
    DbSet<Sale> Sales { get; }
    DbSet<SalePayment> SalePayments { get; }
    DbSet<StockMovement> StockMovements { get; }
    DbSet<SaleItem> SaleItems { get; }
    DbSet<SaleRefund> SaleRefunds { get; }
    DbSet<Expense> Expenses { get; }
    DbSet<RecurringExpense> RecurringExpenses { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}

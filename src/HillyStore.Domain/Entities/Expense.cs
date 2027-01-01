using HillyStore.Domain.Common;
using HillyStore.Domain.Enums;

namespace HillyStore.Domain.Entities;

public class Expense : BaseEntity
{
    public Guid? RequestId { get; set; }
    public int? RecurringExpenseId { get; set; }
    public DateOnly SpentOn { get; set; }
    public decimal Amount { get; set; }
    public ExpenseCategory Category { get; set; }
    public PaymentMethod Method { get; set; }
    public string? Description { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? VoidedAt { get; set; }
    public string? VoidReason { get; set; }

    public RecurringExpense? RecurringExpense { get; set; }
}

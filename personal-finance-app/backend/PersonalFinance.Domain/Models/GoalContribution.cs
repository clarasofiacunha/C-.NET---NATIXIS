namespace PersonalFinance.Domain.Models;

public class GoalContribution
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public Guid? GoalId { get; set; }
    public Goal? Goal { get; set; }
    public Guid? TransferId { get; set; }
    public Transfer? Transfer { get; set; }
    public decimal Amount { get; set; }
    public DateTime Date { get; set; } = DateTime.UtcNow;
    public string? FromAccountName { get; set; }
}

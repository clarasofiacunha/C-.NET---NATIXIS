namespace PersonalFinance.Api.Models;

public class Goal
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public AppUser User { get; set; } = null!;
    public string Name { get; set; } = string.Empty;
    public decimal TargetAmount { get; set; }
    public decimal CurrentAmount { get; set; }
    public DateTime? Deadline { get; set; }
    // Conta onde o dinheiro da meta esta guardado (opcional).
    public Guid? AccountId { get; set; }
    public Account? Account { get; set; }
}

namespace PersonalFinance.Api.Models;

// Movimento de dinheiro entre duas contas do mesmo utilizador.
// Nao e receita nem despesa: o saldo total nao muda, so muda onde o dinheiro esta.
public class Transfer
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public AppUser User { get; set; } = null!;
    public Guid FromAccountId { get; set; }
    public Account FromAccount { get; set; } = null!;
    public Guid ToAccountId { get; set; }
    public Account ToAccount { get; set; } = null!;
    public decimal Amount { get; set; }
    public DateTime Date { get; set; } = DateTime.UtcNow;
    public string? Description { get; set; }
    // Meta para a qual o dinheiro foi transferido (opcional).
    public Guid? GoalId { get; set; }
    public Goal? Goal { get; set; }
}

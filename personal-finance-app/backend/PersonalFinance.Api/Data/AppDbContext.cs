using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using PersonalFinance.Api.Models;

namespace PersonalFinance.Api.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options)
    : IdentityDbContext<AppUser, IdentityRole<Guid>, Guid>(options)
{
    public DbSet<Account> Accounts => Set<Account>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<FinanceTransaction> Transactions => Set<FinanceTransaction>();
    public DbSet<Budget> Budgets => Set<Budget>();
    public DbSet<Goal> Goals => Set<Goal>();
    public DbSet<GoalContribution> GoalContributions => Set<GoalContribution>();
    public DbSet<Transfer> Transfers => Set<Transfer>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.Entity<AppUser>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(150).IsRequired();
            e.HasIndex(x => x.NormalizedEmail).IsUnique();
        });
        builder.Entity<Account>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(120).IsRequired();
            e.Property(x => x.InitialBalance).HasPrecision(18, 2);
            e.Property(x => x.Balance).HasPrecision(18, 2);
            e.Property(x => x.Version).IsConcurrencyToken();
            e.Property(x => x.Type).HasConversion<string>().HasMaxLength(30);
            e.HasOne(x => x.User).WithMany(x => x.Accounts).HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.UserId, x.Id }).IsUnique();
        });
        builder.Entity<Category>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(100).IsRequired();
            e.Property(x => x.Type).HasConversion<string>().HasMaxLength(30);
            e.Property(x => x.Icon).HasMaxLength(32).HasDefaultValue("🧾").IsRequired();
            e.HasIndex(x => new { x.UserId, x.Name, x.Type }).IsUnique();
            e.HasIndex(x => new { x.UserId, x.Id }).IsUnique();
            e.HasOne(x => x.User).WithMany(x => x.Categories).HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<FinanceTransaction>(e =>
        {
            e.Property(x => x.Amount).HasPrecision(18, 2);
            e.Property(x => x.Type).HasConversion<string>().HasMaxLength(30);
            e.Property(x => x.Description).HasMaxLength(500);
            e.ToTable(t => t.HasCheckConstraint("CK_Transactions_Amount", "\"Amount\" > 0"));
            e.HasIndex(x => new { x.UserId, x.Date });
            e.HasOne(x => x.User).WithMany(x => x.Transactions).HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Account).WithMany(x => x.Transactions).HasForeignKey(x => new { x.UserId, x.AccountId }).HasPrincipalKey(x => new { x.UserId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Category).WithMany(x => x.Transactions).HasForeignKey(x => new { x.UserId, x.CategoryId }).HasPrincipalKey(x => new { x.UserId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<Budget>(e =>
        {
            e.Property(x => x.LimitAmount).HasPrecision(18, 2);
            e.HasIndex(x => new { x.UserId, x.CategoryId, x.Year, x.Month }).IsUnique();
            e.ToTable(t =>
            {
                t.HasCheckConstraint("CK_Budgets_Month", "\"Month\" BETWEEN 1 AND 12");
                t.HasCheckConstraint("CK_Budgets_Limit", "\"LimitAmount\" > 0");
            });
            e.HasOne(x => x.User).WithMany(x => x.Budgets).HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Category).WithMany(x => x.Budgets).HasForeignKey(x => new { x.UserId, x.CategoryId }).HasPrincipalKey(x => new { x.UserId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<Goal>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(150).IsRequired();
            e.Property(x => x.TargetAmount).HasPrecision(18, 2);
            e.Property(x => x.CurrentAmount).HasPrecision(18, 2);
            e.ToTable(t =>
            {
                t.HasCheckConstraint("CK_Goals_Target", "\"TargetAmount\" > 0");
                t.HasCheckConstraint("CK_Goals_Current", "\"CurrentAmount\" >= 0");
            });
            e.HasOne(x => x.User).WithMany(x => x.Goals).HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
            // Ao apagar a conta, a meta fica sem conta associada (o valor poupado mantem-se).
            e.HasOne(x => x.Account).WithMany().HasForeignKey(x => x.AccountId).OnDelete(DeleteBehavior.SetNull);
        });
        builder.Entity<GoalContribution>(e =>
        {
            e.Property(x => x.Amount).HasPrecision(18, 2);
            e.Property(x => x.FromAccountName).HasMaxLength(120);
            e.ToTable(t => t.HasCheckConstraint("CK_GoalContributions_Amount", "\"Amount\" > 0"));
            e.HasIndex(x => new { x.UserId, x.GoalId, x.Date });
            e.HasIndex(x => x.TransferId).IsUnique();
            e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Goal).WithMany().HasForeignKey(x => x.GoalId).OnDelete(DeleteBehavior.SetNull);
            e.HasOne(x => x.Transfer).WithMany().HasForeignKey(x => x.TransferId).OnDelete(DeleteBehavior.SetNull);
        });
        builder.Entity<Transfer>(e =>
        {
            e.Property(x => x.Amount).HasPrecision(18, 2);
            e.Property(x => x.Description).HasMaxLength(500);
            e.ToTable(t =>
            {
                t.HasCheckConstraint("CK_Transfers_Amount", "\"Amount\" > 0");
                t.HasCheckConstraint("CK_Transfers_DifferentAccounts", "\"FromAccountId\" <> \"ToAccountId\"");
            });
            e.HasIndex(x => new { x.UserId, x.Date });
            e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
            // Chaves compostas (UserId, AccountId): impedem transferencias para contas de outro utilizador.
            e.HasOne(x => x.FromAccount).WithMany().HasForeignKey(x => new { x.UserId, x.FromAccountId }).HasPrincipalKey(x => new { x.UserId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.ToAccount).WithMany().HasForeignKey(x => new { x.UserId, x.ToAccountId }).HasPrincipalKey(x => new { x.UserId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Goal).WithMany().HasForeignKey(x => x.GoalId).OnDelete(DeleteBehavior.SetNull);
        });
    }
}

using PersonalFinance.Domain.Models;

namespace PersonalFinance.Domain.Categories;

public static class DefaultCategoryPresets
{
    public static IReadOnlyList<(string Name, string Icon)> ExpenseCategories { get; } =
    [
        ("Leisure", "🎉"),
        ("Education", "📚"),
        ("Gifts", "🎁"),
        ("Beauty", "💄"),
        ("Hobbies", "🎨"),
        ("Travel", "✈️"),
        ("Other", "📦")
    ];

    public static IReadOnlyList<(string Name, string Icon)> IncomeCategories { get; } =
    [
        ("Salary", "💶"),
        ("Gifts", "🎁"),
        ("Other", "📦")
    ];

    public static IEnumerable<Category> CreateForUser(Guid userId) =>
        ExpenseCategories.Select(category => new Category
        {
            UserId = userId,
            Name = category.Name,
            Type = TransactionType.Expense,
            Icon = category.Icon
        });

    public static IEnumerable<Category> CreateIncomeForUser(Guid userId) =>
        IncomeCategories.Select(category => new Category
        {
            UserId = userId,
            Name = category.Name,
            Type = TransactionType.Income,
            Icon = category.Icon
        });
}

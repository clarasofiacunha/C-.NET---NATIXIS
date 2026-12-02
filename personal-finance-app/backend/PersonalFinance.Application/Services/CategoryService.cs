using PersonalFinance.Application.Abstractions.Persistence;
using PersonalFinance.Application.DTOs.Categories;
using PersonalFinance.Domain.Models;

namespace PersonalFinance.Application.Services;

public sealed class CategoryService(IApplicationDbContext db) : ICategoryService
{
    private const string CategoryUniqueIndex = "IX_Categories_UserId_Name_Type";

    public async Task<IReadOnlyList<CategoryResponseDto>> GetAllAsync(
        Guid userId, CancellationToken cancellationToken)
    {
        return await db.ToListAsync(db.Query<Category>(asNoTracking: true)
            .Where(category => category.UserId == userId)
            .OrderBy(category => category.Type)
            .ThenBy(category => category.Name == "Other")
            .ThenBy(category => category.Name)
            .Select(category => new CategoryResponseDto(
                category.Id, category.Name, category.Type, category.Icon)),
            cancellationToken);
    }

    public Task<CategoryResponseDto?> GetByIdAsync(
        Guid userId, Guid id, CancellationToken cancellationToken)
    {
        return db.SingleOrDefaultAsync(db.Query<Category>(asNoTracking: true)
            .Where(category => category.UserId == userId && category.Id == id)
            .Select(category => new CategoryResponseDto(
                category.Id, category.Name, category.Type, category.Icon)),
            cancellationToken);
    }

    public async Task<CategoryOperationResult> CreateAsync(
        Guid userId, CategoryRequestDto request, CancellationToken cancellationToken)
    {
        if (!TryValidateRequest(request, out var error))
            return new(CategoryOperationStatus.InvalidRequest, Error: error);

        var name = request.Name!.Trim();
        if (await CategoryExistsAsync(userId, name, request.Type!.Value, null, cancellationToken))
            return new CategoryOperationResult(CategoryOperationStatus.Duplicate);

        var category = new Category
        {
            UserId = userId,
            Name = name,
            Type = request.Type.Value,
            Icon = string.IsNullOrWhiteSpace(request.Icon) ? "🧾" : request.Icon.Trim()
        };
        db.Add(category);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (PersistenceConstraintViolationException exception)
            when (exception.Kind == PersistenceConstraintViolationKind.Unique
                && exception.ConstraintName == CategoryUniqueIndex)
        {
            return new CategoryOperationResult(CategoryOperationStatus.Duplicate);
        }

        return new CategoryOperationResult(
            CategoryOperationStatus.Success, ToResponse(category));
    }

    public async Task<CategoryOperationResult> UpdateAsync(
        Guid userId, Guid id, CategoryRequestDto request, CancellationToken cancellationToken)
    {
        if (!TryValidateRequest(request, out var error))
            return new(CategoryOperationStatus.InvalidRequest, Error: error);

        var category = await db.SingleOrDefaultAsync(
            db.Query<Category>()
                .Where(item => item.UserId == userId && item.Id == id),
                cancellationToken);
        if (category is null)
            return new CategoryOperationResult(CategoryOperationStatus.NotFound);

        if (category.Type != request.Type!.Value
            && await HasReferencesAsync(userId, id, cancellationToken))
        {
            return new CategoryOperationResult(CategoryOperationStatus.InUse);
        }

        var name = request.Name!.Trim();
        if (await CategoryExistsAsync(userId, name, request.Type.Value, id, cancellationToken))
            return new CategoryOperationResult(CategoryOperationStatus.Duplicate);

        category.Name = name;
        category.Type = request.Type.Value;
        if (!string.IsNullOrWhiteSpace(request.Icon))
            category.Icon = request.Icon.Trim();

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (PersistenceConstraintViolationException exception)
            when (exception.Kind == PersistenceConstraintViolationKind.Unique
                && exception.ConstraintName == CategoryUniqueIndex)
        {
            return new CategoryOperationResult(CategoryOperationStatus.Duplicate);
        }

        return new CategoryOperationResult(
            CategoryOperationStatus.Success, ToResponse(category));
    }

    public async Task<CategoryDeleteStatus> DeleteAsync(
        Guid userId, Guid id, CancellationToken cancellationToken)
    {
        var category = await db.SingleOrDefaultAsync(
            db.Query<Category>()
                .Where(item => item.UserId == userId && item.Id == id),
                cancellationToken);
        if (category is null)
            return CategoryDeleteStatus.NotFound;

        if (await HasReferencesAsync(userId, id, cancellationToken))
            return CategoryDeleteStatus.InUse;

        db.Remove(category);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (PersistenceConstraintViolationException exception)
            when (exception.Kind == PersistenceConstraintViolationKind.ForeignKey
                && IsCategoryForeignKeyViolation(exception))
        {
            return CategoryDeleteStatus.InUse;
        }

        return CategoryDeleteStatus.Success;
    }

    private Task<bool> CategoryExistsAsync(
        Guid userId,
        string name,
        TransactionType type,
        Guid? excludedId,
        CancellationToken cancellationToken)
    {
        return db.AnyAsync(db.Query<Category>(asNoTracking: true)
            .Where(category => category.UserId == userId
                && category.Name == name
                && category.Type == type
                && (excludedId == null || category.Id != excludedId)),
            cancellationToken);
    }

    private async Task<bool> HasReferencesAsync(
        Guid userId, Guid categoryId, CancellationToken cancellationToken)
    {
        return await db.AnyAsync(
                db.Query<FinanceTransaction>(asNoTracking: true)
                    .Where(transaction => transaction.UserId == userId
                        && transaction.CategoryId == categoryId),
                cancellationToken)
            || await db.AnyAsync(
                db.Query<Budget>(asNoTracking: true)
                    .Where(budget => budget.UserId == userId
                        && budget.CategoryId == categoryId),
                cancellationToken);
    }

    private static CategoryResponseDto ToResponse(Category category) =>
        new(category.Id, category.Name, category.Type, category.Icon);

    private static bool TryValidateRequest(CategoryRequestDto request, out string? error)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
        {
            error = "The category name cannot be empty.";
            return false;
        }

        if (request.Name.Trim().Length > 100)
        {
            error = "The name can have at most 100 characters.";
            return false;
        }

        if (request.Type is null || !Enum.IsDefined(request.Type.Value))
        {
            error = "The type must be Income or Expense.";
            return false;
        }

        if (request.Icon is { Length: > 32 })
        {
            error = "The icon can have at most 32 characters.";
            return false;
        }

        error = null;
        return true;
    }

    private static bool IsCategoryForeignKeyViolation(
        PersistenceConstraintViolationException exception) =>
        exception.ConstraintName is "FK_Budgets_Categories_UserId_CategoryId"
            or "FK_Transactions_Categories_UserId_CategoryId";
}

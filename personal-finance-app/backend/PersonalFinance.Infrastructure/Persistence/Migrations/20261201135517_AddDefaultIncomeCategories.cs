using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PersonalFinance.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddDefaultIncomeCategories : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                INSERT INTO "Categories" ("Id", "UserId", "Name", "Type", "Icon")
                SELECT gen_random_uuid(), users."Id", preset."Name", 'Income', preset."Icon"
                FROM "AspNetUsers" AS users
                CROSS JOIN (VALUES
                    ('Salary', '💶'),
                    ('Gifts', '🎁'),
                    ('Other', '📦')
                ) AS preset("Name", "Icon")
                WHERE NOT EXISTS (
                    SELECT 1
                    FROM "Categories" AS category
                    WHERE category."UserId" = users."Id"
                      AND category."Name" = preset."Name"
                      AND category."Type" = 'Income'
                );
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Default income categories are kept to avoid deleting categories in use.
        }
    }
}

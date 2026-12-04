using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PersonalFinance.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCategoryIconsAndDefaultExpenses : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Icon",
                table: "Categories",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "🧾");

            migrationBuilder.Sql(
                """
                UPDATE "Categories"
                SET "Icon" = CASE LOWER("Name")
                    WHEN 'housing' THEN '🏠'
                    WHEN 'food' THEN '🛒'
                    WHEN 'transport' THEN '🚗'
                    WHEN 'leisure' THEN '🎉'
                    WHEN 'health' THEN '💊'
                    WHEN 'subscriptions' THEN '📺'
                    WHEN 'other' THEN '📦'
                    WHEN 'salary' THEN '💶'
                    WHEN 'freelance work' THEN '💻'
                    WHEN 'diversão' THEN '🎉'
                    WHEN 'educação' THEN '📚'
                    WHEN 'prendas' THEN '🎁'
                    WHEN 'beleza' THEN '💄'
                    WHEN 'hobbies' THEN '🎨'
                    WHEN 'viagem' THEN '✈️'
                    WHEN 'alimentação' THEN '🛒'
                    WHEN 'transportes' THEN '🚗'
                    WHEN 'lazer' THEN '🎉'
                    WHEN 'saúde' THEN '💊'
                    WHEN 'subscrições' THEN '📺'
                    WHEN 'outros' THEN '📦'
                    WHEN 'salário' THEN '💶'
                    ELSE "Icon"
                END;
                """);

            migrationBuilder.Sql(
                """
                INSERT INTO "Categories" ("Id", "UserId", "Name", "Type", "Icon")
                SELECT gen_random_uuid(), users."Id", preset."Name", 'Expense', preset."Icon"
                FROM "AspNetUsers" AS users
                CROSS JOIN (VALUES
                    ('Diversão', '🎉'),
                    ('Educação', '📚'),
                    ('Prendas', '🎁'),
                    ('Beleza', '💄'),
                    ('Hobbies', '🎨'),
                    ('Viagem', '✈️')
                ) AS preset("Name", "Icon")
                WHERE NOT EXISTS (
                    SELECT 1
                    FROM "Categories" AS existing
                    WHERE existing."UserId" = users."Id"
                      AND existing."Name" = preset."Name"
                      AND existing."Type" = 'Expense'
                );
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Icon",
                table: "Categories");
        }
    }
}

using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PersonalFinance.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class NormalizeDefaultCategoryNames : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                DO $$
                DECLARE
                    mapping RECORD;
                    source_category RECORD;
                    source_budget RECORD;
                    target_category_id uuid;
                    target_budget_id uuid;
                BEGIN
                    FOR mapping IN
                        SELECT *
                        FROM (VALUES
                            ('Habitação', 'Housing'),
                            ('Alimentação', 'Food'),
                            ('Transportes', 'Transport'),
                            ('Lazer', 'Leisure'),
                            ('Diversão', 'Leisure'),
                            ('Saúde', 'Health'),
                            ('Subscrições', 'Subscriptions'),
                            ('Outros', 'Other'),
                            ('Salário', 'Salary'),
                            ('Trabalho independente', 'Freelance work'),
                            ('Educação', 'Education'),
                            ('Prendas', 'Gifts'),
                            ('Beleza', 'Beauty'),
                            ('Viagem', 'Travel')
                        ) AS names("SourceName", "TargetName")
                    LOOP
                        FOR source_category IN
                            SELECT category."Id", category."UserId", category."Type"
                            FROM "Categories" AS category
                            WHERE category."Name" = mapping."SourceName"
                        LOOP
                            target_category_id := NULL;
                            SELECT category."Id"
                            INTO target_category_id
                            FROM "Categories" AS category
                            WHERE category."UserId" = source_category."UserId"
                              AND category."Type" = source_category."Type"
                              AND category."Name" = mapping."TargetName"
                              AND category."Id" <> source_category."Id"
                            LIMIT 1;

                            IF target_category_id IS NULL THEN
                                UPDATE "Categories"
                                SET "Name" = mapping."TargetName"
                                WHERE "Id" = source_category."Id";
                            ELSE
                                UPDATE "Transactions"
                                SET "CategoryId" = target_category_id
                                WHERE "UserId" = source_category."UserId"
                                  AND "CategoryId" = source_category."Id";

                                FOR source_budget IN
                                    SELECT budget."Id", budget."Year", budget."Month", budget."LimitAmount"
                                    FROM "Budgets" AS budget
                                    WHERE budget."UserId" = source_category."UserId"
                                      AND budget."CategoryId" = source_category."Id"
                                LOOP
                                    target_budget_id := NULL;
                                    SELECT budget."Id"
                                    INTO target_budget_id
                                    FROM "Budgets" AS budget
                                    WHERE budget."UserId" = source_category."UserId"
                                      AND budget."CategoryId" = target_category_id
                                      AND budget."Year" = source_budget."Year"
                                      AND budget."Month" = source_budget."Month"
                                    LIMIT 1;

                                    IF target_budget_id IS NULL THEN
                                        UPDATE "Budgets"
                                        SET "CategoryId" = target_category_id
                                        WHERE "Id" = source_budget."Id";
                                    ELSE
                                        UPDATE "Budgets"
                                        SET "LimitAmount" = "LimitAmount" + source_budget."LimitAmount"
                                        WHERE "Id" = target_budget_id;
                                        DELETE FROM "Budgets"
                                        WHERE "Id" = source_budget."Id";
                                    END IF;
                                END LOOP;

                                DELETE FROM "Categories"
                                WHERE "Id" = source_category."Id";
                            END IF;
                        END LOOP;
                    END LOOP;
                END $$;
                """);

            migrationBuilder.Sql(
                """
                INSERT INTO "Categories" ("Id", "UserId", "Name", "Type", "Icon")
                SELECT gen_random_uuid(), users."Id", 'Other', 'Expense', '📦'
                FROM "AspNetUsers" AS users
                WHERE NOT EXISTS (
                    SELECT 1
                    FROM "Categories" AS category
                    WHERE category."UserId" = users."Id"
                      AND category."Name" = 'Other'
                      AND category."Type" = 'Expense'
                );
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Normalized names and merged category references are intentionally irreversible.
        }
    }
}

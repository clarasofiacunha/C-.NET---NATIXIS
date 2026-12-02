using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PersonalFinance.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class LinkGoalContributionsToTransfers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "TransferId",
                table: "GoalContributions",
                type: "uuid",
                nullable: true);

            migrationBuilder.Sql(
                """
                UPDATE "GoalContributions" AS contribution
                SET "TransferId" = transfer."Id"
                FROM "Transfers" AS transfer
                WHERE contribution."Id" = transfer."Id"
                  AND contribution."GoalId" = transfer."GoalId";
                """);

            migrationBuilder.CreateIndex(
                name: "IX_GoalContributions_TransferId",
                table: "GoalContributions",
                column: "TransferId",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_GoalContributions_Transfers_TransferId",
                table: "GoalContributions",
                column: "TransferId",
                principalTable: "Transfers",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_GoalContributions_Transfers_TransferId",
                table: "GoalContributions");

            migrationBuilder.DropIndex(
                name: "IX_GoalContributions_TransferId",
                table: "GoalContributions");

            migrationBuilder.DropColumn(
                name: "TransferId",
                table: "GoalContributions");
        }
    }
}

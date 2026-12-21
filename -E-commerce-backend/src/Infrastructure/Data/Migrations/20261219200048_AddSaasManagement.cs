using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CleanArchitecture.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddSaasManagement : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "CancellationRequestedAt",
                table: "Subscriptions",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CancellationRequestedByUserId",
                table: "Subscriptions",
                type: "character varying(450)",
                maxLength: 450,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "EndedAt",
                table: "Subscriptions",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "FinalReminderSentAt",
                table: "Subscriptions",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "FirstReminderSentAt",
                table: "Subscriptions",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "MaxProducts",
                table: "Subscriptions",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "MaxUsers",
                table: "Subscriptions",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PlanName",
                table: "Subscriptions",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "Price",
                table: "Subscriptions",
                type: "numeric(18,3)",
                precision: 18,
                scale: 3,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "RequestedAt",
                table: "Subscriptions",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RequestedByUserId",
                table: "Subscriptions",
                type: "character varying(450)",
                maxLength: 450,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "SuspendedAt",
                table: "Stores",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SuspendedByUserId",
                table: "Stores",
                type: "character varying(450)",
                maxLength: 450,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SuspensionReason",
                table: "Stores",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            // D42 (added by hand): rows already linked to a plan get their copy of the plan's name, price and limits,
            // so the new rules read the same values as before. Trials (no plan) are not touched. Nothing is deleted.
            migrationBuilder.Sql(
                """
                UPDATE "Subscriptions" AS s
                SET "PlanName" = p."Name",
                    "MaxProducts" = p."MaxProducts",
                    "MaxUsers" = p."MaxUsers",
                    "Price" = CASE WHEN s."BillingPeriod" = 'Yearly' THEN p."YearlyPrice" ELSE p."MonthlyPrice" END
                FROM "Plans" AS p
                WHERE s."PlanId" = p."Id";
                """);

            migrationBuilder.CreateIndex(
                name: "IX_Subscriptions_StoreId_OnePending",
                table: "Subscriptions",
                column: "StoreId",
                unique: true,
                filter: "\"Status\" = 'Pending'");

            migrationBuilder.CreateIndex(
                name: "IX_Subscriptions_StoreId_OneTrial",
                table: "Subscriptions",
                column: "StoreId",
                unique: true,
                filter: "\"PlanId\" IS NULL");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Plans_Limits_Positive",
                table: "Plans",
                sql: "(\"MaxProducts\" IS NULL OR \"MaxProducts\" > 0) AND (\"MaxUsers\" IS NULL OR \"MaxUsers\" > 0)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Subscriptions_StoreId_OnePending",
                table: "Subscriptions");

            migrationBuilder.DropIndex(
                name: "IX_Subscriptions_StoreId_OneTrial",
                table: "Subscriptions");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Plans_Limits_Positive",
                table: "Plans");

            migrationBuilder.DropColumn(
                name: "CancellationRequestedAt",
                table: "Subscriptions");

            migrationBuilder.DropColumn(
                name: "CancellationRequestedByUserId",
                table: "Subscriptions");

            migrationBuilder.DropColumn(
                name: "EndedAt",
                table: "Subscriptions");

            migrationBuilder.DropColumn(
                name: "FinalReminderSentAt",
                table: "Subscriptions");

            migrationBuilder.DropColumn(
                name: "FirstReminderSentAt",
                table: "Subscriptions");

            migrationBuilder.DropColumn(
                name: "MaxProducts",
                table: "Subscriptions");

            migrationBuilder.DropColumn(
                name: "MaxUsers",
                table: "Subscriptions");

            migrationBuilder.DropColumn(
                name: "PlanName",
                table: "Subscriptions");

            migrationBuilder.DropColumn(
                name: "Price",
                table: "Subscriptions");

            migrationBuilder.DropColumn(
                name: "RequestedAt",
                table: "Subscriptions");

            migrationBuilder.DropColumn(
                name: "RequestedByUserId",
                table: "Subscriptions");

            migrationBuilder.DropColumn(
                name: "SuspendedAt",
                table: "Stores");

            migrationBuilder.DropColumn(
                name: "SuspendedByUserId",
                table: "Stores");

            migrationBuilder.DropColumn(
                name: "SuspensionReason",
                table: "Stores");
        }
    }
}

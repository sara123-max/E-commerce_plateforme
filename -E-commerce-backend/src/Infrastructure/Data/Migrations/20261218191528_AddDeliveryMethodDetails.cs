using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CleanArchitecture.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddDeliveryMethodDetails : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "EstimatedDelay",
                table: "DeliveryMethods");

            migrationBuilder.AddColumn<string>(
                name: "Carrier",
                table: "DeliveryMethods",
                type: "character varying(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<decimal>(
                name: "FreeShippingThreshold",
                table: "DeliveryMethods",
                type: "numeric(18,3)",
                precision: 18,
                scale: 3,
                nullable: true);

            migrationBuilder.AddColumn<string[]>(
                name: "Governorates",
                table: "DeliveryMethods",
                type: "text[]",
                nullable: false,
                defaultValue: new string[0]);

            migrationBuilder.AddColumn<int>(
                name: "MaxDays",
                table: "DeliveryMethods",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "MinDays",
                table: "DeliveryMethods",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Type",
                table: "DeliveryMethods",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "");

            // Delivery methods created before this migration: give them valid values instead of the empty
            // defaults above (they keep delivering everywhere, at home, by the shop itself). Their old free-text
            // delay is not kept: the merchant can set the minimum and maximum days again.
            migrationBuilder.Sql(
                """
                UPDATE "DeliveryMethods" SET "Type" = 'HomeDelivery' WHERE "Type" = '';
                UPDATE "DeliveryMethods" SET "Carrier" = 'Mon propre service de livraison' WHERE "Carrier" = '';
                UPDATE "DeliveryMethods"
                SET "Governorates" = ARRAY['Ariana', 'Béja', 'Ben Arous', 'Bizerte', 'Gabès', 'Gafsa', 'Jendouba', 'Kairouan', 'Kasserine', 'Kébili', 'Le Kef', 'Mahdia', 'La Manouba', 'Médenine', 'Monastir', 'Nabeul', 'Sfax', 'Sidi Bouzid', 'Siliana', 'Sousse', 'Tataouine', 'Tozeur', 'Tunis', 'Zaghouan']
                WHERE cardinality("Governorates") = 0;
                """);

            migrationBuilder.AddCheckConstraint(
                name: "CK_DeliveryMethods_Days",
                table: "DeliveryMethods",
                sql: "(\"MinDays\" IS NULL AND \"MaxDays\" IS NULL) OR (\"MinDays\" >= 0 AND \"MinDays\" <= \"MaxDays\")");

            migrationBuilder.AddCheckConstraint(
                name: "CK_DeliveryMethods_FreeShippingThreshold",
                table: "DeliveryMethods",
                sql: "\"FreeShippingThreshold\" IS NULL OR \"FreeShippingThreshold\" > 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_DeliveryMethods_Days",
                table: "DeliveryMethods");

            migrationBuilder.DropCheckConstraint(
                name: "CK_DeliveryMethods_FreeShippingThreshold",
                table: "DeliveryMethods");

            migrationBuilder.DropColumn(
                name: "Carrier",
                table: "DeliveryMethods");

            migrationBuilder.DropColumn(
                name: "FreeShippingThreshold",
                table: "DeliveryMethods");

            migrationBuilder.DropColumn(
                name: "Governorates",
                table: "DeliveryMethods");

            migrationBuilder.DropColumn(
                name: "MaxDays",
                table: "DeliveryMethods");

            migrationBuilder.DropColumn(
                name: "MinDays",
                table: "DeliveryMethods");

            migrationBuilder.DropColumn(
                name: "Type",
                table: "DeliveryMethods");

            migrationBuilder.AddColumn<string>(
                name: "EstimatedDelay",
                table: "DeliveryMethods",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);
        }
    }
}

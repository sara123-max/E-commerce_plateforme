using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CleanArchitecture.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddSlideCollage : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Image2Id",
                table: "HomepageSlides",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Image3Id",
                table: "HomepageSlides",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SourceProductImageId",
                table: "HomepageImages",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_HomepageSlides_Image2Id_StoreId",
                table: "HomepageSlides",
                columns: new[] { "Image2Id", "StoreId" });

            migrationBuilder.CreateIndex(
                name: "IX_HomepageSlides_Image3Id_StoreId",
                table: "HomepageSlides",
                columns: new[] { "Image3Id", "StoreId" });

            migrationBuilder.CreateIndex(
                name: "IX_HomepageImages_StoreId_SourceProductImageId",
                table: "HomepageImages",
                columns: new[] { "StoreId", "SourceProductImageId" });

            migrationBuilder.AddForeignKey(
                name: "FK_HomepageSlides_HomepageImages_Image2Id_StoreId",
                table: "HomepageSlides",
                columns: new[] { "Image2Id", "StoreId" },
                principalTable: "HomepageImages",
                principalColumns: new[] { "Id", "StoreId" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_HomepageSlides_HomepageImages_Image3Id_StoreId",
                table: "HomepageSlides",
                columns: new[] { "Image3Id", "StoreId" },
                principalTable: "HomepageImages",
                principalColumns: new[] { "Id", "StoreId" },
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_HomepageSlides_HomepageImages_Image2Id_StoreId",
                table: "HomepageSlides");

            migrationBuilder.DropForeignKey(
                name: "FK_HomepageSlides_HomepageImages_Image3Id_StoreId",
                table: "HomepageSlides");

            migrationBuilder.DropIndex(
                name: "IX_HomepageSlides_Image2Id_StoreId",
                table: "HomepageSlides");

            migrationBuilder.DropIndex(
                name: "IX_HomepageSlides_Image3Id_StoreId",
                table: "HomepageSlides");

            migrationBuilder.DropIndex(
                name: "IX_HomepageImages_StoreId_SourceProductImageId",
                table: "HomepageImages");

            migrationBuilder.DropColumn(
                name: "Image2Id",
                table: "HomepageSlides");

            migrationBuilder.DropColumn(
                name: "Image3Id",
                table: "HomepageSlides");

            migrationBuilder.DropColumn(
                name: "SourceProductImageId",
                table: "HomepageImages");
        }
    }
}

using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HillyStore.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCategoryAudience : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "audience",
                table: "categories",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            // Las demás quedan en null (mujeres y hombres); se cambian desde el panel
            migrationBuilder.Sql("UPDATE categories SET audience = 'Mujeres' WHERE slug IN ('vestidos', 'tops-blusas')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "audience",
                table: "categories");
        }
    }
}

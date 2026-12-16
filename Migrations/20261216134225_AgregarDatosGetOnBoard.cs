using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace My_Webhook.Migrations
{
    /// <inheritdoc />
    public partial class AgregarDatosGetOnBoard : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Categoria",
                table: "Ofertas",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Ciudades",
                table: "Ofertas",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Descripcion",
                table: "Ofertas",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "IdExterno",
                table: "Ofertas",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Modalidad",
                table: "Ofertas",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Pais",
                table: "Ofertas",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Seniority",
                table: "Ofertas",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Titulo",
                table: "Ofertas",
                type: "nvarchar(max)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Categoria",
                table: "Ofertas");

            migrationBuilder.DropColumn(
                name: "Ciudades",
                table: "Ofertas");

            migrationBuilder.DropColumn(
                name: "Descripcion",
                table: "Ofertas");

            migrationBuilder.DropColumn(
                name: "IdExterno",
                table: "Ofertas");

            migrationBuilder.DropColumn(
                name: "Modalidad",
                table: "Ofertas");

            migrationBuilder.DropColumn(
                name: "Pais",
                table: "Ofertas");

            migrationBuilder.DropColumn(
                name: "Seniority",
                table: "Ofertas");

            migrationBuilder.DropColumn(
                name: "Titulo",
                table: "Ofertas");
        }
    }
}

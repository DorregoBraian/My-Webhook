using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace My_Webhook.Migrations
{
    /// <inheritdoc />
    public partial class AgregarUbicacion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ModalidadRemota",
                table: "Ofertas",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Motivo",
                table: "Ofertas",
                type: "nvarchar(max)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ModalidadRemota",
                table: "Ofertas");

            migrationBuilder.DropColumn(
                name: "Motivo",
                table: "Ofertas");
        }
    }
}

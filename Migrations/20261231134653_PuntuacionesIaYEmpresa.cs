using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace My_Webhook.Migrations
{
    /// <inheritdoc />
    public partial class PuntuacionesIaYEmpresa : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Empresa",
                table: "Ofertas",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "PuntuacionesIa",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    OfertaId = table.Column<int>(type: "int", nullable: false),
                    FuenteCv = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Puntuacion = table.Column<int>(type: "int", nullable: false),
                    Resumen = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    Fortalezas = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Brechas = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Modelo = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    VersionCv = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Fecha = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PuntuacionesIa", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PuntuacionesIa_Ofertas_OfertaId",
                        column: x => x.OfertaId,
                        principalTable: "Ofertas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PuntuacionesIa_OfertaId_FuenteCv",
                table: "PuntuacionesIa",
                columns: new[] { "OfertaId", "FuenteCv" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PuntuacionesIa");

            migrationBuilder.DropColumn(
                name: "Empresa",
                table: "Ofertas");
        }
    }
}

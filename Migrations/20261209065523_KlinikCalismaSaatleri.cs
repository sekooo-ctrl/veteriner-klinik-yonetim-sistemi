using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VeterinerKlinik.Web.Migrations
{
    /// <inheritdoc />
    public partial class KlinikCalismaSaatleri : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "KlinikCalismaSaatleri",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Gun = table.Column<int>(type: "INTEGER", nullable: false),
                    Kapali = table.Column<bool>(type: "INTEGER", nullable: false),
                    AcilisSaati = table.Column<TimeOnly>(type: "TEXT", nullable: false),
                    KapanisSaati = table.Column<TimeOnly>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_KlinikCalismaSaatleri", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_KlinikCalismaSaatleri_Gun",
                table: "KlinikCalismaSaatleri",
                column: "Gun",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "KlinikCalismaSaatleri");
        }
    }
}

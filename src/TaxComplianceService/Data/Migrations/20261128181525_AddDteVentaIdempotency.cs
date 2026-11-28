using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TaxComplianceService.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddDteVentaIdempotency : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_DocumentosTributarios_TenantId_VentaId",
                table: "DocumentosTributarios",
                columns: new[] { "TenantId", "VentaId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_DocumentosTributarios_TenantId_VentaId",
                table: "DocumentosTributarios");
        }
    }
}

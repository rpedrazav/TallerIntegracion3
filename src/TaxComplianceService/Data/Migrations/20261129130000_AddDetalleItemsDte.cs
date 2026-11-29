using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace TaxComplianceService.Data.Migrations;

[DbContext(typeof(TaxDbContext))]
[Migration("20261129130000_AddDetalleItemsDte")]
public sealed class AddDetalleItemsDte : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        migrationBuilder.AddColumn<string>(
            name: "DetalleItemsJson", table: "DocumentosTributarios", type: "jsonb", nullable: true);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.DropColumn(name: "DetalleItemsJson", table: "DocumentosTributarios");
}

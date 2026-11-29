using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace TaxComplianceService.Data.Migrations;

[DbContext(typeof(TaxDbContext))]
[Migration("20261129120000_AddDatosFiscalesEmisor")]
public sealed class AddDatosFiscalesEmisor : Migration
{
    private const string Tabla = "ConfiguracionesFiscales";

    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>("RutEmisor", Tabla, maxLength: 16, nullable: true);
        migrationBuilder.AddColumn<string>("RazonSocial", Tabla, maxLength: 200, nullable: true);
        migrationBuilder.AddColumn<string>("Giro", Tabla, maxLength: 200, nullable: true);
        migrationBuilder.AddColumn<string>("DireccionFiscal", Tabla, maxLength: 250, nullable: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn("RutEmisor", Tabla);
        migrationBuilder.DropColumn("RazonSocial", Tabla);
        migrationBuilder.DropColumn("Giro", Tabla);
        migrationBuilder.DropColumn("DireccionFiscal", Tabla);
    }
}

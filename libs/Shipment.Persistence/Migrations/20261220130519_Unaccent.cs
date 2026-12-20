using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Shipment.Persistence.Migrations;

/// <summary>
/// The search of the top bar ignores diacritics (spec 009). unaccent is a trusted extension, so the owner of the database
/// may create it; it lands in the schema public, which AccessRoles closed: the host may use it, not create in it.
/// </summary>
public partial class _20261220130519_Unaccent : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AlterDatabase().Annotation("Npgsql:PostgresExtension:unaccent", ",,");
        migrationBuilder.Sql("GRANT USAGE ON SCHEMA public TO shipment_api;");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("REVOKE USAGE ON SCHEMA public FROM shipment_api;");
        migrationBuilder.AlterDatabase().OldAnnotation("Npgsql:PostgresExtension:unaccent", ",,");
    }
}

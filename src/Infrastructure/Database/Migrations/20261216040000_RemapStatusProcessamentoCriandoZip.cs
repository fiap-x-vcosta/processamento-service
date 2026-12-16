using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Database.Migrations;

public partial class RemapStatusProcessamentoCriandoZip : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            UPDATE processamentos SET "Status" = 6 WHERE "Status" = 5;
            UPDATE processamentos SET "Status" = 5 WHERE "Status" = 4;
            UPDATE processamentos SET "Status" = 4 WHERE "Status" = 3;
            UPDATE processamentos SET "Status" = 3 WHERE "Status" = 2;
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            UPDATE processamentos SET "Status" = 1 WHERE "Status" = 2;
            UPDATE processamentos SET "Status" = 2 WHERE "Status" = 3;
            UPDATE processamentos SET "Status" = 3 WHERE "Status" = 4;
            UPDATE processamentos SET "Status" = 4 WHERE "Status" = 5;
            UPDATE processamentos SET "Status" = 5 WHERE "Status" = 6;
            """);
    }
}

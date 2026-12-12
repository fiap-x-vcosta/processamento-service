using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Database.Migrations
{
    /// <inheritdoc />
    public partial class AddVideoDuracaoETamanho : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<double>(
                name: "VideoDuracaoSegundos",
                table: "processamentos",
                type: "double precision",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "VideoTamanhoBytes",
                table: "processamentos",
                type: "bigint",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "VideoDuracaoSegundos",
                table: "processamentos");

            migrationBuilder.DropColumn(
                name: "VideoTamanhoBytes",
                table: "processamentos");
        }
    }
}

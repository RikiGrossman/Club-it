using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace ClubIt.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddMallsAndBenefitTerms : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Terms",
                table: "Benefits",
                type: "character varying(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TermsUrl",
                table: "Benefits",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "MallId",
                table: "Branches",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Malls",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    City = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    Address = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: true),
                    Latitude = table.Column<double>(type: "double precision", nullable: false),
                    Longitude = table.Column<double>(type: "double precision", nullable: false),
                    RadiusMeters = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Malls", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Branches_MallId",
                table: "Branches",
                column: "MallId");

            migrationBuilder.AddForeignKey(
                name: "FK_Branches_Malls_MallId",
                table: "Branches",
                column: "MallId",
                principalTable: "Malls",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Branches_Malls_MallId",
                table: "Branches");

            migrationBuilder.DropTable(
                name: "Malls");

            migrationBuilder.DropIndex(
                name: "IX_Branches_MallId",
                table: "Branches");

            migrationBuilder.DropColumn(name: "MallId", table: "Branches");
            migrationBuilder.DropColumn(name: "TermsUrl", table: "Benefits");
            migrationBuilder.DropColumn(name: "Terms", table: "Benefits");
        }
    }
}

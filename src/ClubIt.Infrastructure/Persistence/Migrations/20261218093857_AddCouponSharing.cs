using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ClubIt.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCouponSharing : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ShareGroups",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    JoinCode = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ShareGroups", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ShareMembers",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    GroupId = table.Column<Guid>(type: "uuid", nullable: false),
                    DisplayName = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    TokenHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    CouponsJson = table.Column<string>(type: "text", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ShareMembers", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ShareMembers_ShareGroups_GroupId",
                        column: x => x.GroupId,
                        principalTable: "ShareGroups",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ShareGroups_JoinCode",
                table: "ShareGroups",
                column: "JoinCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ShareMembers_GroupId",
                table: "ShareMembers",
                column: "GroupId");

            migrationBuilder.CreateIndex(
                name: "IX_ShareMembers_TokenHash",
                table: "ShareMembers",
                column: "TokenHash",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ShareMembers");

            migrationBuilder.DropTable(
                name: "ShareGroups");
        }
    }
}

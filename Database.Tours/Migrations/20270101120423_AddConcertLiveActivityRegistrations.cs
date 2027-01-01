using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Database.Tours.Migrations
{
    /// <inheritdoc />
    public partial class AddConcertLiveActivityRegistrations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ConcertLiveActivityRegistration",
                columns: table => new
                {
                    Id = table.Column<string>(type: "varchar(36)", maxLength: 36, nullable: false),
                    ConcertId = table.Column<string>(type: "varchar(63)", maxLength: 63, nullable: false),
                    Token = table.Column<string>(type: "varchar(512)", maxLength: 512, nullable: false),
                    Sandbox = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    SecretHash = table.Column<byte[]>(type: "varbinary(32)", maxLength: 32, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetime", nullable: false),
                    ExpiresAt = table.Column<DateTimeOffset>(type: "datetime", nullable: false),
                    LastDeliveredRevision = table.Column<long>(type: "bigint", nullable: false),
                    LastAttemptTimestamp = table.Column<long>(type: "bigint", nullable: true),
                    NextAttemptAt = table.Column<DateTimeOffset>(type: "datetime", nullable: true),
                    FailedAttempts = table.Column<int>(type: "int", nullable: false),
                    LeaseOwner = table.Column<string>(type: "varchar(36)", maxLength: 36, nullable: true),
                    LeaseExpiresAt = table.Column<DateTimeOffset>(type: "datetime", nullable: true),
                    Version = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ConcertLiveActivityRegistration", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ConcertLiveActivityRegistration_Concert_ConcertId",
                        column: x => x.ConcertId,
                        principalTable: "Concert",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_ConcertLiveActivityRegistration_ConcertId_ExpiresAt",
                table: "ConcertLiveActivityRegistration",
                columns: new[] { "ConcertId", "ExpiresAt" });

            migrationBuilder.CreateIndex(
                name: "IX_ConcertLiveActivityRegistration_ExpiresAt",
                table: "ConcertLiveActivityRegistration",
                column: "ExpiresAt");

            migrationBuilder.CreateIndex(
                name: "IX_ConcertLiveActivityRegistration_Sandbox_Token",
                table: "ConcertLiveActivityRegistration",
                columns: new[] { "Sandbox", "Token" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ConcertLiveActivityRegistration");
        }
    }
}

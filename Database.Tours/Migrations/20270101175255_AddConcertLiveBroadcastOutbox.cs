using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Database.Tours.Migrations
{
    /// <inheritdoc />
    public partial class AddConcertLiveBroadcastOutbox : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ConcertLiveBroadcast",
                columns: table => new
                {
                    Id = table.Column<string>(type: "varchar(36)", maxLength: 36, nullable: false),
                    ConcertId = table.Column<string>(type: "varchar(63)", maxLength: 63, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetime", nullable: false),
                    ChannelId = table.Column<string>(type: "longtext", nullable: true),
                    AnnouncedAt = table.Column<DateTimeOffset>(type: "datetime", nullable: true),
                    LastDeliveredRevision = table.Column<long>(type: "bigint", nullable: false),
                    LastAttemptTimestamp = table.Column<long>(type: "bigint", nullable: true),
                    NextAttemptAt = table.Column<DateTimeOffset>(type: "datetime", nullable: true),
                    FailedAttempts = table.Column<int>(type: "int", nullable: false),
                    LeaseOwner = table.Column<string>(type: "varchar(36)", maxLength: 36, nullable: true),
                    LeaseExpiresAt = table.Column<DateTimeOffset>(type: "datetime", nullable: true),
                    ClosedAt = table.Column<DateTimeOffset>(type: "datetime", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ConcertLiveBroadcast", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ConcertLiveBroadcast_Concert_ConcertId",
                        column: x => x.ConcertId,
                        principalTable: "Concert",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_ConcertLiveBroadcast_ConcertId",
                table: "ConcertLiveBroadcast",
                column: "ConcertId");

            migrationBuilder.CreateIndex(
                name: "IX_ConcertLiveBroadcast_NextAttemptAt_LeaseExpiresAt",
                table: "ConcertLiveBroadcast",
                columns: new[] { "NextAttemptAt", "LeaseExpiresAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ConcertLiveBroadcast");
        }
    }
}

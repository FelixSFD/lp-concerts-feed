using System;
using Microsoft.EntityFrameworkCore.Migrations;
using MySql.EntityFrameworkCore.Metadata;

#nullable disable

namespace Database.Tours.Migrations
{
    /// <inheritdoc />
    public partial class AddLiveActivities : Migration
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

            migrationBuilder.CreateTable(
                name: "ConcertLiveStatus",
                columns: table => new
                {
                    ConcertId = table.Column<string>(type: "varchar(63)", maxLength: 63, nullable: false),
                    CurrentSongTitle = table.Column<string>(type: "varchar(127)", maxLength: 127, nullable: true),
                    CurrentSongCount = table.Column<uint>(type: "int unsigned", nullable: true),
                    ExpectedSongCount = table.Column<uint>(type: "int unsigned", nullable: true),
                    Status = table.Column<int>(type: "int", nullable: false),
                    BroadcastChannelId = table.Column<string>(type: "longtext", nullable: true),
                    Revision = table.Column<long>(type: "bigint", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetime", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ConcertLiveStatus", x => x.ConcertId);
                    table.ForeignKey(
                        name: "FK_ConcertLiveStatus_Concert_ConcertId",
                        column: x => x.ConcertId,
                        principalTable: "Concert",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "ConcertLiveStatusEvent",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    ConcertId = table.Column<string>(type: "varchar(63)", maxLength: 63, nullable: false),
                    Revision = table.Column<long>(type: "bigint", nullable: false),
                    CurrentSongTitle = table.Column<string>(type: "varchar(127)", maxLength: 127, nullable: true),
                    CurrentSongCount = table.Column<uint>(type: "int unsigned", nullable: true),
                    ExpectedSongCount = table.Column<uint>(type: "int unsigned", nullable: true),
                    Status = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetime", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ConcertLiveStatusEvent", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ConcertLiveStatusEvent_Concert_ConcertId",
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

            migrationBuilder.CreateIndex(
                name: "IX_ConcertLiveStatusEvent_ConcertId_Revision",
                table: "ConcertLiveStatusEvent",
                columns: new[] { "ConcertId", "Revision" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ConcertLiveBroadcast");

            migrationBuilder.DropTable(
                name: "ConcertLiveStatus");

            migrationBuilder.DropTable(
                name: "ConcertLiveStatusEvent");
        }
    }
}

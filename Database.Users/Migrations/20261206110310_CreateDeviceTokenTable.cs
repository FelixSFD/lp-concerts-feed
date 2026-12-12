using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Database.Users.Migrations
{
    /// <inheritdoc />
    public partial class CreateDeviceTokenTable : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "DeviceToken",
                columns: table => new
                {
                    Id = table.Column<string>(type: "varchar(36)", maxLength: 36, nullable: false),
                    Token = table.Column<byte[]>(type: "varbinary(2048)", maxLength: 512, nullable: false),
                    Platform = table.Column<string>(type: "varchar(16)", maxLength: 16, nullable: false),
                    UserId = table.Column<string>(type: "varchar(63)", maxLength: 63, nullable: true),
                    ReceiveConcertReminders = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    ConcertRemindersStatus = table.Column<int>(type: "int", nullable: false),
                    ReceiveMainStageTimeUpdates = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    MainStageTimeUpdatesStatus = table.Column<int>(type: "int", nullable: false),
                    ReceiveSetlistSongPremiereAlerts = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetime", nullable: false, defaultValueSql: "NOW()"),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetime", nullable: true),
                    LastUsedAt = table.Column<DateTimeOffset>(type: "datetime", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DeviceToken", x => x.Id);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_DeviceToken_Platform_Token",
                table: "DeviceToken",
                columns: new[] { "Platform", "Token" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DeviceToken");
        }
    }
}

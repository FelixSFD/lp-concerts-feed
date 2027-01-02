using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Database.Users.Migrations
{
    /// <inheritdoc />
    public partial class CreateLiveActivityStartTokenTable : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "LiveActivityStartToken",
                columns: table => new
                {
                    Token = table.Column<byte[]>(type: "varbinary(2048)", maxLength: 512, nullable: false),
                    UserId = table.Column<string>(type: "varchar(63)", maxLength: 63, nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetime", nullable: false, defaultValueSql: "NOW()"),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetime", nullable: true),
                    ExpiresAt = table.Column<DateTimeOffset>(type: "datetime", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LiveActivityStartToken", x => x.Token);
                })
                .Annotation("MySQL:Charset", "utf8mb4");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "LiveActivityStartToken");
        }
    }
}

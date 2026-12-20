using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Database.Setlists.Migrations
{
    /// <inheritdoc />
    public partial class AddSetlistGuessingResults : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "SetlistGameResult",
                columns: table => new
                {
                    Id = table.Column<string>(type: "varchar(63)", maxLength: 63, nullable: false),
                    UserId = table.Column<string>(type: "varchar(63)", maxLength: 63, nullable: false),
                    ConcertId = table.Column<string>(type: "varchar(63)", maxLength: 63, nullable: false),
                    TotalScore = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetime", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetime", nullable: true),
                    DeletedAt = table.Column<DateTimeOffset>(type: "datetime", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SetlistGameResult", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SetlistGameResult_SetlistGuess_ConcertId_UserId",
                        columns: x => new { x.ConcertId, x.UserId },
                        principalTable: "SetlistGuess",
                        principalColumns: new[] { "ConcertId", "UserId" },
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "SetlistGameResultDetail",
                columns: table => new
                {
                    ResultId = table.Column<string>(type: "varchar(63)", maxLength: 63, nullable: false),
                    EntryPosition = table.Column<int>(type: "int", nullable: false),
                    Position = table.Column<int>(type: "int", nullable: false),
                    RuleId = table.Column<string>(type: "varchar(63)", maxLength: 63, nullable: false),
                    WasSuccessful = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    Score = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetime", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetime", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SetlistGameResultDetail", x => new { x.ResultId, x.EntryPosition, x.Position });
                    table.ForeignKey(
                        name: "FK_SetlistGameResultDetail_SetlistGameResult_ResultId",
                        column: x => x.ResultId,
                        principalTable: "SetlistGameResult",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_SetlistGameResult_ConcertId_UserId",
                table: "SetlistGameResult",
                columns: new[] { "ConcertId", "UserId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SetlistGameResultDetail");

            migrationBuilder.DropTable(
                name: "SetlistGameResult");
        }
    }
}

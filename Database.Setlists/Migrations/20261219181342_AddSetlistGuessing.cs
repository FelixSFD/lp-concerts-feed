using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Database.Setlists.Migrations
{
    /// <inheritdoc />
    public partial class AddSetlistGuessing : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ConcertEvaluationSetlist",
                columns: table => new
                {
                    ConcertId = table.Column<string>(type: "varchar(63)", maxLength: 63, nullable: false),
                    SetlistId = table.Column<uint>(type: "int unsigned", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ConcertEvaluationSetlist", x => x.ConcertId);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "SetlistGuess",
                columns: table => new
                {
                    ConcertId = table.Column<string>(type: "varchar(63)", maxLength: 63, nullable: false),
                    UserId = table.Column<string>(type: "varchar(63)", maxLength: 63, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetime", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetime", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SetlistGuess", x => new { x.ConcertId, x.UserId });
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "SetlistGuessEntry",
                columns: table => new
                {
                    ConcertId = table.Column<string>(type: "varchar(63)", maxLength: 63, nullable: false),
                    UserId = table.Column<string>(type: "varchar(63)", maxLength: 63, nullable: false),
                    Position = table.Column<uint>(type: "int unsigned", nullable: false),
                    SongId = table.Column<uint>(type: "int unsigned", nullable: true),
                    SongVariantId = table.Column<uint>(type: "int unsigned", nullable: true),
                    SongMashupId = table.Column<uint>(type: "int unsigned", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SetlistGuessEntry", x => new { x.ConcertId, x.UserId, x.Position });
                    table.CheckConstraint("CK_SetlistGuessEntry_OneItem", "((`SongId` IS NOT NULL) + (`SongVariantId` IS NOT NULL) + (`SongMashupId` IS NOT NULL)) = 1");
                    table.ForeignKey(
                        name: "FK_SetlistGuessEntry_SetlistGuess_ConcertId_UserId",
                        columns: x => new { x.ConcertId, x.UserId },
                        principalTable: "SetlistGuess",
                        principalColumns: new[] { "ConcertId", "UserId" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_SetlistGuessEntry_SongMashup_SongMashupId",
                        column: x => x.SongMashupId,
                        principalTable: "SongMashup",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SetlistGuessEntry_SongVariant_SongVariantId",
                        column: x => x.SongVariantId,
                        principalTable: "SongVariant",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SetlistGuessEntry_Song_SongId",
                        column: x => x.SongId,
                        principalTable: "Song",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_Setlist_ConcertId_Id",
                table: "Setlist",
                columns: new[] { "ConcertId", "Id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SetlistGuessEntry_ConcertId_UserId_SongId",
                table: "SetlistGuessEntry",
                columns: new[] { "ConcertId", "UserId", "SongId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SetlistGuessEntry_ConcertId_UserId_SongMashupId",
                table: "SetlistGuessEntry",
                columns: new[] { "ConcertId", "UserId", "SongMashupId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SetlistGuessEntry_ConcertId_UserId_SongVariantId",
                table: "SetlistGuessEntry",
                columns: new[] { "ConcertId", "UserId", "SongVariantId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SetlistGuessEntry_SongId",
                table: "SetlistGuessEntry",
                column: "SongId");

            migrationBuilder.CreateIndex(
                name: "IX_SetlistGuessEntry_SongMashupId",
                table: "SetlistGuessEntry",
                column: "SongMashupId");

            migrationBuilder.CreateIndex(
                name: "IX_SetlistGuessEntry_SongVariantId",
                table: "SetlistGuessEntry",
                column: "SongVariantId");

            // Concert belongs to ToursDbContext; the remaining composite reference uses
            // an index rather than an EF alternate key so setlists can still be moved.
            migrationBuilder.AddForeignKey(
                name: "FK_SetlistGuess_Concert_ConcertId",
                table: "SetlistGuess",
                column: "ConcertId",
                principalTable: "Concert",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
            migrationBuilder.AddForeignKey(
                name: "FK_ConcertEvaluationSetlist_Concert_ConcertId",
                table: "ConcertEvaluationSetlist",
                column: "ConcertId",
                principalTable: "Concert",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
            migrationBuilder.AddForeignKey(
                name: "FK_ConcertEvaluationSetlist_Setlist",
                table: "ConcertEvaluationSetlist",
                columns: new[] { "ConcertId", "SetlistId" },
                principalTable: "Setlist",
                principalColumns: new[] { "ConcertId", "Id" },
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ConcertEvaluationSetlist");

            migrationBuilder.DropTable(
                name: "SetlistGuessEntry");

            migrationBuilder.DropTable(
                name: "SetlistGuess");

            migrationBuilder.DropIndex(
                name: "IX_Setlist_ConcertId_Id",
                table: "Setlist");
        }
    }
}

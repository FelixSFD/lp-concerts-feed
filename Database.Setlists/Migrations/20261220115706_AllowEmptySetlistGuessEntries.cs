using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Database.Setlists.Migrations
{
    /// <inheritdoc />
    public partial class AllowEmptySetlistGuessEntries : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_SetlistGuessEntry_OneItem",
                table: "SetlistGuessEntry");

            migrationBuilder.AddCheckConstraint(
                name: "CK_SetlistGuessEntry_OneItem",
                table: "SetlistGuessEntry",
                sql: "((`SongId` IS NOT NULL) + (`SongVariantId` IS NOT NULL) + (`SongMashupId` IS NOT NULL)) <= 1");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Validate existing rows before removing the permissive constraint.
            migrationBuilder.AddCheckConstraint(
                name: "CK_SetlistGuessEntry_Downgrade",
                table: "SetlistGuessEntry",
                sql: "((`SongId` IS NOT NULL) + (`SongVariantId` IS NOT NULL) + (`SongMashupId` IS NOT NULL)) = 1");

            migrationBuilder.DropCheckConstraint(
                name: "CK_SetlistGuessEntry_OneItem",
                table: "SetlistGuessEntry");

            migrationBuilder.AddCheckConstraint(
                name: "CK_SetlistGuessEntry_OneItem",
                table: "SetlistGuessEntry",
                sql: "((`SongId` IS NOT NULL) + (`SongVariantId` IS NOT NULL) + (`SongMashupId` IS NOT NULL)) = 1");

            migrationBuilder.DropCheckConstraint(
                name: "CK_SetlistGuessEntry_Downgrade",
                table: "SetlistGuessEntry");
        }
    }
}

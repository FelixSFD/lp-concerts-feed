using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Database.Setlists.Migrations
{
    /// <inheritdoc />
    public partial class UseSetlistEvaluationFlag : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsEvaluationSetlist",
                table: "Setlist",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.Sql("""
                UPDATE `Setlist` AS s
                INNER JOIN `ConcertEvaluationSetlist` AS e
                    ON e.`SetlistId` = s.`Id` AND e.`ConcertId` = s.`ConcertId`
                SET s.`IsEvaluationSetlist` = TRUE
                """);

            migrationBuilder.DropTable(
                name: "ConcertEvaluationSetlist");

            migrationBuilder.DropIndex(
                name: "IX_Setlist_ConcertId_Id",
                table: "Setlist");

            migrationBuilder.AddColumn<string>(
                name: "EvaluationConcertId",
                table: "Setlist",
                type: "varchar(63)",
                maxLength: 63,
                nullable: true,
                computedColumnSql: "CASE WHEN `IsEvaluationSetlist` THEN `ConcertId` ELSE NULL END",
                stored: true);

            migrationBuilder.CreateIndex(
                name: "IX_Setlist_EvaluationConcertId",
                table: "Setlist",
                column: "EvaluationConcertId",
                unique: true);

        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_Setlist_ConcertId_Id",
                table: "Setlist",
                columns: new[] { "ConcertId", "Id" },
                unique: true);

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

            migrationBuilder.Sql("""
                INSERT INTO `ConcertEvaluationSetlist` (`ConcertId`, `SetlistId`)
                SELECT `ConcertId`, `Id` FROM `Setlist` WHERE `IsEvaluationSetlist` = TRUE
                """);

            migrationBuilder.DropIndex(
                name: "IX_Setlist_EvaluationConcertId",
                table: "Setlist");

            migrationBuilder.DropColumn(
                name: "EvaluationConcertId",
                table: "Setlist");

            migrationBuilder.DropColumn(
                name: "IsEvaluationSetlist",
                table: "Setlist");
        }
    }
}

using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace GuitarPractice.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Auto_20261205_144019 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.InsertData(
                table: "Subcategories",
                columns: new[] { "Id", "Artist", "CategoryId", "IsArchived", "IsBuiltIn", "MaxSessionMinutes", "MinSessionMinutes", "Name", "Notes", "Pin", "PinnedMinutes", "ReferenceUrl", "SongKey", "SortOrder", "StartBpm", "Status", "TargetBpm", "TuningId" },
                values: new object[,]
                {
                    { 710, null, 7, false, true, 20, 10, "Open chords", "Learn E, A, D, G, C, Em, Am and Dm. Press just behind the fret and check that every string rings.", 0, null, null, null, 10, null, null, null, null },
                    { 711, null, 7, false, true, 15, 5, "Basic strumming", "Down strums on every beat, then down-up 8ths. Keep the arm moving even when you skip a strum.", 0, null, null, null, 11, 60, null, 120, null },
                    { 712, null, 7, false, true, 20, 10, "Power chords", "Root and fifth (plus the octave) on the low strings. Mute the strings you aren't playing.", 0, null, null, null, 12, 60, null, 140, null },
                    { 809, null, 8, false, true, 15, 5, "Reading tab", "Lines are strings (thinnest on top), numbers are frets. Learn the marks for bends, slides, hammer-ons and pull-offs.", 0, null, null, null, 9, null, null, null, null },
                    { 810, null, 8, false, true, 20, 10, "Minor pentatonic (first shape)", "Box 1 of the minor pentatonic, two notes per string, up and down with alternate picking.", 0, null, null, null, 10, 60, null, 120, null }
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "Subcategories",
                keyColumn: "Id",
                keyValue: 710);

            migrationBuilder.DeleteData(
                table: "Subcategories",
                keyColumn: "Id",
                keyValue: 711);

            migrationBuilder.DeleteData(
                table: "Subcategories",
                keyColumn: "Id",
                keyValue: 712);

            migrationBuilder.DeleteData(
                table: "Subcategories",
                keyColumn: "Id",
                keyValue: 809);

            migrationBuilder.DeleteData(
                table: "Subcategories",
                keyColumn: "Id",
                keyValue: 810);
        }
    }
}

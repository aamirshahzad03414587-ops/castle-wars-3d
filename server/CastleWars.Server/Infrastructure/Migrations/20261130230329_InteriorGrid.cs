using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CastleWars.Server.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class InteriorGrid : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "legacy_x",
                table: "city_buildings",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "legacy_y",
                table: "city_buildings",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "rotation",
                table: "city_buildings",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "grid_size",
                table: "cities",
                type: "integer",
                nullable: false,
                defaultValue: 32);

            migrationBuilder.AddColumn<int>(
                name: "grid_version",
                table: "cities",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            // Existing cities keep grid_version 1: CityGrid.Migrate moves their halls into the 128 frame on the next read
            // (keep first, then nearest free plots) and remembers the old tiles in legacy_x/legacy_y for the way back.
            // Road and planter tiles parked by an earlier Down come back.
            migrationBuilder.Sql(@"
DO $$
BEGIN
  IF to_regclass('m10c_tile_backup') IS NOT NULL THEN
    INSERT INTO city_buildings (id, city_id, kind, level, x, y, finishes_at, rotation, legacy_x, legacy_y)
      SELECT id, city_id, kind, level, x, y, finishes_at, rotation, legacy_x, legacy_y FROM m10c_tile_backup
      ON CONFLICT (id) DO NOTHING;
    DROP TABLE m10c_tile_backup;
  END IF;
END $$;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Nothing is deleted: road and planter tiles (unknown to the old build) are parked in m10c_tile_backup, and
            // migrated halls go back to their 24-grid tiles (halls placed since are scaled back into the 24 grid).
            migrationBuilder.Sql(@"
CREATE TABLE IF NOT EXISTS m10c_tile_backup AS SELECT id, city_id, kind, level, x, y, finishes_at, rotation, legacy_x, legacy_y FROM city_buildings WHERE false;
INSERT INTO m10c_tile_backup SELECT id, city_id, kind, level, x, y, finishes_at, rotation, legacy_x, legacy_y FROM city_buildings WHERE kind IN ('Road', 'Decoration');
DELETE FROM city_buildings WHERE kind IN ('Road', 'Decoration');
UPDATE city_buildings b SET
  x = COALESCE(b.legacy_x, GREATEST(0, LEAST(23, ROUND((b.x - 48) * 0.75)::int))),
  y = COALESCE(b.legacy_y, GREATEST(0, LEAST(23, ROUND((b.y - 48) * 0.75)::int)))
FROM cities c WHERE c.id = b.city_id AND c.grid_version >= 2;");

            migrationBuilder.DropColumn(
                name: "legacy_x",
                table: "city_buildings");

            migrationBuilder.DropColumn(
                name: "legacy_y",
                table: "city_buildings");

            migrationBuilder.DropColumn(
                name: "rotation",
                table: "city_buildings");

            migrationBuilder.DropColumn(
                name: "grid_size",
                table: "cities");

            migrationBuilder.DropColumn(
                name: "grid_version",
                table: "cities");
        }
    }
}

using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CastleWars.Server.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class WaterPopulation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_city_buildings_city_id_kind",
                table: "city_buildings");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "starved_since",
                table: "cities",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_city_buildings_city_id_kind",
                table: "city_buildings",
                columns: new[] { "city_id", "kind" });

            // t101u: live cities start with a little water so nobody is thirsty the moment the update lands.
            // Nothing existing is changed or removed; amounts of the other materials are untouched.
            migrationBuilder.Sql("INSERT INTO city_resources (city_id, resource, amount) SELECT c.id, 'water', 300 FROM cities c WHERE NOT EXISTS (SELECT 1 FROM city_resources r WHERE r.city_id = c.id AND r.resource = 'water');");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Rolling back to the four-material build: water rows go (the old build cannot read them) and, because the
            // old unique (city, kind) index returns, only the highest-level house and well of each city are kept.
            migrationBuilder.Sql("DELETE FROM city_resources WHERE resource = 'water';");
            migrationBuilder.Sql("DELETE FROM city_buildings b USING city_buildings o WHERE b.city_id = o.city_id AND b.kind = o.kind AND (b.level < o.level OR (b.level = o.level AND b.id > o.id));");

            migrationBuilder.DropIndex(
                name: "ix_city_buildings_city_id_kind",
                table: "city_buildings");

            migrationBuilder.DropColumn(
                name: "starved_since",
                table: "cities");

            migrationBuilder.CreateIndex(
                name: "ix_city_buildings_city_id_kind",
                table: "city_buildings",
                columns: new[] { "city_id", "kind" },
                unique: true);
        }
    }
}

using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CastleWars.Server.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class Military : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "battle_reports",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    march_id = table.Column<Guid>(type: "uuid", nullable: false),
                    city_id = table.Column<Guid>(type: "uuid", nullable: false),
                    payload_json = table.Column<string>(type: "text", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_battle_reports", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "commanders",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    title = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    role = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    rarity = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    attack = table.Column<int>(type: "integer", nullable: false),
                    defense = table.Column<int>(type: "integer", nullable: false),
                    health = table.Column<int>(type: "integer", nullable: false),
                    army_boost = table.Column<int>(type: "integer", nullable: false),
                    power = table.Column<int>(type: "integer", nullable: false),
                    ability_name = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    ability_type = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    ability_damage = table.Column<int>(type: "integer", nullable: false),
                    ability_cooldown = table.Column<int>(type: "integer", nullable: false),
                    ability_bonus = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_commanders", x => x.id);
                    table.ForeignKey(
                        name: "fk_commanders_accounts_account_id",
                        column: x => x.account_id,
                        principalTable: "accounts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "marches",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    city_id = table.Column<Guid>(type: "uuid", nullable: false),
                    npc_id = table.Column<Guid>(type: "uuid", nullable: false),
                    departs_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    arrives_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    troops_json = table.Column<string>(type: "text", nullable: false),
                    commander_id = table.Column<Guid>(type: "uuid", nullable: true),
                    status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_marches", x => x.id);
                    table.ForeignKey(
                        name: "fk_marches_cities_city_id",
                        column: x => x.city_id,
                        principalTable: "cities",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "npc_targets",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    city_id = table.Column<Guid>(type: "uuid", nullable: false),
                    camp_id = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    name = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    x = table.Column<int>(type: "integer", nullable: false),
                    y = table.Column<int>(type: "integer", nullable: false),
                    terrain = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    level = table.Column<int>(type: "integer", nullable: false),
                    troops_json = table.Column<string>(type: "text", nullable: false),
                    defeated = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_npc_targets", x => x.id);
                    table.ForeignKey(
                        name: "fk_npc_targets_cities_city_id",
                        column: x => x.city_id,
                        principalTable: "cities",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "training_orders",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    city_id = table.Column<Guid>(type: "uuid", nullable: false),
                    unit_id = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    tier = table.Column<int>(type: "integer", nullable: false),
                    count = table.Column<int>(type: "integer", nullable: false),
                    hall = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    finishes_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_training_orders", x => x.id);
                    table.ForeignKey(
                        name: "fk_training_orders_cities_city_id",
                        column: x => x.city_id,
                        principalTable: "cities",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "troops",
                columns: table => new
                {
                    city_id = table.Column<Guid>(type: "uuid", nullable: false),
                    unit_id = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    tier = table.Column<int>(type: "integer", nullable: false),
                    count = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_troops", x => new { x.city_id, x.unit_id, x.tier });
                    table.ForeignKey(
                        name: "fk_troops_cities_city_id",
                        column: x => x.city_id,
                        principalTable: "cities",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_battle_reports_march_id",
                table: "battle_reports",
                column: "march_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_commanders_account_id",
                table: "commanders",
                column: "account_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_marches_city_id",
                table: "marches",
                column: "city_id",
                unique: true,
                filter: "status = 'marching'");

            migrationBuilder.CreateIndex(
                name: "ix_npc_targets_city_id_camp_id",
                table: "npc_targets",
                columns: new[] { "city_id", "camp_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_training_orders_city_id",
                table: "training_orders",
                column: "city_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "battle_reports");

            migrationBuilder.DropTable(
                name: "commanders");

            migrationBuilder.DropTable(
                name: "marches");

            migrationBuilder.DropTable(
                name: "npc_targets");

            migrationBuilder.DropTable(
                name: "training_orders");

            migrationBuilder.DropTable(
                name: "troops");
        }
    }
}

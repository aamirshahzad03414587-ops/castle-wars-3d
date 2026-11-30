using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CastleWars.Server.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class StateWorlds : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "state_worlds",
                columns: table => new
                {
                    state_id = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    json = table.Column<string>(type: "jsonb", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_state_worlds", x => x.state_id);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "state_worlds");
        }
    }
}

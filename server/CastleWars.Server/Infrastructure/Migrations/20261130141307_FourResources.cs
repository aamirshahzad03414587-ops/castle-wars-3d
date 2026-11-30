using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CastleWars.Server.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class FourResources : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // t68u: the upgrade materials are food, lumber, stone and ore. Rename the stored keys in place;
            // amounts are untouched. Ledger history keeps its original keys (it is an audit trail).
            migrationBuilder.Sql("UPDATE city_resources SET resource = 'lumber' WHERE resource = 'wood';");
            migrationBuilder.Sql("UPDATE city_resources SET resource = 'ore' WHERE resource = 'iron';");

        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("UPDATE city_resources SET resource = 'wood' WHERE resource = 'lumber';");
            migrationBuilder.Sql("UPDATE city_resources SET resource = 'iron' WHERE resource = 'ore';");

        }
    }
}

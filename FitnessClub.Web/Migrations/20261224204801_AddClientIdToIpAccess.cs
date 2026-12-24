using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FitnessClub.Web.Migrations
{
    /// <inheritdoc />
    public partial class AddClientIdToIpAccess : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "ClientId",
                table: "IpAccesses",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_IpAccesses_ClientId",
                table: "IpAccesses",
                column: "ClientId");

            migrationBuilder.AddForeignKey(
                name: "FK_IpAccesses_Clients_ClientId",
                table: "IpAccesses",
                column: "ClientId",
                principalTable: "Clients",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_IpAccesses_Clients_ClientId",
                table: "IpAccesses");

            migrationBuilder.DropIndex(
                name: "IX_IpAccesses_ClientId",
                table: "IpAccesses");

            migrationBuilder.DropColumn(
                name: "ClientId",
                table: "IpAccesses");
        }
    }
}

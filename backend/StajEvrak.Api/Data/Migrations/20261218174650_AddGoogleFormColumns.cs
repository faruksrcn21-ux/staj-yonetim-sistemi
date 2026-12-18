using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StajEvrak.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddGoogleFormColumns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "google_form_url",
                table: "users",
                type: "TEXT",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "google_form_error",
                table: "documents",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "google_form_status",
                table: "documents",
                type: "TEXT",
                maxLength: 20,
                nullable: false,
                defaultValue: "yok");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "google_form_url",
                table: "users");

            migrationBuilder.DropColumn(
                name: "google_form_error",
                table: "documents");

            migrationBuilder.DropColumn(
                name: "google_form_status",
                table: "documents");
        }
    }
}

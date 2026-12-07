using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VittaNexo.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddAvailableSlots : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AvailableSlots",
                schema: "vittanexo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    DayOfWeek = table.Column<int>(type: "integer", nullable: false),
                    StartTime = table.Column<TimeSpan>(type: "interval", nullable: false),
                    EndTime = table.Column<TimeSpan>(type: "interval", nullable: false),
                    Capacity = table.Column<int>(type: "integer", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AvailableSlots", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "SettingParameters",
                schema: "vittanexo",
                columns: table => new
                {
                    Key = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Value = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SettingParameters", x => x.Key);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AvailableSlots_DayOfWeek_StartTime",
                schema: "vittanexo",
                table: "AvailableSlots",
                columns: new[] { "DayOfWeek", "StartTime" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AvailableSlots",
                schema: "vittanexo");

            migrationBuilder.DropTable(
                name: "SettingParameters",
                schema: "vittanexo");
        }
    }
}

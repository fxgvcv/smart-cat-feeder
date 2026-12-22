using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Feeder.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddDeviceStatuses : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "DeviceStatuses",
                columns: table => new
                {
                    DeviceId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    LastSeenAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    IsLastWill = table.Column<bool>(type: "bit", nullable: false),
                    Firmware = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                    UptimeSeconds = table.Column<int>(type: "int", nullable: true),
                    Rssi = table.Column<int>(type: "int", nullable: true),
                    CalibrationFactor = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    LastTareAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    TimeSynced = table.Column<bool>(type: "bit", nullable: true),
                    DeviceTimestamp = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DeviceStatuses", x => x.DeviceId);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DeviceStatuses");
        }
    }
}

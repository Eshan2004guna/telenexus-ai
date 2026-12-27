using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TeleNexus.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddNetworkMonitoringFoundation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "network_nodes",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Key = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    Region = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Latitude = table.Column<decimal>(type: "numeric(9,6)", precision: 9, scale: 6, nullable: false),
                    Longitude = table.Column<decimal>(type: "numeric(9,6)", precision: 9, scale: 6, nullable: false),
                    Technology = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    HealthState = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    IsSimulated = table.Column<bool>(type: "boolean", nullable: false),
                    TowerId = table.Column<Guid>(type: "uuid", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    LastSeenAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_network_nodes", x => x.Id);
                    table.ForeignKey(
                        name: "FK_network_nodes_cell_towers_TowerId",
                        column: x => x.TowerId,
                        principalTable: "cell_towers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "tower_telemetry",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TowerId = table.Column<Guid>(type: "uuid", nullable: false),
                    TimestampUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    LatencyMs = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    PacketLossPercent = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    DownloadMbps = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    UploadMbps = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    RsrpDbm = table.Column<decimal>(type: "numeric(6,2)", precision: 6, scale: 2, nullable: false),
                    RsrqDb = table.Column<decimal>(type: "numeric(6,2)", precision: 6, scale: 2, nullable: false),
                    SinrDb = table.Column<decimal>(type: "numeric(6,2)", precision: 6, scale: 2, nullable: false),
                    NetworkUtilizationPercent = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    ConnectedDeviceCount = table.Column<int>(type: "integer", nullable: false),
                    AvailabilityPercent = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    HealthState = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    IsSimulated = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tower_telemetry", x => x.Id);
                    table.ForeignKey(
                        name: "FK_tower_telemetry_cell_towers_TowerId",
                        column: x => x.TowerId,
                        principalTable: "cell_towers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "network_links",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Key = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    Name = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    SourceNodeId = table.Column<Guid>(type: "uuid", nullable: false),
                    TargetNodeId = table.Column<Guid>(type: "uuid", nullable: false),
                    CapacityMbps = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    UtilizationPercent = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    HealthState = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    IsSimulated = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_network_links", x => x.Id);
                    table.ForeignKey(
                        name: "FK_network_links_network_nodes_SourceNodeId",
                        column: x => x.SourceNodeId,
                        principalTable: "network_nodes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_network_links_network_nodes_TargetNodeId",
                        column: x => x.TargetNodeId,
                        principalTable: "network_nodes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_network_links_Key",
                table: "network_links",
                column: "Key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_network_links_SourceNodeId",
                table: "network_links",
                column: "SourceNodeId");

            migrationBuilder.CreateIndex(
                name: "IX_network_links_TargetNodeId",
                table: "network_links",
                column: "TargetNodeId");

            migrationBuilder.CreateIndex(
                name: "IX_network_nodes_Key",
                table: "network_nodes",
                column: "Key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_network_nodes_TowerId",
                table: "network_nodes",
                column: "TowerId");

            migrationBuilder.CreateIndex(
                name: "IX_tower_telemetry_TowerId_TimestampUtc",
                table: "tower_telemetry",
                columns: new[] { "TowerId", "TimestampUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "network_links");

            migrationBuilder.DropTable(
                name: "tower_telemetry");

            migrationBuilder.DropTable(
                name: "network_nodes");
        }
    }
}

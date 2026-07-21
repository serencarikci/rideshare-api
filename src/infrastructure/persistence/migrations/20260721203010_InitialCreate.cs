using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RideShare.Infrastructure.Persistence.Migrations;

public partial class InitialCreate : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "cities",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false),
                Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                GridX = table.Column<int>(type: "integer", nullable: false),
                GridY = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_cities", x => x.Id);
                table.CheckConstraint("CK_cities_grid", "\"GridX\" >= 0 AND \"GridX\" <= 19 AND \"GridY\" >= 0 AND \"GridY\" <= 9");
            });

        migrationBuilder.CreateTable(
            name: "users",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                FirstName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                LastName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                Email = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                PasswordHash = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: false),
                CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_users", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "trips",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                DriverId = table.Column<Guid>(type: "uuid", nullable: false),
                OriginCityId = table.Column<int>(type: "integer", nullable: false),
                DestinationCityId = table.Column<int>(type: "integer", nullable: false),
                DepartureAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                Description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                SeatCapacity = table.Column<int>(type: "integer", nullable: false),
                AvailableSeatCount = table.Column<int>(type: "integer", nullable: false),
                Status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_trips", x => x.Id);
                table.CheckConstraint("CK_trips_cities", "\"OriginCityId\" <> \"DestinationCityId\"");
                table.CheckConstraint("CK_trips_seats", "\"SeatCapacity\" > 0 AND \"AvailableSeatCount\" >= 0 AND \"AvailableSeatCount\" <= \"SeatCapacity\"");
                table.ForeignKey(
                    name: "FK_trips_cities_DestinationCityId",
                    column: x => x.DestinationCityId,
                    principalTable: "cities",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_trips_cities_OriginCityId",
                    column: x => x.OriginCityId,
                    principalTable: "cities",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_trips_users_DriverId",
                    column: x => x.DriverId,
                    principalTable: "users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "trip_participations",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                TripId = table.Column<Guid>(type: "uuid", nullable: false),
                PassengerId = table.Column<Guid>(type: "uuid", nullable: false),
                RequestedSeatCount = table.Column<int>(type: "integer", nullable: false),
                Status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_trip_participations", x => x.Id);
                table.CheckConstraint("CK_participations_seats", "\"RequestedSeatCount\" > 0");
                table.ForeignKey(
                    name: "FK_trip_participations_trips_TripId",
                    column: x => x.TripId,
                    principalTable: "trips",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_trip_participations_users_PassengerId",
                    column: x => x.PassengerId,
                    principalTable: "users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "trip_route_cities",
            columns: table => new
            {
                TripId = table.Column<Guid>(type: "uuid", nullable: false),
                CityId = table.Column<int>(type: "integer", nullable: false),
                Sequence = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_trip_route_cities", x => new { x.TripId, x.CityId, x.Sequence });
                table.ForeignKey(
                    name: "FK_trip_route_cities_cities_CityId",
                    column: x => x.CityId,
                    principalTable: "cities",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_trip_route_cities_trips_TripId",
                    column: x => x.TripId,
                    principalTable: "trips",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_cities_GridX_GridY",
            table: "cities",
            columns: new[] { "GridX", "GridY" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_trip_participations_PassengerId",
            table: "trip_participations",
            column: "PassengerId");

        migrationBuilder.CreateIndex(
            name: "IX_trip_participations_TripId",
            table: "trip_participations",
            column: "TripId");

        migrationBuilder.CreateIndex(
            name: "IX_trip_participations_TripId_PassengerId",
            table: "trip_participations",
            columns: new[] { "TripId", "PassengerId" },
            unique: true,
            filter: "\"Status\" IN ('Pending', 'Accepted')");

        migrationBuilder.CreateIndex(
            name: "IX_trip_participations_TripId_PassengerId_Status",
            table: "trip_participations",
            columns: new[] { "TripId", "PassengerId", "Status" });

        migrationBuilder.CreateIndex(
            name: "IX_trip_route_cities_CityId_Sequence",
            table: "trip_route_cities",
            columns: new[] { "CityId", "Sequence" });

        migrationBuilder.CreateIndex(
            name: "IX_trip_route_cities_TripId_Sequence",
            table: "trip_route_cities",
            columns: new[] { "TripId", "Sequence" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_trips_DepartureAtUtc",
            table: "trips",
            column: "DepartureAtUtc");

        migrationBuilder.CreateIndex(
            name: "IX_trips_DestinationCityId",
            table: "trips",
            column: "DestinationCityId");

        migrationBuilder.CreateIndex(
            name: "IX_trips_DriverId",
            table: "trips",
            column: "DriverId");

        migrationBuilder.CreateIndex(
            name: "IX_trips_OriginCityId_DestinationCityId",
            table: "trips",
            columns: new[] { "OriginCityId", "DestinationCityId" });

        migrationBuilder.CreateIndex(
            name: "IX_trips_Status",
            table: "trips",
            column: "Status");

        migrationBuilder.CreateIndex(
            name: "IX_users_Email",
            table: "users",
            column: "Email",
            unique: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "trip_participations");

        migrationBuilder.DropTable(
            name: "trip_route_cities");

        migrationBuilder.DropTable(
            name: "trips");

        migrationBuilder.DropTable(
            name: "cities");

        migrationBuilder.DropTable(
            name: "users");
    }
}

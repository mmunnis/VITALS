using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Vitals.Data.SqlServer.Migrations
{
    /// <inheritdoc />
    public partial class Dashboard : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_AuditEvents_UserId",
                table: "AuditEvents");

            migrationBuilder.CreateTable(
                name: "MissingFields",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RecordId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SystemId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FieldKey = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Label = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Position = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MissingFields", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MissingFields_Records_RecordId",
                        column: x => x.RecordId,
                        principalTable: "Records",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MissingFields_Records_SystemId",
                        column: x => x.SystemId,
                        principalTable: "Records",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RecordContacts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RecordId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SystemId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Role = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Email = table.Column<string>(type: "nvarchar(320)", maxLength: 320, nullable: true),
                    Position = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RecordContacts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RecordContacts_Records_RecordId",
                        column: x => x.RecordId,
                        principalTable: "Records",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RecordContacts_Records_SystemId",
                        column: x => x.SystemId,
                        principalTable: "Records",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AuditEvents_UserId_RecordId_At_Action",
                table: "AuditEvents",
                columns: new[] { "UserId", "RecordId", "At", "Action" });

            migrationBuilder.CreateIndex(
                name: "IX_MissingFields_RecordId",
                table: "MissingFields",
                column: "RecordId");

            migrationBuilder.CreateIndex(
                name: "IX_MissingFields_SystemId",
                table: "MissingFields",
                column: "SystemId");

            migrationBuilder.CreateIndex(
                name: "IX_RecordContacts_Email",
                table: "RecordContacts",
                column: "Email");

            migrationBuilder.CreateIndex(
                name: "IX_RecordContacts_RecordId",
                table: "RecordContacts",
                column: "RecordId");

            migrationBuilder.CreateIndex(
                name: "IX_RecordContacts_SystemId",
                table: "RecordContacts",
                column: "SystemId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "MissingFields");

            migrationBuilder.DropTable(
                name: "RecordContacts");

            migrationBuilder.DropIndex(
                name: "IX_AuditEvents_UserId_RecordId_At_Action",
                table: "AuditEvents");

            migrationBuilder.CreateIndex(
                name: "IX_AuditEvents_UserId",
                table: "AuditEvents",
                column: "UserId");
        }
    }
}

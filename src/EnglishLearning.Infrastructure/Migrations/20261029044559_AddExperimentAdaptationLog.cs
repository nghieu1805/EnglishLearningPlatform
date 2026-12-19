using System;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EnglishLearning.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddExperimentAdaptationLog : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ExperimentAdaptationLogs",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    ExperimentSessionId = table.Column<int>(type: "int", nullable: false),
                    BeforeLayoutJson = table.Column<string>(type: "json", nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    ProposedLayoutJson = table.Column<string>(type: "json", nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    AfterLayoutJson = table.Column<string>(type: "json", nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    ConfirmationRequired = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    UserAccepted = table.Column<bool>(type: "tinyint(1)", nullable: true),
                    AdaptationApplied = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    SubmitMoved = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    RecordedAtUtc = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExperimentAdaptationLogs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ExperimentAdaptationLogs_ExperimentSessions_ExperimentSessio~",
                        column: x => x.ExperimentSessionId,
                        principalTable: "ExperimentSessions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_ExperimentAdaptationLogs_ExperimentSessionId",
                table: "ExperimentAdaptationLogs",
                column: "ExperimentSessionId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ExperimentAdaptationLogs");
        }
    }
}

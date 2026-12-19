using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EnglishLearning.Infrastructure.Migrations;

public partial class ExpandExperimentSurvey : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(name: "Q2Rating", table: "ExperimentSurveys", type: "int", nullable: true);
        migrationBuilder.AddColumn<int>(name: "Q3Rating", table: "ExperimentSurveys", type: "int", nullable: true);
        migrationBuilder.AddColumn<int>(name: "Mc1Answer", table: "ExperimentSurveys", type: "int", nullable: true);
        migrationBuilder.AddColumn<int>(name: "Mc2Answer", table: "ExperimentSurveys", type: "int", nullable: true);
        for (var i = 5; i <= 15; i++)
        {
            migrationBuilder.AddColumn<int>(name: $"Q{i}Rating", table: "ExperimentSurveys", type: "int", nullable: true);
        }
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        for (var i = 5; i <= 15; i++)
        {
            migrationBuilder.DropColumn(name: $"Q{i}Rating", table: "ExperimentSurveys");
        }
        migrationBuilder.DropColumn(name: "Q3Rating", table: "ExperimentSurveys");
        migrationBuilder.DropColumn(name: "Q2Rating", table: "ExperimentSurveys");
        migrationBuilder.DropColumn(name: "Mc2Answer", table: "ExperimentSurveys");
        migrationBuilder.DropColumn(name: "Mc1Answer", table: "ExperimentSurveys");
    }
}

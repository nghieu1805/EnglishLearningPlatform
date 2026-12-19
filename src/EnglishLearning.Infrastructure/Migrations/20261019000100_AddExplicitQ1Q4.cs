using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EnglishLearning.Infrastructure.Migrations;

public partial class AddExplicitQ1Q4 : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(name: "Q1Rating", table: "ExperimentSurveys", type: "int", nullable: true);
        migrationBuilder.AddColumn<int>(name: "Q4Rating", table: "ExperimentSurveys", type: "int", nullable: true);

        migrationBuilder.Sql("UPDATE `ExperimentSurveys` SET `Q1Rating` = `PredictabilityRating`, `Q4Rating` = `OverallSatisfactionRating`;");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(name: "Q4Rating", table: "ExperimentSurveys");
        migrationBuilder.DropColumn(name: "Q1Rating", table: "ExperimentSurveys");
    }
}

using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EnglishLearning.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddExperimentElapsedMetrics : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "AllQuestionsAnsweredElapsedMilliseconds",
                table: "ExperimentTasks",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "SubmitStartedElapsedMilliseconds",
                table: "ExperimentTasks",
                type: "bigint",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AllQuestionsAnsweredElapsedMilliseconds",
                table: "ExperimentTasks");

            migrationBuilder.DropColumn(
                name: "SubmitStartedElapsedMilliseconds",
                table: "ExperimentTasks");
        }
    }
}

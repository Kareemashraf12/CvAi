using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CvAi.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddOptimizationRuns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "OptimizationRuns",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    SourceFileName = table.Column<string>(type: "nvarchar(260)", maxLength: 260, nullable: false),
                    SourceFormat = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    OptimizedKey = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: true),
                    OutputFormat = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                    Score = table.Column<double>(type: "float", nullable: true),
                    OptimizationSummary = table.Column<string>(type: "nvarchar(max)", maxLength: 8000, nullable: true),
                    CritiqueHistory = table.Column<string>(type: "nvarchar(max)", maxLength: 10000, nullable: true),
                    ErrorMessage = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CompletedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OptimizationRuns", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "OptimizationRunJobs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RunId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    JobDescription = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    InputKey = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: false),
                    OutputKey = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OptimizationRunJobs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OptimizationRunJobs_OptimizationRuns_RunId",
                        column: x => x.RunId,
                        principalTable: "OptimizationRuns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_OptimizationRunJobs_RunId",
                table: "OptimizationRunJobs",
                column: "RunId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_OptimizationRuns_Status",
                table: "OptimizationRuns",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_OptimizationRuns_UserId_CreatedAtUtc",
                table: "OptimizationRuns",
                columns: new[] { "UserId", "CreatedAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "OptimizationRunJobs");

            migrationBuilder.DropTable(
                name: "OptimizationRuns");
        }
    }
}

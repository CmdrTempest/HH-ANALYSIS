using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace hh_analysis.Migrations
{
    /// <inheritdoc />
    public partial class AddCrawlerEntities : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "crawler_state",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    LastPage = table.Column<int>(type: "integer", nullable: false),
                    LastVacancyIndex = table.Column<int>(type: "integer", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_crawler_state", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "descriptions",
                columns: table => new
                {
                    DescriptionId = table.Column<Guid>(type: "uuid", nullable: false),
                    Content = table.Column<string>(type: "text", nullable: true),
                    CleanContent = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_descriptions", x => x.DescriptionId);
                });

            migrationBuilder.CreateTable(
                name: "weather_readings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    TemperatureC = table.Column<int>(type: "integer", nullable: false),
                    Summary = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_weather_readings", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "job_offers",
                columns: table => new
                {
                    JobOfferId = table.Column<Guid>(type: "uuid", nullable: false),
                    HhId = table.Column<string>(type: "text", nullable: true),
                    Title = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    Url = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    DescriptionId = table.Column<Guid>(type: "uuid", nullable: true),
                    PublishedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ParsedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ClusterGroup = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_job_offers", x => x.JobOfferId);
                    table.ForeignKey(
                        name: "FK_job_offers_descriptions_DescriptionId",
                        column: x => x.DescriptionId,
                        principalTable: "descriptions",
                        principalColumn: "DescriptionId",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "api_data",
                columns: table => new
                {
                    DataId = table.Column<Guid>(type: "uuid", nullable: false),
                    JobOfferId = table.Column<Guid>(type: "uuid", nullable: true),
                    EmployerName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    EmployerId = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    AreaName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    SalaryFrom = table.Column<int>(type: "integer", nullable: true),
                    SalaryTo = table.Column<int>(type: "integer", nullable: true),
                    SalaryCurrency = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                    Experience = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    Employment = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    Schedule = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_api_data", x => x.DataId);
                    table.ForeignKey(
                        name: "FK_api_data_job_offers_JobOfferId",
                        column: x => x.JobOfferId,
                        principalTable: "job_offers",
                        principalColumn: "JobOfferId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "skills",
                columns: table => new
                {
                    SkillRecordId = table.Column<Guid>(type: "uuid", nullable: false),
                    JobOfferId = table.Column<Guid>(type: "uuid", nullable: true),
                    KeySkills = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_skills", x => x.SkillRecordId);
                    table.ForeignKey(
                        name: "FK_skills_job_offers_JobOfferId",
                        column: x => x.JobOfferId,
                        principalTable: "job_offers",
                        principalColumn: "JobOfferId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_api_data_JobOfferId",
                table: "api_data",
                column: "JobOfferId");

            migrationBuilder.CreateIndex(
                name: "IX_job_offers_DescriptionId",
                table: "job_offers",
                column: "DescriptionId");

            migrationBuilder.CreateIndex(
                name: "IX_job_offers_HhId",
                table: "job_offers",
                column: "HhId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_skills_JobOfferId",
                table: "skills",
                column: "JobOfferId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "api_data");

            migrationBuilder.DropTable(
                name: "crawler_state");

            migrationBuilder.DropTable(
                name: "skills");

            migrationBuilder.DropTable(
                name: "weather_readings");

            migrationBuilder.DropTable(
                name: "job_offers");

            migrationBuilder.DropTable(
                name: "descriptions");
        }
    }
}

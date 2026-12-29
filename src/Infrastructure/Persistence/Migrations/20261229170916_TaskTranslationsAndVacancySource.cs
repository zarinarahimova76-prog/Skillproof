using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SkillProof.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class TaskTranslationsAndVacancySource : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "EmployerName",
                table: "vacancies",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SourceName",
                table: "vacancies",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SourceUrl",
                table: "vacancies",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "task_translations",
                columns: table => new
                {
                    TaskId = table.Column<Guid>(type: "uuid", nullable: false),
                    Language = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: false),
                    Title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "character varying(8000)", maxLength: 8000, nullable: false),
                    Instructions = table.Column<string>(type: "character varying(8000)", maxLength: 8000, nullable: true),
                    Criteria = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_task_translations", x => new { x.TaskId, x.Language });
                    table.ForeignKey(
                        name: "FK_task_translations_practical_tasks_TaskId",
                        column: x => x.TaskId,
                        principalTable: "practical_tasks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "task_translations");

            migrationBuilder.DropColumn(
                name: "EmployerName",
                table: "vacancies");

            migrationBuilder.DropColumn(
                name: "SourceName",
                table: "vacancies");

            migrationBuilder.DropColumn(
                name: "SourceUrl",
                table: "vacancies");
        }
    }
}

using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Aurum.App.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddExplanationResults : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "Status",
                table: "explanations",
                type: "character varying(24)",
                maxLength: 24,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(16)",
                oldMaxLength: 16);

            migrationBuilder.AddColumn<int>(
                name: "Attempts",
                table: "explanations",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "CheckAnswerJson",
                table: "explanations",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CheckPrompt",
                table: "explanations",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CheckPromptVersion",
                table: "explanations",
                type: "character varying(16)",
                maxLength: 16,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "CheckScore",
                table: "explanations",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Confidence",
                table: "explanations",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ContextWindow",
                table: "explanations",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ExplainPromptVersion",
                table: "explanations",
                type: "character varying(16)",
                maxLength: 16,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "FinishedAt",
                table: "explanations",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Model",
                table: "explanations",
                type: "character varying(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ModelDigest",
                table: "explanations",
                type: "character varying(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "OllamaVersion",
                table: "explanations",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Reason",
                table: "explanations",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Seed",
                table: "explanations",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Summary",
                table: "explanations",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "Temperature",
                table: "explanations",
                type: "double precision",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "WriteAnswerJson",
                table: "explanations",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "WritePrompt",
                table: "explanations",
                type: "text",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "explanation_factors",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ExplanationId = table.Column<long>(type: "bigint", nullable: false),
                    Cause = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Confidence = table.Column<int>(type: "integer", nullable: false),
                    IsMain = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_explanation_factors", x => x.Id);
                    table.ForeignKey(
                        name: "FK_explanation_factors_explanations_ExplanationId",
                        column: x => x.ExplanationId,
                        principalTable: "explanations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "explanation_sources",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ExplanationId = table.Column<long>(type: "bigint", nullable: false),
                    NewsArticleId = table.Column<long>(type: "bigint", nullable: false),
                    Position = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_explanation_sources", x => x.Id);
                    table.ForeignKey(
                        name: "FK_explanation_sources_explanations_ExplanationId",
                        column: x => x.ExplanationId,
                        principalTable: "explanations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_explanation_sources_news_articles_NewsArticleId",
                        column: x => x.NewsArticleId,
                        principalTable: "news_articles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_explanation_factors_ExplanationId_Cause",
                table: "explanation_factors",
                columns: new[] { "ExplanationId", "Cause" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_explanation_factors_ExplanationId_IsMain",
                table: "explanation_factors",
                column: "ExplanationId",
                unique: true,
                filter: "\"IsMain\"");

            migrationBuilder.CreateIndex(
                name: "IX_explanation_sources_ExplanationId_NewsArticleId",
                table: "explanation_sources",
                columns: new[] { "ExplanationId", "NewsArticleId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_explanation_sources_NewsArticleId",
                table: "explanation_sources",
                column: "NewsArticleId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "explanation_factors");

            migrationBuilder.DropTable(
                name: "explanation_sources");

            migrationBuilder.DropColumn(
                name: "Attempts",
                table: "explanations");

            migrationBuilder.DropColumn(
                name: "CheckAnswerJson",
                table: "explanations");

            migrationBuilder.DropColumn(
                name: "CheckPrompt",
                table: "explanations");

            migrationBuilder.DropColumn(
                name: "CheckPromptVersion",
                table: "explanations");

            migrationBuilder.DropColumn(
                name: "CheckScore",
                table: "explanations");

            migrationBuilder.DropColumn(
                name: "Confidence",
                table: "explanations");

            migrationBuilder.DropColumn(
                name: "ContextWindow",
                table: "explanations");

            migrationBuilder.DropColumn(
                name: "ExplainPromptVersion",
                table: "explanations");

            migrationBuilder.DropColumn(
                name: "FinishedAt",
                table: "explanations");

            migrationBuilder.DropColumn(
                name: "Model",
                table: "explanations");

            migrationBuilder.DropColumn(
                name: "ModelDigest",
                table: "explanations");

            migrationBuilder.DropColumn(
                name: "OllamaVersion",
                table: "explanations");

            migrationBuilder.DropColumn(
                name: "Reason",
                table: "explanations");

            migrationBuilder.DropColumn(
                name: "Seed",
                table: "explanations");

            migrationBuilder.DropColumn(
                name: "Summary",
                table: "explanations");

            migrationBuilder.DropColumn(
                name: "Temperature",
                table: "explanations");

            migrationBuilder.DropColumn(
                name: "WriteAnswerJson",
                table: "explanations");

            migrationBuilder.DropColumn(
                name: "WritePrompt",
                table: "explanations");

            migrationBuilder.AlterColumn<string>(
                name: "Status",
                table: "explanations",
                type: "character varying(16)",
                maxLength: 16,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(24)",
                oldMaxLength: 24);
        }
    }
}

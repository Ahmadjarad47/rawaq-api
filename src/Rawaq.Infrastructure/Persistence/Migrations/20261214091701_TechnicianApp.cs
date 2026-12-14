using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Rawaq.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class TechnicianApp : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "field_notes",
                schema: "operations",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    job_id = table.Column<Guid>(type: "uuid", nullable: true),
                    ticket_id = table.Column<Guid>(type: "uuid", nullable: true),
                    author_id = table.Column<Guid>(type: "uuid", nullable: true),
                    author_name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    text = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_field_notes", x => x.id);
                    table.CheckConstraint("ck_field_notes_author_name", "char_length(author_name) BETWEEN 1 AND 120");
                    table.CheckConstraint("ck_field_notes_owner", "num_nonnulls(job_id, ticket_id) = 1");
                    table.CheckConstraint("ck_field_notes_text", "char_length(text) BETWEEN 1 AND 500");
                    table.ForeignKey(
                        name: "fk_field_notes_jobs_job_id",
                        column: x => x.job_id,
                        principalSchema: "operations",
                        principalTable: "jobs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_field_notes_service_tickets_ticket_id",
                        column: x => x.ticket_id,
                        principalSchema: "aftersales",
                        principalTable: "service_tickets",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_field_notes_users_author_id",
                        column: x => x.author_id,
                        principalSchema: "identity",
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "tech_requests",
                schema: "operations",
                columns: table => new
                {
                    key = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    operation = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    target_id = table.Column<Guid>(type: "uuid", nullable: false),
                    result_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_tech_requests", x => x.key);
                    table.CheckConstraint("ck_tech_requests_operation", "operation IN ('job-status','job-note','visit-done','visit-note','survey-update','survey-submit')");
                });

            migrationBuilder.CreateIndex(
                name: "ix_field_notes_author",
                schema: "operations",
                table: "field_notes",
                column: "author_id");

            migrationBuilder.CreateIndex(
                name: "ix_field_notes_job",
                schema: "operations",
                table: "field_notes",
                columns: new[] { "job_id", "created_at" },
                filter: "job_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_field_notes_ticket",
                schema: "operations",
                table: "field_notes",
                columns: new[] { "ticket_id", "created_at" },
                filter: "ticket_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_tech_requests_created",
                schema: "operations",
                table: "tech_requests",
                column: "created_at");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "field_notes",
                schema: "operations");

            migrationBuilder.DropTable(
                name: "tech_requests",
                schema: "operations");
        }
    }
}

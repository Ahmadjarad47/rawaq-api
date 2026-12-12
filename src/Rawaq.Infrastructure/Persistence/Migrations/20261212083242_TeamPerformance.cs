using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Rawaq.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class TeamPerformance : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "commission_delivery_per_job",
                schema: "masterdata",
                table: "settings",
                type: "numeric(10,3)",
                precision: 10,
                scale: 3,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "commission_installation_per_job",
                schema: "masterdata",
                table: "settings",
                type: "numeric(10,3)",
                precision: 10,
                scale: 3,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<short>(
                name: "fail_count",
                schema: "operations",
                table: "jobs",
                type: "smallint",
                nullable: false,
                defaultValue: (short)0);

            migrationBuilder.AddColumn<DateOnly>(
                name: "first_job_date",
                schema: "operations",
                table: "jobs",
                type: "date",
                nullable: false,
                defaultValue: new DateOnly(1, 1, 1));

            migrationBuilder.AddColumn<short>(
                name: "reschedule_count",
                schema: "operations",
                table: "jobs",
                type: "smallint",
                nullable: false,
                defaultValue: (short)0);

            // S24.17: the first day of an existing job is the day it is on; the two counters start at 0 (there is no history before this part).
            migrationBuilder.Sql("UPDATE operations.jobs SET first_job_date = job_date");

            migrationBuilder.AddCheckConstraint(
                name: "ck_settings_commission_delivery_per_job",
                schema: "masterdata",
                table: "settings",
                sql: "commission_delivery_per_job BETWEEN 0 AND 999.999");

            migrationBuilder.AddCheckConstraint(
                name: "ck_settings_commission_installation_per_job",
                schema: "masterdata",
                table: "settings",
                sql: "commission_installation_per_job BETWEEN 0 AND 999.999");

            migrationBuilder.CreateIndex(
                name: "ix_jobs_team_completed",
                schema: "operations",
                table: "jobs",
                columns: new[] { "team_id", "completed_at" },
                filter: "status = 'done'");

            migrationBuilder.CreateIndex(
                name: "ix_jobs_team_first_date",
                schema: "operations",
                table: "jobs",
                columns: new[] { "team_id", "first_job_date" });

            migrationBuilder.AddCheckConstraint(
                name: "ck_jobs_fail_count",
                schema: "operations",
                table: "jobs",
                sql: "fail_count >= 0");

            migrationBuilder.AddCheckConstraint(
                name: "ck_jobs_reschedule_count",
                schema: "operations",
                table: "jobs",
                sql: "reschedule_count >= 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_settings_commission_delivery_per_job",
                schema: "masterdata",
                table: "settings");

            migrationBuilder.DropCheckConstraint(
                name: "ck_settings_commission_installation_per_job",
                schema: "masterdata",
                table: "settings");

            migrationBuilder.DropIndex(
                name: "ix_jobs_team_completed",
                schema: "operations",
                table: "jobs");

            migrationBuilder.DropIndex(
                name: "ix_jobs_team_first_date",
                schema: "operations",
                table: "jobs");

            migrationBuilder.DropCheckConstraint(
                name: "ck_jobs_fail_count",
                schema: "operations",
                table: "jobs");

            migrationBuilder.DropCheckConstraint(
                name: "ck_jobs_reschedule_count",
                schema: "operations",
                table: "jobs");

            migrationBuilder.DropColumn(
                name: "commission_delivery_per_job",
                schema: "masterdata",
                table: "settings");

            migrationBuilder.DropColumn(
                name: "commission_installation_per_job",
                schema: "masterdata",
                table: "settings");

            migrationBuilder.DropColumn(
                name: "fail_count",
                schema: "operations",
                table: "jobs");

            migrationBuilder.DropColumn(
                name: "first_job_date",
                schema: "operations",
                table: "jobs");

            migrationBuilder.DropColumn(
                name: "reschedule_count",
                schema: "operations",
                table: "jobs");
        }
    }
}

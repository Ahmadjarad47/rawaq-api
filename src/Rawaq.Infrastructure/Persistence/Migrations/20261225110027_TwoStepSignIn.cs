using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Rawaq.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261225110027_TwoStepSignIn : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_sessions_revoke_reason",
            schema: "identity",
            table: "sessions");

        migrationBuilder.AddColumn<long>(
            name: "mfa_last_step",
            schema: "identity",
            table: "users",
            type: "bigint",
            nullable: false,
            defaultValue: 0L);

        migrationBuilder.AddColumn<byte[]>(
            name: "mfa_pending_secret",
            schema: "identity",
            table: "users",
            type: "bytea",
            nullable: true);

        migrationBuilder.AddColumn<string[]>(
            name: "mfa_recovery_hashes",
            schema: "identity",
            table: "users",
            type: "text[]",
            nullable: false,
            defaultValueSql: "'{}'");

        migrationBuilder.AddColumn<bool>(
            name: "mfa_required",
            schema: "identity",
            table: "users",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<byte[]>(
            name: "mfa_secret",
            schema: "identity",
            table: "users",
            type: "bytea",
            nullable: true);

        // Until now mfa_enabled was a flag that nothing checked: whoever had it on is asked to link an app.
        migrationBuilder.Sql("UPDATE identity.users SET mfa_required = true, mfa_enabled = false WHERE mfa_enabled;");

        migrationBuilder.AddCheckConstraint(
            name: "ck_users_mfa_secret",
            schema: "identity",
            table: "users",
            sql: "NOT mfa_enabled OR mfa_secret IS NOT NULL");

        migrationBuilder.AddCheckConstraint(
            name: "ck_sessions_revoke_reason",
            schema: "identity",
            table: "sessions",
            sql: "revoke_reason IS NULL OR revoke_reason IN ('logout','admin','password-change','password-reset','user-suspended','user-deleted','reuse-detected','mfa-change')");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_users_mfa_secret",
            schema: "identity",
            table: "users");

        migrationBuilder.DropCheckConstraint(
            name: "ck_sessions_revoke_reason",
            schema: "identity",
            table: "sessions");

        migrationBuilder.DropColumn(
            name: "mfa_last_step",
            schema: "identity",
            table: "users");

        migrationBuilder.DropColumn(
            name: "mfa_pending_secret",
            schema: "identity",
            table: "users");

        migrationBuilder.DropColumn(
            name: "mfa_recovery_hashes",
            schema: "identity",
            table: "users");

        migrationBuilder.DropColumn(
            name: "mfa_required",
            schema: "identity",
            table: "users");

        migrationBuilder.DropColumn(
            name: "mfa_secret",
            schema: "identity",
            table: "users");

        migrationBuilder.AddCheckConstraint(
            name: "ck_sessions_revoke_reason",
            schema: "identity",
            table: "sessions",
            sql: "revoke_reason IS NULL OR revoke_reason IN ('logout','admin','password-change','password-reset','user-suspended','user-deleted','reuse-detected')");
    }
}

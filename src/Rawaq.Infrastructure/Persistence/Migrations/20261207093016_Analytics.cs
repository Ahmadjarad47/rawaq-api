using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Rawaq.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Part 10. EF cannot express a partitioned table, so <c>analytics.page_hits</c> (monthly range partitions on <c>at</c>, a default partition for stray rows, a BRIN index on <c>at</c> that
    /// every partition inherits, CHECK lists as in <c>AnalyticsKeys</c>) is raw SQL; the model only knows it for reading (<c>ExcludeFromMigrations</c>). The monthly partitions are created
    /// by the partition job at start-up. <c>analytics.daily_stats</c> is the nightly rollup (jsonb counters, 24-hour arrays).
    /// </summary>
    public partial class Analytics : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                CREATE SCHEMA IF NOT EXISTS analytics;

                CREATE TABLE analytics.page_hits (
                    id uuid NOT NULL,
                    at timestamptz NOT NULL,
                    day date NOT NULL,
                    session_id text NOT NULL,
                    page text NOT NULL,
                    source text NOT NULL,
                    device text NOT NULL,
                    region text NOT NULL,
                    step text NOT NULL,
                    new_session boolean NOT NULL,
                    CONSTRAINT ck_page_hits_session CHECK (session_id ~ '^[A-Za-z0-9_-]{16,64}$'),
                    CONSTRAINT ck_page_hits_page CHECK (page IN ('home','doors','door','configurator','projects','about','contact','quote')),
                    CONSTRAINT ck_page_hits_source CHECK (source IN ('google','instagram','direct','whatsapp','tiktok','referral')),
                    CONSTRAINT ck_page_hits_device CHECK (device IN ('mobile','desktop','tablet')),
                    CONSTRAINT ck_page_hits_region CHECK (region IN ('capital','hawalli','farwaniya','ahmadi','jahra','mubarak','unknown')),
                    CONSTRAINT ck_page_hits_step CHECK (step IN ('visit','catalog','configurator','quote','order'))
                ) PARTITION BY RANGE (at);

                CREATE TABLE analytics.page_hits_default PARTITION OF analytics.page_hits DEFAULT;

                CREATE INDEX brin_page_hits_at ON analytics.page_hits USING brin (at) WITH (pages_per_range = 32);

                CREATE TABLE analytics.daily_stats (
                    day date NOT NULL,
                    views integer NOT NULL,
                    sessions integer NOT NULL,
                    uniques integer NOT NULL,
                    bounce_rate numeric(5,1) NOT NULL,
                    avg_session_sec integer NOT NULL,
                    pages jsonb NOT NULL,
                    sources jsonb NOT NULL,
                    devices jsonb NOT NULL,
                    regions jsonb NOT NULL,
                    funnel jsonb NOT NULL,
                    hourly_views integer[] NOT NULL,
                    hourly_sessions integer[] NOT NULL,
                    rolled_at timestamptz NOT NULL,
                    CONSTRAINT pk_daily_stats PRIMARY KEY (day),
                    CONSTRAINT ck_daily_stats_hours CHECK (cardinality(hourly_views) = 24 AND cardinality(hourly_sessions) = 24)
                );
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP TABLE IF EXISTS analytics.daily_stats;
                DROP TABLE IF EXISTS analytics.page_hits;
                DROP SCHEMA IF EXISTS analytics;
                """);
        }
    }
}

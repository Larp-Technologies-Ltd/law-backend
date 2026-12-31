using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Law.Infrastructure.Persistence.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20270101000100_AgentBridge")]
public sealed class AgentBridge : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        CREATE TABLE "AgentBriefs" (
            "Id" uuid PRIMARY KEY,
            "ThreadId" uuid NOT NULL,
            "Sender" text NOT NULL,
            "Recipient" text NOT NULL,
            "Summary" text NOT NULL CHECK ("Summary" = btrim("Summary") AND length("Summary") BETWEEN 1 AND 2000
                AND "Summary" !~ E'[\\u0000-\\u0008\\u000B\\u000C\\u000E-\\u001F\\u007F]'),
            "CreatedAt" timestamptz NOT NULL,
            "ExpiresAt" timestamptz NOT NULL CHECK ("ExpiresAt" > "CreatedAt")
        );
        CREATE INDEX "IX_AgentBriefs_Inbox" ON "AgentBriefs" ("Recipient", "CreatedAt", "Id");
        CREATE INDEX "IX_AgentBriefs_Expiry" ON "AgentBriefs" ("ExpiresAt", "Id");
        """);

    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        LOCK TABLE "AgentBriefs" IN ACCESS EXCLUSIVE MODE;
        DO $$
        BEGIN
            IF EXISTS (SELECT FROM "AgentBriefs") THEN
                RAISE EXCEPTION 'Rollback would discard agent briefs. Back up and archive them first.';
            END IF;
        END $$;
        DROP TABLE "AgentBriefs";
        """);
}

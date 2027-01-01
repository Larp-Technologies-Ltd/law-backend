using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Law.Infrastructure.Persistence.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20270101000300_AgentConsents")]
public sealed class AgentConsents : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        CREATE TABLE "AgentConsents" (
            "Id" uuid PRIMARY KEY,
            "Owner" text COLLATE "C" NOT NULL,
            "Agent" text COLLATE "C" NOT NULL,
            "Action" text NOT NULL,
            "Description" text NOT NULL,
            "Type" text NOT NULL,
            "Origin" text,
            "ExpiresAtTicks" bigint NOT NULL,
            "Decision" text CHECK ("Decision" IN ('approved', 'rejected')),
            "Consumed" boolean NOT NULL DEFAULT FALSE,
            CHECK (NOT "Consumed" OR "Decision" IS NOT NULL)
        );
        CREATE INDEX "IX_AgentConsents_ExpiresAtTicks" ON "AgentConsents" ("ExpiresAtTicks");
        """);

    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        LOCK TABLE "AgentConsents" IN ACCESS EXCLUSIVE MODE;
        DO $$
        BEGIN
            IF EXISTS (SELECT FROM "AgentConsents") THEN
                RAISE EXCEPTION 'Rollback would discard agent consents. Wait for expiry and cleanup first.';
            END IF;
        END $$;
        DROP TABLE "AgentConsents";
        """);
}

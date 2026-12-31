using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Law.Infrastructure.Persistence.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261231180100_PrivateChats")]
public sealed class PrivateChats : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        CREATE TABLE "AgentVersions" (
            "Id" text PRIMARY KEY,
            "Provider" text NOT NULL,
            "Model" text NOT NULL,
            "Tools" text NOT NULL
        );
        CREATE TABLE "Chats" (
            "Id" uuid PRIMARY KEY,
            "Owner" text NOT NULL,
            "Title" text NOT NULL CHECK (length("Title") BETWEEN 1 AND 128),
            "AgentId" text NOT NULL REFERENCES "AgentVersions" ("Id"),
            "CreatedAt" timestamptz NOT NULL,
            "ExpiresAt" timestamptz NOT NULL CHECK ("ExpiresAt" > "CreatedAt"),
            "TurnCount" integer NOT NULL DEFAULT 0 CHECK ("TurnCount" >= 0)
        );
        CREATE INDEX "IX_Chats_Owner" ON "Chats" ("Owner", "CreatedAt" DESC, "Id");
        CREATE INDEX "IX_Chats_Expiry" ON "Chats" ("ExpiresAt");
        CREATE TABLE "ChatTurns" (
            "ChatId" uuid NOT NULL REFERENCES "Chats" ("Id") ON DELETE CASCADE,
            "Number" integer NOT NULL CHECK ("Number" > 0),
            "Question" text NOT NULL,
            "Answer" text NOT NULL,
            "CreatedAt" timestamptz NOT NULL,
            PRIMARY KEY ("ChatId", "Number")
        );
        """);

    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        LOCK TABLE "Chats", "ChatTurns", "AgentVersions" IN ACCESS EXCLUSIVE MODE;
        DO $$
        BEGIN
            IF EXISTS (SELECT FROM "Chats") OR EXISTS (SELECT FROM "AgentVersions") THEN
                RAISE EXCEPTION 'Rollback would discard chats or agent versions. Back up and archive them first.';
            END IF;
        END $$;
        DROP TABLE "ChatTurns", "Chats", "AgentVersions";
        """);
}

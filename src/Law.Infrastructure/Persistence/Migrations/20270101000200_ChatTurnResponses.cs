using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Law.Infrastructure.Persistence.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20270101000200_ChatTurnResponses")]
public sealed class ChatTurnResponses : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        ALTER TABLE "ChatTurns" ADD COLUMN "Response" jsonb
            CHECK (jsonb_typeof("Response") = 'object');
        """);

    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        LOCK TABLE "ChatTurns" IN ACCESS EXCLUSIVE MODE;
        DO $$
        BEGIN
            IF EXISTS (SELECT FROM "ChatTurns" WHERE "Response" IS NOT NULL) THEN
                RAISE EXCEPTION 'Rollback would discard chat response snapshots. Back up and archive them first.';
            END IF;
        END $$;
        ALTER TABLE "ChatTurns" DROP COLUMN "Response";
        """);
}

using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CleanArchitecture.Infrastructure.Data.Migrations
{
    /// <summary>
    /// Hand-written (D49): the audit log can only grow. Any UPDATE or DELETE of an audit row is refused by the database
    /// itself, even from raw SQL. No table or column changes (so no model snapshot change), and nothing existing is
    /// modified or deleted. Safe to run again: the function is replaced and the trigger re-created.
    /// TRUNCATE (used only to reset the test database) does not fire row triggers.
    /// </summary>
    [DbContext(typeof(ApplicationDbContext))]
    [Migration("20261219213000_AddAuditLogProtection")]
    public partial class AddAuditLogProtection : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                CREATE OR REPLACE FUNCTION "AuditLogs_RefuseChange"() RETURNS trigger
                LANGUAGE plpgsql AS $$
                BEGIN
                    RAISE EXCEPTION 'Audit log rows cannot be changed or deleted (D49).'
                        USING ERRCODE = 'insufficient_privilege';
                END;
                $$;
                """);
            migrationBuilder.Sql("""
                DROP TRIGGER IF EXISTS "AuditLogs_AppendOnly" ON "AuditLogs";
                CREATE TRIGGER "AuditLogs_AppendOnly"
                BEFORE UPDATE OR DELETE ON "AuditLogs"
                FOR EACH ROW EXECUTE FUNCTION "AuditLogs_RefuseChange"();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""DROP TRIGGER IF EXISTS "AuditLogs_AppendOnly" ON "AuditLogs";""");
            migrationBuilder.Sql("""DROP FUNCTION IF EXISTS "AuditLogs_RefuseChange"();""");
        }
    }
}

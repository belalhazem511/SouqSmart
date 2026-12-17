using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SouqSmart.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Closes the function privilege gap found while applying the migrations to a hosted Supabase
    /// project: PostgreSQL grants EXECUTE on every new function to PUBLIC by default, and
    /// <c>EnableRowLevelSecurity</c> only revoked <c>anon</c> and <c>authenticated</c>. The catalog
    /// functions and the append-only trigger function stayed callable by PUBLIC, so PostgREST
    /// exposed them as RPC endpoints. This migration revokes PUBLIC as well and records the same
    /// rule in the default privileges for future functions in <c>public</c>.
    /// </summary>
    public partial class RevokePublicFunctionExecute : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                REVOKE ALL ON ALL FUNCTIONS IN SCHEMA public FROM PUBLIC;
                ALTER DEFAULT PRIVILEGES IN SCHEMA public REVOKE ALL ON FUNCTIONS FROM PUBLIC;

                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'anon')
                       AND EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'authenticated') THEN
                        REVOKE ALL ON ALL FUNCTIONS IN SCHEMA public FROM anon, authenticated;
                        ALTER DEFAULT PRIVILEGES IN SCHEMA public REVOKE ALL ON FUNCTIONS FROM anon, authenticated;
                    END IF;
                END $$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                GRANT EXECUTE ON ALL FUNCTIONS IN SCHEMA public TO PUBLIC;
                ALTER DEFAULT PRIVILEGES IN SCHEMA public GRANT EXECUTE ON FUNCTIONS TO PUBLIC;

                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'anon')
                       AND EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'authenticated') THEN
                        GRANT EXECUTE ON ALL FUNCTIONS IN SCHEMA public TO anon, authenticated;
                        ALTER DEFAULT PRIVILEGES IN SCHEMA public GRANT EXECUTE ON FUNCTIONS TO anon, authenticated;
                    END IF;
                END $$;
                """);
        }
    }
}

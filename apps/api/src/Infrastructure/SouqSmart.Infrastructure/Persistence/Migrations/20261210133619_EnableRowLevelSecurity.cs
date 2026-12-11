using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SouqSmart.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Deny-all row level security for the public schema.
    ///
    /// Supabase exposes every table in `public` through PostgREST, so without RLS the `anon` and
    /// `authenticated` roles can read and write the application tables with the public key and
    /// bypass every check this API performs. Enabling RLS with **no policies** makes those roles
    /// see nothing and write nothing. The API connects with a role that bypasses RLS (the table
    /// owner or a role with BYPASSRLS, on Supabase `postgres`), so the API stays the only way in.
    ///
    /// The loop is deliberately dynamic: it covers every table that exists when the migration
    /// runs, including `__EFMigrationsHistory`, and a later slice must enable RLS on its own new
    /// tables in the same migration that creates them. `RowLevelSecurityTests` fails the build if
    /// any public table is left without RLS, so forgetting that rule is caught, not hoped for.
    /// </summary>
    public partial class EnableRowLevelSecurity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $$
                DECLARE
                    target record;
                BEGIN
                    FOR target IN
                        SELECT c.relname
                        FROM pg_class c
                        JOIN pg_namespace n ON n.oid = c.relnamespace
                        WHERE n.nspname = 'public' AND c.relkind IN ('r', 'p')
                        ORDER BY c.relname
                    LOOP
                        EXECUTE format('ALTER TABLE public.%I ENABLE ROW LEVEL SECURITY', target.relname);
                    END LOOP;
                END $$;
                """);

            // Guarded: a plain PostgreSQL has no Supabase roles, and the migration must still apply.
            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'anon')
                       AND EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'authenticated') THEN
                        REVOKE ALL ON ALL TABLES IN SCHEMA public FROM anon, authenticated;
                        REVOKE ALL ON ALL SEQUENCES IN SCHEMA public FROM anon, authenticated;
                        REVOKE ALL ON ALL FUNCTIONS IN SCHEMA public FROM anon, authenticated;
                        ALTER DEFAULT PRIVILEGES IN SCHEMA public REVOKE ALL ON TABLES FROM anon, authenticated;
                        ALTER DEFAULT PRIVILEGES IN SCHEMA public REVOKE ALL ON SEQUENCES FROM anon, authenticated;
                        ALTER DEFAULT PRIVILEGES IN SCHEMA public REVOKE ALL ON FUNCTIONS FROM anon, authenticated;
                    END IF;
                END $$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $$
                DECLARE
                    target record;
                BEGIN
                    FOR target IN
                        SELECT c.relname
                        FROM pg_class c
                        JOIN pg_namespace n ON n.oid = c.relnamespace
                        WHERE n.nspname = 'public' AND c.relkind IN ('r', 'p')
                        ORDER BY c.relname
                    LOOP
                        EXECUTE format('ALTER TABLE public.%I DISABLE ROW LEVEL SECURITY', target.relname);
                    END LOOP;
                END $$;
                """);
        }
    }
}

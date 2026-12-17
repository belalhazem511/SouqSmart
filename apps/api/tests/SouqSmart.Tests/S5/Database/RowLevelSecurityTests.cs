using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using SouqSmart.Tests.S1.Database;

namespace SouqSmart.Tests.S5.Database;

/// <summary>
/// The guard for the RLS convention: every table in `public` must have row level security on,
/// because Supabase exposes that schema through PostgREST. A new slice that forgets to enable RLS
/// on its tables fails here instead of shipping an open table.
/// </summary>
[Collection(PostgresCollection.Name)]
[Trait("Category", "Database")]
public sealed class RowLevelSecurityTests(PostgresFixture fixture)
{
    /// <summary>Tables in `public` without RLS. Empty is the only acceptable answer.</summary>
    private const string UncoveredTables =
        """
        SELECT c.relname AS "Value"
        FROM pg_class c
        JOIN pg_namespace n ON n.oid = c.relnamespace
        WHERE n.nspname = 'public' AND c.relkind IN ('r', 'p') AND NOT c.relrowsecurity
        ORDER BY c.relname
        """;

    /// <summary>
    /// Public-schema functions that PUBLIC, anon or authenticated may execute. PostgreSQL grants
    /// EXECUTE to PUBLIC on new functions, and PostgREST exposes them as RPC endpoints. Empty is the
    /// only acceptable answer.
    /// </summary>
    private const string ExecutablePublicFunctions =
        """
        SELECT p.proname AS "Value"
        FROM pg_proc p
        JOIN pg_namespace n ON n.oid = p.pronamespace
        CROSS JOIN LATERAL aclexplode(coalesce(p.proacl, acldefault('f', p.proowner))) a
        LEFT JOIN pg_roles r ON r.oid = a.grantee
        WHERE n.nspname = 'public'
          AND p.prokind = 'f'
          AND a.privilege_type = 'EXECUTE'
          AND (a.grantee = 0 OR r.rolname IN ('anon', 'authenticated'))
        ORDER BY p.proname
        """;

    [Fact]
    public async Task No_public_function_is_executable_by_public_anon_or_authenticated()
    {
        await using var db = fixture.CreateContext();

        var exposed = await db.Database.SqlQueryRaw<string>(ExecutablePublicFunctions).ToListAsync();

        exposed.Should().BeEmpty(
            "PostgREST exposes public-schema functions as RPC, so only the API role may execute them");
    }

    [Fact]
    public async Task Every_public_table_has_row_level_security_enabled()
    {
        await using var db = fixture.CreateContext();

        var uncovered = await db.Database.SqlQueryRaw<string>(UncoveredTables).ToListAsync();

        uncovered.Should().BeEmpty(
            "every table in the public schema is reachable through the Supabase Data API, so RLS must be on");
    }

    [Fact]
    public async Task The_guard_reports_a_table_that_has_no_row_level_security()
    {
        await using var db = fixture.CreateContext();

        await db.Database.ExecuteSqlRawAsync("CREATE TABLE IF NOT EXISTS public.rls_guard_probe (id integer)");

        try
        {
            await db.Database.ExecuteSqlRawAsync("ALTER TABLE public.rls_guard_probe DISABLE ROW LEVEL SECURITY");

            var uncovered = await db.Database.SqlQueryRaw<string>(UncoveredTables).ToListAsync();

            uncovered.Should().Contain("rls_guard_probe", "the guard must detect an uncovered table, not pass by accident");
        }
        finally
        {
            await db.Database.ExecuteSqlRawAsync("DROP TABLE IF EXISTS public.rls_guard_probe");
        }
    }

    [Fact]
    public async Task The_migration_history_table_is_covered_too()
    {
        await using var db = fixture.CreateContext();

        var covered = await db.Database
            .SqlQueryRaw<bool>("SELECT c.relrowsecurity AS \"Value\" FROM pg_class c JOIN pg_namespace n ON n.oid = c.relnamespace WHERE n.nspname = 'public' AND c.relname = '__EFMigrationsHistory'")
            .SingleAsync();

        covered.Should().BeTrue();
    }
}

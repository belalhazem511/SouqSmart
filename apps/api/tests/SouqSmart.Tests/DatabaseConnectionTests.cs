using Microsoft.Extensions.Configuration;
using Npgsql;
using SouqSmart.Infrastructure.Persistence;

namespace SouqSmart.Tests;

/// <summary>
/// Unit tests for the Supabase connection-string conversion. No database is contacted and no
/// process environment variable is read: <see cref="DatabaseConnection.Resolve"/> and
/// <see cref="DatabaseConnection.ResolveForMigrations"/> take an injected environment reader.
/// </summary>
public sealed class DatabaseConnectionTests
{
    private const string Sentinel = "SuperSecret-Test-Pw-9137";

    public static TheoryData<string> InvalidInputs => new()
    {
        $"postgresql://postgres.abcdefghijklmnop:{Sentinel}@db.abcdefghijklmnop.supabase.co:5432/postgres?sslmode=nope",
        $"postgresql://postgres:{Sentinel}@xyz.pooler.supabase.com:5432/postgres",
        $"postgresql://postgres.abcdefghijklmnop:{Sentinel}@xyz.pooler.supabase.com:5432/",
        $"postgresql://postgres.abcdefghijklmnop:{Sentinel}@db.abcdefghijklmnop.supabase.co:notaport/postgres",
        Sentinel,
    };

    [Fact]
    public void KeyValueConnectionString_IsReturnedUnchanged()
    {
        const string input = "Host=localhost;Port=5432;Database=souq_smart;Username=souq_smart;Password=pw";

        DatabaseConnection.FromPostgresUrl(input).Should().Be(input);
    }

    [Fact]
    public void LocalUrl_MapsEveryPart()
    {
        var connection = Parse("postgresql://souq_smart:local_password@localhost:5432/souq_smart");

        connection.Host.Should().Be("localhost");
        connection.Port.Should().Be(5432);
        connection.Database.Should().Be("souq_smart");
        connection.Username.Should().Be("souq_smart");
        connection.Password.Should().Be("local_password");
    }

    [Fact]
    public void ShortScheme_IsAccepted()
    {
        Parse("postgres://user:pw@localhost:5432/db").Host.Should().Be("localhost");
    }

    [Fact]
    public void DirectSupabaseHost_DefaultsToRequireSsl()
    {
        Parse("postgresql://postgres:pw@db.abcdefghijklmnop.supabase.co:5432/postgres")
            .SslMode.Should().Be(SslMode.Require);
    }

    [Fact]
    public void SupabaseComHost_DefaultsToRequireSsl()
    {
        Parse("postgresql://postgres.abcdefghijklmnop:pw@xyz.pooler.supabase.com:5432/postgres")
            .SslMode.Should().Be(SslMode.Require);
    }

    [Fact]
    public void NonSupabaseHost_KeepsNpgsqlDefaultSslMode()
    {
        Parse("postgresql://user:pw@db.internal:5432/postgres")
            .SslMode.Should().Be(SslMode.Prefer);
    }

    [Fact]
    public void SupabaseLookalikeHost_IsNotDefaultedToRequireSsl()
    {
        Parse("postgresql://user:pw@notsupabase.com:5432/postgres")
            .SslMode.Should().Be(SslMode.Prefer);
    }

    [Fact]
    public void ExplicitSslMode_WinsOverSupabaseDefault()
    {
        Parse("postgresql://postgres:pw@db.abcdefghijklmnop.supabase.co:5432/postgres?sslmode=prefer")
            .SslMode.Should().Be(SslMode.Prefer);
    }

    [Fact]
    public void SessionPoolerUsername_WithProjectRef_IsPreserved()
    {
        var connection = Parse(
            "postgresql://postgres.abcdefghijklmnop:pw@xyz.pooler.supabase.com:5432/postgres");

        connection.Username.Should().Be("postgres.abcdefghijklmnop");
        connection.Port.Should().Be(5432);
        connection.SslMode.Should().Be(SslMode.Require);
    }

    [Fact]
    public void TransactionPooler_KeepsPortAndIgnoresPgbouncerParameter()
    {
        var connection = Parse(
            "postgresql://postgres.abcdefghijklmnop:pw@xyz.pooler.supabase.com:6543/postgres?sslmode=require&pgbouncer=true");

        connection.Port.Should().Be(6543);
        connection.Database.Should().Be("postgres");
        connection.SslMode.Should().Be(SslMode.Require);
    }

    [Fact]
    public void TransactionPooler_DisablesPoolResetBecausePgBouncerTransactionModeDoesNotRunDiscardAll()
    {
        var connection = Parse(
            "postgresql://postgres.abcdefghijklmnop:pw@xyz.pooler.supabase.com:6543/postgres?sslmode=require");

        connection.NoResetOnClose.Should().BeTrue(
            "Npgsql sends DISCARD ALL when it reuses a pooled connection; the shared transaction pooler hangs on that reset");
    }

    [Fact]
    public void PgbouncerParameter_OnAnotherPort_AlsoDisablesPoolReset()
    {
        Parse("postgresql://postgres.abcdefghijklmnop:pw@xyz.pooler.supabase.com:5432/postgres?pgbouncer=true")
            .NoResetOnClose.Should().BeTrue();
    }

    [Fact]
    public void SessionPooler_KeepsPoolResetEnabled()
    {
        Parse("postgresql://postgres.abcdefghijklmnop:pw@xyz.pooler.supabase.com:5432/postgres")
            .NoResetOnClose.Should().BeFalse();
    }

    [Fact]
    public void DirectConnection_KeepsPoolResetEnabled()
    {
        Parse("postgresql://postgres:pw@db.abcdefghijklmnop.supabase.co:5432/postgres")
            .NoResetOnClose.Should().BeFalse();
    }

    [Fact]
    public void CustomPoolerRole_WithProjectRef_IsAccepted()
    {
        Parse("postgresql://app.abcdefghijklmnop:pw@xyz.pooler.supabase.com:5432/postgres")
            .Username.Should().Be("app.abcdefghijklmnop");
    }

    [Fact]
    public void VerifyFullSslMode_WithHyphen_IsParsed()
    {
        Parse("postgresql://postgres:pw@db.abcdefghijklmnop.supabase.co:5432/postgres?sslmode=verify-full")
            .SslMode.Should().Be(SslMode.VerifyFull);
    }

    [Fact]
    public void VerifyFullSslMode_WithUnderscoreAndUpperCase_IsParsed()
    {
        Parse("postgresql://postgres:pw@db.abcdefghijklmnop.supabase.co:5432/postgres?sslmode=VERIFY_FULL")
            .SslMode.Should().Be(SslMode.VerifyFull);
    }

    [Fact]
    public void EncodedPassword_IsDecodedOnce()
    {
        Parse("postgresql://postgres:p%40ss%3Aword%2F1@db.abcdefghijklmnop.supabase.co:5432/postgres")
            .Password.Should().Be("p@ss:word/1");
    }

    [Fact]
    public void RawSpecialCharactersInPassword_AreParsed()
    {
        Parse("postgresql://postgres:p@ss:word/123@db.abcdefghijklmnop.supabase.co:5432/postgres")
            .Password.Should().Be("p@ss:word/123");
    }

    [Fact]
    public void RawHashAndQuestionMarkInPassword_AreParsed()
    {
        Parse("postgresql://postgres:p#ss?word@db.abcdefghijklmnop.supabase.co:5432/postgres")
            .Password.Should().Be("p#ss?word");
    }

    [Fact]
    public void PasswordWithQuestionMark_AndQueryString_IsParsed()
    {
        var connection = Parse(
            "postgresql://postgres:p?ssword@db.abcdefghijklmnop.supabase.co:5432/postgres?sslmode=require");

        connection.Password.Should().Be("p?ssword");
        connection.SslMode.Should().Be(SslMode.Require);
    }

    [Fact]
    public void PasswordWithQuestionMark_WithoutQueryString_IsParsed()
    {
        var connection = Parse("postgresql://postgres:p?ssword@db.abcdefghijklmnop.supabase.co:5432/postgres");

        connection.Password.Should().Be("p?ssword");
        connection.Database.Should().Be("postgres");
        connection.SslMode.Should().Be(SslMode.Require);
    }

    [Fact]
    public void QuestionMarkWithoutEquals_IsTreatedAsPartOfTheDatabaseName()
    {
        Parse("postgresql://postgres:pw@db.abcdefghijklmnop.supabase.co:5432/postgres?weird")
            .Database.Should().Be("postgres?weird");
    }

    [Fact]
    public void LiteralPercentThatIsNotAnEscape_IsPreserved()
    {
        Parse("postgresql://postgres:100%sure@db.abcdefghijklmnop.supabase.co:5432/postgres")
            .Password.Should().Be("100%sure");
    }

    [Fact]
    public void PercentEscapes_AreNotDoubleDecoded()
    {
        Parse("postgresql://postgres:p%2520q@db.abcdefghijklmnop.supabase.co:5432/postgres")
            .Password.Should().Be("p%20q");
    }

    [Fact]
    public void Utf8PercentEscapes_DecodeToOneCharacter()
    {
        Parse("postgresql://postgres:%D8%A7%D8%A8@db.abcdefghijklmnop.supabase.co:5432/postgres")
            .Password.Should().Be("اب");
    }

    [Fact]
    public void Ipv6Host_IsParsedWithoutBrackets()
    {
        var connection = Parse("postgresql://postgres:pw@[2a05:d014:1:2::3]:5432/postgres");

        connection.Host.Should().Be("2a05:d014:1:2::3");
        connection.Port.Should().Be(5432);
    }

    [Fact]
    public void OmittedPort_DefaultsTo5432()
    {
        Parse("postgresql://postgres:pw@db.abcdefghijklmnop.supabase.co/postgres")
            .Port.Should().Be(5432);
    }

    [Fact]
    public void MissingPassword_ResultsInEmptyPassword()
    {
        Parse("postgresql://postgres@db.abcdefghijklmnop.supabase.co:5432/postgres")
            .Password.Should().BeNullOrEmpty();
    }

    [Fact]
    public void DefaultConnectTimeout_IsFiveSeconds()
    {
        var connection = Parse("postgresql://postgres:pw@db.abcdefghijklmnop.supabase.co:5432/postgres");

        connection.Timeout.Should().Be(5);
        connection.CommandTimeout.Should().Be(30);
    }

    [Fact]
    public void ConnectTimeoutQuery_OverridesTheDefault()
    {
        Parse("postgresql://postgres:pw@db.abcdefghijklmnop.supabase.co:5432/postgres?connect_timeout=20")
            .Timeout.Should().Be(20);
    }

    [Theory]
    [MemberData(nameof(InvalidInputs))]
    public void InvalidInput_ThrowsWithoutLeakingThePassword(string input)
    {
        var act = () => DatabaseConnection.FromPostgresUrl(input);

        var exception = act.Should().Throw<InvalidOperationException>().Which;

        exception.Message.Should().NotContain(Sentinel);
        exception.Message.Should().NotContain("p@ss");
    }

    [Fact]
    public void UnknownSslMode_NamesTheVariableAndValidValues()
    {
        var act = () => DatabaseConnection.FromPostgresUrl(
            $"postgresql://postgres:{Sentinel}@db.abcdefghijklmnop.supabase.co:5432/postgres?sslmode=weird");

        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*DATABASE_URL*sslmode*disable, allow, prefer, require, verify-ca, verify-full*");
    }

    [Fact]
    public void PoolerHostWithoutProjectRef_IsRejected()
    {
        var act = () => DatabaseConnection.FromPostgresUrl(
            $"postgresql://postgres:{Sentinel}@xyz.pooler.supabase.com:5432/postgres");

        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*pooler username*<role>.<project-ref>*");
    }

    [Fact]
    public void Resolve_UsesTheConfigurationValueFirst()
    {
        var configuration = Configuration(("DATABASE_URL", "postgresql://config:pw@localhost:5432/db"));

        var connection = new NpgsqlConnectionStringBuilder(
            DatabaseConnection.Resolve(configuration, _ => "postgresql://env:pw@envhost:5432/db"));

        connection.Username.Should().Be("config");
    }

    [Fact]
    public void Resolve_FallsBackToTheEnvironmentReader()
    {
        var configuration = Configuration();

        var connection = new NpgsqlConnectionStringBuilder(
            DatabaseConnection.Resolve(configuration, name =>
                name == "DATABASE_URL" ? "postgresql://env:pw@envhost:5432/db" : null));

        connection.Host.Should().Be("envhost");
    }

    [Fact]
    public void Resolve_EmptyConfigurationValue_FallsBackToTheEnvironmentReader()
    {
        var configuration = Configuration(("DATABASE_URL", string.Empty));

        var connection = new NpgsqlConnectionStringBuilder(
            DatabaseConnection.Resolve(configuration, _ => "postgresql://env:pw@envhost:5432/db"));

        connection.Host.Should().Be("envhost");
    }

    [Fact]
    public void Resolve_MissingEverywhere_ThrowsNamingTheVariable()
    {
        var act = () => DatabaseConnection.Resolve(Configuration(), _ => null);

        act.Should().Throw<InvalidOperationException>().WithMessage("*DATABASE_URL*required*");
    }

    [Fact]
    public void ResolveForMigrations_PrefersDirectUrl()
    {
        var configuration = Configuration(
            ("DATABASE_URL", "postgresql://postgres.ref:pw@xyz.pooler.supabase.com:6543/postgres"),
            ("DIRECT_URL", "postgresql://postgres.ref:pw@xyz.pooler.supabase.com:5432/postgres"));

        var connection = new NpgsqlConnectionStringBuilder(
            DatabaseConnection.ResolveForMigrations(configuration, _ => null));

        connection.Port.Should().Be(5432);
    }

    [Fact]
    public void ResolveForMigrations_FallsBackToDatabaseUrlWithoutWarningOn5432()
    {
        var warnings = new List<string>();
        var configuration = Configuration(
            ("DATABASE_URL", "postgresql://postgres.ref:pw@xyz.pooler.supabase.com:5432/postgres"));

        var connection = new NpgsqlConnectionStringBuilder(
            DatabaseConnection.ResolveForMigrations(configuration, _ => null, warnings.Add));

        connection.Port.Should().Be(5432);
        warnings.Should().BeEmpty();
    }

    [Fact]
    public void ResolveForMigrations_WarnsWhenFallingBackToTheTransactionPooler()
    {
        var warnings = new List<string>();
        var configuration = Configuration(
            ("DATABASE_URL", "postgresql://postgres.ref:pw@xyz.pooler.supabase.com:6543/postgres"));

        var connection = new NpgsqlConnectionStringBuilder(
            DatabaseConnection.ResolveForMigrations(configuration, _ => null, warnings.Add));

        connection.Port.Should().Be(6543);
        warnings.Should().ContainSingle().Which.Should().Contain("DIRECT_URL").And.Contain("6543");
    }

    [Fact]
    public void ResolveForMigrations_WarningDoesNotLeakThePassword()
    {
        var warnings = new List<string>();
        var configuration = Configuration(
            ("DATABASE_URL", $"postgresql://postgres.ref:{Sentinel}@xyz.pooler.supabase.com:6543/postgres"));

        DatabaseConnection.ResolveForMigrations(configuration, _ => null, warnings.Add);

        warnings.Should().ContainSingle().Which.Should().NotContain(Sentinel);
    }

    [Fact]
    public void ResolveForMigrations_DoesNotWarnWhenDirectUrlIsSet()
    {
        var warnings = new List<string>();
        var configuration = Configuration(
            ("DATABASE_URL", "postgresql://postgres.ref:pw@xyz.pooler.supabase.com:6543/postgres"),
            ("DIRECT_URL", "postgresql://postgres.ref:pw@xyz.pooler.supabase.com:6543/postgres"));

        DatabaseConnection.ResolveForMigrations(configuration, _ => null, warnings.Add);

        warnings.Should().BeEmpty();
    }

    [Fact]
    public void ResolveForMigrations_EmptyDirectUrl_FallsBackToDatabaseUrl()
    {
        var configuration = Configuration(
            ("DATABASE_URL", "postgresql://postgres.ref:pw@xyz.pooler.supabase.com:5432/postgres"),
            ("DIRECT_URL", ""));

        var connection = new NpgsqlConnectionStringBuilder(
            DatabaseConnection.ResolveForMigrations(configuration, _ => null));

        connection.Port.Should().Be(5432);
    }

    [Fact]
    public void ResolveForMigrations_MissingBoth_ThrowsNamingBothVariables()
    {
        var act = () => DatabaseConnection.ResolveForMigrations(Configuration(), _ => null);

        act.Should().Throw<InvalidOperationException>().WithMessage("*DIRECT_URL*DATABASE_URL*");
    }

    private static NpgsqlConnectionStringBuilder Parse(string url) =>
        new(DatabaseConnection.FromPostgresUrl(url));

    private static IConfiguration Configuration(params (string Key, string Value)[] values) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(values.ToDictionary(pair => pair.Key, pair => (string?)pair.Value))
            .Build();
}

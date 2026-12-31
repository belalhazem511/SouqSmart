using System.Text;
using FluentAssertions;
using SouqSmart.Application.Features.Authentication;
using SouqSmart.Infrastructure.AdminBootstrap;

namespace SouqSmart.Tests.AdminBootstrap;

/// <summary>
/// Unit tests of the operator bootstrap flow: input rules, host guard, output and exit codes.
/// No database is opened and no connection is attempted; the store call is a fake callback.
/// </summary>
public sealed class AdminBootstrapCliTests
{
    private const string Email = "bootstrap-sentinel-local@example.test";
    private const string Password = "Sentinel-Passw0rd-91c4";
    private const string LocalConnection = "postgresql://postgres@127.0.0.1:55434/postgres";
    private const string SentinelHost = "sentinel-remote-host.invalid";

    private static async Task<RunFixture> RunAsync(
        Action<RunFixture>? configure = null,
        Func<string, string, string, CancellationToken, Task<AdminBootstrapResult>>? bootstrap = null,
        string[]? args = null)
    {
        var fixture = new RunFixture();
        fixture.Environment[AdminBootstrapCli.EmailVariable] = Email;
        fixture.Environment[AdminBootstrapCli.PasswordVariable] = Password;
        fixture.Environment["DIRECT_URL"] = LocalConnection;
        configure?.Invoke(fixture);

        fixture.ExitCode = await AdminBootstrapCli.RunAsync(
            args ?? [],
            fixture.Console,
            fixture.ReadEnvironment,
            fixture.ClearEnvironment,
            bootstrap ?? fixture.RecordAndSucceed,
            CancellationToken.None);

        return fixture;
    }

    [Fact]
    public async Task Command_line_arguments_are_refused_and_their_values_never_appear_in_output()
    {
        var attempted = false;

        var run = await RunAsync(
            args: ["--email", Email, "--password", Password],
            bootstrap: (_, _, _, _) =>
            {
                attempted = true;
                return Task.FromResult(new AdminBootstrapResult(AdminBootstrapOutcome.Created, Guid.NewGuid()));
            });

        run.ExitCode.Should().Be(AdminBootstrapCli.ExitValidation);
        attempted.Should().BeFalse("no work starts when arguments are given");
        run.Output.Should().Contain("command-line arguments are not accepted");
        run.Output.Should().NotContain(Email).And.NotContain(Password);
    }

    [Fact]
    public async Task A_weak_password_is_refused_with_the_registration_policy_message()
    {
        const string weak = "short7";
        var attempted = false;

        var run = await RunAsync(
            f => f.Environment[AdminBootstrapCli.PasswordVariable] = weak,
            bootstrap: (_, _, _, _) =>
            {
                attempted = true;
                return Task.FromResult(new AdminBootstrapResult(AdminBootstrapOutcome.Created, Guid.NewGuid()));
            });

        run.ExitCode.Should().Be(AdminBootstrapCli.ExitValidation);
        attempted.Should().BeFalse();
        run.Output.Should().Contain("Password must be at least 8 characters.");
        run.Output.Should().NotContain(weak);
        run.Output.Should().NotContain(Email);
    }

    [Fact]
    public async Task Missing_or_invalid_email_is_refused_without_echoing_the_input()
    {
        var missing = await RunAsync(f => f.Environment.Remove(AdminBootstrapCli.EmailVariable));
        missing.ExitCode.Should().Be(AdminBootstrapCli.ExitValidation);
        missing.Output.Should().Contain("An email is required");
        missing.Calls.Should().BeEmpty();

        const string invalid = "invalid-email-sentinel";
        var bad = await RunAsync(f => f.Environment[AdminBootstrapCli.EmailVariable] = invalid);
        bad.ExitCode.Should().Be(AdminBootstrapCli.ExitValidation);
        bad.Output.Should().Contain("A valid email is required");
        bad.Output.Should().NotContain(invalid);
        bad.Calls.Should().BeEmpty();
    }

    [Fact]
    public async Task Mismatched_interactive_confirmation_is_refused_and_neither_entry_is_printed()
    {
        const string first = "First-Sentinel-Pass-01";
        const string second = "Second-Sentinel-Pass-02";

        var run = await RunAsync(f =>
        {
            f.Console.IsInteractive = true;
            f.Console.HiddenPasswords.Enqueue(first);
            f.Console.HiddenPasswords.Enqueue(second);
        });

        run.ExitCode.Should().Be(AdminBootstrapCli.ExitValidation);
        run.Calls.Should().BeEmpty();
        run.Console.HiddenPrompts.Should().HaveCount(2);
        run.Output.Should().Contain("the passwords do not match");
        run.Output.Should().NotContain(first).And.NotContain(second);
    }

    [Fact]
    public async Task Interactive_mode_takes_the_hidden_prompt_and_not_the_environment_variable()
    {
        const string hidden = "Hidden-Sentinel-Pass-11";
        const string envValue = "Env-Sentinel-Pass-22";

        var run = await RunAsync(f =>
        {
            f.Console.IsInteractive = true;
            f.Console.HiddenPasswords.Enqueue(hidden);
            f.Console.HiddenPasswords.Enqueue(hidden);
            f.Environment[AdminBootstrapCli.PasswordVariable] = envValue;
        });

        run.ExitCode.Should().Be(AdminBootstrapCli.ExitSuccess);
        run.Calls.Should().ContainSingle();
        run.Calls[0].Password.Should().Be(hidden);
        run.Output.Should().NotContain(hidden).And.NotContain(envValue).And.NotContain(Email);
        run.Cleared.Should().Contain(AdminBootstrapCli.PasswordVariable);
    }

    [Fact]
    public async Task Non_interactive_mode_reads_the_password_variable_once_and_clears_it()
    {
        var run = await RunAsync();

        run.ExitCode.Should().Be(AdminBootstrapCli.ExitSuccess);
        run.Calls.Should().ContainSingle();
        run.Calls[0].Email.Should().Be(Email);
        run.Calls[0].Password.Should().Be(Password);
        run.Cleared.Should().ContainSingle(name => name == AdminBootstrapCli.PasswordVariable);
        run.Output.Should().NotContain(Password).And.NotContain(Email);
        run.Output.Should().Contain("Admin created");
    }

    [Fact]
    public async Task Remote_host_without_the_flag_is_refused_before_anything_is_attempted()
    {
        var run = await RunAsync(f => f.Environment["DIRECT_URL"] =
            $"postgresql://postgres:{Password}@{SentinelHost}:5432/postgres");

        run.ExitCode.Should().Be(AdminBootstrapCli.ExitRefused);
        run.Calls.Should().BeEmpty("nothing may connect or reach the store");
        run.Output.Should().Contain("SOUQ_ALLOW_REMOTE_MIGRATE").And.Contain("REMOTE");
        run.Output.Should().NotContain(SentinelHost).And.NotContain("postgres").And.NotContain(Password).And.NotContain(Email);
    }

    [Theory]
    [InlineData("localhost.sentinel.invalid")]
    [InlineData("notlocalhost")]
    [InlineData("localhost-sentinel")]
    public async Task A_host_that_only_contains_localhost_is_not_local(string host)
    {
        var run = await RunAsync(f => f.Environment["DIRECT_URL"] = $"postgresql://postgres@{host}:5432/postgres");

        run.ExitCode.Should().Be(AdminBootstrapCli.ExitRefused);
        run.Calls.Should().BeEmpty();
        run.Output.Should().Contain("SOUQ_ALLOW_REMOTE_MIGRATE").And.Contain("REMOTE");
        run.Output.Should().NotContain(host);
    }

    [Fact]
    public async Task Remote_host_with_the_flag_but_no_interactive_confirmation_is_refused()
    {
        var run = await RunAsync(f =>
        {
            f.Environment["DIRECT_URL"] = $"postgresql://postgres@{SentinelHost}:5432/postgres";
            f.Environment["SOUQ_ALLOW_REMOTE_MIGRATE"] = "yes";
            f.Console.IsInteractive = false;
        });

        run.ExitCode.Should().Be(AdminBootstrapCli.ExitRefused);
        run.Calls.Should().BeEmpty();
        run.Output.Should().Contain("SOUQ_ALLOW_REMOTE_MIGRATE").And.Contain("REMOTE");
        run.Output.Should().NotContain(SentinelHost);
    }

    [Fact]
    public async Task Remote_run_with_the_flag_needs_the_exact_confirmation_phrase()
    {
        var run = await RunAsync(f =>
        {
            f.Environment["DIRECT_URL"] = $"postgresql://postgres@{SentinelHost}:5432/postgres";
            f.Environment["SOUQ_ALLOW_REMOTE_MIGRATE"] = "yes";
            f.Console.IsInteractive = true;
            f.Console.HiddenPasswords.Enqueue(Password);
            f.Console.HiddenPasswords.Enqueue(Password);
            f.Console.Lines.Enqueue("yes");
        });

        run.ExitCode.Should().Be(AdminBootstrapCli.ExitRefused);
        run.Calls.Should().BeEmpty();
        run.Output.Should().Contain("REMOTE");
        run.Output.Should().NotContain(SentinelHost).And.NotContain(Password).And.NotContain(Email);
    }

    [Fact]
    public async Task Remote_run_with_the_flag_and_exact_phrase_reaches_the_store_without_printing_the_host()
    {
        var run = await RunAsync(f =>
        {
            f.Environment["DIRECT_URL"] = $"postgresql://postgres@{SentinelHost}:5432/postgres";
            f.Environment["SOUQ_ALLOW_REMOTE_MIGRATE"] = "yes";
            f.Console.IsInteractive = true;
            f.Console.HiddenPasswords.Enqueue(Password);
            f.Console.HiddenPasswords.Enqueue(Password);
            f.Console.Lines.Enqueue(AdminBootstrapCli.RemoteConfirmationPhrase);
        }, bootstrap: (connection, _, _, _) =>
        {
            connection.Should().Contain(SentinelHost);
            return Task.FromResult(new AdminBootstrapResult(AdminBootstrapOutcome.RefusedAdminExists, null));
        });

        run.ExitCode.Should().Be(AdminBootstrapCli.ExitRefused);
        run.Console.Lines.Should().BeEmpty("the confirmation phrase was consumed");
        run.Console.Prompts.Should().ContainSingle(prompt => prompt.Contains("REMOTE"));
        run.Output.Should().Contain("an Admin account already exists");
        run.Output.Should().NotContain(SentinelHost).And.NotContain(Password).And.NotContain(Email);
    }

    [Fact]
    public async Task Ipv6_loopback_is_local_and_reaches_the_store()
    {
        var reached = false;

        var run = await RunAsync(
            f => f.Environment["DIRECT_URL"] = "postgresql://postgres@[::1]:55434/postgres",
            bootstrap: (_, _, _, _) =>
            {
                reached = true;
                return Task.FromResult(new AdminBootstrapResult(AdminBootstrapOutcome.RefusedAdminExists, null));
            });

        reached.Should().BeTrue();
        run.ExitCode.Should().Be(AdminBootstrapCli.ExitRefused);
        run.Output.Should().Contain("an Admin account already exists");
        run.Output.Should().NotContain("::1");
    }

    [Fact]
    public async Task Existing_email_outcome_is_a_refusal_line_without_data()
    {
        var run = await RunAsync(
            bootstrap: (_, _, _, _) => Task.FromResult(new AdminBootstrapResult(AdminBootstrapOutcome.RefusedEmailExists, null)));

        run.ExitCode.Should().Be(AdminBootstrapCli.ExitRefused);
        run.Output.Should().Contain("an account with that email already exists");
        run.Output.Should().NotContain(Email).And.NotContain(Password);
    }

    [Fact]
    public async Task Unexpected_exceptions_are_reported_by_type_only()
    {
        var run = await RunAsync(
            bootstrap: (_, _, _, _) => throw new InvalidOperationException($"secret message {Password} {Email}"));

        run.ExitCode.Should().Be(AdminBootstrapCli.ExitUnexpected);
        run.Output.Should().Contain("InvalidOperationException");
        run.Output.Should().NotContain(Password).And.NotContain(Email).And.NotContain("secret message");
        run.Output.Trim().Split('\n').Should().ContainSingle("the refusal is one short line");
    }

    [Fact]
    public async Task A_missing_connection_setting_is_refused_without_attempting_a_connection()
    {
        var run = await RunAsync(f =>
        {
            f.Environment.Remove("DIRECT_URL");
            f.Environment.Remove("DATABASE_URL");
        });

        run.ExitCode.Should().Be(AdminBootstrapCli.ExitRefused);
        run.Calls.Should().BeEmpty();
        run.Output.Should().Contain("DIRECT_URL");
        run.Output.Should().NotContain(Email).And.NotContain(Password);
    }

    private sealed record Call(string ConnectionString, string Email, string Password);

    private sealed class RunFixture
    {
        public Dictionary<string, string?> Environment { get; } = new(StringComparer.Ordinal);

        public FakeConsole Console { get; } = new();

        public List<string> Cleared { get; } = [];

        public List<Call> Calls { get; } = [];

        public int ExitCode { get; set; }

        public string Output => Console.Output;

        public string? ReadEnvironment(string name) => Environment.TryGetValue(name, out var value) ? value : null;

        public void ClearEnvironment(string name)
        {
            Cleared.Add(name);
            Environment.Remove(name);
        }

        public Task<AdminBootstrapResult> RecordAndSucceed(
            string connectionString,
            string email,
            string password,
            CancellationToken cancellationToken)
        {
            Calls.Add(new Call(connectionString, email, password));
            return Task.FromResult(new AdminBootstrapResult(AdminBootstrapOutcome.Created, Guid.NewGuid()));
        }
    }

    private sealed class FakeConsole : IAdminBootstrapConsole
    {
        public bool IsInteractive { get; set; }

        public Queue<string> HiddenPasswords { get; } = new();

        public Queue<string> Lines { get; } = new();

        public List<string> HiddenPrompts { get; } = [];

        public List<string> Prompts { get; } = [];

        private readonly StringBuilder _output = new();

        public string Output => _output.ToString();

        public void Write(string text)
        {
            Prompts.Add(text);
            _output.Append(text);
        }

        public void WriteLine(string text) => _output.AppendLine(text);

        public string? ReadLine() => Lines.Count > 0 ? Lines.Dequeue() : null;

        public string ReadHiddenPassword(string prompt)
        {
            HiddenPrompts.Add(prompt);
            Prompts.Add(prompt);
            _output.Append(prompt);
            return HiddenPasswords.Count > 0 ? HiddenPasswords.Dequeue() : string.Empty;
        }
    }
}

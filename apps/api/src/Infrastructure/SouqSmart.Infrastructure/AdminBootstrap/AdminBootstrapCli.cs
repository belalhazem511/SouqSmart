using Microsoft.EntityFrameworkCore;
using SouqSmart.Application.Features.Authentication;
using SouqSmart.Infrastructure.Persistence;
using SouqSmart.Infrastructure.Persistence.Stores;
using SouqSmart.Infrastructure.Security;

namespace SouqSmart.Infrastructure.AdminBootstrap;

/// <summary>
/// The one-time operator bootstrap flow: process-environment input, the local-host guard, the
/// one-time guard through <see cref="AdminBootstrapService"/>, a short fixed output line and a
/// stable exit code. No input value is ever printed.
/// </summary>
public static class AdminBootstrapCli
{
    public const string EmailVariable = "SOUQ_ADMIN_EMAIL";

    public const string PasswordVariable = "SOUQ_ADMIN_INITIAL_PASSWORD";

    public const string RemoteConfirmationPhrase = "REMOTE";

    public const int ExitSuccess = 0;

    public const int ExitUnexpected = 1;

    public const int ExitRefused = 2;

    public const int ExitValidation = 3;

    public static async Task<int> RunAsync(
        string[] args,
        IAdminBootstrapConsole console,
        Func<string, string?> environment,
        Action<string>? clearEnvironment = null,
        Func<string, string, string, CancellationToken, Task<AdminBootstrapResult>>? bootstrap = null,
        CancellationToken cancellationToken = default)
    {
        clearEnvironment ??= name => Environment.SetEnvironmentVariable(name, null);

        try
        {
            if (args.Length > 0)
            {
                console.WriteLine("Validation error: command-line arguments are not accepted.");
                return ExitValidation;
            }

            var email = environment(EmailVariable)?.Trim();
            string? password;

            if (console.IsInteractive)
            {
                var first = console.ReadHiddenPassword("Admin password: ");
                var second = console.ReadHiddenPassword("Confirm admin password: ");

                if (!string.Equals(first, second, StringComparison.Ordinal))
                {
                    console.WriteLine("Validation error: the passwords do not match.");
                    return ExitValidation;
                }

                password = first;
            }
            else
            {
                password = environment(PasswordVariable);
            }

            // The variable is read at most once and immediately removed from the process.
            clearEnvironment(PasswordVariable);

            var errors = AdminBootstrapValidation.Validate(email, password);
            if (errors.Count > 0)
            {
                console.WriteLine("Validation error: " + errors[0]);
                return ExitValidation;
            }

            var rawConnection = environment(DatabaseConnection.MigrationsVariable);
            if (string.IsNullOrWhiteSpace(rawConnection))
            {
                rawConnection = environment(DatabaseConnection.RuntimeVariable);
            }

            if (string.IsNullOrWhiteSpace(rawConnection))
            {
                console.WriteLine(
                    $"Refused: {DatabaseConnection.MigrationsVariable} or {DatabaseConnection.RuntimeVariable} must be set.");
                return ExitRefused;
            }

            string connectionString;
            try
            {
                connectionString = DatabaseConnection.FromPostgresUrl(rawConnection);
            }
            catch (InvalidOperationException)
            {
                // The parser message is not echoed: it could repeat a value from the setting.
                console.WriteLine("Refused: the database connection setting is not valid.");
                return ExitRefused;
            }

            if (!DatabaseConnection.IsLocalConnection(connectionString))
            {
                var allowed = string.Equals(
                    environment(DatabaseConnection.AllowRemoteMigrationsVariable)?.Trim(),
                    "yes",
                    StringComparison.OrdinalIgnoreCase);

                if (!allowed)
                {
                    console.WriteLine(
                        $"Refused: REMOTE database is blocked. Set {DatabaseConnection.AllowRemoteMigrationsVariable}=yes " +
                        "in this shell only for a deliberate REMOTE run.");
                    return ExitRefused;
                }

                if (!console.IsInteractive)
                {
                    console.WriteLine(
                        $"Refused: a REMOTE run needs {DatabaseConnection.AllowRemoteMigrationsVariable}=yes and the " +
                        $"interactive {RemoteConfirmationPhrase} confirmation phrase.");
                    return ExitRefused;
                }

                console.Write($"Type {RemoteConfirmationPhrase} to confirm a REMOTE database run: ");
                var phrase = console.ReadLine()?.Trim();

                if (!string.Equals(phrase, RemoteConfirmationPhrase, StringComparison.Ordinal))
                {
                    console.WriteLine("Refused: REMOTE confirmation did not match. Nothing was changed.");
                    return ExitRefused;
                }
            }

            var run = bootstrap ?? RunBootstrapAsync;
            var result = await run(connectionString, email!, password!, cancellationToken);

            switch (result.Outcome)
            {
                case AdminBootstrapOutcome.Created:
                    console.WriteLine("Admin created. Enrol 2FA through the API before using admin routes.");
                    return ExitSuccess;

                case AdminBootstrapOutcome.RefusedAdminExists:
                    console.WriteLine("Refused: an Admin account already exists.");
                    return ExitRefused;

                case AdminBootstrapOutcome.RefusedEmailExists:
                    console.WriteLine("Refused: an account with that email already exists.");
                    return ExitRefused;

                default:
                    console.WriteLine("Unexpected error: unknown bootstrap outcome.");
                    return ExitUnexpected;
            }
        }
        catch (Exception exception)
        {
            // Type name only: a message, inner exception or stack trace could carry a value.
            console.WriteLine($"Unexpected error: {exception.GetType().Name}.");
            return ExitUnexpected;
        }
    }

    private static async Task<AdminBootstrapResult> RunBootstrapAsync(
        string connectionString,
        string email,
        string password,
        CancellationToken cancellationToken)
    {
        var options = new DbContextOptionsBuilder<SouqSmartDbContext>()
            .UseNpgsql(connectionString)
            .Options;

        await using var db = new SouqSmartDbContext(options);
        var service = new AdminBootstrapService(new AdminBootstrapStore(db), new Pbkdf2PasswordHasher());

        return await service.BootstrapAsync(email, password, cancellationToken);
    }
}

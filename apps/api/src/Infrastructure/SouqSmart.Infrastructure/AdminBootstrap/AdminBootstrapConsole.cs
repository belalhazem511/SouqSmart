using System.Text;

namespace SouqSmart.Infrastructure.AdminBootstrap;

/// <summary>
/// Console surface used by <see cref="AdminBootstrapCli"/>. A fake implementation lets the tests
/// cover the interactive rules (hidden prompt, mismatched confirmation, remote phrase) without a
/// terminal.
/// </summary>
public interface IAdminBootstrapConsole
{
    bool IsInteractive { get; }

    void Write(string text);

    void WriteLine(string text);

    string? ReadLine();

    /// <summary>Reads a line without echoing it and without adding it to any history.</summary>
    string ReadHiddenPassword(string prompt);
}

public sealed class SystemAdminBootstrapConsole : IAdminBootstrapConsole
{
    public bool IsInteractive => !Console.IsInputRedirected && !Console.IsOutputRedirected;

    public void Write(string text) => Console.Out.Write(text);

    public void WriteLine(string text) => Console.Out.WriteLine(text);

    public string? ReadLine() => Console.ReadLine();

    public string ReadHiddenPassword(string prompt)
    {
        Console.Out.Write(prompt);

        var buffer = new StringBuilder();

        while (true)
        {
            var key = Console.ReadKey(intercept: true);

            if (key.Key == ConsoleKey.Enter)
            {
                Console.Out.WriteLine();
                break;
            }

            if (key.Key == ConsoleKey.Backspace)
            {
                if (buffer.Length > 0)
                {
                    buffer.Length--;
                }

                continue;
            }

            if (!char.IsControl(key.KeyChar))
            {
                buffer.Append(key.KeyChar);
            }
        }

        var value = buffer.ToString();
        buffer.Clear();
        return value;
    }
}

using DotNetEnv;

namespace SouqSmart.Infrastructure.Configuration;

/// <summary>
/// Loads the API's <c>.env</c> file during local development and design-time tooling.
/// </summary>
/// <remarks>
/// Search order:
/// <list type="number">
/// <item>the source <c>apps/api/.env</c>, found by walking up from the start directory to the
/// directory containing <c>SouqSmart.slnx</c> (this beats a stale copy in <c>bin/</c>);</item>
/// <item><c>.env</c> next to the running assembly (the build copies it there);</item>
/// <item><c>TraversePath()</c> from the current working directory, which is a no-op when no file
/// exists.</item>
/// </list>
/// Values are never clobbered: a real environment variable always wins, which keeps deployment
/// configuration authoritative. Percent-encoded or quoted values are handled by DotNetEnv.
/// </remarks>
public static class DotEnvFile
{
    private const string FileName = ".env";
    private const string WorkspaceMarker = "SouqSmart.slnx";

    public static void LoadIfPresent(string? startDirectory = null)
    {
        var start = startDirectory ?? AppContext.BaseDirectory;

        var source = FindSourceFile(start);
        if (source is not null)
        {
            Env.NoClobber().Load(source);
            return;
        }

        var local = Path.Combine(start, FileName);
        if (File.Exists(local))
        {
            Env.NoClobber().Load(local);
            return;
        }

        Env.NoClobber().TraversePath().Load();
    }

    private static string? FindSourceFile(string startDirectory)
    {
        var directory = new DirectoryInfo(Path.GetFullPath(startDirectory));

        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, WorkspaceMarker)))
            {
                var candidate = Path.Combine(directory.FullName, FileName);
                return File.Exists(candidate) ? candidate : null;
            }

            directory = directory.Parent;
        }

        return null;
    }
}

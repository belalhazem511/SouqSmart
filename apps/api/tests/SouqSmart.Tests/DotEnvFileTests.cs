using SouqSmart.Infrastructure.Configuration;

namespace SouqSmart.Tests;

/// <summary>
/// Tests for <see cref="DotEnvFile"/>. Every test uses a temporary directory and a unique variable
/// name so no real configuration (for example <c>DATABASE_URL</c>) is touched.
/// </summary>
public sealed class DotEnvFileTests
{
    private const string LoadedKey = "SOUQSMART_TEST_DOTENV_LOADED";
    private const string ClobberKey = "SOUQSMART_TEST_DOTENV_CLOBBER";
    private const string SourceKey = "SOUQSMART_TEST_DOTENV_SOURCE";

    [Fact]
    public void LoadsTheSourceFileFoundAboveTheStartDirectory()
    {
        WithTempWorkspace(workspace =>
        {
            WriteEnvFile(workspace, $"{LoadedKey}=from-source");
            var startDirectory = Directory.CreateDirectory(Path.Combine(workspace, "bin", "Debug")).FullName;

            DotEnvFile.LoadIfPresent(startDirectory);

            Environment.GetEnvironmentVariable(LoadedKey).Should().Be("from-source");
        }, LoadedKey);
    }

    [Fact]
    public void DoesNotOverrideAnExistingEnvironmentVariable()
    {
        WithTempWorkspace(workspace =>
        {
            Environment.SetEnvironmentVariable(ClobberKey, "from-environment");
            WriteEnvFile(workspace, $"{ClobberKey}=from-file");

            DotEnvFile.LoadIfPresent(workspace);

            Environment.GetEnvironmentVariable(ClobberKey).Should().Be("from-environment");
        }, ClobberKey);
    }

    [Fact]
    public void MissingFile_IsANoOp()
    {
        var directory = Directory.CreateTempSubdirectory("souq-dotenv-missing-").FullName;

        try
        {
            var act = () => DotEnvFile.LoadIfPresent(directory);

            act.Should().NotThrow();
            Environment.GetEnvironmentVariable(LoadedKey).Should().BeNull();
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void SourceFile_WinsOverAStaleCopyInTheBuildOutput()
    {
        WithTempWorkspace(workspace =>
        {
            WriteEnvFile(workspace, $"{SourceKey}=from-source");

            var outputDirectory = Directory.CreateDirectory(
                Path.Combine(workspace, "src", "bin", "Debug", "net10.0")).FullName;
            File.WriteAllText(
                Path.Combine(outputDirectory, ".env"),
                $"{SourceKey}=from-bin-copy");

            DotEnvFile.LoadIfPresent(outputDirectory);

            Environment.GetEnvironmentVariable(SourceKey).Should().Be("from-source");
        }, SourceKey);
    }

    private static void WriteEnvFile(string workspace, string contents)
    {
        File.WriteAllText(Path.Combine(workspace, "SouqSmart.slnx"), "<Solution />");
        File.WriteAllText(Path.Combine(workspace, ".env"), contents + Environment.NewLine);
    }

    private static void WithTempWorkspace(Action<string> test, string variable)
    {
        var workspace = Directory.CreateTempSubdirectory("souq-dotenv-").FullName;

        try
        {
            test(workspace);
        }
        finally
        {
            Environment.SetEnvironmentVariable(variable, null);
            Directory.Delete(workspace, recursive: true);
        }
    }
}

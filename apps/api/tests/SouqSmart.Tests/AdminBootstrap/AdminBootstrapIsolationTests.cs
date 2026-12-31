using FluentAssertions;

namespace SouqSmart.Tests.AdminBootstrap;

/// <summary>
/// Meta checks for the operator tool: nothing may reference it, no Dockerfile or publish output
/// may include it, and it is not an API route or controller feature.
/// </summary>
public sealed class AdminBootstrapIsolationTests
{
    private const string ToolName = "Souq.AdminBootstrap";

    private static string RepoRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "apps", "api", "SouqSmart.slnx")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("repository root (apps/api/SouqSmart.slnx) was not found above the test output");
    }

    private static IEnumerable<string> Files(string root, string pattern, Func<string, bool>? skip = null)
    {
        foreach (var path in Directory.EnumerateFiles(root, pattern, SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(root, path).Replace('\\', '/');
            if (relative.Contains("/node_modules/") || relative.Contains("/bin/") || relative.Contains("/obj/")
                || relative.StartsWith("node_modules/", StringComparison.Ordinal))
            {
                continue;
            }

            if (skip is not null && skip(relative))
            {
                continue;
            }

            yield return path;
        }
    }

    [Fact]
    public void The_tool_project_exists_and_references_only_the_application_and_infrastructure_projects()
    {
        var root = RepoRoot();
        var projectPath = Path.Combine(root, "tools", ToolName, $"{ToolName}.csproj");
        File.Exists(projectPath).Should().BeTrue("the console tool lives under tools/");

        var text = File.ReadAllText(projectPath);
        var references = System.Text.RegularExpressions.Regex
            .Matches(text, "ProjectReference\\s+Include=\"([^\"]+)\"")
            .Select(match => match.Groups[1].Value.Replace('\\', '/'))
            .ToArray();

        references.Should().OnlyContain(reference =>
            reference.EndsWith("SouqSmart.Application.csproj", StringComparison.Ordinal)
            || reference.EndsWith("SouqSmart.Infrastructure.csproj", StringComparison.Ordinal),
            "the tool may reference the application and infrastructure projects only");
    }

    [Fact]
    public void No_project_references_the_tool_project()
    {
        var root = RepoRoot();
        var toolProject = Path.Combine(root, "tools", ToolName, $"{ToolName}.csproj");
        var projects = Files(root, "*.csproj")
            .Where(project => !string.Equals(Path.GetFullPath(project), Path.GetFullPath(toolProject), StringComparison.OrdinalIgnoreCase))
            .ToArray();
        projects.Should().NotBeEmpty();

        foreach (var project in projects)
        {
            var text = File.ReadAllText(project);
            text.Should().NotContain(ToolName,
                $"{Path.GetRelativePath(root, project)} must not reference the operator tool");
        }
    }

    [Fact]
    public void No_dockerfile_or_docker_context_includes_the_tool()
    {
        var root = RepoRoot();
        var dockerfiles = Files(root, "Dockerfile*").ToArray();
        dockerfiles.Should().NotBeEmpty();

        foreach (var dockerfile in dockerfiles)
        {
            var text = File.ReadAllText(dockerfile);
            text.Should().NotContain(ToolName, $"{Path.GetRelativePath(root, dockerfile)} must not copy the tool");
            text.Should().NotContain("tools/Souq", $"{Path.GetRelativePath(root, dockerfile)} must not copy tools/");
        }

        // The only Dockerfile builds the API from context apps/api. tools/ is a sibling of apps/
        // and therefore outside the context; the defensive .dockerignore entry is asserted too.
        var dockerIgnore = Path.Combine(root, "apps", "api", ".dockerignore");
        File.Exists(dockerIgnore).Should().BeTrue();
        File.ReadAllLines(dockerIgnore).Select(line => line.Trim())
            .Should().Contain("tools", "the API Docker context must exclude tools defensively");
    }

    [Fact]
    public void The_api_publish_output_does_not_contain_the_tool()
    {
        var root = RepoRoot();
        var apiProjectDir = Path.Combine(root, "apps", "api", "src", "Presentation", "SouqSmart.API");
        var binDir = Path.Combine(apiProjectDir, "bin");

        if (Directory.Exists(binDir))
        {
            var toolFiles = Directory.EnumerateFiles(binDir, "*", SearchOption.AllDirectories)
                .Where(path => Path.GetFileName(path).Contains(ToolName, StringComparison.OrdinalIgnoreCase))
                .ToArray();

            toolFiles.Should().BeEmpty("the tool is not part of the API build or publish output");
        }

        var publishDir = Path.Combine(apiProjectDir, "publish");
        if (Directory.Exists(publishDir))
        {
            Directory.EnumerateFiles(publishDir, "*", SearchOption.AllDirectories)
                .Where(path => Path.GetFileName(path).Contains(ToolName, StringComparison.OrdinalIgnoreCase))
                .Should().BeEmpty("the tool is not part of the API publish output");
        }
    }

    [Fact]
    public void The_tool_is_not_an_api_route_or_controller_feature()
    {
        var root = RepoRoot();
        var controllers = Path.Combine(root, "apps", "api", "src", "Presentation", "SouqSmart.API", "Controllers");
        Directory.Exists(controllers).Should().BeTrue();

        foreach (var file in Directory.EnumerateFiles(controllers, "*.cs", SearchOption.AllDirectories))
        {
            File.ReadAllText(file).Should().NotContain("AdminBootstrap",
                "the bootstrap tool is an operator tool, not an API route or controller feature");
        }

        var program = Path.Combine(root, "tools", ToolName, "Program.cs");
        File.Exists(program).Should().BeTrue();
        File.ReadAllText(program).Should().NotContain("MapControllers");
    }
}

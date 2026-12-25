using System.Reflection;
using FluentAssertions;

namespace SouqSmart.Tests;

/// <summary>
/// CI gate robustness (S11 part 5). The workflow counts the database suite with
/// <c>--filter "Category=Database"</c> and compares the total with one integer in
/// <c>database-test-baseline.txt</c>. That count depends on the trait, not on a namespace, so a
/// test that moves to another namespace keeps its place. This meta-test (a unit test, it runs in
/// the non-database part of the suite) reads the same baseline file and counts the [Fact] methods
/// that carry <c>[Trait("Category", "Database")]</c>: a database test that loses its trait lowers
/// this count and fails here, and a new database test without a baseline update fails here too.
/// </summary>
public sealed class DatabaseTestInventoryTests
{
    [Fact]
    public void The_database_trait_selects_exactly_the_baseline_number_of_tests()
    {
        var baselinePath = FindBaseline();
        var lines = File.ReadAllLines(baselinePath)
            .Select(line => line.Trim())
            .Where(line => line.Length > 0 && !line.StartsWith('#'))
            .ToArray();
        lines.Should().ContainSingle("the baseline file holds exactly one integer");
        int.TryParse(lines[0], out var baseline).Should().BeTrue("the baseline is an integer");
        baseline.Should().BeGreaterThan(0);

        var assembly = typeof(DatabaseTestInventoryTests).Assembly;
        var databaseFacts = assembly.GetTypes()
            .Where(type => HasDatabaseTrait(type.GetCustomAttributesData()))
            .SelectMany(type => type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static))
            .Count(method => method.GetCustomAttributes(typeof(Xunit.FactAttribute), true).Any());

        databaseFacts.Should().Be(baseline,
            "the Category=Database trait must select exactly the baseline number of tests: a test that loses the trait, or a new database test without a baseline update, fails here even before CI");
    }

    private static bool HasDatabaseTrait(IEnumerable<CustomAttributeData> attributes)
    {
        foreach (var attribute in attributes)
        {
            if (attribute.AttributeType.FullName != "Xunit.TraitAttribute")
            {
                continue;
            }

            var values = attribute.ConstructorArguments.Select(argument => argument.Value as string).ToArray();
            if (values.Length == 2 && values[0] == "Category" && values[1] == "Database")
            {
                return true;
            }
        }

        return false;
    }

    private static string FindBaseline()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            var candidate = Path.Combine(directory.FullName, "database-test-baseline.txt");
            if (File.Exists(candidate))
            {
                return candidate;
            }

            directory = directory.Parent;
        }

        throw new FileNotFoundException("database-test-baseline.txt was not found above the test output directory");
    }
}

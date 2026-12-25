using System.Reflection;
using FluentAssertions;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace SouqSmart.Tests.S11.Database;

/// <summary>
/// Structural guard for the PERSISTENCE AUDIT (part 4). Every served mutating route (POST, PUT,
/// PATCH, DELETE) must have an entry in <see cref="PersistenceReadbackRegistry"/>. An entry with a
/// test name must point at an existing [Trait("Category","Database")] test. An entry marked as a
/// known gap (empty test name) is frozen by <see cref="PersistenceReadbackFrozenGaps"/>: the exact
/// gap route keys live in one file and the set may only shrink. A new mutating route fails until it
/// is added with a read-back test; a gap that is not in the frozen baseline fails; a covered entry
/// that names no existing Database test fails; the registry is compared with the real served route
/// table, so a stale row fails too.
/// </summary>
[Collection("s11-real-postgres")]
[Trait("Category", "Database")]
public sealed class PersistenceReadbackMetaTests(S11RealPostgresHost host)
{
    [Fact]
    public void Every_served_mutating_route_has_a_readback_entry_and_every_named_test_exists()
    {
        var served = host.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Select(endpoint => (Method: endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods.FirstOrDefault() ?? "?", Route: endpoint.RoutePattern.RawText ?? string.Empty))
            .Where(route => route.Method is "POST" or "PUT" or "PATCH" or "DELETE")
            .Select(route => route.Method + " " + route.Route)
            .OrderBy(x => x, StringComparer.Ordinal)
            .ToArray();

        var registry = PersistenceReadbackRegistry.Entries;
        served.Should().BeEquivalentTo(registry.Keys, "every mutating route needs one registry row; a new mutating route without a read-back decision must fail here");

        var assembly = typeof(PersistenceReadbackMetaTests).Assembly;
        foreach (var pair in registry)
        {
            if (string.IsNullOrEmpty(pair.Value)) continue;
            var name = pair.Value.Split('.')[^1];
            var methods = assembly.GetTypes()
                .SelectMany(type => type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static))
                .Where(method => method.Name == name && method.GetCustomAttributes(typeof(Xunit.FactAttribute), true).Any())
                .ToArray();
            methods.Should().ContainSingle("{0} names exactly one existing [Fact] read-back test", pair.Key);
            var traits = methods[0].DeclaringType!.GetCustomAttributesData()
                .Where(attribute => attribute.AttributeType.FullName == "Xunit.TraitAttribute")
                .SelectMany(attribute => attribute.ConstructorArguments.Select(argument => argument.Value as string ?? string.Empty))
                .ToArray();
            traits.Should().Contain("Category", "{0}: the read-back test must carry the Database trait", pair.Key);
            traits.Should().Contain("Database", "{0}: the read-back test must run against real PostgreSQL", pair.Key);
        }

        var gapList = registry.Where(entry => string.IsNullOrEmpty(entry.Value)).Select(entry => entry.Key).ToHashSet(StringComparer.Ordinal);
        gapList.Except(PersistenceReadbackFrozenGaps.Keys).Should().BeEmpty(
            "a route registered as a gap that is not in the frozen baseline is not allowed: cover it with a read-back test or remove the gap, the list may only shrink");
        PersistenceReadbackFrozenGaps.Keys.Except(gapList).Should().BeEmpty(
            "a key in the frozen baseline that is no longer a gap in the registry must be deleted from the baseline in the same commit");
        gapList.Should().HaveCount(PersistenceReadbackFrozenGaps.Keys.Count, "registry gaps and the frozen baseline must be the same set");
        PersistenceReadbackFrozenGaps.Keys.Count.Should().BeLessThanOrEqualTo(PersistenceReadbackFrozenGaps.Maximum,
            "the gap count never increases: a new mutating route must ship with a read-back test, not join the gaps");
    }
}

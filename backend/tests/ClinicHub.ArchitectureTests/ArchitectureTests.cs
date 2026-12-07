using System.Reflection;
using ClinicHub.Api.Common.Handlers;
using NetArchTest.Rules;

namespace ClinicHub.ArchitectureTests;

/// <summary>
/// Executable versions of the rules described in docs/adr/0001-vertical-slices.md.
/// The code base is a single project, so boundaries are expressed by namespace:
/// <c>Domain</c> (entities, pure rules) ← <c>Data</c> / <c>Common</c> (infrastructure, cross-cutting) ← <c>Features.*</c> (slices).
/// </summary>
public sealed class ArchitectureTests
{
    private const string Root = "ClinicHub.Api";
    private const string Domain = $"{Root}.Domain";
    private const string Data = $"{Root}.Data";
    private const string Common = $"{Root}.Common";
    private const string Features = $"{Root}.Features";

    private static readonly Assembly Api = typeof(IHandler).Assembly;

    public static TheoryData<string> FeatureNamespaces()
    {
        var data = new TheoryData<string>();
        foreach (var ns in AllFeatureNamespaces())
        {
            data.Add(ns);
        }
        return data;
    }

    [Theory]
    [MemberData(nameof(FeatureNamespaces))]
    public void A_feature_slice_does_not_depend_on_another_slice(string feature)
    {
        var otherSlices = AllFeatureNamespaces().Where(ns => ns != feature).ToArray();

        var result = Types.InAssembly(Api)
            .That().ResideInNamespace(feature)
            .ShouldNot().HaveDependencyOnAny(otherSlices)
            .GetResult();

        AssertSuccessful(result, $"{feature} must not reference other slices; move shared code to Common or Domain");
    }

    [Fact]
    public void Domain_has_no_dependencies_on_infrastructure_or_web()
    {
        var result = Types.InAssembly(Api)
            .That().ResideInNamespace(Domain)
            .ShouldNot().HaveDependencyOnAny(Data, Common, Features, "Microsoft.EntityFrameworkCore", "Microsoft.AspNetCore", "Dapper")
            .GetResult();

        AssertSuccessful(result, "Domain must stay persistence- and HTTP-agnostic");
    }

    [Fact]
    public void Infrastructure_does_not_depend_on_feature_slices()
    {
        var result = Types.InAssembly(Api)
            .That().ResideInNamespace(Data).Or().ResideInNamespace(Common)
            .ShouldNot().HaveDependencyOn(Features)
            .GetResult();

        AssertSuccessful(result, "Data and Common are shared by every slice and must not know about any of them");
    }

    [Fact]
    public void Handlers_live_in_a_feature_slice_and_are_sealed()
    {
        var result = Types.InAssembly(Api)
            .That().ImplementInterface(typeof(IHandler))
            .Should().ResideInNamespaceStartingWith(Features)
            .And().BeSealed()
            .And().HaveName("Handler")
            .GetResult();

        AssertSuccessful(result, "handlers are sealed nested 'Handler' classes inside a slice");
    }

    [Fact]
    public void Endpoint_mappings_are_static_classes_inside_slices()
    {
        var result = Types.InAssembly(Api)
            .That().HaveNameEndingWith("Endpoints")
            .Should().ResideInNamespaceStartingWith(Features)
            .And().BeStatic()
            .GetResult();

        AssertSuccessful(result, "each slice exposes a static XxxEndpoints class");
    }

    [Fact]
    public void Dapper_is_only_used_by_read_model_slices()
    {
        string[] allowed = [$"{Features}.Dashboard"];

        var result = Types.InAssembly(Api)
            .That().ResideInNamespaceStartingWith(Features)
            .And().DoNotResideInNamespaceMatching($"^({string.Join('|', allowed.Select(a => a.Replace(".", @"\.", StringComparison.Ordinal)))})")
            .ShouldNot().HaveDependencyOn("Dapper")
            .GetResult();

        AssertSuccessful(result, "transactional slices use EF Core; Dapper is reserved for reporting queries (ADR 0002)");
    }

    private static string[] AllFeatureNamespaces() =>
        Api.GetTypes()
            .Select(t => t.Namespace)
            .OfType<string>()
            .Where(ns => ns.StartsWith(Features + ".", StringComparison.Ordinal))
            .Select(ns => string.Join('.', ns.Split('.').Take(4))) // ClinicHub.Api.Features.<Slice>
            .Distinct()
            .Order(StringComparer.Ordinal)
            .ToArray();

    private static void AssertSuccessful(TestResult result, string because)
    {
        var offenders = result.FailingTypeNames ?? [];
        Assert.True(result.IsSuccessful, $"{because}. Offending types: {string.Join(", ", offenders)}");
    }
}

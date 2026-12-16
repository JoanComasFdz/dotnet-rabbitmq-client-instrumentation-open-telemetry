using System.Reflection;
using System.Text.RegularExpressions;
using InstrumentedRabbitMqDotNetClient.E2E.Infrastructure;

namespace InstrumentedRabbitMqDotNetClient.E2E.Shape;

/// <summary>
/// Checks every scenario against E2E-TEST-CODE-RULES.md (rules a and g), from its type and its own source, embedded in
/// the assembly. Needs no Docker.
/// </summary>
public sealed partial class ScenarioShapeTests
{
    private const string ScenariosNamespace = "InstrumentedRabbitMqDotNetClient.E2E.Scenarios";

    // What only Infrastructure/ may touch: a scenario calls Api, Jaeger, RabbitMq, Containers and Asserting.That.
    private static readonly string[] Forbidden =
        ["HttpClient", "Assert.", "Task.Delay", "Thread.Sleep", "Testcontainers", "JsonDocument", "http://", "https://"];

    public static TheoryData<string> Scenarios() =>
        new(ScenarioTypes().Select(type => type.FullName!));

    [Fact]
    public void ThereIsAtLeastOneScenario()
    {
        Assert.NotEmpty(ScenarioTypes());
    }

    [Theory, MemberData(nameof(Scenarios))]
    public void IsAPublicSealedTestsClassInItsDomainNamespace(string scenario)
    {
        var type = TypeOf(scenario);

        Assert.True(type.IsPublic && type.IsSealed, $"{type.Name} must be a public sealed class.");
        Assert.EndsWith("Tests", type.Name, StringComparison.Ordinal);
        Assert.Matches($@"^{Regex.Escape(ScenariosNamespace)}\.[A-Z][A-Za-z0-9]*$", type.Namespace);
    }

    [Theory, MemberData(nameof(Scenarios))]
    public void LivesInAFolderOfItsOwnUnderItsDomainFolder(string scenario)
    {
        var type = TypeOf(scenario);
        var domain = type.Namespace![(ScenariosNamespace.Length + 1)..];
        var expected = $"Scenarios/{domain}/{type.Name[..^"Tests".Length]}/{type.Name}.cs";

        Assert.True(
            SourcePaths().Contains(expected),
            $"{type.Name} must be in {expected}, but the scenarios are in: {string.Join(", ", SourcePaths())}.");
    }

    [Theory, MemberData(nameof(Scenarios))]
    public void EveryMethodIsAnAsyncScenarioWithoutParameters(string scenario)
    {
        var methods = TypeOf(scenario).GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly);

        Assert.NotEmpty(methods);
        Assert.All(methods, method =>
        {
            Assert.True(method.GetCustomAttribute<PlayAgainstContainersAttribute>() is not null, $"{method.Name} must be [PlayAgainstContainers].");
            Assert.Equal(typeof(Task), method.ReturnType);
            Assert.Empty(method.GetParameters());
        });
    }

    [Theory, MemberData(nameof(Scenarios))]
    public void CallsOnlyTheInfrastructurePropertiesAndAssertingThat(string scenario)
    {
        var source = SourceOf(TypeOf(scenario));

        Assert.All(Forbidden, forbidden => Assert.DoesNotContain(forbidden, source, StringComparison.Ordinal));
    }

    [Theory, MemberData(nameof(Scenarios))]
    public void ItsBodyIsAGivenThenAWhenAndAThenForEachRound(string scenario)
    {
        var bodies = SourceOf(TypeOf(scenario)).Split("[PlayAgainstContainers]").Skip(1);

        Assert.All(bodies, body =>
        {
            var marks = string.Concat(BlockMark().Matches(body).Select(match => match.Groups[1].Value[0]));
            Assert.Matches("^G?(WT)+$", marks);
        });
    }

    private static IReadOnlyList<Type> ScenarioTypes() =>
        typeof(BaseE2E).Assembly.GetTypes()
            .Where(type => type is { IsClass: true, IsAbstract: false } && type.IsSubclassOf(typeof(BaseE2E)))
            .OrderBy(type => type.FullName, StringComparer.Ordinal)
            .ToList();

    private static Type TypeOf(string scenario) => typeof(BaseE2E).Assembly.GetType(scenario)!;

    private static HashSet<string> SourcePaths() =>
        typeof(BaseE2E).Assembly.GetManifestResourceNames()
            .Where(name => name.Replace('\\', '/').StartsWith("Scenarios/", StringComparison.Ordinal))
            .Select(name => name.Replace('\\', '/'))
            .ToHashSet();

    private static string SourceOf(Type type)
    {
        var assembly = typeof(BaseE2E).Assembly;
        var resource = assembly.GetManifestResourceNames().Single(name => name.Replace('\\', '/').EndsWith($"/{type.Name}.cs", StringComparison.Ordinal));
        using var reader = new StreamReader(assembly.GetManifestResourceStream(resource)!);
        return reader.ReadToEnd();
    }

    [GeneratedRegex(@"^\s*// (Given|When|Then)\s*$", RegexOptions.Multiline)]
    private static partial Regex BlockMark();
}

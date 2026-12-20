using NetArchTest.Rules;
using Shipment.Application.Common;
using Shipment.Domain.Common;

namespace Shipment.Tests.Architecture;

/// <summary>The boundaries no compiler checks: one project holds every module (ADR 0008, 0013, 0014).</summary>
[Trait("verify", "architecture")]
public sealed class BoundaryTests
{
    /// <summary>The modules in the order of docs/domain.md: each reads itself and the ones before it.</summary>
    private static readonly string[] Modules =
    [
        "Platform",
        "Crm",
        "Catalog",
        "Carriers",
        "Compliance",
        "Ordering",
        "Dispatch",
        "Tracking",
        "Billing",
    ];

    public static TheoryData<string> LowerModules => [.. Modules[..^1]];

    [Theory]
    [MemberData(nameof(LowerModules))]
    public void A_module_does_not_know_the_modules_above_it(string module)
    {
        var above = Modules[(Array.IndexOf(Modules, module) + 1)..]
            .SelectMany(m => new[] { $"Shipment.Domain.{m}", $"Shipment.Application.{m}" })
            .ToArray();

        var result = Types
            .InAssemblies([typeof(Result).Assembly, typeof(IHandler).Assembly])
            .That()
            .ResideInNamespaceMatching($@"^Shipment\.(Domain|Application)\.{module}(\.|$)")
            .ShouldNot()
            .HaveDependencyOnAny(above)
            .GetResult();

        Assert.Empty(result.FailingTypeNames ?? []);
    }

    [Fact]
    public void The_domain_knows_no_database_and_no_web()
    {
        var result = Types
            .InAssembly(typeof(Result).Assembly)
            .ShouldNot()
            .HaveDependencyOnAny(
                "Microsoft.EntityFrameworkCore",
                "Microsoft.AspNetCore",
                "Npgsql",
                "Shipment.Persistence",
                "Shipment.Application"
            )
            .GetResult();

        Assert.Empty(result.FailingTypeNames ?? []);
    }

    [Fact]
    public void A_slice_does_not_call_another_slices_handler()
    {
        var handlers = typeof(IHandler)
            .Assembly.GetTypes()
            .Where(t => t.IsAssignableTo(typeof(IHandler)) && t.IsClass)
            .ToList();
        Assert.NotEmpty(handlers);

        Assert.DoesNotContain(handlers, h =>
            h.GetConstructors()
                .SelectMany(c => c.GetParameters())
                .Any(p => p.ParameterType.IsAssignableTo(typeof(IHandler)))
        );
    }
}

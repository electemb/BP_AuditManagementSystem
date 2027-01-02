using System.Reflection;
using Crm.Administration.Application;
using Crm.Administration.Contracts;
using Crm.Administration.Domain;
using Crm.Administration.Endpoints;
using Crm.Auditors.Application;
using Crm.Auditors.Contracts;
using Crm.Auditors.Domain;
using Crm.Auditors.Endpoints;
using Crm.Clients.Application;
using Crm.Clients.Contracts;
using Crm.Clients.Domain.Leads;
using Crm.Clients.Endpoints;
using Crm.Identity.Application;
using Crm.Identity.Contracts;
using Crm.Identity.Domain.Users;
using Crm.Identity.Endpoints;
using Crm.Portals.Application;
using Crm.Portals.Contracts;
using Crm.Portals.Domain;
using Crm.Portals.Endpoints;
using Crm.SharedKernel.Results;
using NetArchTest.Rules;

namespace Crm.ArchitectureTests;

/// <summary>
/// Dependencies point inwards: Endpoints and Infrastructure, then Application, then Domain.
/// A module sees another module only through that module's Contracts.
/// </summary>
public class LayeringTests
{
    private static readonly string[] ModuleNames = ["Identity", "Clients", "Portals", "Auditors", "Scheduling", "Administration"];

    public static TheoryData<string> Modules => [.. ModuleNames];

    [Theory]
    [MemberData(nameof(Modules))]
    public void Domain_depends_on_no_other_layer(string module) =>
        AssertNoDependency(Assemblies(module).Domain,
            [
                .. Layers(module, "Application", "Infrastructure", "Endpoints", "Contracts"), .. OtherModules(module),
                "Microsoft.EntityFrameworkCore", "Microsoft.AspNetCore.Http",
            ]);

    [Theory]
    [MemberData(nameof(Modules))]
    public void Application_does_not_depend_on_infrastructure_or_the_web(string module) =>
        AssertNoDependency(Assemblies(module).Application,
            [
                .. Layers(module, "Infrastructure", "Endpoints"), .. OtherModulesExceptContracts(module),
                "Microsoft.EntityFrameworkCore", "Npgsql", "Microsoft.AspNetCore.Http",
            ]);

    [Theory]
    [MemberData(nameof(Modules))]
    public void Contracts_depend_on_nothing_inside_the_module(string module) =>
        AssertNoDependency(Assemblies(module).Contracts,
            [.. Layers(module, "Domain", "Application", "Infrastructure", "Endpoints"), .. OtherModules(module)]);

    [Theory]
    [MemberData(nameof(Modules))]
    public void Endpoints_reach_the_database_only_through_the_application(string module) =>
        AssertNoDependency(Assemblies(module).Endpoints,
            [.. Layers(module, "Infrastructure"), .. OtherModulesExceptContracts(module), "Microsoft.EntityFrameworkCore", "Npgsql"]);

    [Fact]
    public void The_shared_kernel_knows_no_module() =>
        AssertNoDependency(typeof(Result).Assembly,
            [.. ModuleNames.Select(m => $"Crm.{m}"), "Crm.Web", "Crm.Infrastructure", "Microsoft.AspNetCore"]);

    private static (Assembly Domain, Assembly Application, Assembly Contracts, Assembly Endpoints) Assemblies(string module) =>
        module switch
        {
            "Identity" => (typeof(User).Assembly, typeof(IdentityModuleOptions).Assembly, typeof(Permissions).Assembly, typeof(IdentityEndpoints).Assembly),
            "Clients" => (typeof(Lead).Assembly, typeof(ClientAccess).Assembly, typeof(LeadRequest).Assembly, typeof(ClientsEndpoints).Assembly),

            "Auditors" => (typeof(Auditor).Assembly, typeof(AuditorAccess).Assembly, typeof(AuditorRequest).Assembly, typeof(AuditorsEndpoints).Assembly),
            "Scheduling" => (typeof(Crm.Scheduling.Domain.Audit).Assembly, typeof(Crm.Scheduling.Application.SchedulingAccess).Assembly, typeof(Crm.Scheduling.Contracts.OfferLine).Assembly, typeof(Crm.Scheduling.Endpoints.SchedulingEndpoints).Assembly),

            "Administration" => (typeof(MessageTemplate).Assembly, typeof(TemplateService).Assembly, typeof(AuditLogItem).Assembly, typeof(AdministrationEndpoints).Assembly),
            "Portals" => (typeof(Scheme).Assembly, typeof(SchemeService).Assembly, typeof(ISchemeDirectory).Assembly, typeof(PortalsEndpoints).Assembly),
            _ => throw new ArgumentOutOfRangeException(nameof(module)),
        };

    private static IEnumerable<string> Layers(string module, params string[] layers) => layers.Select(l => $"Crm.{module}.{l}");

    private static IEnumerable<string> OtherModules(string module) =>
        ModuleNames.Where(m => m != module).Select(m => $"Crm.{m}");

    private static IEnumerable<string> OtherModulesExceptContracts(string module) =>
        ModuleNames.Where(m => m != module).SelectMany(m => Layers(m, "Domain", "Application", "Infrastructure", "Endpoints"));

    private static void AssertNoDependency(Assembly assembly, string[] forbidden)
    {
        var result = Types.InAssembly(assembly).ShouldNot().HaveDependencyOnAny(forbidden).GetResult();

        Assert.True(
            result.IsSuccessful,
            $"{assembly.GetName().Name} must not depend on {string.Join(", ", forbidden)}. "
            + $"Offending types: {string.Join(", ", result.FailingTypeNames ?? [])}");
    }
}

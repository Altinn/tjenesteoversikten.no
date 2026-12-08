using System.Text;
using Altinn.Authorization.Api.Contracts.AccessManagement;
using AltinnServiceCatalogue.PolicyStatistics;

namespace AltinnServiceCatalogue.Server.Tests;

public class Altinn2RoleUsageStatisticsTests
{
    [Theory]
    [InlineData("UTIN", "UTIN")]
    [InlineData("PRIV,UTIN", "UTIN")]
    [InlineData("SELN,UTIN", "UTIN")]
    [InlineData("DAGL,UTIN", "UTIN")]
    [InlineData("PRIV,DAGL,UTIN", "UTIN")]
    public async Task Includes_resources_with_at_least_one_role_being_phased_out(
        string roleList,
        string expectedRoleList)
    {
        var result = await ScanAsync(CreatePolicy(roleList.Split(',')));

        Assert.Equal(1, result.Altinn2RoleResourceCount);
        var resource = Assert.Single(Assert.Single(result.Altinn2RoleGroups).Resources);
        Assert.Equal(
            expectedRoleList.Split(',').OrderBy(static code => code, StringComparer.OrdinalIgnoreCase),
            resource.Altinn2RoleCodes);
        Assert.False(resource.HasAccessPackages);
    }

    [Theory]
    [InlineData("PRIV")]
    [InlineData("SELN")]
    [InlineData("DAGL")]
    [InlineData("PRIV,DAGL")]
    [InlineData("SELN,DAGL")]
    public async Task Excludes_resources_with_only_persistent_or_er_roles(string roleList)
    {
        var result = await ScanAsync(CreatePolicy(roleList.Split(',')));

        Assert.Equal(0, result.Altinn2RoleResourceCount);
        Assert.Empty(result.Altinn2RoleGroups);
    }

    [Fact]
    public async Task Excludes_migrated_apps_even_with_roles_being_phased_out()
    {
        var result = await ScanAsync(CreatePolicy(["UTIN"]), "MigratedApp");

        Assert.Equal(0, result.Altinn2RoleResourceCount);
        Assert.Empty(result.Altinn2RoleGroups);
    }

    [Fact]
    public async Task Includes_resources_that_also_have_access_packages()
    {
        var result = await ScanAsync(CreatePolicy(["UTIN"], ["skattegrunnlag"]));

        Assert.Equal(1, result.Altinn2RoleResourceCount);
        Assert.Equal(0, result.Altinn2RoleOnlyResourceCount);
        var resource = Assert.Single(Assert.Single(result.Altinn2RoleGroups).Resources);
        Assert.True(resource.HasAccessPackages);
        Assert.Equal(["UTIN"], resource.Altinn2RoleCodes);
    }

    [Theory]
    [InlineData("UTINN", "business", 1, 0)]
    [InlineData("utinn", "BUSINESS,urn:altinn:accesspackage:business", 1, 0)]
    [InlineData("UTINN", "business,guardian", 0, 0)]
    [InlineData("UTINN", "business,unknown", 0, 1)]
    [InlineData("UTINN", "", 0, 0)]
    [InlineData("DAGL", "business", 0, 0)]
    [InlineData("PRIV", "business", 0, 0)]
    [InlineData("EKTJ", "business", 0, 0)]
    [InlineData("ECKEYROLE", "business", 0, 0)]
    [InlineData("A0286", "business", 0, 0)]
    [InlineData("A0236", "business", 1, 0)]
    public async Task Counts_only_roles_inherited_from_priv_with_known_business_packages(
        string role, string packages, int count, int unclassified)
    {
        var xml = CreatePolicy([role], packages.Split(',', StringSplitOptions.RemoveEmptyEntries))
            .Replace("1.0:function:string-equal", "3.0:function:string-equal-ignore-case");
        var result = await ScanAsync(xml, packageAudience: await LoadPackageAudience());
        var statistic = Assert.IsType<PolicyBusinessPackageStatisticsDto>(result.BusinessPackagesWithoutCitizenPackage);
        Assert.Equal(count, statistic.ResourceCount);
        Assert.Equal(unclassified, statistic.UnclassifiedResourceCount);
        if (count > 0)
        {
            var row = Assert.Single(statistic.Resources);
            Assert.Equal([role.ToUpperInvariant()], row.Altinn2RoleCodes);
            Assert.Equal(["urn:altinn:accesspackage:business"], row.BusinessPackageUrns);
        }
    }

    [Theory]
    [InlineData("Permit", 0)]
    [InlineData("Deny", 1)]
    public async Task Checks_citizen_packages_across_all_permit_rules(string effect, int count)
    {
        var xml = CreatePolicy(["UTINN"], ["business"]).Replace("</Policy>", $$"""
            <Rule RuleId="urn:altinn:rule:guardian" Effect="{{effect}}">
              <Target><AnyOf><AllOf>{{CreateMatch("guardian", "urn:altinn:accesspackage")}}</AllOf></AnyOf></Target>
            </Rule></Policy>
            """);
        var result = await ScanAsync(xml, packageAudience: await LoadPackageAudience());
        Assert.Equal(count, result.BusinessPackagesWithoutCitizenPackage!.ResourceCount);
    }

    [Theory]
    [InlineData("Permit", "urn:altinn:rolecode", "pRiV", true)]
    [InlineData("Permit", "urn:altinn:role", "privatperson", true)]
    [InlineData("Deny", "urn:altinn:rolecode", "PRIV", false)]
    [InlineData("Permit", "urn:altinn:rolecode", "PRIUT", false)]
    public async Task Distinguishes_explicit_priv_from_inherited_roles(string effect, string attribute,
        string value, bool expected)
    {
        var xml = CreatePolicy(["UTINN"], ["business"]).Replace("</Policy>", $$"""
            <Rule RuleId="urn:altinn:rule:extra" Effect="{{effect}}">
              <Target><AnyOf><AllOf>{{CreateMatch(value, attribute)}}</AllOf></AnyOf></Target>
            </Rule></Policy>
            """);
        var result = await ScanAsync(xml, packageAudience: await LoadPackageAudience());
        var row = Assert.Single(result.BusinessPackagesWithoutCitizenPackage!.Resources);
        Assert.Equal(expected, row.HasExplicitPriv);
    }

    private static Task<PolicyPackageAudience?> LoadPackageAudience()
    {
        return PolicyPackageAudience.LoadAsync(() => Task.FromResult<List<AreaGroupDto>>([new() { Areas = [new() { Packages = [
            new() { Urn = "urn:altinn:accesspackage:business", Type = new() { Name = "Organisasjon" } },
            new() { Urn = "urn:altinn:accesspackage:guardian", Type = new() { Name = "Person" } }
        ] }] }]), CancellationToken.None);
    }

    private static Task<PolicyStatisticsDto> ScanAsync(string policyXml, string resourceType = "AltinnApp",
        PolicyPackageAudience? packageAudience = null)
    {
        var metadata = new[]
        {
            new PolicyResourceMetadataDto(
                "resource-1",
                new Dictionary<string, string> { ["nb"] = "Test" },
                "owner",
                new Dictionary<string, string> { ["nb"] = "Owner" },
                resourceType)
        };

        return PolicyStatisticsScanner.ScanAsync(
            "prod",
            metadata,
            (_, _) => Task.FromResult<Stream>(
                new MemoryStream(Encoding.UTF8.GetBytes(policyXml))),
            CancellationToken.None,
            erLegacyRoleCodes: new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "DAGL" },
            packageAudience: packageAudience);
    }

    private static string CreatePolicy(
        IEnumerable<string> roles,
        IEnumerable<string>? accessPackages = null)
    {
        var matches = string.Join(
            Environment.NewLine,
            roles.Select(role => CreateMatch(role, "urn:altinn:rolecode"))
                .Concat((accessPackages ?? []).Select(package =>
                    CreateMatch(package, "urn:altinn:accesspackage"))));

        return $$"""
            <?xml version="1.0" encoding="utf-8"?>
            <Policy xmlns="urn:oasis:names:tc:xacml:3.0:core:schema:wd-17"
              PolicyId="urn:altinn:policy:test"
              Version="1.0"
              RuleCombiningAlgId="{{PolicyStatisticsScanner.DefaultRuleCombiningAlgorithm}}">
              <Target />
              <Rule RuleId="urn:altinn:rule:test" Effect="Permit">
                <Target>
                  <AnyOf><AllOf>{{matches}}</AllOf></AnyOf>
                </Target>
              </Rule>
            </Policy>
            """;
    }

    private static string CreateMatch(string value, string attributeId) =>
        $$"""
          <Match MatchId="urn:oasis:names:tc:xacml:1.0:function:string-equal">
            <AttributeValue DataType="http://www.w3.org/2001/XMLSchema#string">{{value}}</AttributeValue>
            <AttributeDesignator
              AttributeId="{{attributeId}}"
              Category="urn:oasis:names:tc:xacml:1.0:subject-category:access-subject"
              DataType="http://www.w3.org/2001/XMLSchema#string"
              MustBePresent="false" />
          </Match>
          """;
}

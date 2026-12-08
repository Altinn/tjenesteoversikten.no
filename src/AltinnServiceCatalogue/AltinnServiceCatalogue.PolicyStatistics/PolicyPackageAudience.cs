using System.Text.Json;
using System.Xml.Linq;
using Altinn.Authorization.Api.Contracts.AccessManagement;

namespace AltinnServiceCatalogue.PolicyStatistics;

public sealed class PolicyPackageAudience
{
    private const string PackageAttribute = "urn:altinn:accesspackage";
    private const string RoleAttribute = "urn:altinn:rolecode";
    private const string Subject = "urn:oasis:names:tc:xacml:1.0:subject-category:access-subject";
    private const string StringEqual = "urn:oasis:names:tc:xacml:1.0:function:string-equal";
    private const string StringEqualIgnoreCase = "urn:oasis:names:tc:xacml:3.0:function:string-equal-ignore-case";
    private readonly HashSet<string> legacyRoles;
    private readonly Dictionary<string, string?> packageTypes;

    private PolicyPackageAudience(IEnumerable<RoleDto> roles, IEnumerable<AreaGroupDto> groups)
    {
        // EKTJ represents explicitly delegated service rights. The role itself cannot be delegated.
        legacyRoles = roles.Where(role => role.Provider?.Code == "sys-altinn2" && !role.IsKeyRole
                && !string.IsNullOrWhiteSpace(role.Code)
                && !role.Code.Equals("ektj", StringComparison.OrdinalIgnoreCase))
            .Select(role => role.Code).ToHashSet(StringComparer.OrdinalIgnoreCase);
        packageTypes = groups.SelectMany(group => group.Areas ?? [])
            .SelectMany(area => area.Packages ?? [])
            .Where(package => !string.IsNullOrWhiteSpace(package.Urn))
            .ToDictionary(package => package.Urn, package => package.Type?.Name, StringComparer.OrdinalIgnoreCase);
    }

    public static async Task<PolicyPackageAudience?> LoadAsync(IEnumerable<RoleDto> roles,
        Func<Task<List<AreaGroupDto>>> fetchPackages, CancellationToken ct)
    {
        try
        {
            var catalog = new PolicyPackageAudience(roles, await fetchPackages());
            return catalog.legacyRoles.Count > 0 && catalog.packageTypes.Count > 0 ? catalog : null;
        }
        catch (HttpRequestException) { return null; }
        catch (JsonException) { return null; }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { return null; }
    }

    internal (PolicyBusinessPackageResourceDto? Finding, bool Unclassified) Analyze(
        XElement policy, PolicyResourceMetadataDto resource)
    {
        var ns = policy.Name.Namespace;
        var permits = policy.Elements(ns + "Rule").Where(rule => (string?)rule.Attribute("Effect") == "Permit").ToArray();
        if (permits.Length == 0) return (null, false);
        var matches = policy.Elements(ns + "Target").Concat(permits.Elements(ns + "Target"))
            .Elements(ns + "AnyOf").Elements(ns + "AllOf").Elements(ns + "Match");
        var roles = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        var businessPackages = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        var unknownPackage = false;
        foreach (var match in matches)
        {
            var designator = match.Element(ns + "AttributeDesignator");
            if ((string?)designator?.Attribute("Category") != Subject) continue;
            var attribute = (string?)designator.Attribute("AttributeId");
            if (attribute != RoleAttribute && attribute != PackageAttribute) continue;
            var value = match.Element(ns + "AttributeValue")?.Value.Trim() ?? "";
            var prefix = attribute + ":";
            var code = value.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) ? value[prefix.Length..] : value;
            if ((string?)match.Attribute("MatchId") is not (StringEqual or StringEqualIgnoreCase))
            {
                if (attribute == PackageAttribute) unknownPackage = true;
                continue;
            }
            if (attribute == RoleAttribute)
            {
                if (legacyRoles.Contains(code)) roles.Add(code.ToUpperInvariant());
                continue;
            }
            var urn = prefix + code.ToLowerInvariant();
            packageTypes.TryGetValue(urn, out var type);
            switch (type)
            {
                case "Person": return (null, false);
                case "Organisasjon": case "Organization": businessPackages.Add(urn); break;
                default: unknownPackage = true; break;
            }
        }
        if (roles.Count == 0) return (null, false);
        if (unknownPackage) return (null, true);
        return businessPackages.Count == 0 ? (null, false)
            : (new PolicyBusinessPackageResourceDto(resource, roles.ToArray(), businessPackages.ToArray()), false);
    }
}

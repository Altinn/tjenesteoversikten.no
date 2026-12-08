using System.Text.Json;
using System.Xml.Linq;
using Altinn.Authorization.Api.Contracts.AccessManagement;

namespace AltinnServiceCatalogue.PolicyStatistics;

public sealed class PolicyPackageAudience
{
    private const string PackageAttribute = "urn:altinn:accesspackage";
    private const string RoleAttribute = "urn:altinn:rolecode";
    private const string AltinnRoleAttribute = "urn:altinn:role";
    private const string Subject = "urn:oasis:names:tc:xacml:1.0:subject-category:access-subject";
    private const string StringEqual = "urn:oasis:names:tc:xacml:1.0:function:string-equal";
    private const string StringEqualIgnoreCase = "urn:oasis:names:tc:xacml:3.0:function:string-equal-ignore-case";
    // Altinn II role definitions with PRIV (RoleDefinitionId 82) in ParentRoleDefinitionIds.
    // https://github.com/Altinn/altinn-studio-docs/blob/23c24b89a5b8c9d70f9726e232b85d157a033aa3/content/authorization/reference/architecture/accesscontrol/roletypes.json
    private static readonly HashSet<string> RolesInheritedFromPriv = new(StringComparer.OrdinalIgnoreCase)
    {
        "A0212", "A0236", "A0278", "A0282", "ADMAI", "BOADM", "KOMAB", "LOPER",
        "PAVAD", "PRIUT", "REGNA", "SISKD", "UILUF", "UTINN", "UTOMR"
    };
    private readonly Dictionary<string, string?> packageTypes;

    private PolicyPackageAudience(IEnumerable<AreaGroupDto> groups)
    {
        packageTypes = groups.SelectMany(group => group.Areas ?? [])
            .SelectMany(area => area.Packages ?? [])
            .Where(package => !string.IsNullOrWhiteSpace(package.Urn))
            .ToDictionary(package => package.Urn, package => package.Type?.Name, StringComparer.OrdinalIgnoreCase);
    }

    public static async Task<PolicyPackageAudience?> LoadAsync(Func<Task<List<AreaGroupDto>>> fetchPackages,
        CancellationToken ct)
    {
        try
        {
            var catalog = new PolicyPackageAudience(await fetchPackages());
            return catalog.packageTypes.Count > 0 ? catalog : null;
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
        var hasExplicitPriv = false;
        foreach (var match in matches)
        {
            var designator = match.Element(ns + "AttributeDesignator");
            if ((string?)designator?.Attribute("Category") != Subject) continue;
            var attribute = (string?)designator.Attribute("AttributeId");
            if (attribute is not (RoleAttribute or AltinnRoleAttribute or PackageAttribute)) continue;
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
                hasExplicitPriv |= code.Equals("PRIV", StringComparison.OrdinalIgnoreCase);
                if (RolesInheritedFromPriv.Contains(code)) roles.Add(code.ToUpperInvariant());
                continue;
            }
            if (attribute == AltinnRoleAttribute)
            {
                hasExplicitPriv |= code.Equals("privatperson", StringComparison.OrdinalIgnoreCase);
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
            : (new PolicyBusinessPackageResourceDto(resource, roles.ToArray(), businessPackages.ToArray(), hasExplicitPriv), false);
    }
}

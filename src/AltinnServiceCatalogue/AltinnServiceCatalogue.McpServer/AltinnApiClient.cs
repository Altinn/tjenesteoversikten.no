using System.Collections.Concurrent;
using System.Net.Http.Json;
using System.Text.Json;
using Altinn.Authorization.Api.Contracts.AccessManagement;
using Altinn.Authorization.Api.Contracts.ResourceRegistry;
using Altinn.ResourceRegistry.Core.Models;
using AltinnServiceCatalogue.PolicyStatistics;

namespace AltinnServiceCatalogue.McpServer;

public class AltinnApiClient
{
    private const string ProdBaseUrl = "https://platform.altinn.no";
    private const string Tt02BaseUrl = "https://platform.tt02.altinn.no";

    /// <summary>Default Altinn environment for tool calls. Production unless explicitly overridden.</summary>
    public const string DefaultEnvironment = "prod";

    private const string ResourceRegistryBase = "/resourceregistry/api/v1/resource";
    private const string MetadataBase = "/accessmanagement/api/v1/meta";
    private static readonly TimeSpan PolicyStatisticsCacheDuration = TimeSpan.FromMinutes(30);

    /// <summary>Resolve the platform base URL for an environment. Anything other than "tt02" maps to production.</summary>
    private static string BaseUrlFor(string? environment) =>
        string.Equals(environment, "tt02", StringComparison.OrdinalIgnoreCase) ? Tt02BaseUrl : ProdBaseUrl;

    internal static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = true
    };

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ConcurrentDictionary<string, CachedPolicyStatistics> _policyStatisticsCache =
        new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, SemaphoreSlim> _policyStatisticsLocks =
        new(StringComparer.OrdinalIgnoreCase);
    private sealed record CachedPolicyStatistics(DateTimeOffset ExpiresAt, PolicyStatisticsDto Value);

    public AltinnApiClient(IHttpClientFactory httpClientFactory)
    {
        _httpClientFactory = httpClientFactory;
    }

    private HttpClient CreateClient() => _httpClientFactory.CreateClient("Altinn");

    // Resource Registry

    public async Task<List<ServiceResource>> GetResourceListAsync(bool includeApps = false, bool includeAltinn2 = false, string environment = DefaultEnvironment, CancellationToken ct = default)
    {
        using var client = CreateClient();
        var url = $"{BaseUrlFor(environment)}{ResourceRegistryBase}/resourcelist?includeMigratedApps=true&includeApps={B(includeApps)}&includeAltinn2={B(includeAltinn2)}";
        return await client.GetFromJsonAsync<List<ServiceResource>>(url, JsonOptions, ct) ?? [];
    }

    public async Task<PolicyStatisticsDto> GetPolicyStatisticsAsync(
        string environment = DefaultEnvironment,
        CancellationToken ct = default)
    {
        var normalizedEnvironment = string.Equals(environment, "tt02", StringComparison.OrdinalIgnoreCase)
            ? "tt02"
            : DefaultEnvironment;
        if (_policyStatisticsCache.TryGetValue(normalizedEnvironment, out var cached)
            && cached.ExpiresAt > DateTimeOffset.UtcNow)
        {
            return cached.Value;
        }

        var cacheLock = _policyStatisticsLocks.GetOrAdd(
            normalizedEnvironment,
            static _ => new SemaphoreSlim(1, 1));
        await cacheLock.WaitAsync(ct);
        try
        {
            if (_policyStatisticsCache.TryGetValue(normalizedEnvironment, out cached)
                && cached.ExpiresAt > DateTimeOffset.UtcNow)
            {
                return cached.Value;
            }

            var resources = await GetResourceListAsync(
                includeApps: true,
                includeAltinn2: true,
                normalizedEnvironment,
                ct);
            var roles = await GetRolesAsync(normalizedEnvironment, ct);
            var packageAudience = await PolicyPackageAudience.LoadAsync(roles,
                () => ExportPackagesAsync(normalizedEnvironment, ct), ct);
            var erLegacyRoleCodes = roles
                .Where(static role => !string.IsNullOrWhiteSpace(role.LegacyRoleCode)
                    && (string.Equals(role.Provider?.Code, "sys-ccr", StringComparison.OrdinalIgnoreCase)
                        || role.Urn?.StartsWith(
                            "urn:altinn:external-role:ccr:",
                            StringComparison.OrdinalIgnoreCase) == true))
                .Select(static role => role.LegacyRoleCode)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            var result = await PolicyStatisticsScanner.ScanAsync(
                normalizedEnvironment,
                resources.Select(static resource => new PolicyResourceMetadataDto(
                    resource.Identifier ?? string.Empty,
                    resource.Title ?? new Dictionary<string, string>(),
                    resource.HasCompetentAuthority?.Orgcode
                        ?? resource.HasCompetentAuthority?.Organization
                        ?? string.Empty,
                    resource.HasCompetentAuthority?.Name ?? new Dictionary<string, string>(),
                    resource.ResourceType.ToString())),
                (id, token) => GetResourcePolicyStreamAsync(id, normalizedEnvironment, token),
                ct,
                erLegacyRoleCodes: erLegacyRoleCodes, packageAudience: packageAudience);

            _policyStatisticsCache[normalizedEnvironment] = new CachedPolicyStatistics(
                DateTimeOffset.UtcNow.Add(PolicyStatisticsCacheDuration),
                result);
            return result;
        }
        finally
        {
            cacheLock.Release();
        }
    }

    private async Task<Stream> GetResourcePolicyStreamAsync(
        string id,
        string environment,
        CancellationToken ct)
    {
        using var client = CreateClient();
        using var response = await client.GetAsync(
            $"{BaseUrlFor(environment)}{ResourceRegistryBase}/{Uri.EscapeDataString(id)}/policy",
            HttpCompletionOption.ResponseHeadersRead,
            ct);
        response.EnsureSuccessStatusCode();

        var copy = new MemoryStream();
        await response.Content.CopyToAsync(copy, ct);
        copy.Position = 0;
        return copy;
    }

    public async Task<ServiceResource?> GetResourceAsync(string id, string environment = DefaultEnvironment, CancellationToken ct = default)
    {
        using var client = CreateClient();
        var url = $"{BaseUrlFor(environment)}{ResourceRegistryBase}/{Uri.EscapeDataString(id)}";
        return await client.GetFromJsonAsync<ServiceResource>(url, JsonOptions, ct);
    }

    public async Task<List<ServiceResource>> SearchResourcesAsync(string? id = null, string? title = null, string? description = null, string? resourceType = null, string? keyword = null, string? reference = null, string environment = DefaultEnvironment, CancellationToken ct = default)
    {
        using var client = CreateClient();
        var queryParts = new List<string>();
        if (id != null) queryParts.Add($"Id={Uri.EscapeDataString(id)}");
        if (title != null) queryParts.Add($"Title={Uri.EscapeDataString(title)}");
        if (description != null) queryParts.Add($"Description={Uri.EscapeDataString(description)}");
        if (resourceType != null) queryParts.Add($"ResourceType={Uri.EscapeDataString(resourceType)}");
        if (keyword != null) queryParts.Add($"Keyword={Uri.EscapeDataString(keyword)}");
        if (reference != null) queryParts.Add($"Reference={Uri.EscapeDataString(reference)}");
        var query = queryParts.Count > 0 ? "?" + string.Join("&", queryParts) : "";
        var url = $"{BaseUrlFor(environment)}{ResourceRegistryBase}/Search{query}";
        return await client.GetFromJsonAsync<List<ServiceResource>>(url, JsonOptions, ct) ?? [];
    }

    public async Task<OrgList?> GetOrgsAsync(string environment = DefaultEnvironment, CancellationToken ct = default)
    {
        using var client = CreateClient();
        var url = $"{BaseUrlFor(environment)}{ResourceRegistryBase}/orgs";
        return await client.GetFromJsonAsync<OrgList>(url, JsonOptions, ct);
    }

    // Policy endpoints use raw stream pass-through to avoid UrnJsonTypeValue serialization issues
    public async Task<string> GetResourcePolicyRightsAsync(string id, string language = "nb", string environment = DefaultEnvironment, CancellationToken ct = default)
    {
        using var client = CreateClient();
        var url = $"{BaseUrlFor(environment)}/resourceregistry/api/v2/resource/{Uri.EscapeDataString(id)}/policy/rights";
        var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Add("Accept-Language", language);
        var response = await client.SendAsync(request, ct);
        response.EnsureSuccessStatusCode();
        return await FormatJsonAsync(response, ct);
    }

    public async Task<string> GetResourcePolicySubjectsAsync(string id, string environment = DefaultEnvironment, CancellationToken ct = default)
    {
        using var client = CreateClient();
        var url = $"{BaseUrlFor(environment)}{ResourceRegistryBase}/{Uri.EscapeDataString(id)}/policy/subjects";
        var response = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct);
        response.EnsureSuccessStatusCode();
        return await FormatJsonAsync(response, ct);
    }

    public async Task<string> GetResourcePolicyRulesAsync(string id, string environment = DefaultEnvironment, CancellationToken ct = default)
    {
        using var client = CreateClient();
        var url = $"{BaseUrlFor(environment)}{ResourceRegistryBase}/{Uri.EscapeDataString(id)}/policy/rules";
        var response = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct);
        response.EnsureSuccessStatusCode();
        return await FormatJsonAsync(response, ct);
    }

    public async Task<string> GetResourcesBySubjectsAsync(string[] subjectUrns, string environment = DefaultEnvironment, CancellationToken ct = default)
    {
        using var client = CreateClient();
        var url = $"{BaseUrlFor(environment)}{ResourceRegistryBase}/bysubjects";
        var response = await client.PostAsJsonAsync(url, subjectUrns, ct);
        response.EnsureSuccessStatusCode();
        return await FormatJsonAsync(response, ct);
    }

    // Metadata API - Access Packages

    public async Task<List<SearchObjectOfPackageDto>> SearchPackagesAsync(string? term = null, string? typeName = null, string environment = DefaultEnvironment, CancellationToken ct = default)
    {
        using var client = CreateClient();
        var queryParts = new List<string>();
        if (term != null) queryParts.Add($"term={Uri.EscapeDataString(term)}");
        if (typeName != null) queryParts.Add($"typeName={Uri.EscapeDataString(typeName)}");
        var query = queryParts.Count > 0 ? "?" + string.Join("&", queryParts) : "";
        var url = $"{BaseUrlFor(environment)}{MetadataBase}/info/accesspackages/search{query}";
        return await client.GetFromJsonAsync<List<SearchObjectOfPackageDto>>(url, JsonOptions, ct) ?? [];
    }

    public async Task<List<AreaGroupDto>> ExportPackagesAsync(string environment = DefaultEnvironment, CancellationToken ct = default)
    {
        using var client = CreateClient();
        var url = $"{BaseUrlFor(environment)}{MetadataBase}/info/accesspackages/export";
        return await client.GetFromJsonAsync<List<AreaGroupDto>>(url, JsonOptions, ct) ?? [];
    }

    public async Task<List<AreaGroupDto>> GetPackageGroupsAsync(string environment = DefaultEnvironment, CancellationToken ct = default)
    {
        using var client = CreateClient();
        var url = $"{BaseUrlFor(environment)}{MetadataBase}/info/accesspackages/group";
        return await client.GetFromJsonAsync<List<AreaGroupDto>>(url, JsonOptions, ct) ?? [];
    }

    public async Task<List<AreaDto>> GetPackageGroupAreasAsync(string groupId, string environment = DefaultEnvironment, CancellationToken ct = default)
    {
        using var client = CreateClient();
        var url = $"{BaseUrlFor(environment)}{MetadataBase}/info/accesspackages/group/{Uri.EscapeDataString(groupId)}/areas";
        return await client.GetFromJsonAsync<List<AreaDto>>(url, JsonOptions, ct) ?? [];
    }

    public async Task<List<PackageDto>> GetAreaPackagesAsync(string areaId, string environment = DefaultEnvironment, CancellationToken ct = default)
    {
        using var client = CreateClient();
        var url = $"{BaseUrlFor(environment)}{MetadataBase}/info/accesspackages/area/{Uri.EscapeDataString(areaId)}/packages";
        return await client.GetFromJsonAsync<List<PackageDto>>(url, JsonOptions, ct) ?? [];
    }

    public async Task<PackageDto?> GetPackageByIdAsync(string packageId, string environment = DefaultEnvironment, CancellationToken ct = default)
    {
        using var client = CreateClient();
        var url = $"{BaseUrlFor(environment)}{MetadataBase}/info/accesspackages/package/{Uri.EscapeDataString(packageId)}";
        return await client.GetFromJsonAsync<PackageDto>(url, JsonOptions, ct);
    }

    public async Task<PackageDto?> GetPackageByUrnAsync(string urnValue, string environment = DefaultEnvironment, CancellationToken ct = default)
    {
        using var client = CreateClient();
        var url = $"{BaseUrlFor(environment)}{MetadataBase}/info/accesspackages/package/urn/{Uri.EscapeDataString(urnValue)}";
        return await client.GetFromJsonAsync<PackageDto>(url, JsonOptions, ct);
    }

    public async Task<List<ResourceDto>> GetPackageResourcesAsync(string packageId, string environment = DefaultEnvironment, CancellationToken ct = default)
    {
        using var client = CreateClient();
        var url = $"{BaseUrlFor(environment)}{MetadataBase}/info/accesspackages/package/{Uri.EscapeDataString(packageId)}/resources";
        return await client.GetFromJsonAsync<List<ResourceDto>>(url, JsonOptions, ct) ?? [];
    }

    // Metadata API - Roles

    public async Task<List<RoleDto>> GetRolesAsync(string environment = DefaultEnvironment, CancellationToken ct = default)
    {
        using var client = CreateClient();
        var url = $"{BaseUrlFor(environment)}{MetadataBase}/info/roles";
        return await client.GetFromJsonAsync<List<RoleDto>>(url, JsonOptions, ct) ?? [];
    }

    public async Task<RoleDto?> GetRoleByIdAsync(string id, string environment = DefaultEnvironment, CancellationToken ct = default)
    {
        using var client = CreateClient();
        var url = $"{BaseUrlFor(environment)}{MetadataBase}/info/roles/{Uri.EscapeDataString(id)}";
        var roles = await client.GetFromJsonAsync<List<RoleDto>>(url, JsonOptions, ct);
        return roles?.FirstOrDefault();
    }

    public async Task<List<RolePackageDto>> GetRolePackagesAsync(string role, string variant, bool includeResources = false, string environment = DefaultEnvironment, CancellationToken ct = default)
    {
        using var client = CreateClient();
        var url = $"{BaseUrlFor(environment)}{MetadataBase}/info/roles/packages?role={Uri.EscapeDataString(role)}&variant={Uri.EscapeDataString(variant)}&includeResources={B(includeResources)}";
        return await client.GetFromJsonAsync<List<RolePackageDto>>(url, JsonOptions, ct) ?? [];
    }

    public async Task<List<ResourceDto>> GetRoleResourcesAsync(string role, string variant, bool includePackageResources = false, string environment = DefaultEnvironment, CancellationToken ct = default)
    {
        using var client = CreateClient();
        var url = $"{BaseUrlFor(environment)}{MetadataBase}/info/roles/resources?role={Uri.EscapeDataString(role)}&variant={Uri.EscapeDataString(variant)}&includePackageResources={B(includePackageResources)}";
        return await client.GetFromJsonAsync<List<ResourceDto>>(url, JsonOptions, ct) ?? [];
    }

    // Metadata API - Types

    public async Task<List<SubTypeDto>> GetOrganizationSubTypesAsync(string environment = DefaultEnvironment, CancellationToken ct = default)
    {
        using var client = CreateClient();
        var url = $"{BaseUrlFor(environment)}{MetadataBase}/types/organization/subtypes";
        return await client.GetFromJsonAsync<List<SubTypeDto>>(url, JsonOptions, ct) ?? [];
    }

    private static string B(bool value) => value ? "true" : "false";

    private static async Task<string> FormatJsonAsync(HttpResponseMessage response, CancellationToken ct)
    {
        var raw = await response.Content.ReadAsStringAsync(ct);
        try
        {
            using var doc = JsonDocument.Parse(raw);
            return JsonSerializer.Serialize(doc.RootElement, JsonOptions);
        }
        catch
        {
            return raw;
        }
    }
}

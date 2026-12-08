export interface Org {
  name: Record<string, string>;
  logo?: string;
  orgnr: string;
  homepage?: string;
  environments: string[];
}

export interface OrgList {
  orgs: Record<string, Org>;
}

export interface CompetentAuthority {
  name: Record<string, string>;
  organization: string;
  orgcode: string;
}

export interface ContactPoint {
  category?: string;
  email?: string;
  telephone?: string;
  contactPage?: string;
}

export interface ResourceReference {
  referenceSource?: string;
  reference?: string;
  referenceType?: string;
}

export interface Keyword {
  word: string;
  language: string;
}

export interface AuthorizationReferenceAttribute {
  id: string;
  value: string;
}

export interface ServiceResource {
  identifier: string;
  version?: string;
  title: Record<string, string>;
  description: Record<string, string>;
  rightDescription?: Record<string, string>;
  homepage?: string;
  status?: string;
  spatial?: string[];
  contactPoints?: ContactPoint[];
  produces?: string[];
  isPartOf?: string;
  thematicAreas?: string[];
  resourceReferences?: ResourceReference[];
  delegable: boolean;
  visible: boolean;
  hasCompetentAuthority: CompetentAuthority;
  keywords?: Keyword[];
  accessListMode: string;
  selfIdentifiedUserEnabled: boolean;
  enterpriseUserEnabled: boolean;
  resourceType: string;
  availableForType?: string[];
  authorizationReference?: AuthorizationReferenceAttribute[];
  consentTemplate?: string;
  consentText?: Record<string, string>;
  isOneTimeConsent: boolean;
  versionId: number;
}

export interface ResourceSummary {
  identifier: string;
  title: Record<string, string>;
  description: Record<string, string>;
  status?: string;
  delegable: boolean;
  visible: boolean;
  hasCompetentAuthority?: CompetentAuthority;
  resourceType: string;
}

// Access Management Metadata types

export interface MetaProviderType {
  id: string;
  name: string;
}

export interface MetaResourceType {
  id: string;
  name: string;
}

export interface MetaProvider {
  id: string;
  name: string;
  refId?: string;
  logoUrl?: string;
  code?: string;
  typeId?: string;
  type?: MetaProviderType;
}

export interface MetaType {
  id: string;
  providerId?: string;
  name: string;
  provider?: MetaProvider;
}

export interface MetaResource {
  id: string;
  providerId?: string;
  typeId?: string;
  name: string;
  description?: string;
  refId: string;
  provider?: MetaProvider;
  type?: MetaResourceType;
}

export interface PackageDto {
  id: string;
  name: string;
  urn: string;
  description: string;
  /** English texts merged client-side from the language=eng export */
  nameEn?: string;
  descriptionEn?: string;
  isDelegable: boolean;
  isAssignable: boolean;
  isResourcePolicyAvailable: boolean;
  area?: AreaDto;
  type?: MetaType;
  resources?: MetaResource[];
}

export interface AreaDto {
  id: string;
  name: string;
  urn: string;
  description: string;
  /** English texts merged client-side from the language=eng export */
  nameEn?: string;
  descriptionEn?: string;
  iconUrl?: string;
  packages?: PackageDto[];
  group?: AreaGroupDto;
}

export interface AreaGroupDto {
  id: string;
  name: string;
  urn: string;
  description: string;
  /** English texts merged client-side from the language=eng export */
  nameEn?: string;
  descriptionEn?: string;
  type: string;
  areas?: AreaDto[];
}

// Roles

/** Packages a role grants for one specific entity variant (organization form), e.g. NUF/ESEK/BRL. */
export interface RoleVariantPackagesDto {
  variantName: string;
  variantDescription?: string;
  packages: PackageDto[];
}

export interface RoleDto {
  id: string;
  name: string;
  code: string;
  description: string;
  isKeyRole: boolean;
  urn: string;
  legacyRoleCode?: string;
  legacyUrn?: string;
  isResourcePolicyAvailable: boolean;
  provider?: MetaProvider;
}

// Subject resources (bysubjects response)

export interface SubjectAttribute {
  type: string;
  value: string;
  urn: string;
}

export interface SubjectResourcesEntry {
  subject: SubjectAttribute;
  resources: SubjectAttribute[];
}

export interface SubjectResourcesResponse {
  links: Record<string, string>;
  data: SubjectResourcesEntry[];
}

// Policy rights (v2 API)

export interface AttributeMatch {
  type: string;
  value: string;
}

export interface ResourceRight {
  key: string;
  name: string;
  resource: AttributeMatch[];
  action: AttributeMatch;
}

// Policy rules

export interface PolicyRuleSubject {
  type: string;
  value: string;
}

export interface PolicyRuleAction {
  type: string;
  value: string;
}

export interface PolicyRule {
  subject: PolicyRuleSubject[];
  action: PolicyRuleAction;
  resource: { type: string; value: string }[];
}

// Statistics types

export interface AppAuthLevelEntry {
  identifier: string;
  title: Record<string, string>;
  hasCompetentAuthority?: CompetentAuthority;
  userLevel: number | null;
  orgLevel: number | null;
  error: boolean;
}

export interface AuthLevelStatistics {
  totalApps: number;
  level4Apps: AppAuthLevelEntry[];
  level3Apps: AppAuthLevelEntry[];
  level2Apps: AppAuthLevelEntry[];
  otherApps: AppAuthLevelEntry[];
  errorCount: number;
}

export interface StatsJobStatus {
  status: 'running' | 'done' | 'error' | 'not_started';
  progress?: number;
  total?: number;
  result?: AuthLevelStatistics;
  error?: string;
}

export interface PolicyAccessPackageEntry {
  identifier: string;
  title: Record<string, string>;
  hasCompetentAuthority?: CompetentAuthority;
  resourceType: string | null;
  accessPackageCount: number;
  subjectCount: number;
  error: boolean;
}

export interface AccessPackageStatistics {
  totalPolicies: number;
  withAccessPackages: number;
  withoutAccessPackages: PolicyAccessPackageEntry[];
  errorCount: number;
}

export interface AccessPackageStatsJobStatus {
  status: 'running' | 'done' | 'error' | 'not_started';
  progress?: number;
  total?: number;
  result?: AccessPackageStatistics;
  error?: string;
}

export interface CaseSensitiveMatch {
  category: 'role' | 'action' | 'accesspackage' | string;
  attributeId: string;
  value: string;
  matchFunction: string;
}

export interface PolicyCaseSensitiveEntry {
  identifier: string;
  title: Record<string, string>;
  hasCompetentAuthority?: CompetentAuthority;
  resourceType: string | null;
  hasRoleIssue: boolean;
  hasActionIssue: boolean;
  hasAccessPackageIssue: boolean;
  matches: CaseSensitiveMatch[];
  error: boolean;
}

export interface CaseSensitiveStatistics {
  totalPolicies: number;
  withIssues: number;
  roleIssues: number;
  actionIssues: number;
  accessPackageIssues: number;
  affected: PolicyCaseSensitiveEntry[];
  errorCount: number;
}

export interface CaseSensitiveStatsJobStatus {
  status: 'running' | 'done' | 'error' | 'not_started';
  progress?: number;
  total?: number;
  result?: CaseSensitiveStatistics;
  error?: string;
}
export interface PolicyAlgorithmUsage {
  algorithm: string;
  kind: 'rule-combining' | 'policy-combining' | 'unrecognised' | string;
  count: number;
}

export interface PolicyResourceStatistics {
  resourceId: string;
  algorithm: string;
  algorithmKind: 'rule-combining' | 'policy-combining' | 'unrecognised' | string;
  ruleCount: number;
  denyRuleCount: number;
  hasMustBePresent: boolean;
  hasCondition: boolean;
  usesPolicyCombiningAlgorithmInRuleSlot: boolean;
  wouldLegacyPdpEvaluateIncorrectly: boolean;
}

export interface PolicyAltinn2RoleResource {
  resourceId: string;
  title: Record<string, string>;
  ownerId: string;
  ownerName: Record<string, string>;
  resourceType: string;
  altinn2RoleCodes: string[];
  hasAccessPackages: boolean;
}

export interface PolicyAltinn2RoleGroup {
  ownerId: string;
  ownerName: Record<string, string>;
  resourceType: string;
  resourceCount: number;
  resources: PolicyAltinn2RoleResource[];
}

export interface PolicyAltinn2RoleOnlyResource {
  resourceId: string;
  title: Record<string, string>;
  ownerId: string;
  ownerName: Record<string, string>;
  resourceType: string;
  altinn2RoleCodes: string[];
  erRoleCodes: string[];
  otherAltinn2RoleCodes: string[];
}

export interface PolicyAltinn2RoleOnlyGroup {
  ownerId: string;
  ownerName: Record<string, string>;
  resourceType: string;
  resourceCount: number;
  resources: PolicyAltinn2RoleOnlyResource[];
}

export interface PolicyStatistics {
  environment: string;
  generatedAt: string;
  scanDurationMilliseconds: number;
  maxConcurrency: number;
  nonDefaultResourceLimit: number;
  resourcesScanned: number;
  policiesFetched: number;
  policiesParsed: number;
  resourcesWithoutPolicy: number;
  fetchFailures: number;
  parseFailures: number;
  policiesUsingPolicyCombiningAlgorithmInRuleSlot: number;
  policiesWithDenyRules: number;
  policiesWithMustBePresent: number;
  policiesWithConditions: number;
  legacyIncorrectEvaluationCount: number;
  algorithmUsage: PolicyAlgorithmUsage[];
  nonDefaultResourceCount: number;
  nonDefaultResourcesCapped: boolean;
  nonDefaultResources: PolicyResourceStatistics[];
  altinn2RoleResourceCount: number;
  altinn2RoleGroups: PolicyAltinn2RoleGroup[];
  altinn2RoleOnlyResourceCount: number;
  altinn2RoleOnlyWithErRolesCount: number;
  altinn2RoleOnlyWithoutErRolesCount: number;
  altinn2RoleOnlyGroups: PolicyAltinn2RoleOnlyGroup[];
  mixedTargetPoliciesChecked: number;
  mixedTargetResourceCount: number;
  mixedTargetResources: PolicyMixedTargetResource[];
  subjectAttributePoliciesChecked: number;
  subjectAttributeUsage: PolicySubjectAttributeUsage[];
  businessPackagesWithoutCitizenPackage?: {
    resourceCount: number;
    unclassifiedResourceCount: number;
    resources: PolicyBusinessPackageResource[];
  } | null;
}

export interface PolicyBusinessPackageResource {
  resource: Pick<PolicyAltinn2RoleResource, 'resourceId' | 'title' | 'ownerId' | 'ownerName' | 'resourceType'>;
  altinn2RoleCodes: string[];
  businessPackageUrns: string[];
  hasExplicitPriv: boolean;
}

export interface PolicySubjectAttributeUsage {
  attributeId: string;
  policyCount: number;
  values: { value: string; policyCount: number }[];
}

export interface PolicyMixedTargetFinding {
  targetKind: string;
  ruleId: string | null;
  anyOfIndex: number;
  allOfIndex: number;
  actions: string[];
  resourceAttributeIds: string[];
}

export interface PolicyMixedTargetResource {
  resourceId: string;
  title: Record<string, string>;
  ownerId: string;
  ownerName: Record<string, string>;
  resourceType: string;
  findings: PolicyMixedTargetFinding[];
}

export interface RoleMapContext { code: string; description?: string | null; kind: 'person' | 'organization' }
export type RoleMapError = 'upstream_http_error' | 'upstream_timeout' | 'invalid_upstream_payload' | 'context_catalog_unavailable';
export interface RolePackageMapDto {
  environment: 'prod' | 'tt02'; role: RoleDto; selectedVariant: string; status: 'complete' | 'partial' | 'failed';
  contextDiscovery: { source: 'person-and-organization-subtypes'; status: 'complete' | 'failed'; items: RoleMapContext[]; errorCode: RoleMapError | null };
  selection: { status: 'complete'; packages: PackageDto[]; packageCount: number; errorCode: null } | { status: 'failed' | 'unavailable'; packages: null; packageCount: null; errorCode: RoleMapError };
}

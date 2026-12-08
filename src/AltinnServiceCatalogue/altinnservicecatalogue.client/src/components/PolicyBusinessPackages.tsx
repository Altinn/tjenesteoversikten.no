import { Link } from 'react-router-dom';
import { getText } from '../helpers';
import type { PolicyBusinessPackageResource, PolicyStatistics } from '../types';

export default function PolicyBusinessPackages({ statistics, lang, format }: {
  statistics: PolicyStatistics; lang: string; format: (value: number) => string;
}) {
  const nb = lang === 'nb';
  const result = statistics.businessPackagesWithoutCitizenPackage;
  const rows = result?.resources ?? [];
  const ownerCount = new Set(rows.map(row => row.resource.ownerId.toLowerCase())).size;
  const hasPrivBreakdown = rows.every(row => typeof row.hasExplicitPriv === 'boolean');
  return <section className="role-category-section business-package-section" aria-labelledby="business-package-title">
    <header className="role-category-header">
      <div><h3 id="business-package-title">{nb ? 'Virksomhetspakke uten innbyggerpakke' : 'Business package without a citizen package'}</h3>
        <p>{nb
          ? 'Tjenester der tillatelsesreglene omfatter en Altinn 2-rolle som privatpersoner fikk gjennom PRIV, og minst én virksomhetspakke. Ingen innbyggerpakke er oppført. Listen viser om tillatelsesreglene også oppgir privatpersonrollen (PRIV) direkte.'
          : 'Services whose permit rules list an Altinn 2 role inherited through the private person role (PRIV) and at least one business package. No citizen package is listed. The lists show whether the permit rules also name the private person role (PRIV) directly.'}</p>
      </div>
      {result && <strong>{format(result.resourceCount)}</strong>}
    </header>
    {result ? <>
      <p className="results-count">{format(statistics.policiesParsed)} {nb ? 'tolkede policyer' : 'parsed policies'} · {format(ownerCount)} {nb ? 'tjenesteeiere med treff' : 'owners with findings'}</p>
      {result.unclassifiedResourceCount > 0 && <p className="notice">{nb ? 'Utelatt på grunn av ukjent pakketype' : 'Excluded due to unclassified packages'}: {format(result.unclassifiedResourceCount)}</p>}
      {rows.length === 0 ? <p>{nb ? 'Ingen treff blant tjenestene som kunne klassifiseres.' : 'No findings among the services that could be classified.'}</p>
        : hasPrivBreakdown ? [true, false].map(withPriv => {
          const group = rows.filter(row => row.hasExplicitPriv === withPriv);
          const title = withPriv
            ? (nb ? 'Med eksplisitt PRIV' : 'With explicit PRIV')
            : (nb ? 'Uten eksplisitt PRIV' : 'Without explicit PRIV');
          return <section key={title} aria-label={title}>
            <h4>{title} ({format(group.length)})</h4>
            {group.length > 0 ? <OwnerList resources={group} lang={lang} format={format} />
              : <p>{nb ? 'Ingen tjenester i denne listen.' : 'No services in this list.'}</p>}
          </section>;
        }) : <OwnerList resources={rows} lang={lang} format={format} />}
    </> : <p className="notice">{nb ? 'Mangler katalogdata for å beregne statistikken.' : 'Catalogue data for this statistic is unavailable.'}</p>}
  </section>;
}

function OwnerList({ resources, lang, format }: {
  resources: PolicyBusinessPackageResource[]; lang: string; format: (value: number) => string;
}) {
  const nb = lang === 'nb';
  const owners = new Map<string, PolicyBusinessPackageResource[]>();
  for (const row of resources) {
    const key = row.resource.ownerId.toLowerCase();
    const group = owners.get(key);
    if (group) group.push(row);
    else owners.set(key, [row]);
  }
  return <div className="statistics-group-list">{[...owners].map(([key, rows]) => <details key={key}>
    <summary>
      <span className="statistics-group-owner"><strong>{getText(rows[0].resource.ownerName, lang) || key || (nb ? 'Ukjent eier' : 'Unknown owner')}</strong><small>{key}</small></span>
      <strong className="statistics-group-count">{format(rows.length)}</strong>
    </summary>
    <div className="result-list">{rows.map(({ resource, altinn2RoleCodes, businessPackageUrns }) =>
      <Link key={resource.resourceId} to={'/resource/' + encodeURIComponent(resource.resourceId)}>
        <span className={'type-chip type-' + resource.resourceType}>{resource.resourceType}</span>
        <div><strong>{getText(resource.title, lang) || resource.resourceId}</strong><p>{resource.resourceId}</p>
        <small className="role-breakdown">
          <span><b>{nb ? 'Altinn 2-roller' : 'Altinn 2 roles'}</b> {altinn2RoleCodes.join(', ')}</span>
          <span><b>{nb ? 'Virksomhetspakker' : 'Business packages'}</b> {businessPackageUrns.map(urn => urn.replace('urn:altinn:accesspackage:', '')).join(', ')}</span>
        </small></div><span className="chevron">›</span>
      </Link>)}</div>
  </details>)}</div>;
}

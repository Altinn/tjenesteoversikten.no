import { Link } from 'react-router-dom';
import { getText } from '../helpers';
import type { PolicyBusinessPackageResource, PolicyStatistics } from '../types';

export default function PolicyBusinessPackages({ statistics, lang, format }: {
  statistics: PolicyStatistics; lang: string; format: (value: number) => string;
}) {
  const nb = lang === 'nb';
  const result = statistics.businessPackagesWithoutCitizenPackage;
  const owners = new Map<string, PolicyBusinessPackageResource[]>();
  for (const row of result?.resources ?? []) {
    const key = row.resource.ownerId.toLowerCase();
    const group = owners.get(key);
    if (group) group.push(row);
    else owners.set(key, [row]);
  }
  return <section className="role-category-section business-package-section" aria-labelledby="business-package-title">
    <header className="role-category-header">
      <div><h3 id="business-package-title">{nb ? 'Virksomhetspakke uten innbyggerpakke' : 'Business package without a citizen package'}</h3>
        <p>{nb
          ? 'Tjenester der tillatelsesreglene omfatter en Altinn 2-rolle som privatpersoner fikk gjennom PRIV, og minst én virksomhetspakke. Ingen innbyggerpakke er oppført. Tjenesteeier kan vurdere om innbyggere også skal kunne gi fullmakt.'
          : 'Services whose permit rules list an Altinn 2 role inherited through the private person role (PRIV) and at least one business package. No citizen package is listed. Service owners can review whether individuals should also be able to delegate access.'}</p>
      </div>
      {result && <strong>{format(result.resourceCount)}</strong>}
    </header>
    {result ? <>
      <p className="results-count">{format(statistics.policiesParsed)} {nb ? 'tolkede policyer' : 'parsed policies'} · {format(owners.size)} {nb ? 'tjenesteeiere med treff' : 'owners with findings'}</p>
      {result.unclassifiedResourceCount > 0 && <p className="notice">{nb ? 'Utelatt på grunn av ukjent pakketype' : 'Excluded due to unclassified packages'}: {format(result.unclassifiedResourceCount)}</p>}
      {owners.size === 0 && <p>{nb ? 'Ingen treff blant tjenestene som kunne klassifiseres.' : 'No findings among the services that could be classified.'}</p>}
      <div className="statistics-group-list">{[...owners].map(([key, rows]) => <details key={key}>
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
      </details>)}</div>
    </> : <p className="notice">{nb ? 'Mangler katalogdata for å beregne statistikken.' : 'Catalogue data for this statistic is unavailable.'}</p>}
  </section>;
}

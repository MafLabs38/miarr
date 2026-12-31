import type { Status } from '../api/types';
import { BrandLogo } from './BrandLogo';

/** At the bottom of the menu, as in the other *arr apps: which lab this instance belongs to, its picture and the version. */
export function IdentityBadge({ status }: { status: Status }) {
  return (
    <div className="identity" title={status.name}>
      <span className="identity-name">{status.name}</span>
      {status.logoUrl ? (
        <img className="identity-logo" src={status.logoUrl} alt={status.name} />
      ) : (
        <span className="identity-logo" aria-hidden>
          <BrandLogo size={72} />
        </span>
      )}
      <span className="identity-version">v{status.version}</span>
    </div>
  );
}

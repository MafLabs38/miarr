import type { ConnectionState } from '../api/types';

const STATES: Record<ConnectionState, { label: string; className: string }> = {
  Stopped: { label: 'Arrêté', className: 'badge' },
  Connecting: { label: 'Connexion…', className: 'badge warning' },
  CodeRequired: { label: 'Code attendu', className: 'badge warning' },
  PasswordRequired: { label: 'Mot de passe attendu', className: 'badge warning' },
  Connected: { label: 'Connecté', className: 'badge ok' },
  Error: { label: 'Erreur', className: 'badge danger' },
};

export function StateBadge({ state }: { state: ConnectionState }) {
  return <span className={STATES[state].className}>{STATES[state].label}</span>;
}

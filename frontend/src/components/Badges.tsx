import { libelleCouverture, libelleStatut } from '../api';

export function BadgePriorite({ p }: { p: string }) {
  return <span className={`badge prio-${p}`}>{p}</span>;
}

export function BadgeStatut({ s }: { s: string }) {
  return <span className="badge statut">{libelleStatut[s] ?? s}</span>;
}

export function BadgeCouverture({ c }: { c: string | null }) {
  if (!c) return <span className="badge">Non contrôlée</span>;
  return <span className={`badge couv-${c}`}>{libelleCouverture[c] ?? c}</span>;
}

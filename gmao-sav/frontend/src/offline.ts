import { ApiError, appel } from './api';

// File d'attente des actions terrain saisies sans réseau (démarrage, pointage, clôture avec signature).
// Chaque action garde l'heure réelle (actionLe) : le serveur la conserve dans l'historique.
// Les photos ne sont pas mises en file : elles se joignent une fois le réseau revenu.

export interface ActionEnFile {
  id: string;
  interventionId: number;
  libelle: string;
  method: string;
  url: string;
  body: unknown;
  erreur?: string; // refusée par le serveur au rejeu : à corriger à la main
}

const CLE_FILE = 'gmao.file';
const CLE_CACHE = 'gmao.cache.';

function lire<T>(cle: string, defaut: T): T {
  try { return JSON.parse(localStorage.getItem(cle) ?? '') as T; } catch { return defaut; }
}
function ecrire(cle: string, v: unknown) {
  try { localStorage.setItem(cle, JSON.stringify(v)); } catch { /* stockage plein ou indisponible */ }
}

export const file = () => lire<ActionEnFile[]>(CLE_FILE, []);
export const enAttente = () => file().filter(a => !a.erreur).length;

export const garder = (cle: string, v: unknown) => ecrire(CLE_CACHE + cle, v);
export const retrouver = <T,>(cle: string) => lire<T | null>(CLE_CACHE + cle, null);

const coupure = (e: unknown) => !(e instanceof ApiError); // fetch rejeté = pas de réseau

/** Envoie l'action ; sans réseau, la met en file. Renvoie 'envoye' (avec la réponse) ou 'en_file'. */
export async function agir<T>(interventionId: number, libelle: string, method: string, url: string, body: Record<string, unknown>)
  : Promise<{ etat: 'envoye'; reponse: T } | { etat: 'en_file' }> {
  const corps = { ...body, actionLe: new Date().toISOString() };
  if (navigator.onLine) {
    try { return { etat: 'envoye', reponse: await appel<T>(url, { method, body: JSON.stringify(corps) }) }; }
    catch (e) { if (!coupure(e)) throw e; }
  }
  ecrire(CLE_FILE, [...file(), { id: crypto.randomUUID(), interventionId, libelle, method, url, body: corps }]);
  return { etat: 'en_file' };
}

/** Rejoue la file dans l'ordre. S'arrête si le réseau manque ; marque en erreur les actions refusées par le serveur. */
export async function synchroniser(): Promise<number> {
  let faites = 0;
  for (const a of file()) {
    if (a.erreur) continue;
    try {
      await appel(a.url, { method: a.method, body: JSON.stringify(a.body) });
      ecrire(CLE_FILE, file().filter(x => x.id !== a.id));
      faites++;
    } catch (e) {
      if (coupure(e)) break;
      ecrire(CLE_FILE, file().map(x => (x.id === a.id ? { ...x, erreur: (e as Error).message } : x)));
    }
  }
  return faites;
}

export const retirer = (id: string) => ecrire(CLE_FILE, file().filter(x => x.id !== id));

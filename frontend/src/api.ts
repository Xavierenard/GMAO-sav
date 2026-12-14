import { InteractionRequiredAuthError } from '@azure/msal-browser';
import { apiScopes, ESSAI, msal } from './auth';

export type Priorite = 'P1' | 'P2' | 'P3' | 'P4';

export interface TicketResume {
  id: number;
  numero: string;
  priorite: Priorite;
  statut: string;
  client: string;
  site: string;
  equipement: string | null;
  couverture: string | null;
  createdAt: string;
  echeanceResolution: string | null;
}

export interface TicketDetail {
  id: number;
  numero: string;
  priorite: Priorite;
  statut: string;
  description: string;
  client: string;
  site: string;
  equipement: string | null;
  numeroSerie: string | null;
  dateFinGarantie: string | null;
  couverture: string | null;
  contrat: string | null;
  typePanneId: number | null;
  typePanne: string | null;
  symptomes: string | null;
  diagnosticPresume: string | null;
  causeProbable: string | null;
  piecesProbables: string | null;
  echeancePriseEnCharge: string | null;
  echeanceResolution: string | null;
  prisEnChargeLe: string | null;
  creePar: string;
  createdAt: string;
}

export interface HistoriqueLigne {
  horodatage: string;
  utilisateur: string | null;
  action: string;
}

export interface ClientRef {
  id: number; code: string; raisonSociale: string; siret: string | null; adresse: string | null;
  codePostal: string | null; ville: string | null; telephone: string | null; email: string | null;
}
export type ClientSaisie = Omit<ClientRef, 'id'>;
export interface SiteRef {
  id: number; clientId: number; nom: string; adresse: string | null; codePostal: string | null; ville: string | null;
  zoneDeplacement: string | null; distanceKm: number | null;
}
export interface SiteSaisie { clientId: number; nom: string; adresse: string | null; codePostal: string | null; ville: string | null; zoneDeplacement: string | null; distanceKm: number | null }
export interface EquipementRef {
  id: number; siteId: number; reference: string; designation: string;
  numeroSerie: string | null; dateFinGarantie: string | null; qrCode: string;
  typeEquipementId: number; typeLibelle: string; dateInstallation: string | null; dureeGarantieMois: number | null;
}
export interface EquipementSaisie { siteId: number; typeEquipementId: number; reference: string; designation: string; numeroSerie: string | null; dateInstallation: string | null; dureeGarantieMois: number | null }
export interface TypeEquipement { id: number; libelle: string; dureeGarantieMois: number | null }
export interface TypePanne { id: number; libelle: string }

export class ApiError extends Error {
  constructor(public status: number, message: string) { super(message); }
}

export const CLE_ESSAI = 'essaiUtilisateur';

async function jeton(): Promise<string> {
  if (ESSAI) {
    let email = '';
    try { email = localStorage.getItem(CLE_ESSAI) ?? ''; } catch { /* stockage indisponible */ }
    return `essai:${email}`;
  }
  const compte = msal.getActiveAccount() ?? msal.getAllAccounts()[0];
  if (!compte) {
    await msal.loginRedirect({ scopes: apiScopes });
    throw new Error('Connexion en cours');
  }
  try {
    return (await msal.acquireTokenSilent({ scopes: apiScopes, account: compte })).accessToken;
  } catch (e) {
    if (e instanceof InteractionRequiredAuthError) await msal.acquireTokenRedirect({ scopes: apiScopes });
    throw e;
  }
}

export async function appel<T>(url: string, init?: RequestInit): Promise<T> {
  const r = await fetch(url, {
    ...init,
    headers: { 'Content-Type': 'application/json', Authorization: `Bearer ${await jeton()}`, ...init?.headers }
  });
  if (!r.ok) {
    const pb = await r.json().catch(() => null);
    throw new ApiError(r.status, pb?.detail ?? pb?.title ?? `Erreur ${r.status}`);
  }
  return r.json() as Promise<T>;
}

export interface LigneDevis { ordre?: number; nature: string; designation: string; quantite: number; unite: string; prixUnitaireHt: number; remisePct: number; tauxTva: number; montantHt?: number }
export interface DevisResume { id: number; numero: string; type: string; statut: string; client: string; ticketNumero: string | null; dateDevis: string; totalHt: number; totalTtc: number }
export interface DebourseLigne { poste: string; libelle: string; quantite: number; coutUnitaire: number; montant?: number; fournisseur: string | null }
export interface MargeDevis { caHt: number; debourse: number; margeBrute: number; tauxMargePct: number | null; lignes: DebourseLigne[] }
export interface DevisDetail extends DevisResume {
  emailClient: string | null; site: string | null; ticketId: number | null; totalTva: number; validiteJours: number; motifRefus: string | null; conditions: string | null; lignes: LigneDevis[] }

export const libelleStatutDevis: Record<string, string> = { BROUILLON: 'Brouillon', ENVOYE: 'Envoyé', ACCEPTE: 'Accepté', REFUSE: 'Refusé', FACTURE: 'Facturé' };
export const euro = (v: number) => v.toLocaleString('fr-FR', { style: 'currency', currency: 'EUR' });

export async function ouvrirPdfDevis(id: number) {
  const r = await fetch(`/api/devis/${id}/pdf`, { headers: { Authorization: `Bearer ${await jeton()}` } });
  if (!r.ok) throw new Error(`Erreur ${r.status}`);
  window.open(URL.createObjectURL(await r.blob()), '_blank');
}

export interface InterventionResume {
  id: number; numero: string; statut: string; ticketId: number; ticketNumero: string; priorite: Priorite;
  client: string; site: string; adresseSite: string | null; equipement: string | null; description: string;
  debutPrevu: string; finPrevue: string; debutReel: string | null; finReelle: string | null; techniciens: string; couverture: string | null;
}
export interface PointageLigne { technicienId: number; technicien: string; heuresNormales: number; heuresMajorees: number; tempsTrajetH: number; kmParcourus: number; fraisAnnexes: number }
export interface InterventionDetail {
  resume: InterventionResume; compteRendu: string | null; signatureNom: string | null; signeLe: string | null;
  pointages: PointageLigne[]; photos: { id: number; nomFichier: string; prisLe: string | null }[];
}
export interface Technicien { id: number; nom: string }
export const libelleStatutIntervention: Record<string, string> = { PLANIFIEE: 'Planifiée', EN_COURS: 'En cours', TERMINEE: 'Terminée', ANNULEE: 'Annulée' };

export async function envoyerPhoto(interventionId: number, fichier: File) {
  const f = new FormData();
  f.append('fichier', fichier);
  const r = await fetch(`/api/interventions/${interventionId}/photos?priseLe=${encodeURIComponent(new Date(fichier.lastModified).toISOString())}`,
    { method: 'POST', body: f, headers: { Authorization: `Bearer ${await jeton()}` } });
  if (!r.ok) throw new ApiError(r.status, `Envoi de la photo impossible (${r.status})`);
}
export async function urlPhoto(interventionId: number, photoId: number) {
  const r = await fetch(`/api/interventions/${interventionId}/photos/${photoId}`, { headers: { Authorization: `Bearer ${await jeton()}` } });
  if (!r.ok) throw new ApiError(r.status, 'Photo indisponible');
  return URL.createObjectURL(await r.blob());
}

async function appelVide(url: string, method: string, corps: unknown): Promise<void> {
  const r = await fetch(url, { method, body: JSON.stringify(corps), headers: { 'Content-Type': 'application/json', Authorization: `Bearer ${await jeton()}` } });
  if (!r.ok) {
    const pb = await r.json().catch(() => null);
    throw new ApiError(r.status, pb?.detail ?? pb?.title ?? `Erreur ${r.status}`);
  }
}

export interface Compte { libelle: string; nombre: number }
export interface Indicateurs {
  du: string; au: string; ticketsOuverts: number; ticketsEnRetard: number; ticketsCrees: number; ticketsResolus: number;
  ouvertsParStatut: Compte[]; ouvertsParPriorite: Compte[];
  slaPriseEnChargeMesures: number; slaPriseEnChargePct: number | null; slaResolutionMesures: number; slaResolutionPct: number | null;
  delaiMoyenResolutionH: number | null;
  devisEnAttente: number; devisAcceptes: number; devisRefuses: number; tauxAcceptationPct: number | null; caDevisAccepteHt: number;
  interventionsSemaine: number; interventionsEnCours: number;
  mensuel: { mois: string; crees: number; resolus: number }[];
  topClients: { client: string; nombre: number }[];
  marge: { caHt: number; debourseHt: number; margeBrute: number; tauxMargePct: number | null; devisSansDebourse: number } | null;
}

export interface Moi { id: number; nom: string; role: string }
export interface UtilisateurLigne { id: number; nom: string; prenom: string; email: string; role: string; qualification: string | null; actif: boolean; connecte: boolean }
export interface UtilisateurSaisie { nom: string; prenom: string; email: string; role: string; qualification: string | null; actif: boolean }
export interface EvenementAudit { id: number; horodatage: string; actionLe: string; utilisateur: string | null; action: string; table: string; enregistrementId: number; avant: string | null; apres: string | null }
export interface ClientInactif { id: number; code: string; raisonSociale: string; derniereActivite: string | null }
export const libelleRole: Record<string, string> = {
  ADMINISTRATEUR: 'Administrateur', RESPONSABLE_SAV: 'Responsable SAV', ASSISTANTE_SAV: 'Assistante SAV', TECHNICIEN: 'Technicien', DIRECTION: 'Direction'
};

export const api = {
  moi: () => appel<Moi>('/api/moi'),
  utilisateurs: () => appel<UtilisateurLigne[]>('/api/utilisateurs'),
  creerUtilisateur: (u: UtilisateurSaisie) => appel<{ id: number }>('/api/utilisateurs', { method: 'POST', body: JSON.stringify(u) }),
  modifierUtilisateur: (id: number, u: UtilisateurSaisie) => appelVide(`/api/utilisateurs/${id}`, 'PUT', u),
  audit: (table: string, du: string, au: string) => {
    const q = new URLSearchParams();
    if (table) q.set('table', table);
    if (du) q.set('du', new Date(du).toISOString());
    if (au) q.set('au', new Date(new Date(au).getTime() + 86400000).toISOString());
    return appel<EvenementAudit[]>(`/api/audit?${q}`);
  },
  clientsInactifs: (mois: number) => appel<ClientInactif[]>(`/api/conformite/clients-inactifs?mois=${mois}`),
  anonymiser: (id: number) => appelVide(`/api/clients/${id}/anonymisation`, 'POST', {}),
  indicateurs: (jours: number) => {
    const au = new Date(); const du = new Date(au.getTime() - jours * 86400000);
    return appel<Indicateurs>(`/api/indicateurs?du=${encodeURIComponent(du.toISOString())}&au=${encodeURIComponent(au.toISOString())}`);
  },
  techniciens: () => appel<Technicien[]>('/api/techniciens'),
  planning: (du: Date, au: Date) => appel<InterventionResume[]>(`/api/planning?du=${encodeURIComponent(du.toISOString())}&au=${encodeURIComponent(au.toISOString())}`),
  planifier: (d: { ticketId: number; debutPrevu: string; finPrevue: string; technicienIds: number[] }) =>
    appel<InterventionResume>('/api/interventions', { method: 'POST', body: JSON.stringify(d) }),
  annuler: (id: number) => appel<InterventionResume>(`/api/interventions/${id}/annulation`, { method: 'POST' }),
  mesInterventions: () => appel<InterventionResume[]>('/api/interventions/mes'),
  intervention: (id: number) => appel<InterventionDetail>(`/api/interventions/${id}`),
  devisListe: () => appel<DevisResume[]>('/api/devis'),
  devis: (id: number) => appel<DevisDetail>(`/api/devis/${id}`),
  creerDevis: (ticketId: number, type: 'INTERVENTION' | 'PIECES') =>
    appel<DevisDetail>('/api/devis', { method: 'POST', body: JSON.stringify({ ticketId, type, validiteJours: null, conditions: null }) }),
  lignesDevis: (id: number, lignes: LigneDevis[]) => appel<DevisDetail>(`/api/devis/${id}/lignes`, { method: 'PUT', body: JSON.stringify({ lignes }) }),
  envoyerDevis: (id: number, destinataire: string | null, message: string | null) =>
    appel<DevisDetail>(`/api/devis/${id}/envoi`, { method: 'POST', body: JSON.stringify({ destinataire, message }) }),
  marge: (id: number) => appel<MargeDevis>(`/api/devis/${id}/marge`),
  debourses: (id: number, l: DebourseLigne[]) => appel<MargeDevis>(`/api/devis/${id}/debourses`, { method: 'PUT', body: JSON.stringify(l) }),
  decisionDevis: (id: number, accepte: boolean, motifRefus?: string) =>
    appel<DevisDetail>(`/api/devis/${id}/decision`, { method: 'POST', body: JSON.stringify({ accepte, motifRefus }) }),
  tickets: (statut?: string) => appel<TicketResume[]>(`/api/tickets${statut ? `?statut=${statut}` : ''}`),
  ticket: (id: number) => appel<TicketDetail>(`/api/tickets/${id}`),
  historique: (id: number) => appel<HistoriqueLigne[]>(`/api/tickets/${id}/historique`),
  creerTicket: (d: {
    clientId: number; siteId: number; equipementId: number | null; contactId: null; description: string; priorite: Priorite;
  }) => appel<TicketDetail>('/api/tickets', { method: 'POST', body: JSON.stringify(d) }),
  qualifier: (id: number, q: {
    typePanneId: number; symptomes: string; diagnosticPresume: string; causeProbable: string; piecesProbables: string;
  }) => appel<TicketDetail>(`/api/tickets/${id}/qualification`, { method: 'PUT', body: JSON.stringify(q) }),
  clients: (recherche: string) => appel<ClientRef[]>(`/api/clients?recherche=${encodeURIComponent(recherche)}`),
  sites: (clientId: number) => appel<SiteRef[]>(`/api/clients/${clientId}/sites`),
  equipements: (siteId: number) => appel<EquipementRef[]>(`/api/sites/${siteId}/equipements`),
  client: (id: number) => appel<ClientRef>(`/api/clients/${id}`),
  creerClient: (c: ClientSaisie) => appel<{ id: number }>('/api/clients', { method: 'POST', body: JSON.stringify(c) }),
  modifierClient: (id: number, c: ClientSaisie) => appelVide(`/api/clients/${id}`, 'PUT', c),
  creerSite: (s: SiteSaisie) => appel<{ id: number }>('/api/sites', { method: 'POST', body: JSON.stringify(s) }),
  modifierSite: (id: number, s: SiteSaisie) => appelVide(`/api/sites/${id}`, 'PUT', s),
  creerEquipement: (e: EquipementSaisie) => appel<{ id: number }>('/api/equipements', { method: 'POST', body: JSON.stringify(e) }),
  modifierEquipement: (id: number, e: EquipementSaisie) => appelVide(`/api/equipements/${id}`, 'PUT', e),
  typesEquipement: () => appel<TypeEquipement[]>('/api/types-equipement'),
  creerTypeEquipement: (t: { libelle: string; dureeGarantieMois: number | null }) => appel<{ id: number }>('/api/types-equipement', { method: 'POST', body: JSON.stringify(t) }),
  modifierTypeEquipement: (id: number, t: { libelle: string; dureeGarantieMois: number | null }) => appelVide(`/api/types-equipement/${id}`, 'PUT', t),
  typesPanne: () => appel<TypePanne[]>('/api/types-panne')
};

export const libelleCouverture: Record<string, string> = {
  SOUS_GARANTIE: 'Sous garantie',
  SOUS_CONTRAT: 'Sous contrat',
  HORS_GARANTIE: 'Hors garantie'
};

export const libelleStatut: Record<string, string> = {
  NOUVEAU: 'Nouveau',
  QUALIFIE: 'Qualifié',
  ATTENTE_DEVIS: 'Devis à faire',
  ATTENTE_VALIDATION: 'Attente validation client',
  PLANIFIE: 'Planifié',
  EN_COURS: 'En cours',
  TERMINE: 'Terminé',
  FACTURE: 'Facturé',
  CLOTURE: 'Clôturé',
  CLOTURE_SANS_INTERVENTION: 'Clôturé sans intervention'
};

export const dateHeure = (iso: string | null) =>
  iso ? new Date(iso).toLocaleString('fr-FR', { dateStyle: 'short', timeStyle: 'short' }) : '—';

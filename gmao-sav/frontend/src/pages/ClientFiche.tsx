import { FormEvent, useEffect, useState } from 'react';
import { Link, useParams } from 'react-router-dom';
import { api, ClientRef, EquipementRef, SiteRef, TypeEquipement } from '../api';
import { FormClient } from './Clients';

const vers = (s: string) => (s.trim() === '' ? null : s.trim());
const jour = (iso: string | null) => (iso ? new Date(iso).toLocaleDateString('fr-FR') : '—');

export default function ClientFiche() {
  const id = Number(useParams().id);
  const [client, setClient] = useState<ClientRef | null>(null);
  const [sites, setSites] = useState<SiteRef[]>([]);
  const [types, setTypes] = useState<TypeEquipement[]>([]);
  const [edition, setEdition] = useState(false);
  const [erreur, setErreur] = useState('');
  const [siteForm, setSiteForm] = useState<SiteRef | 'nouveau' | null>(null);

  const charger = () => {
    api.client(id).then(setClient).catch(e => setErreur(e.message));
    api.sites(id).then(setSites).catch(e => setErreur(e.message));
  };
  useEffect(charger, [id]);
  useEffect(() => { api.typesEquipement().then(setTypes).catch(() => undefined); }, []);

  if (!client) return <p>{erreur || 'Chargement…'}</p>;
  return (
    <>
      <header className="entete"><h1>{client.code} · {client.raisonSociale}</h1><Link to="/clients" className="bouton">← Clients</Link></header>
      {erreur && <p className="erreur">{erreur}</p>}
      {edition
        ? <FormClient client={client} onFait={() => { setEdition(false); charger(); }} onAnnule={() => setEdition(false)} />
        : <section className="carte">
            <dl>
              <dt>Adresse</dt><dd>{[client.adresse, [client.codePostal, client.ville].filter(Boolean).join(' ')].filter(Boolean).join(', ') || '—'}</dd>
              <dt>Téléphone</dt><dd>{client.telephone ?? '—'}</dd>
              <dt>E-mail</dt><dd>{client.email ?? '—'}</dd>
              <dt>SIRET</dt><dd>{client.siret ?? '—'}</dd>
            </dl>
            <div className="actions"><button onClick={() => setEdition(true)}>Modifier</button></div>
          </section>}

      <header className="entete" style={{ marginTop: 24 }}>
        <h2 style={{ margin: 0 }}>Sites et équipements</h2>
        <button className="primaire" onClick={() => setSiteForm('nouveau')}>Nouveau site</button>
      </header>
      {siteForm && <FormSite clientId={id} site={siteForm === 'nouveau' ? undefined : siteForm}
        onFait={() => { setSiteForm(null); charger(); }} onAnnule={() => setSiteForm(null)} />}
      {sites.map(s => <SiteBloc key={s.id} site={s} types={types} onModifier={() => setSiteForm(s)} />)}
      {sites.length === 0 && <p className="vide">Aucun site : créez le premier pour pouvoir y rattacher des équipements.</p>}
    </>
  );
}

function SiteBloc({ site, types, onModifier }: { site: SiteRef; types: TypeEquipement[]; onModifier: () => void }) {
  const [eq, setEq] = useState<EquipementRef[]>([]);
  const [form, setForm] = useState<EquipementRef | 'nouveau' | null>(null);
  const charger = () => api.equipements(site.id).then(setEq).catch(() => undefined);
  useEffect(() => { charger(); }, [site.id]);
  return (
    <section className="carte" style={{ marginTop: 12 }}>
      <header className="entete" style={{ marginBottom: 8 }}>
        <div><b>{site.nom}</b> <span className="secondaire">{[site.adresse, site.codePostal, site.ville].filter(Boolean).join(' ')}</span></div>
        <span><button className="lien" onClick={onModifier}>Modifier le site</button> <button onClick={() => setForm('nouveau')}>Ajouter un équipement</button></span>
      </header>
      {form && <FormEquipement siteId={site.id} types={types} equipement={form === 'nouveau' ? undefined : form}
        onFait={() => { setForm(null); charger(); }} onAnnule={() => setForm(null)} />}
      <table className="liste">
        <thead><tr><th>Désignation</th><th>Type</th><th>Référence</th><th>N° de série</th><th>Installé le</th><th>Fin de garantie</th><th /></tr></thead>
        <tbody>
          {eq.map(e => (
            <tr key={e.id} style={{ cursor: 'default' }}>
              <td>{e.designation}</td><td>{e.typeLibelle}</td><td>{e.reference}</td><td>{e.numeroSerie ?? '—'}</td>
              <td>{jour(e.dateInstallation)}</td>
              <td className={e.dateFinGarantie && new Date(e.dateFinGarantie) < new Date() ? 'retard' : ''}>{jour(e.dateFinGarantie)}</td>
              <td><button className="lien" onClick={() => setForm(e)}>Modifier</button></td>
            </tr>
          ))}
          {eq.length === 0 && <tr><td colSpan={7} className="vide">Aucun équipement</td></tr>}
        </tbody>
      </table>
    </section>
  );
}

function FormSite({ clientId, site, onFait, onAnnule }: { clientId: number; site?: SiteRef; onFait: () => void; onAnnule: () => void }) {
  const [f, setF] = useState({ nom: site?.nom ?? '', adresse: site?.adresse ?? '', codePostal: site?.codePostal ?? '', ville: site?.ville ?? '',
    zoneDeplacement: site?.zoneDeplacement ?? '', distanceKm: site?.distanceKm?.toString() ?? '' });
  const [erreur, setErreur] = useState('');
  const c = (k: keyof typeof f) => (e: { target: { value: string } }) => setF({ ...f, [k]: e.target.value });
  async function valider(e: FormEvent) {
    e.preventDefault();
    const d = { clientId, nom: f.nom.trim(), adresse: vers(f.adresse), codePostal: vers(f.codePostal), ville: vers(f.ville),
      zoneDeplacement: vers(f.zoneDeplacement), distanceKm: f.distanceKm.trim() === '' ? null : Number(f.distanceKm) };
    try { if (site) await api.modifierSite(site.id, d); else await api.creerSite(d); onFait(); }
    catch (err) { setErreur((err as Error).message); }
  }
  return (
    <form className="carte formulaire" style={{ marginBottom: 12 }} onSubmit={valider}>
      <h2>{site ? 'Modifier le site' : 'Nouveau site'}</h2>
      <label>Nom du site<input value={f.nom} onChange={c('nom')} required /></label>
      <label>Adresse<input value={f.adresse} onChange={c('adresse')} /></label>
      <label>Code postal<input value={f.codePostal} onChange={c('codePostal')} /></label>
      <label>Ville<input value={f.ville} onChange={c('ville')} /></label>
      <label>Zone de déplacement <span className="secondaire">(facultatif)</span><input value={f.zoneDeplacement} onChange={c('zoneDeplacement')} /></label>
      <label>Distance depuis Anthon (km) <span className="secondaire">(facultatif)</span><input type="number" min={0} step="0.1" value={f.distanceKm} onChange={c('distanceKm')} /></label>
      {erreur && <p className="erreur">{erreur}</p>}
      <div className="actions"><button type="button" onClick={onAnnule}>Annuler</button><button className="primaire" type="submit">Enregistrer</button></div>
    </form>
  );
}

function FormEquipement({ siteId, types, equipement, onFait, onAnnule }:
  { siteId: number; types: TypeEquipement[]; equipement?: EquipementRef; onFait: () => void; onAnnule: () => void }) {
  const [f, setF] = useState({ typeEquipementId: equipement?.typeEquipementId ?? 0, reference: equipement?.reference ?? '', designation: equipement?.designation ?? '',
    numeroSerie: equipement?.numeroSerie ?? '', dateInstallation: equipement?.dateInstallation?.slice(0, 10) ?? '', dureeGarantieMois: equipement?.dureeGarantieMois?.toString() ?? '' });
  const [erreur, setErreur] = useState('');
  const c = (k: keyof typeof f) => (e: { target: { value: string } }) => setF({ ...f, [k]: k === 'typeEquipementId' ? Number(e.target.value) : e.target.value });
  const defaut = types.find(t => t.id === f.typeEquipementId)?.dureeGarantieMois;

  async function valider(e: FormEvent) {
    e.preventDefault();
    const d = { siteId, typeEquipementId: f.typeEquipementId, reference: f.reference.trim(), designation: f.designation.trim(), numeroSerie: vers(f.numeroSerie),
      dateInstallation: f.dateInstallation || null, dureeGarantieMois: f.dureeGarantieMois.trim() === '' ? null : Number(f.dureeGarantieMois) };
    try { if (equipement) await api.modifierEquipement(equipement.id, d); else await api.creerEquipement(d); onFait(); }
    catch (err) { setErreur((err as Error).message); }
  }
  return (
    <form className="carte formulaire" style={{ marginBottom: 12 }} onSubmit={valider}>
      <h2>{equipement ? "Modifier l'équipement" : 'Nouvel équipement'}</h2>
      <label>Type d'équipement
        <select value={f.typeEquipementId || ''} onChange={c('typeEquipementId')} required>
          <option value="">—</option>{types.map(t => <option key={t.id} value={t.id}>{t.libelle}</option>)}
        </select>
        {types.length === 0 && <span className="secondaire">Aucun type : créez-les depuis « Types d'équipement » (Responsable SAV ou Administrateur).</span>}
      </label>
      <label>Désignation<input value={f.designation} onChange={c('designation')} required /></label>
      <label>Référence<input value={f.reference} onChange={c('reference')} required /></label>
      <label>N° de série<input value={f.numeroSerie} onChange={c('numeroSerie')} /></label>
      <label>Date d'installation <span className="secondaire">(point de départ de la garantie)</span><input type="date" value={f.dateInstallation} onChange={c('dateInstallation')} /></label>
      <label>Durée de garantie (mois) <span className="secondaire">{defaut != null ? `vide = ${defaut} mois (valeur du type)` : 'vide = valeur du type, non définie pour l’instant'}</span>
        <input type="number" min={0} value={f.dureeGarantieMois} onChange={c('dureeGarantieMois')} /></label>
      {erreur && <p className="erreur">{erreur}</p>}
      <div className="actions"><button type="button" onClick={onAnnule}>Annuler</button><button className="primaire" type="submit">Enregistrer</button></div>
    </form>
  );
}

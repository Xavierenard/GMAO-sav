import { FormEvent, useEffect, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { api, ClientRef, EquipementRef, Priorite, SiteRef } from '../api';

// Création d'un ticket : client → site → équipement (§5-7)
export default function TicketForm() {
  const nav = useNavigate();
  const [recherche, setRecherche] = useState('');
  const [clients, setClients] = useState<ClientRef[]>([]);
  const [client, setClient] = useState<ClientRef | null>(null);
  const [sites, setSites] = useState<SiteRef[]>([]);
  const [siteId, setSiteId] = useState<number | null>(null);
  const [equipements, setEquipements] = useState<EquipementRef[]>([]);
  const [equipementId, setEquipementId] = useState<number | null>(null);
  const [priorite, setPriorite] = useState<Priorite>('P3');
  const [description, setDescription] = useState('');
  const [erreur, setErreur] = useState('');
  const [envoi, setEnvoi] = useState(false);

  useEffect(() => {
    if (client || recherche.trim().length < 2) { setClients([]); return; }
    const t = setTimeout(() => api.clients(recherche.trim()).then(setClients).catch(e => setErreur(e.message)), 250);
    return () => clearTimeout(t);
  }, [recherche, client]);

  useEffect(() => {
    setSiteId(null); setSites([]);
    if (client) api.sites(client.id).then(setSites).catch(e => setErreur(e.message));
  }, [client]);

  useEffect(() => {
    setEquipementId(null); setEquipements([]);
    if (siteId) api.equipements(siteId).then(setEquipements).catch(e => setErreur(e.message));
  }, [siteId]);

  async function valider(e: FormEvent) {
    e.preventDefault();
    if (!client || !siteId) { setErreur('Choisissez un client et un site.'); return; }
    setEnvoi(true); setErreur('');
    try {
      const t = await api.creerTicket({ clientId: client.id, siteId, equipementId, contactId: null, description, priorite });
      nav(`/tickets/${t.id}`);
    } catch (err) {
      setErreur((err as Error).message);
      setEnvoi(false);
    }
  }

  return (
    <>
      <header className="entete"><h1>Nouveau ticket</h1></header>
      <form className="carte formulaire" onSubmit={valider}>
        <label>Client
          {client ? (
            <div className="choisi">{client.code} · {client.raisonSociale}
              <button type="button" className="lien" onClick={() => { setClient(null); setRecherche(''); }}>Changer</button>
            </div>
          ) : (
            <>
              <input value={recherche} onChange={e => setRecherche(e.target.value)} placeholder="Nom ou code client" autoFocus />
              {clients.length > 0 && (
                <ul className="suggestions">
                  {clients.map(c => <li key={c.id} onClick={() => setClient(c)}>{c.code} · {c.raisonSociale} {c.ville && `(${c.ville})`}</li>)}
                </ul>
              )}
            </>
          )}
        </label>

        <label>Site
          <select value={siteId ?? ''} onChange={e => setSiteId(e.target.value ? Number(e.target.value) : null)} disabled={!client}>
            <option value="">—</option>
            {sites.map(s => <option key={s.id} value={s.id}>{s.nom}{s.ville ? ` · ${s.ville}` : ''}</option>)}
          </select>
        </label>

        <label>Équipement <span className="secondaire">(facultatif, sert au contrôle de garantie)</span>
          <select value={equipementId ?? ''} onChange={e => setEquipementId(e.target.value ? Number(e.target.value) : null)} disabled={!siteId}>
            <option value="">Non identifié</option>
            {equipements.map(q => <option key={q.id} value={q.id}>{q.designation} · {q.reference}{q.numeroSerie ? ` · S/N ${q.numeroSerie}` : ''}</option>)}
          </select>
        </label>

        <fieldset className="priorites">
          <legend>Priorité</legend>
          {(['P1', 'P2', 'P3', 'P4'] as Priorite[]).map(p => (
            <label key={p} className={`choix prio-${p} ${priorite === p ? 'coche' : ''}`}>
              <input type="radio" name="prio" value={p} checked={priorite === p} onChange={() => setPriorite(p)} />{p}
            </label>
          ))}
        </fieldset>

        <label>Description de la demande
          <textarea rows={5} value={description} onChange={e => setDescription(e.target.value)} required />
        </label>

        {erreur && <p className="erreur">{erreur}</p>}
        <div className="actions">
          <button type="button" onClick={() => nav('/tickets')}>Annuler</button>
          <button type="submit" className="primaire" disabled={envoi}>Créer le ticket</button>
        </div>
      </form>
    </>
  );
}

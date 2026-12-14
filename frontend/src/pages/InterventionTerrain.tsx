import { useEffect, useRef, useState } from 'react';
import { useParams } from 'react-router-dom';
import { api, envoyerPhoto, InterventionDetail, libelleStatutIntervention, urlPhoto } from '../api';
import SignaturePad, { SignatureHandle } from '../components/SignaturePad';
import { agir, enAttente, file, garder, retirer, retrouver, synchroniser } from '../offline';

export default function InterventionTerrain() {
  const id = Number(useParams().id);
  const cle = `inter.${id}`;
  const [d, setD] = useState<InterventionDetail | null>(retrouver<InterventionDetail>(cle));
  const [message, setMessage] = useState('');
  const [erreur, setErreur] = useState('');
  const [attente, setAttente] = useState(enAttente());
  const [vignettes, setVignettes] = useState<Record<number, string>>({});
  const [f, setF] = useState({ heuresNormales: 0, heuresMajorees: 0, tempsTrajetH: 0, kmParcourus: 0, fraisAnnexes: 0 });
  const [cr, setCr] = useState('');
  const [nom, setNom] = useState('');
  const sig = useRef<SignatureHandle>(null);

  const charger = async () => {
    await synchroniser();
    setAttente(enAttente());
    try {
      const r = await api.intervention(id);
      setD(r); garder(cle, r);
      if (r.pointages[0]) setF({ heuresNormales: r.pointages[0].heuresNormales, heuresMajorees: r.pointages[0].heuresMajorees, tempsTrajetH: r.pointages[0].tempsTrajetH, kmParcourus: r.pointages[0].kmParcourus, fraisAnnexes: r.pointages[0].fraisAnnexes });
    } catch { /* hors ligne : copie locale */ }
  };
  useEffect(() => { charger(); }, [id]);
  useEffect(() => {
    d?.photos.filter(p => !(p.id in vignettes)).forEach(p => urlPhoto(id, p.id).then(u => setVignettes(v => ({ ...v, [p.id]: u }))).catch(() => undefined));
  }, [d?.photos.length]);

  if (!d) return <p>{erreur || 'Chargement…'}</p>;
  const r = d.resume;
  const mesActions = file().filter(a => a.interventionId === id && !a.erreur);
  const rejetees = file().filter(a => a.interventionId === id && a.erreur);
  const demarreLocal = mesActions.some(a => a.url.endsWith('/demarrage'));
  const termineLocal = mesActions.some(a => a.url.endsWith('/cloture'));
  const statut = termineLocal ? 'TERMINEE' : demarreLocal && r.statut === 'PLANIFIEE' ? 'EN_COURS' : r.statut;

  async function action<T>(libelle: string, method: string, url: string, body: Record<string, unknown>) {
    setErreur(''); setMessage('');
    try {
      const res = await agir<T>(id, libelle, method, url, body);
      setAttente(enAttente());
      if (res.etat === 'en_file') setMessage('Pas de réseau : action enregistrée sur ce téléphone, elle partira automatiquement.');
      else await charger();
    } catch (e) { setErreur((e as Error).message); }
  }

  const num = (k: keyof typeof f) => (
    <input type="number" inputMode="decimal" min={0} step="0.25" value={f[k]} onChange={e => setF({ ...f, [k]: Number(e.target.value) })} />
  );

  return (
    <>
      <header className="entete"><h1>{r.numero} <span className="badge statut">{libelleStatutIntervention[statut]}</span></h1></header>
      {message && <div className="bandeau">{message}</div>}
      {rejetees.map(a => (
        <div key={a.id} className="bandeau rouge">« {a.libelle} » refusé par le serveur : {a.erreur}{' '}
          <button className="lien" onClick={() => { retirer(a.id); setAttente(enAttente()); }}>Ignorer</button></div>
      ))}
      {erreur && <p className="erreur">{erreur}</p>}

      <section className="carte">
        <dl>
          <dt>Client</dt><dd>{r.client}</dd>
          <dt>Site</dt><dd>{r.site}{r.adresseSite ? ` · ${r.adresseSite}` : ''}</dd>
          <dt>Équipement</dt><dd>{r.equipement ?? 'Non identifié'}</dd>
          <dt>Ticket</dt><dd>{r.ticketNumero}</dd>
        </dl>
        <p className="texte">{r.description}</p>
      </section>

      {statut === 'PLANIFIEE' && (
        <button className="primaire gros" style={{ marginTop: 16 }} onClick={() => action('Démarrage', 'POST', `/api/interventions/${id}/demarrage`, {})}>
          Démarrer l'intervention
        </button>
      )}

      {statut !== 'PLANIFIEE' && (
        <>
          <section className="carte" style={{ marginTop: 16 }}>
            <h2>Mon pointage</h2>
            <div className="formulaire">
              <label>Heures normales{num('heuresNormales')}</label>
              <label>Heures majorées (nuit, week-end){num('heuresMajorees')}</label>
              <label>Temps de trajet (h){num('tempsTrajetH')}</label>
              <label>Kilomètres{num('kmParcourus')}</label>
              <label>Frais annexes (€, péage, repas…){num('fraisAnnexes')}</label>
              <button className="primaire" onClick={() => action('Pointage', 'PUT', `/api/interventions/${id}/pointage`, f)}>Enregistrer mon pointage</button>
            </div>
          </section>

          <section className="carte" style={{ marginTop: 16 }}>
            <h2>Photos</h2>
            <div className="photos">{d.photos.map(p => vignettes[p.id] && <img key={p.id} src={vignettes[p.id]} alt={p.nomFichier} />)}</div>
            <input type="file" accept="image/*" capture="environment" style={{ marginTop: 8 }}
              onChange={async e => {
                const fichier = e.target.files?.[0];
                if (!fichier) return;
                try { await envoyerPhoto(id, fichier); await charger(); setErreur(''); }
                catch { setErreur('Photo non envoyée (pas de réseau ?). Reprenez-la une fois connecté.'); }
                e.target.value = '';
              }} />
          </section>
        </>
      )}

      {statut === 'EN_COURS' && (
        <section className="carte" style={{ marginTop: 16 }}>
          <h2>Compte rendu et signature du client</h2>
          <div className="formulaire">
            <label>Compte rendu<textarea rows={5} value={cr} onChange={e => setCr(e.target.value)} /></label>
            <label>Nom du signataire<input value={nom} onChange={e => setNom(e.target.value)} /></label>
            <SignaturePad ref={sig} />
            <button type="button" onClick={() => sig.current?.effacer()}>Effacer la signature</button>
            <button className="primaire gros" onClick={() => {
              if (!cr.trim() || !nom.trim()) { setErreur('Compte rendu et nom du signataire obligatoires.'); return; }
              if (sig.current?.vide()) { setErreur('La signature du client est nécessaire.'); return; }
              action('Clôture', 'POST', `/api/interventions/${id}/cloture`,
                { compteRendu: cr, signatureNom: nom, signatureImage: sig.current?.png(), saisiHorsLigne: !navigator.onLine });
            }}>Terminer et envoyer</button>
          </div>
        </section>
      )}

      {r.statut === 'TERMINEE' && d.compteRendu && (
        <section className="carte" style={{ marginTop: 16 }}>
          <h2>Compte rendu</h2>
          <p className="texte">{d.compteRendu}</p>
          <p className="secondaire">Signé par {d.signatureNom}{d.signeLe ? ` le ${new Date(d.signeLe).toLocaleString('fr-FR')}` : ''}</p>
        </section>
      )}
      {attente > 0 && <p className="secondaire">{attente} action(s) en attente d'envoi sur cet appareil.</p>}
    </>
  );
}

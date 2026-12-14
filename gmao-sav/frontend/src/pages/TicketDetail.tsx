import { FormEvent, useEffect, useState } from 'react';
import { Link, useNavigate, useParams } from 'react-router-dom';
import { api, dateHeure, HistoriqueLigne, TicketDetail as Ticket, TypePanne } from '../api';
import { BadgeCouverture, BadgePriorite, BadgeStatut } from '../components/Badges';

export default function TicketDetail() {
  const id = Number(useParams().id);
  const [t, setT] = useState<Ticket | null>(null);
  const [histo, setHisto] = useState<HistoriqueLigne[]>([]);
  const [erreur, setErreur] = useState('');
  const nav = useNavigate();

  const charger = () => {
    api.ticket(id).then(setT).catch(e => setErreur(e.message));
    api.historique(id).then(setHisto).catch(() => setHisto([]));
  };
  useEffect(charger, [id]);

  if (erreur) return <p className="erreur">{erreur}</p>;
  if (!t) return <p>Chargement…</p>;

  const qualifiable = t.statut === 'NOUVEAU' || t.statut === 'QUALIFIE';

  return (
    <>
      <header className="entete">
        <h1>{t.numero} <BadgePriorite p={t.priorite} /> <BadgeStatut s={t.statut} /></h1>
        <span>
          <Link to={`/devis?ticket=${t.id}`} className="bouton">Devis du ticket</Link>{' '}
          {['ATTENTE_DEVIS', 'QUALIFIE'].includes(t.statut) && (
            <button className="primaire" onClick={() => api.creerDevis(t.id, 'INTERVENTION').then(d => nav(`/devis/${d.id}`)).catch(e => setErreur(e.message))}>
              Créer un devis
            </button>
          )}
        </span>
      </header>

      <div className="grille">
        <section className="carte">
          <h2>Demande</h2>
          <dl>
            <dt>Client</dt><dd>{t.client}</dd>
            <dt>Site</dt><dd>{t.site}</dd>
            <dt>Créé le</dt><dd>{dateHeure(t.createdAt)} par {t.creePar}</dd>
          </dl>
          <p className="texte">{t.description}</p>
        </section>

        <section className="carte">
          <h2>Équipement et garantie</h2>
          <dl>
            <dt>Équipement</dt><dd>{t.equipement ?? 'Non identifié'}</dd>
            <dt>N° de série</dt><dd>{t.numeroSerie ?? '—'}</dd>
            <dt>Fin de garantie</dt><dd>{t.dateFinGarantie ? new Date(t.dateFinGarantie).toLocaleDateString('fr-FR') : '—'}</dd>
            <dt>Couverture</dt><dd><BadgeCouverture c={t.couverture} />{t.contrat && ` · contrat ${t.contrat}`}</dd>
          </dl>
          {t.couverture === 'HORS_GARANTIE' && <p className="alerte">Hors garantie : un devis devra être accepté avant intervention.</p>}
        </section>

        <section className="carte">
          <h2>Délais (SLA)</h2>
          <dl>
            <dt>Prise en charge avant</dt><dd>{dateHeure(t.echeancePriseEnCharge)}</dd>
            <dt>Pris en charge le</dt><dd>{dateHeure(t.prisEnChargeLe)}</dd>
            <dt>Résolution avant</dt><dd>{dateHeure(t.echeanceResolution)}</dd>
          </dl>
        </section>

        <section className="carte large">
          <h2>Qualification</h2>
          {qualifiable ? <Qualification t={t} onFait={charger} /> : (
            <dl>
              <dt>Type de panne</dt><dd>{t.typePanne ?? '—'}</dd>
              <dt>Symptômes</dt><dd>{t.symptomes ?? '—'}</dd>
              <dt>Diagnostic présumé</dt><dd>{t.diagnosticPresume ?? '—'}</dd>
              <dt>Cause probable</dt><dd>{t.causeProbable ?? '—'}</dd>
              <dt>Pièces probables</dt><dd>{t.piecesProbables ?? '—'}</dd>
            </dl>
          )}
        </section>

        <section className="carte large">
          <h2>Historique</h2>
          <ul className="historique">
            {histo.map((h, i) => <li key={i}><b>{dateHeure(h.horodatage)}</b> · {h.utilisateur ?? 'système'} · {h.action}</li>)}
          </ul>
        </section>
      </div>
    </>
  );
}

function Qualification({ t, onFait }: { t: Ticket; onFait: () => void }) {
  const [types, setTypes] = useState<TypePanne[]>([]);
  const [f, setF] = useState({
    typePanneId: t.typePanneId ?? 0,
    symptomes: t.symptomes ?? '',
    diagnosticPresume: t.diagnosticPresume ?? '',
    causeProbable: t.causeProbable ?? '',
    piecesProbables: t.piecesProbables ?? ''
  });
  const [erreur, setErreur] = useState('');

  useEffect(() => { api.typesPanne().then(setTypes).catch(e => setErreur(e.message)); }, []);
  const champ = (k: keyof typeof f) => (e: { target: { value: string } }) =>
    setF({ ...f, [k]: k === 'typePanneId' ? Number(e.target.value) : e.target.value });

  async function valider(e: FormEvent) {
    e.preventDefault();
    try { await api.qualifier(t.id, f); onFait(); } catch (err) { setErreur((err as Error).message); }
  }

  return (
    <form className="formulaire" onSubmit={valider}>
      <label>Type de panne
        <select value={f.typePanneId || ''} onChange={champ('typePanneId')} required>
          <option value="">—</option>
          {types.map(x => <option key={x.id} value={x.id}>{x.libelle}</option>)}
        </select>
      </label>
      <label>Symptômes<textarea rows={2} value={f.symptomes} onChange={champ('symptomes')} /></label>
      <label>Diagnostic présumé<textarea rows={2} value={f.diagnosticPresume} onChange={champ('diagnosticPresume')} /></label>
      <label>Cause probable<input value={f.causeProbable} onChange={champ('causeProbable')} /></label>
      <label>Pièces probables<input value={f.piecesProbables} onChange={champ('piecesProbables')} /></label>
      {erreur && <p className="erreur">{erreur}</p>}
      <div className="actions"><button type="submit" className="primaire">Enregistrer la qualification</button></div>
    </form>
  );
}

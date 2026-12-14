import { FormEvent, useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { api, InterventionResume, libelleStatutIntervention, Technicien, TicketResume } from '../api';

const lundi = (d: Date) => { const x = new Date(d); x.setHours(0, 0, 0, 0); x.setDate(x.getDate() - ((x.getDay() + 6) % 7)); return x; };
const heure = (iso: string) => new Date(iso).toLocaleTimeString('fr-FR', { hour: '2-digit', minute: '2-digit' });
const local = (d: Date) => new Date(d.getTime() - d.getTimezoneOffset() * 60000).toISOString().slice(0, 16);

export default function Planning() {
  const [debut, setDebut] = useState(lundi(new Date()));
  const [items, setItems] = useState<InterventionResume[]>([]);
  const [techs, setTechs] = useState<Technicien[]>([]);
  const [tickets, setTickets] = useState<TicketResume[]>([]);
  const [erreur, setErreur] = useState('');

  const fin = new Date(debut); fin.setDate(fin.getDate() + 7);
  const charger = () => api.planning(debut, fin).then(setItems).catch(e => setErreur(e.message));
  useEffect(() => { charger(); }, [debut]);
  useEffect(() => {
    api.techniciens().then(setTechs).catch(() => undefined);
    Promise.all([api.tickets('QUALIFIE'), api.tickets('PLANIFIE')]).then(([a, b]) => setTickets([...a, ...b])).catch(() => undefined);
  }, []);

  const jours = Array.from({ length: 6 }, (_, i) => { const d = new Date(debut); d.setDate(d.getDate() + i); return d; });
  const decale = (n: number) => { const d = new Date(debut); d.setDate(d.getDate() + n); setDebut(d); };

  return (
    <>
      <header className="entete">
        <h1>Planning</h1>
        <span>
          <button onClick={() => decale(-7)}>← Semaine précédente</button>{' '}
          <button onClick={() => setDebut(lundi(new Date()))}>Aujourd'hui</button>{' '}
          <button onClick={() => decale(7)}>Semaine suivante →</button>
        </span>
      </header>
      {erreur && <p className="erreur">{erreur}</p>}
      <div className="semaine">
        {jours.map(j => (
          <div key={j.toISOString()} className="jour">
            <h3>{j.toLocaleDateString('fr-FR', { weekday: 'long', day: 'numeric', month: 'short' })}</h3>
            {items.filter(i => new Date(i.debutPrevu).toDateString() === j.toDateString()).map(i => (
              <div key={i.id} className={`creneau ${i.statut}`}>
                <b>{heure(i.debutPrevu)}–{heure(i.finPrevue)}</b> · <Link to={`/tickets/${i.ticketId}`}>{i.ticketNumero}</Link>
                <div>{i.client} · {i.site}</div>
                <div className="secondaire">{i.techniciens} · {libelleStatutIntervention[i.statut]}</div>
                {i.statut === 'PLANIFIEE' && (
                  <button className="lien" style={{ padding: 0 }} onClick={() => api.annuler(i.id).then(charger).catch(e => setErreur(e.message))}>Annuler</button>
                )}
              </div>
            ))}
          </div>
        ))}
      </div>
      <Formulaire techs={techs} tickets={tickets} onFait={() => { setErreur(''); charger(); }} />
    </>
  );
}

function Formulaire({ techs, tickets, onFait }: { techs: Technicien[]; tickets: TicketResume[]; onFait: () => void }) {
  const [ticketId, setTicketId] = useState(0);
  const [debut, setDebut] = useState(local(new Date(Date.now() + 86400000)));
  const [fin, setFin] = useState(local(new Date(Date.now() + 86400000 + 4 * 3600000)));
  const [choisis, setChoisis] = useState<number[]>([]);
  const [erreur, setErreur] = useState('');

  async function valider(e: FormEvent) {
    e.preventDefault();
    try {
      await api.planifier({ ticketId, debutPrevu: new Date(debut).toISOString(), finPrevue: new Date(fin).toISOString(), technicienIds: choisis });
      setErreur(''); setChoisis([]); onFait();
    } catch (err) { setErreur((err as Error).message); }
  }

  return (
    <form className="carte formulaire" style={{ marginTop: 20 }} onSubmit={valider}>
      <h2>Planifier une intervention</h2>
      <label>Ticket (qualifié ; hors garantie : devis accepté requis)
        <select value={ticketId || ''} onChange={e => setTicketId(Number(e.target.value))} required>
          <option value="">—</option>
          {tickets.map(t => <option key={t.id} value={t.id}>{t.numero} · {t.client} · {t.site}</option>)}
        </select>
      </label>
      <label>Début<input type="datetime-local" value={debut} onChange={e => setDebut(e.target.value)} required /></label>
      <label>Fin<input type="datetime-local" value={fin} onChange={e => setFin(e.target.value)} required /></label>
      <fieldset className="techs" style={{ border: 0, padding: 0 }}>
        <legend style={{ fontWeight: 600 }}>Techniciens</legend>
        {techs.map(t => (
          <label key={t.id}>
            <input type="checkbox" checked={choisis.includes(t.id)}
              onChange={e => setChoisis(e.target.checked ? [...choisis, t.id] : choisis.filter(x => x !== t.id))} />{t.nom}
          </label>
        ))}
        {techs.length === 0 && <span className="secondaire">Aucun technicien : ajoutez-les dans l'administration (rôle Technicien).</span>}
      </fieldset>
      {erreur && <p className="erreur">{erreur}</p>}
      <div className="actions"><button className="primaire" type="submit">Planifier</button></div>
    </form>
  );
}

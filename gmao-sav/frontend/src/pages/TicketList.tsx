import { useEffect, useState } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { api, dateHeure, libelleStatut, TicketResume } from '../api';
import { BadgeCouverture, BadgePriorite, BadgeStatut } from '../components/Badges';

export default function TicketList() {
  const [statut, setStatut] = useState('');
  const [tickets, setTickets] = useState<TicketResume[]>([]);
  const [erreur, setErreur] = useState('');
  const nav = useNavigate();

  useEffect(() => {
    api.tickets(statut || undefined).then(setTickets).catch(e => setErreur(e.message));
  }, [statut]);

  const enRetard = (t: TicketResume) => t.echeanceResolution && new Date(t.echeanceResolution) < new Date()
    && !['TERMINE', 'FACTURE', 'CLOTURE', 'CLOTURE_SANS_INTERVENTION'].includes(t.statut);

  return (
    <>
      <header className="entete">
        <h1>Tickets SAV</h1>
        <Link to="/tickets/nouveau" className="bouton primaire">Nouveau ticket</Link>
      </header>
      <div className="filtres">
        <select value={statut} onChange={e => setStatut(e.target.value)}>
          <option value="">Tous les statuts</option>
          {Object.entries(libelleStatut).map(([k, v]) => <option key={k} value={k}>{v}</option>)}
        </select>
      </div>
      {erreur && <p className="erreur">{erreur}</p>}
      <table className="liste">
        <thead>
          <tr><th>N°</th><th>Prio.</th><th>Client / site</th><th>Équipement</th><th>Couverture</th><th>Statut</th><th>Échéance</th></tr>
        </thead>
        <tbody>
          {tickets.map(t => (
            <tr key={t.id} onClick={() => nav(`/tickets/${t.id}`)}>
              <td className="numero">{t.numero}</td>
              <td><BadgePriorite p={t.priorite} /></td>
              <td>{t.client}<div className="secondaire">{t.site}</div></td>
              <td>{t.equipement ?? '—'}</td>
              <td><BadgeCouverture c={t.couverture} /></td>
              <td><BadgeStatut s={t.statut} /></td>
              <td className={enRetard(t) ? 'retard' : ''}>{dateHeure(t.echeanceResolution)}</td>
            </tr>
          ))}
          {tickets.length === 0 && <tr><td colSpan={7} className="vide">Aucun ticket</td></tr>}
        </tbody>
      </table>
    </>
  );
}

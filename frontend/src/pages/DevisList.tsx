import { useEffect, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { api, DevisResume, euro, libelleStatutDevis } from '../api';

export default function DevisList() {
  const [l, setL] = useState<DevisResume[]>([]);
  const [erreur, setErreur] = useState('');
  const nav = useNavigate();
  useEffect(() => { api.devisListe().then(setL).catch(e => setErreur(e.message)); }, []);
  return (
    <>
      <header className="entete"><h1>Devis</h1></header>
      {erreur && <p className="erreur">{erreur}</p>}
      <table className="liste">
        <thead><tr><th>N°</th><th>Client</th><th>Ticket</th><th>Date</th><th>Statut</th><th>Total HT</th><th>Total TTC</th></tr></thead>
        <tbody>
          {l.map(d => (
            <tr key={d.id} onClick={() => nav(`/devis/${d.id}`)}>
              <td className="numero">{d.numero}</td><td>{d.client}</td><td>{d.ticketNumero ?? '—'}</td>
              <td>{new Date(d.dateDevis).toLocaleDateString('fr-FR')}</td>
              <td><span className="badge statut">{libelleStatutDevis[d.statut]}</span></td>
              <td>{euro(d.totalHt)}</td><td>{euro(d.totalTtc)}</td>
            </tr>
          ))}
          {l.length === 0 && <tr><td colSpan={7} className="vide">Aucun devis</td></tr>}
        </tbody>
      </table>
    </>
  );
}

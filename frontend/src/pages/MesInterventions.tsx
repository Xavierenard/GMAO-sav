import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { api, InterventionResume, libelleStatutIntervention } from '../api';
import { BadgePriorite } from '../components/Badges';
import { enAttente, garder, retrouver, synchroniser } from '../offline';

const heure = (iso: string) => new Date(iso).toLocaleString('fr-FR', { weekday: 'short', day: 'numeric', month: 'short', hour: '2-digit', minute: '2-digit' });

export default function MesInterventions() {
  const [l, setL] = useState<InterventionResume[]>(retrouver<InterventionResume[]>('mes') ?? []);
  const [horsLigne, setHorsLigne] = useState(false);
  const [attente, setAttente] = useState(enAttente());

  const charger = async () => {
    await synchroniser();
    setAttente(enAttente());
    try { const r = await api.mesInterventions(); setL(r); garder('mes', r); setHorsLigne(false); }
    catch { setHorsLigne(true); } // on garde la dernière copie reçue
  };
  useEffect(() => {
    charger();
    window.addEventListener('online', charger);
    return () => window.removeEventListener('online', charger);
  }, []);

  return (
    <>
      <header className="entete"><h1>Mes interventions</h1><button onClick={charger}>Actualiser</button></header>
      {horsLigne && <div className="bandeau">Hors ligne : liste enregistrée lors de la dernière connexion.</div>}
      {attente > 0 && <div className="bandeau">{attente} action(s) en attente d'envoi : elles partiront dès le retour du réseau.</div>}
      <div className="cartes">
        {l.map(i => (
          <Link key={i.id} to={`/terrain/${i.id}`} className={`carte-inter ${i.statut}`}>
            <div><b>{i.numero}</b> <BadgePriorite p={i.priorite} /> <span className="badge statut">{libelleStatutIntervention[i.statut]}</span></div>
            <div>{i.client} · {i.site}</div>
            <div className="secondaire">{heure(i.debutPrevu)}{i.adresseSite ? ` · ${i.adresseSite}` : ''}</div>
            {i.equipement && <div className="secondaire">{i.equipement}</div>}
          </Link>
        ))}
        {l.length === 0 && <p className="vide">Aucune intervention planifiée.</p>}
      </div>
    </>
  );
}

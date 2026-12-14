import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { api, euro, Indicateurs, libelleStatut } from '../api';

const pct = (v: number | null) => (v === null ? '—' : `${v.toLocaleString('fr-FR')} %`);
const moisCourt = (m: string) => new Date(`${m}-01`).toLocaleDateString('fr-FR', { month: 'short' });

function Kpi({ titre, valeur, detail, ton }: { titre: string; valeur: string | number; detail?: string; ton?: 'alerte-kpi' | 'bon' }) {
  return (
    <div className={`kpi ${ton ?? ''}`}>
      <div className="valeur">{valeur}</div>
      <div className="titre">{titre}</div>
      {detail && <div className="secondaire">{detail}</div>}
    </div>
  );
}

function Barres({ lignes }: { lignes: { libelle: string; nombre: number }[] }) {
  const max = Math.max(1, ...lignes.map(l => l.nombre));
  return (
    <>
      {lignes.map(l => (
        <div key={l.libelle} className="ligne-barre">
          <span>{l.libelle}</span>
          <div className="rail"><div className="rempli" style={{ width: `${(l.nombre / max) * 100}%` }} /></div>
          <b>{l.nombre}</b>
        </div>
      ))}
      {lignes.length === 0 && <p className="secondaire">Aucune donnée.</p>}
    </>
  );
}

export default function TableauDeBord() {
  const [jours, setJours] = useState(30);
  const [i, setI] = useState<Indicateurs | null>(null);
  const [erreur, setErreur] = useState('');
  useEffect(() => { setI(null); api.indicateurs(jours).then(setI).catch(e => setErreur(e.message)); }, [jours]);

  if (erreur) return <p className="erreur">{erreur}</p>;
  if (!i) return <p>Chargement…</p>;
  const max = Math.max(1, ...i.mensuel.flatMap(m => [m.crees, m.resolus]));

  return (
    <>
      <header className="entete">
        <h1>Tableau de bord</h1>
        <select style={{ width: 'auto' }} value={jours} onChange={e => setJours(Number(e.target.value))}>
          <option value={7}>7 derniers jours</option><option value={30}>30 derniers jours</option>
          <option value={90}>90 derniers jours</option><option value={365}>12 derniers mois</option>
        </select>
      </header>

      <div className="kpis">
        <Kpi titre="Tickets ouverts" valeur={i.ticketsOuverts} />
        <Kpi titre="Tickets en retard (SLA)" valeur={i.ticketsEnRetard} ton={i.ticketsEnRetard > 0 ? 'alerte-kpi' : 'bon'} detail="échéance de résolution dépassée" />
        <Kpi titre="Tickets créés" valeur={i.ticketsCrees} detail={`${i.ticketsResolus} résolus sur la période`} />
        <Kpi titre="Respect SLA résolution" valeur={pct(i.slaResolutionPct)} detail={i.slaResolutionMesures ? `sur ${i.slaResolutionMesures} tickets` : 'délais SLA non définis ou aucun ticket résolu'} />
        <Kpi titre="Respect SLA prise en charge" valeur={pct(i.slaPriseEnChargePct)} detail={i.slaPriseEnChargeMesures ? `sur ${i.slaPriseEnChargeMesures} tickets` : undefined} />
        <Kpi titre="Délai moyen de résolution" valeur={i.delaiMoyenResolutionH === null ? '—' : `${i.delaiMoyenResolutionH.toLocaleString('fr-FR')} h`} />
        <Kpi titre="Devis en attente du client" valeur={i.devisEnAttente} />
        <Kpi titre="Taux d'acceptation des devis" valeur={pct(i.tauxAcceptationPct)} detail={`${i.devisAcceptes} acceptés · ${i.devisRefuses} refusés`} />
        <Kpi titre="Devis acceptés (HT)" valeur={euro(i.caDevisAccepteHt)} />
        <Kpi titre="Interventions cette semaine" valeur={i.interventionsSemaine} detail={`${i.interventionsEnCours} en cours`} />
      </div>

      {i.marge && (
        <section className="carte" style={{ marginBottom: 16 }}>
          <h2>Marge prévisionnelle des devis acceptés</h2>
          <p style={{ margin: 0 }}>
            CA HT {euro(i.marge.caHt)} − déboursés {euro(i.marge.debourseHt)} = <b>{euro(i.marge.margeBrute)}{i.marge.tauxMargePct !== null && ` (${i.marge.tauxMargePct.toLocaleString('fr-FR')} %)`}</b>
          </p>
          {i.marge.devisSansDebourse > 0 && <p className="secondaire">{i.marge.devisSansDebourse} devis accepté(s) sans déboursés saisis, non pris en compte.</p>}
        </section>
      )}

      <div className="grille">
        <section className="carte">
          <h2>Tickets ouverts par statut</h2>
          <Barres lignes={i.ouvertsParStatut.map(s => ({ libelle: libelleStatut[s.libelle] ?? s.libelle, nombre: s.nombre }))} />
        </section>
        <section className="carte">
          <h2>Tickets ouverts par priorité</h2>
          <Barres lignes={i.ouvertsParPriorite} />
        </section>
        <section className="carte">
          <h2>Clients les plus demandeurs</h2>
          <Barres lignes={i.topClients.map(c => ({ libelle: c.client, nombre: c.nombre }))} />
        </section>
        <section className="carte large">
          <h2>Tickets créés et résolus, 6 derniers mois</h2>
          <div className="barres" role="img" aria-label="Tickets créés et résolus par mois">
            {i.mensuel.map(m => (
              <div key={m.mois} className="col">
                <div className="paire">
                  <div className="b" title={`${m.crees} créés`} style={{ height: `${(m.crees / max) * 100}%` }} />
                  <div className="b vert" title={`${m.resolus} résolus`} style={{ height: `${(m.resolus / max) * 100}%` }} />
                </div>
                <span className="mois">{moisCourt(m.mois)}</span>
                <span className="secondaire">{m.crees} / {m.resolus}</span>
              </div>
            ))}
          </div>
          <p className="secondaire">Foncé : créés · clair : résolus</p>
        </section>
      </div>
      <p style={{ marginTop: 12 }}><Link to="/tickets">Voir les tickets</Link></p>
    </>
  );
}

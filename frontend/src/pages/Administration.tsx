import { FormEvent, useEffect, useState } from 'react';
import { api, ClientInactif, dateHeure, EvenementAudit, libelleRole, UtilisateurLigne } from '../api';

type Onglet = 'utilisateurs' | 'journal' | 'rgpd';

export default function Administration() {
  const [onglet, setOnglet] = useState<Onglet>('utilisateurs');
  return (
    <>
      <header className="entete"><h1>Administration</h1></header>
      <div className="filtres" style={{ display: 'flex', gap: 8 }}>
        {([['utilisateurs', 'Utilisateurs'], ['journal', "Journal d'audit"], ['rgpd', 'RGPD : anonymisation']] as [Onglet, string][]).map(([k, v]) => (
          <button key={k} className={onglet === k ? 'primaire' : ''} onClick={() => setOnglet(k)}>{v}</button>
        ))}
      </div>
      {onglet === 'utilisateurs' && <Utilisateurs />}
      {onglet === 'journal' && <Journal />}
      {onglet === 'rgpd' && <Rgpd />}
    </>
  );
}

function Utilisateurs() {
  const [l, setL] = useState<UtilisateurLigne[]>([]);
  const [edition, setEdition] = useState<UtilisateurLigne | 'nouveau' | null>(null);
  const [erreur, setErreur] = useState('');
  const charger = () => api.utilisateurs().then(setL).catch(e => setErreur(e.message));
  useEffect(() => { charger(); }, []);
  return (
    <>
      <p className="secondaire">Ajoutez une personne avec son adresse e-mail Microsoft professionnelle : à sa première connexion, son compte est relié à cette fiche et elle reçoit le rôle choisi. Aucune intervention dans le portail Azure n'est nécessaire.</p>
      {erreur && <p className="erreur">{erreur}</p>}
      <p><button className="primaire" onClick={() => setEdition('nouveau')}>Ajouter une personne</button></p>
      {edition && <FormUtilisateur u={edition === 'nouveau' ? undefined : edition} onFait={() => { setEdition(null); charger(); }} onAnnule={() => setEdition(null)} />}
      <table className="liste">
        <thead><tr><th>Nom</th><th>E-mail</th><th>Rôle</th><th>Qualification</th><th>Première connexion</th><th>Accès</th><th /></tr></thead>
        <tbody>
          {l.map(u => (
            <tr key={u.id} style={{ cursor: 'default', opacity: u.actif ? 1 : 0.55 }}>
              <td>{u.prenom} {u.nom}</td><td>{u.email}</td><td>{libelleRole[u.role]}</td><td>{u.qualification ?? '—'}</td>
              <td>{u.connecte ? 'Faite' : 'Pas encore'}</td><td>{u.actif ? 'Actif' : 'Désactivé'}</td>
              <td><button className="lien" onClick={() => setEdition(u)}>Modifier</button></td>
            </tr>
          ))}
        </tbody>
      </table>
    </>
  );
}

function FormUtilisateur({ u, onFait, onAnnule }: { u?: UtilisateurLigne; onFait: () => void; onAnnule: () => void }) {
  const [f, setF] = useState({ nom: u?.nom ?? '', prenom: u?.prenom ?? '', email: u?.email ?? '', role: u?.role ?? 'ASSISTANTE_SAV', qualification: u?.qualification ?? '', actif: u?.actif ?? true });
  const [erreur, setErreur] = useState('');
  const c = (k: 'nom' | 'prenom' | 'email' | 'role' | 'qualification') => (e: { target: { value: string } }) => setF({ ...f, [k]: e.target.value });
  async function valider(e: FormEvent) {
    e.preventDefault();
    const d = { ...f, qualification: f.qualification.trim() || null };
    try { if (u) await api.modifierUtilisateur(u.id, d); else await api.creerUtilisateur(d); onFait(); }
    catch (err) { setErreur((err as Error).message); }
  }
  return (
    <form className="carte formulaire" style={{ marginBottom: 16 }} onSubmit={valider}>
      <h2>{u ? 'Modifier la personne' : 'Ajouter une personne'}</h2>
      <label>Prénom<input value={f.prenom} onChange={c('prenom')} required /></label>
      <label>Nom<input value={f.nom} onChange={c('nom')} required /></label>
      <label>E-mail Microsoft professionnel<input type="email" value={f.email} onChange={c('email')} required /></label>
      <label>Rôle
        <select value={f.role} onChange={c('role')}>{Object.entries(libelleRole).map(([k, v]) => <option key={k} value={k}>{v}</option>)}</select>
      </label>
      <label>Qualification <span className="secondaire">(sert au coût horaire des techniciens)</span><input value={f.qualification} onChange={c('qualification')} /></label>
      {u && <label style={{ flexDirection: 'row', gap: 8, alignItems: 'center' }}>
        <input type="checkbox" style={{ width: 'auto' }} checked={f.actif} onChange={e => setF({ ...f, actif: e.target.checked })} /> Accès actif (décocher à son départ)
      </label>}
      {erreur && <p className="erreur">{erreur}</p>}
      <div className="actions"><button type="button" onClick={onAnnule}>Annuler</button><button className="primaire" type="submit">Enregistrer</button></div>
    </form>
  );
}

function Journal() {
  const [table, setTable] = useState('');
  const [du, setDu] = useState('');
  const [au, setAu] = useState('');
  const [l, setL] = useState<EvenementAudit[]>([]);
  const [erreur, setErreur] = useState('');
  useEffect(() => { api.audit(table, du, au).then(l => { setL(l); setErreur(''); }).catch(e => setErreur(e.message)); }, [table, du, au]);
  return (
    <>
      <p className="secondaire">Chaque création, modification et validation est enregistrée avec la personne, l'heure réelle et l'adresse IP. Le journal ne peut ni être modifié ni être effacé. Les données personnelles (téléphone, e-mail, adresse…) n'y sont jamais copiées. 300 derniers événements affichés.</p>
      <div className="filtres" style={{ display: 'flex', gap: 8, flexWrap: 'wrap' }}>
        <select style={{ width: 'auto' }} value={table} onChange={e => setTable(e.target.value)}>
          <option value="">Toutes les données</option>
          {['ticket', 'devis', 'intervention', 'intervention_technicien', 'client', 'site', 'equipement', 'type_equipement', 'utilisateur'].map(t => <option key={t} value={t}>{t}</option>)}
        </select>
        <input type="date" style={{ width: 'auto' }} value={du} onChange={e => setDu(e.target.value)} aria-label="Du" />
        <input type="date" style={{ width: 'auto' }} value={au} onChange={e => setAu(e.target.value)} aria-label="Au" />
      </div>
      {erreur && <p className="erreur">{erreur}</p>}
      <table className="liste">
        <thead><tr><th>Date</th><th>Personne</th><th>Action</th><th>Donnée</th><th>Avant → après</th></tr></thead>
        <tbody>
          {l.map(e => (
            <tr key={e.id} style={{ cursor: 'default' }}>
              <td>{dateHeure(e.horodatage)}{e.actionLe !== e.horodatage && <div className="secondaire">saisi à {dateHeure(e.actionLe)}</div>}</td>
              <td>{e.utilisateur ?? 'système'}</td><td>{e.action}</td><td>{e.table} #{e.enregistrementId}</td>
              <td className="secondaire" style={{ maxWidth: 420, wordBreak: 'break-word' }}>{e.avant ?? '∅'} → {e.apres ?? '∅'}</td>
            </tr>
          ))}
          {l.length === 0 && <tr><td colSpan={5} className="vide">Aucun événement</td></tr>}
        </tbody>
      </table>
    </>
  );
}

function Rgpd() {
  const [mois, setMois] = useState(36);
  const [l, setL] = useState<ClientInactif[]>([]);
  const [erreur, setErreur] = useState('');
  const charger = () => api.clientsInactifs(mois).then(r => { setL(r); setErreur(''); }).catch(e => setErreur(e.message));
  useEffect(() => { charger(); }, [mois]);

  async function anonymiser(c: ClientInactif) {
    if (!window.confirm(`Anonymiser définitivement « ${c.raisonSociale} » ?\n\nSes coordonnées et celles de ses contacts seront effacées. Les tickets, devis et interventions sont conservés. Cette action est irréversible.`)) return;
    try { await api.anonymiser(c.id); charger(); } catch (e) { setErreur((e as Error).message); }
  }

  return (
    <>
      <p className="secondaire">La durée de conservation n'étant pas encore arrêtée, vous choisissez ici la durée d'inactivité et validez client par client : rien n'est supprimé automatiquement. Seuls les clients sans ticket ouvert sont proposés.</p>
      <div className="filtres">
        Clients sans activité depuis{' '}
        <select style={{ width: 'auto' }} value={mois} onChange={e => setMois(Number(e.target.value))}>
          {[12, 24, 36, 60].map(m => <option key={m} value={m}>{m} mois</option>)}
        </select>
      </div>
      {erreur && <p className="erreur">{erreur}</p>}
      <table className="liste">
        <thead><tr><th>Code</th><th>Client</th><th>Dernière activité</th><th /></tr></thead>
        <tbody>
          {l.map(c => (
            <tr key={c.id} style={{ cursor: 'default' }}>
              <td className="numero">{c.code}</td><td>{c.raisonSociale}</td>
              <td>{c.derniereActivite ? new Date(c.derniereActivite).toLocaleDateString('fr-FR') : '—'}</td>
              <td><button onClick={() => anonymiser(c)}>Anonymiser</button></td>
            </tr>
          ))}
          {l.length === 0 && <tr><td colSpan={4} className="vide">Aucun client à anonymiser</td></tr>}
        </tbody>
      </table>
    </>
  );
}

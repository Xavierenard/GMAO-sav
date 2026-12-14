import { FormEvent, useEffect, useState } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { api, ClientRef } from '../api';

export default function Clients() {
  const [q, setQ] = useState('');
  const [l, setL] = useState<ClientRef[]>([]);
  const [erreur, setErreur] = useState('');
  const [creation, setCreation] = useState(false);
  const nav = useNavigate();

  useEffect(() => {
    const t = setTimeout(() => api.clients(q.trim()).then(setL).catch(e => setErreur(e.message)), 250);
    return () => clearTimeout(t);
  }, [q]);

  return (
    <>
      <header className="entete">
        <h1>Clients et parc installé</h1>
        <span>
          <Link to="/types-equipement" className="bouton">Types d'équipement</Link>{' '}
          <button className="primaire" onClick={() => setCreation(!creation)}>Nouveau client</button>
        </span>
      </header>
      {creation && <FormClient onFait={id => nav(`/clients/${id}`)} onAnnule={() => setCreation(false)} />}
      <div className="filtres"><input style={{ maxWidth: 360 }} placeholder="Rechercher (nom ou code)" value={q} onChange={e => setQ(e.target.value)} /></div>
      {erreur && <p className="erreur">{erreur}</p>}
      <table className="liste">
        <thead><tr><th>Code</th><th>Raison sociale</th><th>Ville</th><th>Téléphone</th><th>E-mail</th></tr></thead>
        <tbody>
          {l.map(c => (
            <tr key={c.id} onClick={() => nav(`/clients/${c.id}`)}>
              <td className="numero">{c.code}</td><td>{c.raisonSociale}</td><td>{c.ville ?? '—'}</td><td>{c.telephone ?? '—'}</td><td>{c.email ?? '—'}</td>
            </tr>
          ))}
          {l.length === 0 && <tr><td colSpan={5} className="vide">Aucun client</td></tr>}
        </tbody>
      </table>
    </>
  );
}

const vers = (s: string) => (s.trim() === '' ? null : s.trim());

export function FormClient({ client, onFait, onAnnule }: { client?: ClientRef; onFait: (id: number) => void; onAnnule: () => void }) {
  const [f, setF] = useState({
    code: client?.code ?? '', raisonSociale: client?.raisonSociale ?? '', siret: client?.siret ?? '', adresse: client?.adresse ?? '',
    codePostal: client?.codePostal ?? '', ville: client?.ville ?? '', telephone: client?.telephone ?? '', email: client?.email ?? ''
  });
  const [erreur, setErreur] = useState('');
  const c = (k: keyof typeof f) => (e: { target: { value: string } }) => setF({ ...f, [k]: e.target.value });

  async function valider(e: FormEvent) {
    e.preventDefault();
    const d = { code: f.code.trim(), raisonSociale: f.raisonSociale.trim(), siret: vers(f.siret), adresse: vers(f.adresse),
      codePostal: vers(f.codePostal), ville: vers(f.ville), telephone: vers(f.telephone), email: vers(f.email) };
    try {
      if (client) { await api.modifierClient(client.id, d); onFait(client.id); }
      else onFait((await api.creerClient(d)).id);
    } catch (err) { setErreur((err as Error).message); }
  }

  return (
    <form className="carte formulaire" style={{ marginBottom: 16 }} onSubmit={valider}>
      <h2>{client ? 'Modifier le client' : 'Nouveau client'}</h2>
      <label>Code client<input value={f.code} onChange={c('code')} required /></label>
      <label>Raison sociale<input value={f.raisonSociale} onChange={c('raisonSociale')} required /></label>
      <label>SIRET <span className="secondaire">(14 chiffres, facultatif)</span><input value={f.siret} onChange={c('siret')} inputMode="numeric" maxLength={14} /></label>
      <label>Adresse<input value={f.adresse} onChange={c('adresse')} /></label>
      <label>Code postal<input value={f.codePostal} onChange={c('codePostal')} /></label>
      <label>Ville<input value={f.ville} onChange={c('ville')} /></label>
      <label>Téléphone<input value={f.telephone} onChange={c('telephone')} /></label>
      <label>E-mail <span className="secondaire">(sert à l'envoi des devis)</span><input type="email" value={f.email} onChange={c('email')} /></label>
      {erreur && <p className="erreur">{erreur}</p>}
      <div className="actions"><button type="button" onClick={onAnnule}>Annuler</button><button className="primaire" type="submit">Enregistrer</button></div>
    </form>
  );
}

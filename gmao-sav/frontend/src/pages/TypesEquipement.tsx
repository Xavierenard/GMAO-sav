import { FormEvent, useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { api, TypeEquipement } from '../api';

export default function TypesEquipement() {
  const [l, setL] = useState<TypeEquipement[]>([]);
  const [libelle, setLibelle] = useState('');
  const [duree, setDuree] = useState('');
  const [edition, setEdition] = useState<TypeEquipement | null>(null);
  const [erreur, setErreur] = useState('');
  const charger = () => api.typesEquipement().then(setL).catch(e => setErreur(e.message));
  useEffect(() => { charger(); }, []);

  async function valider(e: FormEvent) {
    e.preventDefault();
    const d = { libelle: libelle.trim(), dureeGarantieMois: duree.trim() === '' ? null : Number(duree) };
    try {
      if (edition) await api.modifierTypeEquipement(edition.id, d); else await api.creerTypeEquipement(d);
      setLibelle(''); setDuree(''); setEdition(null); setErreur(''); charger();
    } catch (err) { setErreur((err as Error).message); }
  }

  return (
    <>
      <header className="entete"><h1>Types d'équipement</h1><Link to="/clients" className="bouton">← Clients et parc</Link></header>
      <p className="secondaire">La durée de garantie du type est reprise automatiquement sur chaque nouvel équipement (modifiable équipement par équipement).</p>
      <form className="carte formulaire" onSubmit={valider}>
        <label>Libellé<input value={libelle} onChange={e => setLibelle(e.target.value)} required /></label>
        <label>Durée de garantie par défaut (mois) <span className="secondaire">(facultatif tant que non défini)</span>
          <input type="number" min={0} value={duree} onChange={e => setDuree(e.target.value)} /></label>
        {erreur && <p className="erreur">{erreur}</p>}
        <div className="actions">
          {edition && <button type="button" onClick={() => { setEdition(null); setLibelle(''); setDuree(''); }}>Annuler</button>}
          <button className="primaire" type="submit">{edition ? 'Enregistrer' : 'Ajouter le type'}</button>
        </div>
      </form>
      <table className="liste" style={{ marginTop: 16 }}>
        <thead><tr><th>Type</th><th>Garantie par défaut</th><th /></tr></thead>
        <tbody>
          {l.map(t => (
            <tr key={t.id} style={{ cursor: 'default' }}>
              <td>{t.libelle}</td><td>{t.dureeGarantieMois != null ? `${t.dureeGarantieMois} mois` : 'non définie'}</td>
              <td><button className="lien" onClick={() => { setEdition(t); setLibelle(t.libelle); setDuree(t.dureeGarantieMois?.toString() ?? ''); }}>Modifier</button></td>
            </tr>
          ))}
          {l.length === 0 && <tr><td colSpan={3} className="vide">Aucun type</td></tr>}
        </tbody>
      </table>
    </>
  );
}

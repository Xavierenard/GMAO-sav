import { useEffect, useState } from 'react';
import { useParams } from 'react-router-dom';
import { api, DebourseLigne, DevisDetail as Devis, euro, LigneDevis, libelleStatutDevis, MargeDevis, ouvrirPdfDevis } from '../api';

const natures: Record<string, string> = {
  MAIN_OEUVRE: "Main-d'œuvre", DEPLACEMENT: 'Déplacement', SOUS_TRAITANCE: 'Sous-traitance',
  FOURNITURE: 'Fourniture', PIECE: 'Pièce', KIT: 'Kit', ACCESSOIRE: 'Accessoire', FORFAIT_CONTRAT: 'Forfait contrat'
};
const vide = (): LigneDevis => ({ nature: 'MAIN_OEUVRE', designation: '', quantite: 1, unite: 'h', prixUnitaireHt: 0, remisePct: 0, tauxTva: 20 });

export default function DevisDetail() {
  const id = Number(useParams().id);
  const [d, setD] = useState<Devis | null>(null);
  const [lignes, setLignes] = useState<LigneDevis[]>([]);
  const [erreur, setErreur] = useState('');
  const [motif, setMotif] = useState('');
  const [dest, setDest] = useState('');
  const [marge, setMarge] = useState<MargeDevis | null>(null);
  const [deb, setDeb] = useState<DebourseLigne[]>([]);
  const [autoriseMarge, setAutoriseMarge] = useState(true);

  const maj = (x: Devis) => { setD(x); setLignes(x.lignes); setErreur(''); };
  useEffect(() => { api.devis(id).then(maj).catch(e => setErreur(e.message)); }, [id]);
  const chargerMarge = () => api.marge(id)
    .then(m => { setMarge(m); setDeb(m.lignes); })
    .catch(() => setAutoriseMarge(false)); // 403 : profil sans accès à la marge
  useEffect(() => { chargerMarge(); }, [id]);
  const agir = (p: Promise<Devis>) => p.then(maj).catch(e => setErreur(e.message));

  if (!d) return erreur ? <p className="erreur">{erreur}</p> : <p>Chargement…</p>;
  const edition = d.statut === 'BROUILLON';
  const set = (i: number, k: keyof LigneDevis, v: string | number) => setLignes(lignes.map((l, j) => (j === i ? { ...l, [k]: v } : l)));
  const montant = (l: LigneDevis) => Math.round(l.quantite * l.prixUnitaireHt * (1 - l.remisePct / 100) * 100) / 100;

  return (
    <>
      <header className="entete">
        <h1>{d.numero} <span className="badge statut">{libelleStatutDevis[d.statut]}</span></h1>
        <span><button onClick={() => ouvrirPdfDevis(d.id).catch(e => setErreur(e.message))}>Voir le PDF</button></span>
      </header>
      <section className="carte">
        <dl><dt>Client</dt><dd>{d.client}</dd><dt>Site</dt><dd>{d.site ?? '—'}</dd><dt>Ticket</dt><dd>{d.ticketNumero ?? '—'}</dd>
          {d.motifRefus && <><dt>Motif de refus</dt><dd>{d.motifRefus}</dd></>}</dl>
      </section>
      <section className="carte" style={{ marginTop: 16 }}>
        <h2>Lignes</h2>
        <table className="liste">
          <thead><tr><th>Nature</th><th>Désignation</th><th>Qté</th><th>Unité</th><th>PU HT</th><th>Remise %</th><th>TVA %</th><th>Total HT</th><th /></tr></thead>
          <tbody>
            {lignes.map((l, i) => (
              <tr key={i} style={{ cursor: 'default' }}>
                <td><select disabled={!edition} value={l.nature} onChange={e => set(i, 'nature', e.target.value)}>
                  {Object.entries(natures).map(([k, v]) => <option key={k} value={k}>{v}</option>)}</select></td>
                <td><input disabled={!edition} value={l.designation} onChange={e => set(i, 'designation', e.target.value)} /></td>
                <td><input type="number" disabled={!edition} value={l.quantite} onChange={e => set(i, 'quantite', Number(e.target.value))} /></td>
                <td><input disabled={!edition} value={l.unite} onChange={e => set(i, 'unite', e.target.value)} /></td>
                <td><input type="number" disabled={!edition} value={l.prixUnitaireHt} onChange={e => set(i, 'prixUnitaireHt', Number(e.target.value))} /></td>
                <td><input type="number" disabled={!edition} value={l.remisePct} onChange={e => set(i, 'remisePct', Number(e.target.value))} /></td>
                <td><input type="number" disabled={!edition} value={l.tauxTva} onChange={e => set(i, 'tauxTva', Number(e.target.value))} /></td>
                <td>{euro(montant(l))}</td>
                <td>{edition && <button className="lien" onClick={() => setLignes(lignes.filter((_, j) => j !== i))}>Retirer</button>}</td>
              </tr>
            ))}
          </tbody>
        </table>
        {edition && <div className="actions" style={{ marginTop: 12, justifyContent: 'space-between' }}>
          <button onClick={() => setLignes([...lignes, vide()])}>Ajouter une ligne</button>
          <button className="primaire" onClick={() => agir(api.lignesDevis(d.id, lignes))}>Enregistrer les lignes</button>
        </div>}
        <p style={{ textAlign: 'right' }}>Total HT {euro(d.totalHt)} · TVA {euro(d.totalTva)} · <b>Total TTC {euro(d.totalTtc)}</b></p>
      </section>
      {erreur && <p className="erreur">{erreur}</p>}
      <div className="actions" style={{ marginTop: 16 }}>
        {edition && <>
          <input style={{ maxWidth: 300 }} type="email" placeholder={d.emailClient ?? 'E-mail du client'} value={dest} onChange={e => setDest(e.target.value)} />
          <button className="primaire" onClick={() => agir(api.envoyerDevis(d.id, dest || null, null))}>Envoyer le devis par mail</button>
        </>}
        {d.statut === 'ENVOYE' && <>
          <input style={{ maxWidth: 280 }} placeholder="Motif si refus" value={motif} onChange={e => setMotif(e.target.value)} />
          <button onClick={() => agir(api.decisionDevis(d.id, false, motif))}>Refusé par le client</button>
          <button className="primaire" onClick={() => agir(api.decisionDevis(d.id, true))}>Accepté par le client</button>
        </>}
      </div>
      {autoriseMarge && marge && (
        <section className="carte" style={{ marginTop: 16 }}>
          <h2>Déboursés prévisionnels et marge <span className="secondaire">(interne, absent du PDF)</span></h2>
          <table className="liste">
            <thead><tr><th>Poste</th><th>Libellé</th><th>Qté</th><th>Coût unitaire</th><th>Montant</th><th /></tr></thead>
            <tbody>
              {deb.map((x, i) => (
                <tr key={i} style={{ cursor: 'default' }}>
                  <td><select value={x.poste} onChange={e => setDeb(deb.map((y, j) => j === i ? { ...y, poste: e.target.value } : y))}>
                    {Object.entries(natures).filter(([k]) => k !== 'FORFAIT_CONTRAT').map(([k, v]) => <option key={k} value={k}>{v}</option>)}</select></td>
                  <td><input value={x.libelle} onChange={e => setDeb(deb.map((y, j) => j === i ? { ...y, libelle: e.target.value } : y))} /></td>
                  <td><input type="number" value={x.quantite} onChange={e => setDeb(deb.map((y, j) => j === i ? { ...y, quantite: Number(e.target.value) } : y))} /></td>
                  <td><input type="number" value={x.coutUnitaire} onChange={e => setDeb(deb.map((y, j) => j === i ? { ...y, coutUnitaire: Number(e.target.value) } : y))} /></td>
                  <td>{euro(Math.round(x.quantite * x.coutUnitaire * 100) / 100)}</td>
                  <td><button className="lien" onClick={() => setDeb(deb.filter((_, j) => j !== i))}>Retirer</button></td>
                </tr>
              ))}
            </tbody>
          </table>
          <div className="actions" style={{ marginTop: 12, justifyContent: 'space-between' }}>
            <button onClick={() => setDeb([...deb, { poste: 'MAIN_OEUVRE', libelle: '', quantite: 1, coutUnitaire: 0, fournisseur: null }])}>Ajouter un déboursé</button>
            <button className="primaire" onClick={() => api.debourses(d.id, deb).then(m => { setMarge(m); setDeb(m.lignes); setErreur(''); }).catch(e => setErreur(e.message))}>Enregistrer</button>
          </div>
          <p style={{ textAlign: 'right' }}>
            CA HT {euro(marge.caHt)} − déboursés {euro(marge.debourse)} = <b>marge {euro(marge.margeBrute)}
            {marge.tauxMargePct !== null && ` (${marge.tauxMargePct.toLocaleString('fr-FR')} %)`}</b>
          </p>
        </section>
      )}
    </>
  );
}

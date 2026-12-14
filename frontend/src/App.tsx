import { AuthenticatedTemplate, UnauthenticatedTemplate, useMsal } from '@azure/msal-react';
import { ReactNode, useEffect, useState } from 'react';
import { NavLink, Navigate, Route, Routes } from 'react-router-dom';
import { api, CLE_ESSAI, Moi } from './api';
import { apiScopes } from './auth';
import TicketList from './pages/TicketList';
import TicketForm from './pages/TicketForm';
import TicketDetail from './pages/TicketDetail';
import DevisList from './pages/DevisList';
import DevisDetail from './pages/DevisDetail';
import Planning from './pages/Planning';
import Administration from './pages/Administration';
import TableauDeBord from './pages/TableauDeBord';
import Clients from './pages/Clients';
import ClientFiche from './pages/ClientFiche';
import TypesEquipement from './pages/TypesEquipement';
import MesInterventions from './pages/MesInterventions';
import InterventionTerrain from './pages/InterventionTerrain';

function Menu({ pied }: { pied: (moi: Moi | null) => ReactNode }) {
  const lien = ({ isActive }: { isActive: boolean }) => (isActive ? 'actif' : '');
  const [moi, setMoi] = useState<Moi | null>(null);
  useEffect(() => { api.moi().then(setMoi).catch(() => undefined); }, []);
  const role = moi?.role;
  return (
    <aside className="menu">
      <div className="logo">COMETE-J.PARIS<span>GMAO SAV</span></div>
      <nav>
        <NavLink to="/tableau-de-bord" className={lien}>Tableau de bord</NavLink>
        <NavLink to="/tickets" className={lien}>Tickets</NavLink>
        <NavLink to="/devis" className={lien}>Devis</NavLink>
        <NavLink to="/clients" className={lien}>Clients et parc</NavLink>
        <NavLink to="/planning" className={lien}>Planning</NavLink>
        <NavLink to="/terrain" className={lien}>Mes interventions</NavLink>
        {role === 'ADMINISTRATEUR' && <NavLink to="/administration" className={lien}>Administration</NavLink>}
      </nav>
      <div className="utilisateur">{pied(moi)}</div>
    </aside>
  );
}

function Routage() {
  return (
    <Routes>
      <Route path="/" element={<Navigate to="/tableau-de-bord" replace />} />
      <Route path="/tableau-de-bord" element={<TableauDeBord />} />
      <Route path="/tickets" element={<TicketList />} />
      <Route path="/tickets/nouveau" element={<TicketForm />} />
      <Route path="/tickets/:id" element={<TicketDetail />} />
      <Route path="/devis" element={<DevisList />} />
      <Route path="/devis/:id" element={<DevisDetail />} />
      <Route path="/planning" element={<Planning />} />
      <Route path="/administration" element={<Administration />} />
      <Route path="/clients" element={<Clients />} />
      <Route path="/clients/:id" element={<ClientFiche />} />
      <Route path="/types-equipement" element={<TypesEquipement />} />
      <Route path="/terrain" element={<MesInterventions />} />
      <Route path="/terrain/:id" element={<InterventionTerrain />} />
    </Routes>
  );
}

function MenuMicrosoft() {
  const { instance, accounts } = useMsal();
  return (
    <Menu pied={(moi) => (
      <>
        {moi?.nom ?? accounts[0]?.name}
        <button className="lien" onClick={() => instance.logoutRedirect()}>Se déconnecter</button>
      </>
    )} />
  );
}

interface CompteEssai { email: string; libelle: string; role: string }

/** MODE ESSAI : choix d'un compte de démonstration, sans connexion Microsoft. */
export function AppEssai() {
  const [comptes, setComptes] = useState<CompteEssai[]>([]);
  const [email, setEmail] = useState<string>(() => {
    try { return localStorage.getItem(CLE_ESSAI) ?? ''; } catch { return ''; }
  });
  const [erreur, setErreur] = useState<string | null>(null);
  useEffect(() => {
    fetch('/api/essai/utilisateurs')
      .then((r) => (r.ok ? r.json() : Promise.reject(new Error(`Erreur ${r.status}`))))
      .then((l: CompteEssai[]) => setComptes(l))
      .catch((e: Error) => setErreur(e.message));
  }, []);
  const choisir = (v: string) => {
    try { localStorage.setItem(CLE_ESSAI, v); } catch { /* stockage indisponible */ }
    setEmail(v);
  };
  const connu = comptes.some((c) => c.email === email);

  if (!connu) {
    return (
      <div className="connexion">
        <div className="logo">COMETE-J.PARIS<span>GMAO SAV : MODE ESSAI</span></div>
        {erreur && <p>Le serveur ne répond pas ({erreur}).</p>}
        <p>Choisissez un compte de démonstration :</p>
        {comptes.map((c) => (
          <button key={c.email} className="primaire" onClick={() => choisir(c.email)}>
            {c.libelle} ({c.role})
          </button>
        ))}
      </div>
    );
  }
  return (
    <div className="appli" key={email}>
      <Menu pied={(moi) => (
        <>
          {moi?.nom ?? email}
          <button className="lien" onClick={() => choisir('')}>Changer de compte (essai)</button>
        </>
      )} />
      <main>
        <Routage />
      </main>
    </div>
  );
}

export default function App() {
  const { instance } = useMsal();
  return (
    <>
      <AuthenticatedTemplate>
        <div className="appli">
          <MenuMicrosoft />
          <main>
            <Routage />
          </main>
        </div>
      </AuthenticatedTemplate>
      <UnauthenticatedTemplate>
        <div className="connexion">
          <div className="logo">COMETE-J.PARIS<span>GMAO SAV</span></div>
          <button className="primaire" onClick={() => instance.loginRedirect({ scopes: apiScopes })}>
            Se connecter avec Microsoft
          </button>
        </div>
      </UnauthenticatedTemplate>
    </>
  );
}

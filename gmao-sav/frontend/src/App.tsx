import { AuthenticatedTemplate, UnauthenticatedTemplate, useMsal } from '@azure/msal-react';
import { useEffect, useState } from 'react';
import { NavLink, Navigate, Route, Routes } from 'react-router-dom';
import { api, Moi } from './api';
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

function Menu() {
  const { instance, accounts } = useMsal();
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
      <div className="utilisateur">
        {moi?.nom ?? accounts[0]?.name}
        <button className="lien" onClick={() => instance.logoutRedirect()}>Se déconnecter</button>
      </div>
    </aside>
  );
}

export default function App() {
  const { instance } = useMsal();
  return (
    <>
      <AuthenticatedTemplate>
        <div className="appli">
          <Menu />
          <main>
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

# Mise en service : liste de contrôle

À dérouler dans l'ordre, avant d'ouvrir l'application aux utilisateurs.

## 1. Microsoft Entra ID (portail Azure)
- [ ] Application **API** « GMAO SAV API » : exposer une API `api://<id>/access_as_user`.
- [ ] Application **Web (SPA)** « GMAO SAV » : URI de redirection de production, autorisée à appeler l'API.
- [ ] Dans « Applications d'entreprise », activer **« Attribution requise »** et n'affecter que les personnes autorisées à utiliser la GMAO.
- [ ] **Authentification multifacteur** imposée par accès conditionnel.
- [ ] Les rôles ne se gèrent **pas** dans Azure : ils sont attribués dans l'application (menu Administration).
- [ ] Ajouter le premier administrateur par `database/002_premier_administrateur.sql` (son e-mail Microsoft suffit ; le compte est relié à la première connexion).

## 2. Hébergement et secrets
- [ ] Ressources Azure en **région UE** (App Service ou conteneur, PostgreSQL flexible server, Blob Storage).
- [ ] **Azure Key Vault** pour : mot de passe de la base, secret de l'application d'envoi de mail. Rien de secret dans `appsettings.json`.
- [ ] HTTPS uniquement ; `Cors:Origins` limité à l'adresse de production ; `AllowedHosts` renseigné.
- [ ] Désactiver Swagger en production (déjà limité à l'environnement de développement).

## 3. Base de données
- [ ] Exécuter `001_schema.sql`, créer le compte `gmao_app`, puis `003_droits.sql`.
- [ ] **Sauvegardes** : sauvegarde automatique avec restauration à un instant donné (PITR) activée, rétention d'au moins 30 jours ; **faire un test de restauration** avant l'ouverture.
- [ ] Paramétrer les valeurs « à définir » du §30 : `sla_priorite` (délais par priorité), durées de garantie par type d'équipement, `cout_horaire`, `parametre_valorisation` (clé `COUT_KM`).
- [ ] Confirmer les horaires ouvrés et les jours fériés de `appsettings.json` (section `Sla`).

## 4. Fichiers
- [ ] Remplacer `LocalFileStore` par un stockage **Azure Blob Storage** (interface `IFileStore`), conteneur privé, accès par identité managée.
- [ ] Chiffrement au repos activé, suppression logique / rétention définie.

## 5. Mail (Outlook)
- [ ] Application Entra ID d'envoi avec la permission applicative `Mail.Send`.
- [ ] **Restreindre à la seule boîte SAV** par une « application access policy » Exchange Online (sinon l'application pourrait envoyer au nom de n'importe quelle boîte).
- [ ] Renseigner la section `Mail` et passer `Actif` à `true` ; envoyer un devis de test à une adresse interne.

## 6. RGPD
- [ ] Inscrire la GMAO au **registre des traitements** (clients, contacts, techniciens, photos, signatures).
- [ ] Arrêter la **durée de conservation** (§30), puis utiliser Administration > RGPD pour anonymiser les clients inactifs.
- [ ] Information des personnes concernées (mentions sur les devis / rapports si nécessaire) ; accès limités par rôle (déjà en place).
- [ ] Point à trancher avec le DPO : le journal d'audit est inaltérable ; il ne contient pas de données personnelles (téléphone, e-mail, adresse masqués), mais garde les noms des utilisateurs de la GMAO (salariés) pendant sa durée de conservation.
- [ ] Photos et signatures : peuvent contenir des personnes ; définir leur durée de conservation (`document.conserver_jusquau`).

## 7. Recette avant ouverture
- [ ] Un ticket de bout en bout : création, qualification, devis (PDF + mail), acceptation, planification, intervention sur téléphone (avec une coupure réseau), clôture signée.
- [ ] Un ticket hors garantie : refus de planifier sans devis accepté.
- [ ] Un technicien ne voit que ses interventions et pas les marges.
- [ ] Un conflit de planning est refusé.
- [ ] Le journal d'audit refuse toute modification (`database/tests/protections.sql`).
- [ ] `dotnet build` et `npm run build` sans erreur, puis tests des écrans sur téléphone et ordinateur.
- [ ] Remplacer l'icône d'installation (`frontend/public/logo.png`) par de vraies icônes 192 et 512 px.

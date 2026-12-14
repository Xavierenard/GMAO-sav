# GMAO SAV · COMETE-J.PARIS — code de départ

Première brique de l'application décrite dans le cahier des charges V1.1 (onglet « Lots ») :

| Lot | Contenu | État dans ce code |
|---|---|---|
| 0 · Socle | Connexion Microsoft Entra ID (SSO/MFA), rôles, journal d'audit, base PostgreSQL | Fait |
| 1 · Référentiel | Clients, sites, parc installé, types d'équipement (saisie manuelle, pas de reprise) | API + écrans faits (création et modification) |
| 2 · Tickets | Création, contrôle garantie/contrat, SLA, qualification, historique | API + écrans faits |
| 3 · Devis | Création depuis un ticket, lignes, totaux HT/TVA/TTC, PDF (logo, « SAV_Travaux »), envoi, acceptation/refus | Premier jet fait (voir ci-dessous) |
| 4 · Planning et terrain | Planning par semaine, conflits de créneaux, tournée du technicien, pointage, photos, signature, clôture, déboursés réels, mode hors ligne | Premier jet fait (voir ci-dessous) |
| 5 · Stock | Non retenu : pas de stock de pièces, les pièces se saisissent à la main dans les déboursés | Abandonné |
| 6 · Facturation | Non retenu : la facturation reste dans SAP | Abandonné |
| 7 · Pilotage | Tableau de bord et indicateurs, visibles de tous les profils | Premier jet fait |
| 8 · Conformité | Administration des utilisateurs, journal d'audit consultable, anonymisation RGPD, droits de la base, liste de mise en service | Premier jet fait |

## Structure

```
database/      001_schema.sql (30 tables, règles métier en base), 002_premier_administrateur.sql, 003_droits.sql, 004_donnees_demo.sql, tests/
docs/          MISE_EN_SERVICE.md (liste de contrôle avant ouverture)
backend/       API ASP.NET Core 8 (Dapper + Npgsql)
frontend/      Interface React + TypeScript (Vite), aux couleurs COMETE-J.PARIS
```

## Installation

### 1. Base de données (PostgreSQL 16)

```bash
createdb gmao
psql -d gmao -f database/001_schema.sql
# compléter puis exécuter :
psql -d gmao -f database/002_premier_administrateur.sql
```

Créer un compte applicatif `gmao_app` avec les droits SELECT/INSERT/UPDATE sur le schéma `gmao`
(pas de DELETE ni UPDATE sur `journal_audit` : la base le refuse de toute façon).

**Données de démonstration (base de test uniquement)** : `psql -d <base_de_test> -f database/004_donnees_demo.sql` charge 3 clients fictifs, 6 équipements, 8 tickets à tous les stades (dont un en retard), 3 devis, 3 interventions, 5 comptes fictifs et des délais SLA / coûts d'exemple. Le script refuse de s'exécuter si la base contient déjà des clients. Pour vous connecter, ajoutez votre propre e-mail comme administrateur (`002_premier_administrateur.sql`).

Tests des règles métier : `psql -d <base_de_test> -f database/tests/regles_metier.sql` puis `protections.sql`.

### 2. Microsoft Entra ID (portail Azure)

1. **Application API** « GMAO SAV API » : exposer une API (`api://<id>/access_as_user`).
2. **Application Web** « GMAO SAV » (SPA, URI de redirection `http://localhost:5173` puis l'URL de production), autorisée à appeler l'API.
3. Activer « Attribution requise » et l'authentification multifacteur (accès conditionnel).
4. **Les rôles ne se gèrent pas dans Azure** : l'Administrateur ajoute les personnes et choisit leur rôle dans l'application (menu Administration). À la première connexion, le compte Microsoft est relié à la fiche par l'adresse e-mail. Seul le premier administrateur se crée en base (`database/002_premier_administrateur.sql`).

### 3. API

Renseigner `backend/Comete.Gmao.Api/appsettings.json` (tenant, id de l'API, chaîne de connexion) — en production,
mettre le mot de passe dans Azure Key Vault, jamais dans le fichier.

```bash
cd backend/Comete.Gmao.Api
dotnet run          # http://localhost:5080, documentation Swagger sur /swagger
```

### 4. Interface

```bash
cd frontend
cp .env.example .env    # renseigner les identifiants Entra
npm install
npm run dev             # http://localhost:5173
```

## Règles déjà en place

- Couverture calculée à la création du ticket (sous garantie / sous contrat / hors garantie) et figée sur le ticket.
- Hors garantie : la qualification fait passer le ticket en « Devis à faire » (pas d'intervention sans devis).
- Échéances SLA calculées en heures ouvrées (8 h – 18 h du lundi au vendredi, jours fériés exclus — à confirmer
  dans `appsettings.json`). Les délais du contrat priment sur les délais standards.
- Numérotation continue `SAV-AAAA-00001`.
- Chaque création ou modification est tracée dans `journal_audit` avec la personne, l'heure et l'adresse IP.
- Ticket P1 : notification mail + Teams (pour l'instant écrite dans le journal ; branchement Microsoft Graph à faire).

## Lot 3 · Devis (premier jet)

- Un devis se crée depuis un ticket (Responsable SAV / Administrateur) ; seul un brouillon est modifiable.
- « Marquer comme envoyé » fige le devis et passe le ticket en « Attente validation client ».
- Accepté → ticket « Qualifié » (prêt à planifier). Refusé → motif obligatoire, ticket « Clôturé sans intervention ». *(hypothèse à valider)*
- PDF généré par PDFsharp / MigraDoc (licence MIT, gratuite en usage commercial), sans numéro de mobile. La police Liberation Sans (licence libre SIL OFL) est livrée avec l'application : le rendu est identique sous Windows et Linux, aucune licence à acheter.
- **Envoi du mail** : « Envoyer le devis par mail » envoie le PDF en pièce jointe depuis la boîte SAV via Microsoft Graph, puis fige le devis. Si le mail échoue, le devis reste brouillon et l'erreur est tracée (table `notification`). Prérequis : application Entra ID avec la permission applicative `Mail.Send`, **restreinte à la seule boîte SAV** par une application access policy Exchange Online, secret dans Key Vault, puis `Mail:Actif = true`.
- **Déboursés et marge** : saisie des déboursés prévisionnels (main-d'œuvre, déplacement, pièces, sous-traitance…), marge = CA HT − déboursés. Visible de l'Administrateur, du Responsable SAV, de l'Assistante SAV et de la Direction (pas des techniciens) ; jamais dans le PDF.
- **Pas encore fait** : calcul automatique des déboursés (coûts horaires, kilomètres, prix moyen des pièces — en attente des valeurs du §30), lignes tirées du catalogue de pièces, signature électronique, relances.

## Lot 1 · Clients, sites et parc (écrans)

- Menu « Clients et parc » : recherche, création et modification d'un client, de ses sites et de leurs équipements. Un client mal saisi se corrige (la modification est tracée avec l'ancienne valeur).
- « Types d'équipement » : libellé et durée de garantie par défaut, reprise automatiquement sur chaque nouvel équipement (modifiable équipement par équipement). Réservé Administrateur et Responsable SAV ; la saisie des clients et du parc est ouverte aussi à l'assistante.
- Le code client, la référence d'équipement et le libellé de type doivent être uniques : un doublon affiche un message clair.
- Pas encore fait : désactivation d'un client/site/équipement, contacts du site, rattachement des équipements à un contrat de maintenance, import en masse.

## Lot 8 · Conformité et administration

- **Administration** (Administrateur seul) : ajout, modification et désactivation des personnes avec leur rôle. Garde-fous : on ne peut pas se retirer soi-même l'accès, ni supprimer le dernier administrateur. Un changement de rôle joue en moins de 30 secondes.
- **Journal d'audit** consultable (filtres par donnée et par période) : qui, quoi, quand (heure réelle, y compris saisie hors ligne), valeurs avant et après. Les données personnelles (téléphone, e-mail, adresse, SIRET, signature…) sont masquées avant d'être écrites dans le journal, car celui-ci est inaltérable.
- **RGPD** : liste des clients sans activité depuis N mois (sans ticket ouvert) ; l'Administrateur anonymise client par client (coordonnées, contacts, adresses des sites effacés ; tickets, devis et interventions conservés sous « Client anonymisé »). Irréversible, jamais automatique tant que la durée de conservation n'est pas fixée.
- `database/003_droits.sql` : compte applicatif au moindre privilège (aucune modification ni suppression possible du journal d'audit). `docs/MISE_EN_SERVICE.md` : liste de contrôle avant ouverture.
- Les descriptions libres des tickets et comptes rendus peuvent contenir des données personnelles : l'anonymisation du client ne les réécrit pas.

## Lot 7 · Tableau de bord

- Page d'accueil, **visible de tous les profils** : tickets ouverts (par statut et priorité), tickets en retard, créés/résolus, respect des SLA (prise en charge et résolution), délai moyen de résolution, devis en attente, taux d'acceptation et montant HT des devis acceptés, interventions de la semaine, clients les plus demandeurs, évolution sur 6 mois. Période au choix (7 jours à 12 mois).
- La **marge prévisionnelle** des devis acceptés ne s'affiche que pour les profils autorisés à voir les marges (Administrateur, Responsable SAV, Assistante SAV, Direction), pas pour les techniciens.
- Les pourcentages de SLA restent vides tant que les délais du §30 ne sont pas saisis dans `sla_priorite`. Le temps d'attente de réponse à un devis est déduit des délais.
- Pas de marge « réalisée » : elle viendrait de la facturation, qui reste dans SAP. Un rapprochement avec SAP (import du montant facturé par ticket) pourrait l'ajouter plus tard.

## Lot 4 · Planning et appli terrain (premier jet)

- **Planning** : vue semaine ; on planifie un ticket « Qualifié » sur un créneau avec un ou plusieurs techniciens. Refusé si un technicien est déjà pris sur le créneau (des créneaux qui se suivent sont acceptés), ou si le ticket est hors garantie sans devis accepté. Annulation possible tant que l'intervention n'est pas démarrée.
- **Appli terrain** (menu « Mes interventions », installable sur téléphone) : démarrer, pointer (heures normales/majorées, trajet, km, frais), photos, compte rendu, signature du client au doigt, clôture. Un technicien ne voit que ses interventions.
- **Hors ligne** : l'application s'ouvre sans réseau, la tournée reste consultable, et démarrage, pointage et clôture (avec signature) sont mis en file sur le téléphone puis envoyés au retour du réseau, avec l'heure réelle de chaque action. Rejouer une action ne crée pas de doublon. **Limite** : les photos ne sont pas mises en file (à prendre en ligne), et l'installation sur écran d'accueil demande de vraies icônes (le logo est utilisé en attendant).
- **Déboursés réels** à la clôture : heures × coût horaire, km × `COUT_KM` (table `parametre_valorisation`), frais annexes au réel. Tant que les coûts du §30 ne sont pas saisis, ces lignes ne sont pas valorisées et la clôture le trace dans le journal : aucun coût n'est inventé. Les heures majorées sont pour l'instant comptées au même coût que les heures normales (majoration à définir).
- La clôture passe le ticket en « Terminé » (s'il n'y a plus d'autre intervention en cours) et enregistre la date de résolution pour le suivi des SLA. Le temps d'attente de réponse à un devis est déduit du délai SLA.
- Les photos et signatures sont stockées sur disque en développement (`Stockage:Dossier`) : **à brancher sur Azure Blob Storage (UE) avant la mise en production** (interface `IFileStore`).
- **Pas encore fait** : saisie des pièces consommées (lot 5, stock), notification au technicien affecté, rapport d'intervention en PDF, vue planning par technicien, déplacement par glisser-déposer.

## Points à savoir

- Les requêtes SQL de l'API ont été testées sur PostgreSQL. Le code C# et l'interface n'ont pas pu être compilés
  dans l'environnement où ils ont été écrits (pas de SDK .NET ni d'accès aux paquets npm) : prévoir un premier
  `dotnet build` et `npm run build` pour corriger d'éventuelles coquilles.
- Les valeurs « à définir » du §30 (durées de garantie, SLA, coûts, outil comptable, conservation) sont des
  paramètres en base : l'application fonctionne avec des valeurs vides (pas d'échéance SLA tant qu'elles ne sont
  pas saisies).

## Essai rapide

Voir `docs/ESSAI.md` : mode essai avec données fictives dans GitHub Codespaces (`bash essai/demarrer.sh`), sans compte Microsoft.

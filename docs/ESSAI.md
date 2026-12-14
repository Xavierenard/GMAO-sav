# Essayer la GMAO (mode essai, sans compte Microsoft)

Le mode essai sert uniquement à tester. Il utilise des **données fictives** et un choix de compte de démonstration à la place de la connexion Microsoft. Il est impossible de l'activer en production (le serveur l'exige explicitement : environnement « Development » et réglage `Essai:Actif`).

## Dans GitHub Codespaces (rien à installer)

1. Sur la page du dépôt GitHub : bouton vert **« Code »**, onglet **« Codespaces »**, **« Create codespace on main »**. Un éditeur s'ouvre dans le navigateur (1 à 2 minutes).
2. Dans le **terminal** en bas de l'écran, tapez : `bash essai/demarrer.sh` puis Entrée.
   La première fois, comptez 5 à 8 minutes (installation de PostgreSQL, compilation, chargement des données).
3. À la fin, un cadre indique que la GMAO est prête. Ouvrez l'onglet **« PORTS »** (à côté de « TERMINAL »), puis cliquez sur le globe à côté du port **5173**.
4. Choisissez un compte de démonstration (Administrateur, Responsable, Assistante, Technicien, Direction) : le menu change selon le rôle.

Pour repartir de données neuves : `bash essai/demarrer.sh --reset`.
Pour arrêter : fermez l'onglet, le Codespace s'éteint seul après 30 minutes d'inactivité. Arrêtez-le ou supprimez-le sur github.com/codespaces pour ne pas consommer le quota gratuit.

## Si quelque chose ne marche pas

Les journaux sont dans `/tmp/gmao-api.log` (serveur) et `/tmp/gmao-front.log` (interface). Copiez les dernières lignes à Claude.

# Vérifier que le code se compile (sans savoir programmer)

Le code a été écrit sans pouvoir être compilé : il peut contenir quelques coquilles. Deux façons de les trouver.

## Option A : GitHub fait la compilation à votre place (rien à installer)

1. Créez un compte gratuit sur github.com, puis un **dépôt privé** (bouton « New », cocher « Private »).
2. Sur la page du dépôt vide, cliquez « uploading an existing file » et glissez-déposez **le contenu** du dossier `gmao-sav` décompressé (y compris le dossier caché `.github`).
3. Ouvrez l'onglet **Actions** : « Vérification de la compilation » démarre seule (3 à 5 minutes).
4. Pastille verte = tout compile. Pastille rouge = cliquez dessus, ouvrez l'étape en erreur et **copiez-collez le texte rouge** à Claude, qui corrigera.

Le dépôt doit rester privé : le code est celui de l'entreprise.

## Option B : sur un poste Windows

1. Installer le **SDK .NET 8** (dotnet.microsoft.com, « Download .NET 8.0 SDK ») et **Node.js LTS** (nodejs.org).
2. Ouvrir un terminal dans le dossier `gmao-sav` et lancer :
   - `cd backend\Comete.Gmao.Api` puis `dotnet build`
   - `cd ..\..\frontend` puis `npm install` puis `npm run build`
3. Copier les messages d'erreur à Claude.

## Option C : un collègue informaticien ou un prestataire
Lui transmettre le dossier et ce fichier : il lance les commandes de l'option B et renvoie le résultat.

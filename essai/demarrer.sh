#!/usr/bin/env bash
# Démarre la GMAO en MODE ESSAI dans GitHub Codespaces : base PostgreSQL + données de démonstration + serveur + interface.
# Utilisation (dans le terminal) :   bash essai/demarrer.sh          (ajoutez  --reset  pour repartir d'une base vide)
# Jamais en production : le mode essai n'exige aucun compte Microsoft.
set -euo pipefail

RACINE="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
API="$RACINE/backend/Comete.Gmao.Api"
FRONT="$RACINE/frontend"
LOGS="${ESSAI_LOGS:-/tmp}"
MDP_BASE="essai"
# Commande d'administration PostgreSQL (surchargeable pour les tests)
PSQL_ADMIN="${PSQL_ADMIN:-sudo -u postgres psql}"
RESET=0
[ "${1:-}" = "--reset" ] && RESET=1

etape() { printf '\n\033[1;34m== %s\033[0m\n' "$1"; }

[ -f "$API/Comete.Gmao.Api.csproj" ] || { echo "Projet introuvable dans $API : le dossier backend n'est pas à la racine du dépôt."; exit 1; }
[ -f "$FRONT/package.json" ] || { echo "Projet introuvable dans $FRONT : le dossier frontend n'est pas à la racine du dépôt."; exit 1; }

# 1. PostgreSQL 16 -------------------------------------------------------------
if [ -z "${SKIP_INSTALL:-}" ]; then
  if ! command -v psql >/dev/null 2>&1 || ! psql --version | grep -q " 16\."; then
    etape "Installation de PostgreSQL 16 (2 à 3 minutes, une seule fois)"
    sudo apt-get update -y
    sudo apt-get install -y postgresql-common curl ca-certificates
    sudo /usr/share/postgresql-common/pgdg/apt.postgresql.org.sh -y
    sudo apt-get install -y postgresql-16
  fi
  etape "Démarrage de PostgreSQL"
  sudo pg_ctlcluster 16 main start 2>/dev/null || sudo service postgresql start || true
  for _ in $(seq 1 20); do $PSQL_ADMIN -Atc "select 1" >/dev/null 2>&1 && break; sleep 1; done
fi

# 2. .NET 8 --------------------------------------------------------------------
if [ -z "${SKIP_INSTALL:-}" ]; then
  if ! dotnet --list-sdks 2>/dev/null | grep -q "^8\."; then
    etape "Installation du SDK .NET 8"
    curl -sSL https://dot.net/v1/dotnet-install.sh -o /tmp/dotnet-install.sh
    bash /tmp/dotnet-install.sh --channel 8.0 --install-dir "$HOME/.dotnet"
    export PATH="$HOME/.dotnet:$PATH"
    export DOTNET_ROOT="$HOME/.dotnet"
  fi
fi

# 3. Base de données ---------------------------------------------------------------
etape "Base de données"
existe() { $PSQL_ADMIN -Atc "select 1 from pg_database where datname = 'gmao'" | grep -q 1; }
if [ "$RESET" = 1 ] && existe; then
  $PSQL_ADMIN -qc "drop database gmao"
fi
if ! existe; then
  $PSQL_ADMIN -qc "create database gmao"
  $PSQL_ADMIN -Atc "select 1 from pg_roles where rolname = 'gmao_app'" | grep -q 1 \
    || $PSQL_ADMIN -qc "create role gmao_app login password '$MDP_BASE'"
  for f in 001_schema.sql 003_droits.sql 004_donnees_demo.sql; do
    echo "  -> $f"
    $PSQL_ADMIN -d gmao -v ON_ERROR_STOP=1 -q -f "$RACINE/database/$f" >/dev/null
  done
  echo "  Base créée avec les données de démonstration."
else
  echo "  Base déjà prête (pour repartir de zéro : bash essai/demarrer.sh --reset)."
fi

[ -n "${SKIP_RUN:-}" ] && { echo "Préparation terminée (SKIP_RUN)."; exit 0; }

# 4. Serveur (API) -------------------------------------------------------------------
etape "Démarrage du serveur (la première fois, compte 1 à 2 minutes)"
pkill -f "Comete.Gmao.Api" 2>/dev/null || true
cd "$API"
ASPNETCORE_ENVIRONMENT=Development \
ASPNETCORE_URLS="http://localhost:5080" \
Essai__Actif=true \
ConnectionStrings__Gmao="Host=localhost;Port=5432;Database=gmao;Username=gmao_app;Password=$MDP_BASE;Search Path=gmao" \
  nohup dotnet run --no-launch-profile > "$LOGS/gmao-api.log" 2>&1 &
for i in $(seq 1 120); do
  curl -fs http://localhost:5080/api/health >/dev/null 2>&1 && break
  if [ "$i" = 120 ]; then echo "Le serveur ne démarre pas. Dernières lignes du journal :"; tail -n 40 "$LOGS/gmao-api.log"; exit 1; fi
  sleep 2
done
echo "  Serveur prêt."

# 5. Interface -----------------------------------------------------------------------
etape "Démarrage de l'interface"
cd "$FRONT"
[ -d node_modules ] || npm install --no-audit --no-fund
pkill -f "vite" 2>/dev/null || true
VITE_ESSAI=true nohup npm run dev > "$LOGS/gmao-front.log" 2>&1 &
sleep 5

cat <<'FIN'

==================================================================
  La GMAO est prête (mode essai, données fictives).
  Ouvrez l'onglet « PORTS » en bas de l'écran, puis cliquez sur
  l'icône globe (« Ouvrir dans le navigateur ») à côté du port 5173.
==================================================================
FIN

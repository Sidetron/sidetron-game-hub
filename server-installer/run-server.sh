#!/usr/bin/env bash
set -euo pipefail
cd /home/container

# Fix fuer Pterodactyl PTY mit rows=0 (verhindert .NET ArgumentOutOfRangeException: top = -4)
export TERM="${TERM:-xterm-256color}"
export COLUMNS=120
export LINES=40
stty rows 40 cols 120 2>/dev/null || true

# Pull the game from GitHub (fixes "detected dubious ownership" and stuck --ff-only pulls).
# Takes effect from the NEXT start, since this script is already running from the old state.
PROJECT_DIR=/home/container/projects/sidetron-game-hub
if [ "${AUTO_UPDATE:-1}" = "1" ] && command -v git >/dev/null 2>&1 && [ -d "${PROJECT_DIR}/.git" ]; then
  git config --global --add safe.directory '*' 2>/dev/null || true
  if git -C "${PROJECT_DIR}" fetch --depth 1 origin && git -C "${PROJECT_DIR}" reset --hard FETCH_HEAD; then
    echo "[Sidetron s&box] Game-Stand: $(git -C "${PROJECT_DIR}" log -1 --format='%h %s')"
  else
    echo '[WARN] Git-Update fehlgeschlagen, nutze vorhandenen Stand.'
  fi
fi
if [ ! -f "${PROJECT_DIR}/Assets/scenes/hub.scene_c" ]; then
  echo '[WARN] Assets/scenes/hub.scene_c fehlt im Projekt — der Server kann die Startszene nicht laden!'
fi

# Steamworks SDK Symlink (laut offizieller Facepunch s&box Doku erforderlich)
mkdir -p "${HOME}/.steam/sdk64" "${HOME}/.steam/sdk32"
# Prefer the steamclient.so that ships with the s&box server (matches its build),
# SteamCMD's only as a fallback.
SC64=""
# (/home/container/steamclient.so is 32-bit and must NOT be used)
for c in /home/container/linux64/steamclient.so /home/container/steamcmd/linux64/steamclient.so; do
  if [ -f "$c" ]; then SC64="$c"; break; fi
done
if [ -n "${SC64}" ]; then
  ln -sf "${SC64}" "${HOME}/.steam/sdk64/steamclient.so"
  echo "[Sidetron s&box] steamclient.so (64-bit) verlinkt: ${SC64}"
else
  echo '[WARN] steamclient.so nicht gefunden — Steam-Verbindung koennte OFFLINE bleiben!'
fi
if [ -f /home/container/steamcmd/linux32/steamclient.so ]; then
  ln -sf /home/container/steamcmd/linux32/steamclient.so "${HOME}/.steam/sdk32/steamclient.so"
fi

if [ "${AUTO_UPDATE:-1}" = "1" ]; then
  if [ -x /home/container/steamcmd/steamcmd.sh ]; then
    echo '[Sidetron s&box] Pruefe auf s&box Server-Updates (App ID 1892930, Linux)...'
    BETA_FLAG=""
    if [ -n "${STEAM_BRANCH:-}" ] && [ "${STEAM_BRANCH}" != "public" ]; then
      BETA_FLAG="-beta ${STEAM_BRANCH}"
    fi
    /home/container/steamcmd/steamcmd.sh \
      +@sSteamCmdForcePlatformType linux \
      +force_install_dir /home/container \
      +login anonymous \
      +app_update 1892930 ${BETA_FLAG} \
      +quit || echo '[WARN] SteamCMD Update fehlgeschlagen, starte bestehende Version...'
  fi
fi

if [ ! -f /home/container/sbox-server ]; then
  echo '[FEHLER] Nativer Linux sbox-server wurde nicht gefunden! Bitte fuehre im Panel Settings -> Reinstall Server aus.'
  exit 1
fi
chmod +x /home/container/sbox-server 2>/dev/null || true

GAME_ARG="${GAME_IDENT:-/home/container/projects/sidetron-game-hub/sidetron_game_hub.sbproj}"
if [[ "${GAME_ARG}" == *.sbproj && "${GAME_ARG}" != /* ]]; then
  GAME_ARG="/home/container/${GAME_ARG}"
fi

# Order matters: +game starts the server immediately, so ALL settings
# (port, token, extra) must come BEFORE +game, otherwise they apply too late.
ARGS=(
  +hostname "${SERVER_NAME:-Sidetron Game Hub}"
  +port "${SERVER_PORT:-27015}"
  +net_query_port "${QUERY_PORT:-27016}"
  # Without this, s&box only accepts connections via the Steam relay
  # (connect <SteamID>); with 0 it binds the game port -> "connect IP:27015" works.
  +net_hide_address 0
)

if [ -n "${STEAM_TOKEN:-}" ]; then
  ARGS+=(+net_game_server_token "${STEAM_TOKEN}")
fi

if [ -n "${EXTRA_ARGS:-}" ]; then
  # shellcheck disable=SC2206
  ARGS+=(${EXTRA_ARGS})
fi

ARGS+=(+game "${GAME_ARG}")

echo "[Sidetron s&box] Starte ./sbox-server ${ARGS[*]}"
# The panel console (xterm.js) answers the server's cursor queries (ESC[6n) as input.
# Without a filter those answers end up in front of every command -> "Unknown Command '�...'".
exec /home/container/sbox-server "${ARGS[@]}" < <(sed -u -e 's/\x1b\[[0-9;?]*[A-Za-z]//g' -e 's/\x1b//g')

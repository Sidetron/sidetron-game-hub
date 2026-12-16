#!/usr/bin/env bash
# ==============================================================================
# Sidetron Pterodactyl Zero-Click Auto-Provisioner
# Richtet auf einem Server mit installiertem Pterodactyl Panel v1 + Wings
# KOMPLETT AUTOMATISCH ein:
#   1. Location ("DE" / "Sidetron Root Server")
#   2. Node ("DE-Root-1") mit automatisch erkanntem RAM, Speicher & FQDN/IP
#   3. Wings Konfiguration (/etc/pterodactyl/config.yml) + Wings Start
#   4. Allocations (Ports 27015..27025 auf deiner Server-IP)
#   5. Nest ("s&box") + Import von egg-sidetron-sbox-server.json
#   6. Fertigen "Sidetron Game Hub" s&box Dedicated Server (Port 27015 + Query 27016)
# ==============================================================================
set -euo pipefail

C_RESET="\033[0m"
C_CYAN="\033[1;36m"
C_GREEN="\033[1;32m"
C_YELLOW="\033[1;33m"
C_RED="\033[1;31m"
C_BOLD="\033[1m"

log_info() { echo -e "${C_CYAN}[INFO]${C_RESET} $*"; }
log_ok()   { echo -e "${C_GREEN}[ OK ]${C_RESET} $*"; }
log_warn() { echo -e "${C_YELLOW}[WARN]${C_RESET} $*"; }
log_err()  { echo -e "${C_RED}[ERR ]${C_RESET} $*" >&2; }

if [[ "${EUID}" -ne 0 ]]; then
  log_err "Bitte als root starten: sudo bash $0"
  exit 1
fi

PANEL_DIR="/var/www/pterodactyl"
EGG_FILE="/root/egg-sidetron-sbox-server.json"
EGG_URL="https://raw.githubusercontent.com/Sidetron/sidetron-game-hub/main/server-installer/egg-sidetron-sbox-server.json"

if [[ ! -f "${PANEL_DIR}/artisan" ]]; then
  log_err "Pterodactyl Panel wurde unter ${PANEL_DIR} nicht gefunden! Bitte zuerst install-pterodactyl-sbox.sh ausführen."
  exit 1
fi

# Stelle sicher, dass Wings installiert ist
if [[ ! -x /usr/local/bin/wings ]]; then
  log_warn "Wings nicht gefunden — lade Wings jetzt herunter..."
  mkdir -p /etc/pterodactyl
  WINGS_ARCH="amd64"
  [[ "$(uname -m)" != "x86_64" ]] && WINGS_ARCH="arm64"
  curl -fsSL -o /usr/local/bin/wings "https://github.com/pterodactyl/wings/releases/latest/download/wings_linux_${WINGS_ARCH}"
  chmod u+x /usr/local/bin/wings
fi

if ! command -v docker >/dev/null 2>&1; then
  log_info "Installiere Docker CE..."
  curl -sSL https://get.docker.com/ | CHANNEL=stable bash
fi
systemctl enable --now docker

# Aktuelles s&box Egg JSON laden
log_info "Lade aktuelles Sidetron s&box Egg nach ${EGG_FILE}..."
curl -fsSL "${EGG_URL}" -o "${EGG_FILE}"

# Server-Daten automatisch erkennen
SERVER_IP="$(hostname -I | awk '{print $1}')"
SERVER_IP="${SERVER_IP:-127.0.0.1}"

APP_URL="$(grep '^APP_URL=' "${PANEL_DIR}/.env" | cut -d'=' -f2- | tr -d '"' | tr -d "'" | tr -d '\r')"
APP_URL="${APP_URL:-http://${SERVER_IP}}"
SCHEME="http"
if [[ "${APP_URL}" == https://* ]]; then
  SCHEME="https"
fi
FQDN="${APP_URL#http://}"
FQDN="${FQDN#https://}"
FQDN="${FQDN%%/*}"
FQDN="${FQDN%%:*}"
FQDN="${FQDN:-${SERVER_IP}}"

# Prüfe ob bei https auch Let's Encrypt Zertifikat für Wings existiert
if [[ "${SCHEME}" == "https" && ! -f "/etc/letsencrypt/live/${FQDN}/fullchain.pem" ]]; then
  log_warn "Kein Let's Encrypt Zertifikat für ${FQDN} gefunden — setze Wings-Schema auf http."
  SCHEME="http"
fi

TOTAL_MEM_MB="$(awk '/MemTotal/ {print int($2/1024)}' /proc/meminfo)"
TOTAL_MEM_MB="${TOTAL_MEM_MB:-8192}"
NODE_MEM_MB=$(( TOTAL_MEM_MB > 1024 ? TOTAL_MEM_MB - 512 : TOTAL_MEM_MB ))

TOTAL_DISK_MB="$(df -m / | awk 'NR==2 {print $4}')"
TOTAL_DISK_MB="${TOTAL_DISK_MB:-30720}"
NODE_DISK_MB=$(( TOTAL_DISK_MB > 4096 ? TOTAL_DISK_MB - 2048 : TOTAL_DISK_MB ))

SBOX_MEM_MB=4096
if [[ "${NODE_MEM_MB}" -ge 7000 ]]; then
  SBOX_MEM_MB=6144
elif [[ "${NODE_MEM_MB}" -lt 4200 ]]; then
  SBOX_MEM_MB=$(( NODE_MEM_MB - 512 ))
fi
[[ "${SBOX_MEM_MB}" -lt 2048 ]] && SBOX_MEM_MB=2048

SBOX_DISK_MB=15360
if [[ "${NODE_DISK_MB}" -lt 16000 ]]; then
  SBOX_DISK_MB=$(( NODE_DISK_MB - 1024 ))
fi
[[ "${SBOX_DISK_MB}" -lt 8192 ]] && SBOX_DISK_MB=8192

echo ""
echo -e "${C_CYAN}================================================================${C_RESET}"
echo -e "${C_BOLD}       SIDETRON PTERODACTYL AUTO-SETUP (ZERO-CLICK)             ${C_RESET}"
echo -e "${C_CYAN}================================================================${C_RESET}"
echo -e "  Panel URL   : ${C_GREEN}${APP_URL}${C_RESET}"
echo -e "  Node FQDN   : ${C_GREEN}${FQDN} (${SCHEME})${C_RESET}"
echo -e "  Server IP   : ${C_GREEN}${SERVER_IP}${C_RESET}"
echo -e "  Node RAM    : ${C_GREEN}${NODE_MEM_MB} MB${C_RESET} (s&box Server: ${SBOX_MEM_MB} MB)"
echo -e "  Node Disk   : ${C_GREEN}${NODE_DISK_MB} MB${C_RESET} (s&box Server: ${SBOX_DISK_MB} MB)"
echo ""

# ---- PHASE 1: Location, Node, Allocations, Nest, Egg & Wings config.yml anlegen ----
log_info "Phase 1/3: Erstelle Location, Node, Allocations, s&box Nest & Egg in Pterodactyl..."

PHASE1_PHP="$(mktemp /tmp/sidetron_ptero_p1_XXXX.php)"
cat > "${PHASE1_PHP}" <<'PHP'
<?php
require '/var/www/pterodactyl/vendor/autoload.php';
$app = require_once '/var/www/pterodactyl/bootstrap/app.php';
$kernel = $app->make(Illuminate\Contracts\Console\Kernel::class);
$kernel->bootstrap();

use Illuminate\Http\UploadedFile;
use Pterodactyl\Models\Location;
use Pterodactyl\Models\Node;
use Pterodactyl\Models\Allocation;
use Pterodactyl\Models\Nest;
use Pterodactyl\Models\Egg;
use Pterodactyl\Services\Nodes\NodeCreationService;
use Pterodactyl\Services\Eggs\Sharing\EggImporterService;
use Ramsey\Uuid\Uuid;

$fqdn       = getenv('AUTO_FQDN');
$scheme     = getenv('AUTO_SCHEME');
$serverIp   = getenv('AUTO_SERVER_IP');
$nodeMem    = (int) getenv('AUTO_NODE_MEM');
$nodeDisk   = (int) getenv('AUTO_NODE_DISK');
$eggPath    = getenv('AUTO_EGG_FILE');

try {

// 1. Location anlegen oder wiederverwenden
$location = Location::query()->first();
if (!$location) {
    $location = Location::query()->create([
        'short' => 'DE',
        'long'  => 'Sidetron Root Server',
    ]);
    echo "[ OK ] Location 'DE' erstellt (ID {$location->id}).\n";
} else {
    echo "[ OK ] Vorhandene Location '{$location->short}' wird genutzt (ID {$location->id}).\n";
}

// 2. Node anlegen oder wiederverwenden
$node = Node::query()->first();
if (!$node) {
    /** @var NodeCreationService $nodeCreator */
    $nodeCreator = app(NodeCreationService::class);
    $node = $nodeCreator->handle([
        'name'                => 'DE-Root-1',
        'description'         => 'Sidetron Automatische Root-Node',
        'location_id'         => $location->id,
        'public'              => true,
        'fqdn'                => $fqdn,
        'scheme'              => $scheme,
        'behind_proxy'        => false,
        'memory'              => $nodeMem,
        'memory_overallocate' => 0,
        'disk'                => $nodeDisk,
        'disk_overallocate'   => 0,
        'daemonBase'          => '/var/lib/pterodactyl/volumes',
        'daemonListen'        => 8080,
        'daemonSFTP'          => 2022,
        'upload_size'         => 256,
        'maintenance_mode'    => false,
    ]);
    echo "[ OK ] Node '{$node->name}' erstellt (ID {$node->id}, {$scheme}://{$fqdn}:8080).\n";
} else {
    echo "[ OK ] Vorhandene Node '{$node->name}' wird genutzt (ID {$node->id}, {$node->scheme}://{$node->fqdn}:{$node->daemonListen}).\n";
    // Falls Node manuell auf https angelegt wurde, aber kein SSL-Zertifikat vorhanden ist -> automatisch auf http korrigieren!
    if ($node->scheme === 'https' && !file_exists("/etc/letsencrypt/live/{$node->fqdn}/fullchain.pem")) {
        $node->scheme = 'http';
        $node->save();
        echo "[WARN] Node '{$node->name}' hatte HTTPS ohne Zertifikat — automatisch auf HTTP umgestellt!\n";
    }
    if ((int) $node->memory < $nodeMem) {
        $node->memory = $nodeMem;
        $node->save();
    }
    if ((int) $node->disk < $nodeDisk) {
        $node->disk = $nodeDisk;
        $node->save();
    }
}

// 3. Wings config.yml direkt generieren!
if (!is_dir('/etc/pterodactyl')) {
    mkdir('/etc/pterodactyl', 0755, true);
}
$yaml = $node->getYamlConfiguration();
file_put_contents('/etc/pterodactyl/config.yml', $yaml);
chmod('/etc/pterodactyl/config.yml', 0600);
echo "[ OK ] /etc/pterodactyl/config.yml automatisch geschrieben!\n";

// 4. Allocations (Ports 27015..27025) anlegen
$createdPorts = 0;
for ($port = 27015; $port <= 27025; $port++) {
    $exists = Allocation::query()
        ->where('node_id', $node->id)
        ->where('ip', $serverIp)
        ->where('port', $port)
        ->exists();
    if (!$exists) {
        Allocation::query()->create([
            'node_id' => $node->id,
            'ip'      => $serverIp,
            'port'    => $port,
        ]);
        $createdPorts++;
    }
}
echo "[ OK ] Allocations fuer {$serverIp}:27015-27025 bereit ({$createdPorts} neu angelegt).\n";

// 5. Nest 's&box' finden oder anlegen
$nest = Nest::query()->where('name', 's&box')->first();
if (!$nest) {
    $nest = new Nest();
    $nest->uuid = Uuid::uuid4()->toString();
    $nest->author = 'admin@sidetron.local';
    $nest->name = 's&box';
    $nest->description = 's&box Dedicated Server (Source 2)';
    $nest->save();
    echo "[ OK ] Nest 's&box' erstellt (ID {$nest->id}).\n";
} else {
    echo "[ OK ] Vorhandenes Nest 's&box' wird genutzt (ID {$nest->id}).\n";
}

// 6. s&box Egg importieren oder aktualisieren
$egg = Egg::query()->where('name', 'Sidetron s&box Dedicated Server')->first();
if (!$egg) {
    /** @var EggImporterService $importer */
    $importer = app(EggImporterService::class);
    $uploaded = new UploadedFile($eggPath, basename($eggPath), 'application/json', UPLOAD_ERR_OK, true);
    $egg = $importer->handle($uploaded, $nest->id);
    echo "[ OK ] Egg '{$egg->name}' importiert (ID {$egg->id}).\n";
} else {
    $eggJson = json_decode(file_get_contents($eggPath), true);
    if (is_array($eggJson) && !empty($eggJson['scripts']['installation']['script'])) {
        $egg->script_install = $eggJson['scripts']['installation']['script'];
        if (!empty($eggJson['description'])) {
            $egg->description = $eggJson['description'];
        }
        if (!empty($eggJson['config']['startup'])) {
            $egg->config_startup = $eggJson['config']['startup'];
        }
        if (!empty($eggJson['config']['stop'])) {
            $egg->config_stop = $eggJson['config']['stop'];
        }
        $egg->save();
    }
    echo "[ OK ] Vorhandenes Egg '{$egg->name}' aktualisiert (ID {$egg->id}).\n";
}

} catch (\Throwable $e) {
    fwrite(STDERR, "[ERR ] Phase 1 fehlgeschlagen: " . $e->getMessage() . "\n");
    exit(1);
}
PHP

AUTO_FQDN="${FQDN}" \
AUTO_SCHEME="${SCHEME}" \
AUTO_SERVER_IP="${SERVER_IP}" \
AUTO_NODE_MEM="${NODE_MEM_MB}" \
AUTO_NODE_DISK="${NODE_DISK_MB}" \
AUTO_EGG_FILE="${EGG_FILE}" \
php "${PHASE1_PHP}"
rm -f "${PHASE1_PHP}"

# ---- PHASE 2: Wings Service sicherstellen & starten ----
log_info "Phase 2/3: Starte Pterodactyl Wings Daemon..."

if [[ ! -f /etc/systemd/system/wings.service ]]; then
  cat > /etc/systemd/system/wings.service <<'EOF'
[Unit]
Description=Pterodactyl Wings Daemon
After=docker.service
Requires=docker.service
PartOf=docker.service

[Service]
User=root
WorkingDirectory=/etc/pterodactyl
LimitNOFILE=4096
PIDFile=/var/run/wings/daemon.pid
ExecStart=/usr/local/bin/wings
Restart=on-failure
StartLimitInterval=180
StartLimitBurst=30
RestartSec=5s

[Install]
WantedBy=multi-user.target
EOF
  systemctl daemon-reload
fi

systemctl enable wings
systemctl restart wings

WINGS_PORT="$(awk '/^  port:/ {print $2; exit}' /etc/pterodactyl/config.yml 2>/dev/null || true)"
WINGS_PORT="${WINGS_PORT:-8080}"

# Warte bis Wings auf seinem API-Port lauscht (max 25s)
WINGS_READY=false
for i in $(seq 1 25); do
  if ss -tln 2>/dev/null | grep -qE ":${WINGS_PORT}\b" || curl -sk "http://127.0.0.1:${WINGS_PORT}/api/system" >/dev/null 2>&1 || curl -sk "https://127.0.0.1:${WINGS_PORT}/api/system" >/dev/null 2>&1; then
    WINGS_READY=true
    break
  fi
  sleep 1
done

if [[ "${WINGS_READY}" == true ]]; then
  log_ok "Wings laeuft und lauscht auf Port ${WINGS_PORT}!"
else
  log_err "Wings antwortet nicht auf Port ${WINGS_PORT} — letzte Wings-Logs:"
  journalctl -u wings -n 25 --no-pager || true
  exit 1
fi

# ---- PHASE 3: Fertigen Sidetron Game Hub s&box Server anlegen ----
log_info "Phase 3/3: Erstelle 'Sidetron Game Hub' s&box Server im Panel & starte SteamCMD-Installation..."

PHASE3_PHP="$(mktemp /tmp/sidetron_ptero_p3_XXXX.php)"
cat > "${PHASE3_PHP}" <<'PHP'
<?php
require '/var/www/pterodactyl/vendor/autoload.php';
$app = require_once '/var/www/pterodactyl/bootstrap/app.php';
$kernel = $app->make(Illuminate\Contracts\Console\Kernel::class);
$kernel->bootstrap();

use Pterodactyl\Models\User;
use Pterodactyl\Models\Node;
use Pterodactyl\Models\Allocation;
use Pterodactyl\Models\Egg;
use Pterodactyl\Models\Server;
use Pterodactyl\Services\Servers\ServerCreationService;
use Pterodactyl\Services\Servers\ReinstallServerService;

try {

$sboxMem  = (int) getenv('AUTO_SBOX_MEM');
$sboxDisk = (int) getenv('AUTO_SBOX_DISK');

$existing = Server::query()->where('name', 'Sidetron Game Hub')->first();
if ($existing) {
    $volDir = "/var/lib/pterodactyl/volumes/{$existing->uuid}";
    if (file_exists("{$volDir}/sbox-server.exe") || !file_exists("{$volDir}/sbox-server")) {
        echo "[INFO] Altes oder unvollstaendiges Setup erkannt — starte automatisch Reinstall auf nativen Linux-Server...\n";
        app(ReinstallServerService::class)->handle($existing);
        echo "[ OK ] Reinstall fuer 'Sidetron Game Hub' (UUID: {$existing->uuidShort}) gestartet!\n";
    } else {
        $launcher = <<<'LAUNCHER'
#!/usr/bin/env bash
set -euo pipefail
cd /home/container

if [ "${AUTO_UPDATE:-1}" = "1" ] && command -v git >/dev/null 2>&1 && [ -d /home/container/projects/sidetron-game-hub/.git ]; then
  echo '[Sidetron s&box] Pruefe auf Sidetron Game Hub Updates...'
  git -C /home/container/projects/sidetron-game-hub pull --ff-only || true
fi

if [ -f /home/container/projects/sidetron-game-hub/server-installer/run-server.sh ]; then
  exec bash /home/container/projects/sidetron-game-hub/server-installer/run-server.sh
fi

export TERM="${TERM:-xterm-256color}"
export COLUMNS=120
export LINES=40
stty rows 40 cols 120 2>/dev/null || true

exec /home/container/sbox-server +hostname "${SERVER_NAME:-Sidetron Game Hub}" +game "${GAME_IDENT:-/home/container/projects/sidetron-game-hub/sidetron_game_hub.sbproj}" +port "${SERVER_PORT:-27015}" +net_query_port "${QUERY_PORT:-27016}"
LAUNCHER;
        file_put_contents("{$volDir}/start-sidetron-sbox.sh", $launcher);
        chmod("{$volDir}/start-sidetron-sbox.sh", 0755);
        chown("{$volDir}/start-sidetron-sbox.sh", 'pterodactyl');
        @chgrp("{$volDir}/start-sidetron-sbox.sh", 'pterodactyl');
        echo "[ OK ] Start-Script fuer 'Sidetron Game Hub' (UUID: {$existing->uuidShort}) aktualisiert (kein Reinstall noetig)!\n";
    }
    exit(0);
}

$owner = User::query()->where('root_admin', true)->first() ?? User::query()->first();
if (!$owner) {
    fwrite(STDERR, "[ERR ] Kein Benutzer im Panel gefunden!\n");
    exit(1);
}

$node = Node::query()->firstOrFail();
$egg  = Egg::query()->where('name', 'Sidetron s&box Dedicated Server')->firstOrFail();

$primaryAlloc = Allocation::query()
    ->where('node_id', $node->id)
    ->whereNull('server_id')
    ->where('port', 27015)
    ->first()
    ?? Allocation::query()->where('node_id', $node->id)->whereNull('server_id')->orderBy('port')->firstOrFail();

$queryAlloc = Allocation::query()
    ->where('node_id', $node->id)
    ->whereNull('server_id')
    ->where('id', '!=', $primaryAlloc->id)
    ->where('port', 27016)
    ->first()
    ?? Allocation::query()->where('node_id', $node->id)->whereNull('server_id')->where('id', '!=', $primaryAlloc->id)->orderBy('port')->first();

$additionalIds = $queryAlloc ? [$queryAlloc->id] : [];
$queryPortVal  = $queryAlloc ? (string) $queryAlloc->port : '27016';

/** @var ServerCreationService $creator */
$creator = app(ServerCreationService::class);
$server = $creator->handle([
    'name'                  => 'Sidetron Game Hub',
    'description'           => 'Sidetron Game Hub (18 Minigames, 8 Maps & Custom Maps) - s&box Dedicated Server',
    'owner_id'              => $owner->id,
    'node_id'               => $node->id,
    'nest_id'               => $egg->nest_id,
    'egg_id'                => $egg->id,
    'allocation_id'         => $primaryAlloc->id,
    'allocation_additional' => $additionalIds,
    'memory'                => $sboxMem,
    'swap'                  => 0,
    'disk'                  => $sboxDisk,
    'io'                    => 500,
    'cpu'                   => 0,
    'oom_disabled'          => true,
    'database_limit'        => 0,
    'allocation_limit'      => 2,
    'backup_limit'          => 2,
    'startup'               => $egg->startup,
    'image'                 => 'ghcr.io/pterodactyl/yolks:wine_latest',
    'start_on_completion'   => true,
    'environment'           => [
        'GAME_IDENT'    => 'projects/sidetron-game-hub/sidetron_game_hub.sbproj',
        'GAME_REPO_URL' => 'https://github.com/Sidetron/sidetron-game-hub.git',
        'SERVER_NAME'   => 'Sidetron Game Hub | 18 Minigames',
        'QUERY_PORT'    => $queryPortVal,
        'AUTO_UPDATE'   => '1',
        'STEAM_BRANCH'  => 'public',
        'STEAM_TOKEN'   => '',
        'EXTRA_ARGS'    => '',
    ],
]);

echo "[ OK ] Server 'Sidetron Game Hub' erstellt (ID {$server->id}, Port {$primaryAlloc->port}, Query {$queryPortVal})!\n";
echo "[ OK ] Wings installiert gerade SteamCMD + s&box Server (App ID 1892930) + Sidetron Game Hub im Hintergrund!\n";

} catch (\Throwable $e) {
    fwrite(STDERR, "[ERR ] Phase 3 fehlgeschlagen: " . $e->getMessage() . "\n");
    exit(1);
}
PHP

AUTO_SBOX_MEM="${SBOX_MEM_MB}" \
AUTO_SBOX_DISK="${SBOX_DISK_MB}" \
php "${PHASE3_PHP}"
rm -f "${PHASE3_PHP}"

echo ""
echo -e "${C_GREEN}================================================================${C_RESET}"
echo -e "${C_BOLD}    ALLES FERTIG EINGERICHTET — KEIN KLICKEN MEHR NOETIG!       ${C_RESET}"
echo -e "${C_GREEN}================================================================${C_RESET}"
echo -e "  Panel URL       : ${C_CYAN}${APP_URL}${C_RESET}"
echo -e "  Zugangsdaten    : ${C_YELLOW}cat /root/pterodactyl-credentials.txt${C_RESET}"
echo -e "  s&box Server    : ${C_GREEN}Sidetron Game Hub (${SERVER_IP}:27015)${C_RESET}"
echo ""
echo "  Oeffne jetzt einfach ${APP_URL} im Browser — dein Server"
echo "  'Sidetron Game Hub' wird gerade automatisch installiert und"
echo "  startet danach von selbst!"
echo ""
echo "  Verbinden im s&box Spiel (Konsole):"
echo -e "    ${C_CYAN}connect ${SERVER_IP}:27015${C_RESET}"
echo ""

#!/usr/bin/env bash
# ==============================================================================
# Sidetron Root-Server Installer: Pterodactyl Panel v1 + Wings + s&box Server
# Basierend auf der offiziellen Dokumentation:
#   https://docs.pterodactyl.io/v1/panel/getting-started
#   https://docs.pterodactyl.io/v1/wings/installing
#
# Unterstützte Betriebssysteme (frischer Root-Server):
#   Ubuntu 22.04 / 24.04  |  Debian 11 / 12
# ==============================================================================
set -euo pipefail

# ---- Farben & Ausgabe-Helfer ----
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

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
CRED_FILE="/root/pterodactyl-credentials.txt"
PANEL_DIR="/var/www/pterodactyl"
EGG_SRC="${SCRIPT_DIR}/egg-sidetron-sbox-server.json"
EGG_DST="/root/egg-sidetron-sbox-server.json"

# ---- Root & OS Check ----
if [[ "${EUID}" -ne 0 ]]; then
  log_err "Bitte starte diesen Installer als root (z. B. mit: sudo bash $0)."
  exit 1
fi

if [[ ! -f /etc/os-release ]]; then
  log_err "Konnte /etc/os-release nicht lesen. Nur Ubuntu 22.04/24.04 und Debian 11/12 werden unterstützt."
  exit 1
fi

# shellcheck disable=SC1091
source /etc/os-release
OS_ID="${ID:-unknown}"
OS_CODENAME="${VERSION_CODENAME:-}"
OS_VERSION="${VERSION_ID:-}"
ARCH="$(uname -m)"

if [[ "${OS_ID}" != "ubuntu" && "${OS_ID}" != "debian" ]]; then
  log_err "Nicht unterstütztes OS: ${OS_ID} ${OS_VERSION}. Bitte nutze Ubuntu 22.04/24.04 oder Debian 11/12."
  exit 1
fi

SERVER_IP="$(hostname -I | awk '{print $1}')"
if [[ -z "${SERVER_IP}" ]]; then
  SERVER_IP="127.0.0.1"
fi

# ---- Banner & Menü ----
clear || true
echo -e "${C_CYAN}================================================================${C_RESET}"
echo -e "${C_BOLD}   SIDETRON SERVER INSTALLER — Pterodactyl v1 + Wings + s&box   ${C_RESET}"
echo -e "${C_CYAN}================================================================${C_RESET}"
echo -e "  Erkanntes System : ${C_GREEN}${PRETTY_NAME} (${ARCH})${C_RESET}"
echo -e "  Server-IP        : ${C_GREEN}${SERVER_IP}${C_RESET}"
echo ""
echo "  Was möchtest du installieren?"
echo "    [1] Komplett-Installation: Pterodactyl Panel + Wings + Firewall + s&box Egg (Empfohlen)"
echo "    [2] Nur Pterodactyl Panel installieren"
echo "    [3] Nur Pterodactyl Wings (Docker + Daemon) installieren"
echo "    [4] Nur Firewall-Ports öffnen & s&box Egg nach /root kopieren"
echo ""
read -rp "Deine Auswahl [1-4] (Standard: 1): " INSTALL_CHOICE
INSTALL_CHOICE="${INSTALL_CHOICE:-1}"

INSTALL_PANEL=false
INSTALL_WINGS=false
CONFIGURE_FW=false

case "${INSTALL_CHOICE}" in
  1) INSTALL_PANEL=true; INSTALL_WINGS=true; CONFIGURE_FW=true ;;
  2) INSTALL_PANEL=true; CONFIGURE_FW=true ;;
  3) INSTALL_WINGS=true; CONFIGURE_FW=true ;;
  4) CONFIGURE_FW=true ;;
  *) log_err "Ungültige Auswahl: ${INSTALL_CHOICE}"; exit 1 ;;
esac

# ---- Interaktive Abfrage für Panel-Konfiguration ----
PANEL_FQDN=""
USE_SSL="n"
ADMIN_EMAIL=""
ADMIN_USER=""
ADMIN_FIRST=""
ADMIN_LAST=""
ADMIN_PASS=""
TIMEZONE="Europe/Berlin"

if [[ "${INSTALL_PANEL}" == true ]]; then
  echo ""
  echo -e "${C_YELLOW}--- Panel-Konfiguration ---${C_RESET}"
  read -rp "Domain oder IP für das Panel (z. B. panel.deinedomain.de oder ${SERVER_IP}): " PANEL_FQDN
  PANEL_FQDN="${PANEL_FQDN:-${SERVER_IP}}"

  if [[ "${PANEL_FQDN}" =~ ^[0-9]+\.[0-9]+\.[0-9]+\.[0-9]+$ ]]; then
    log_warn "Du hast eine IP-Adresse angegeben — Let's Encrypt SSL funktioniert nur mit einer Domain. Panel wird per HTTP eingerichtet."
    USE_SSL="n"
  else
    read -rp "Kostenloses Let's Encrypt SSL (HTTPS) für ${PANEL_FQDN} einrichten? (j/n) [j]: " USE_SSL
    USE_SSL="${USE_SSL:-j}"
  fi

  read -rp "Admin E-Mail-Adresse (z. B. admin@deinedomain.de): " ADMIN_EMAIL
  while [[ -z "${ADMIN_EMAIL}" || "${ADMIN_EMAIL}" != *@* ]]; do
    read -rp "Bitte eine gültige E-Mail-Adresse eingeben: " ADMIN_EMAIL
  done

  read -rp "Admin Benutzername [admin]: " ADMIN_USER
  ADMIN_USER="${ADMIN_USER:-admin}"

  read -rp "Admin Vorname [Sidetron]: " ADMIN_FIRST
  ADMIN_FIRST="${ADMIN_FIRST:-Sidetron}"

  read -rp "Admin Nachname [Admin]: " ADMIN_LAST
  ADMIN_LAST="${ADMIN_LAST:-Admin}"

  echo "Hinweis: Passwort muss mind. 8 Zeichen, Groß-/Kleinbuchstaben und eine Zahl enthalten!"
  while true; do
    read -rsp "Admin Passwort: " ADMIN_PASS
    echo ""
    if [[ ${#ADMIN_PASS} -ge 8 && "${ADMIN_PASS}" =~ [A-Z] && "${ADMIN_PASS}" =~ [a-z] && "${ADMIN_PASS}" =~ [0-9] ]]; then
      break
    fi
    log_warn "Passwort zu schwach! Mind. 8 Zeichen, 1 Großbuchstabe, 1 Kleinbuchstabe, 1 Zahl."
  done

  read -rp "Zeitzone [Europe/Berlin]: " TIMEZONE_INPUT
  TIMEZONE="${TIMEZONE_INPUT:-Europe/Berlin}"
  if [[ ! -f "/usr/share/zoneinfo/${TIMEZONE}" ]]; then
    log_warn "Ungültige Zeitzone erkannt — verwende automatisch 'Europe/Berlin'."
    TIMEZONE="Europe/Berlin"
  fi
fi

# ==============================================================================
# FUNKTION: PTERODACTYL PANEL v1 INSTALLIEREN
# ==============================================================================
install_panel() {
  log_info "Aktualisiere Paketquellen & installiere Basis-Abhängigkeiten..."
  export DEBIAN_FRONTEND=noninteractive
  apt-get update -y
  apt-get install -y software-properties-common curl apt-transport-https ca-certificates gnupg lsb-release tar unzip git openssl cron

  # PHP 8.3 Repository (Ubuntu PPA / Debian Sury)
  if [[ "${OS_ID}" == "ubuntu" ]]; then
    log_info "Füge ondrej/php PPA für PHP 8.3 hinzu..."
    LC_ALL=C.UTF-8 add-apt-repository -y ppa:ondrej/php
  else
    log_info "Füge packages.sury.org Repository für PHP 8.3 (Debian) hinzu..."
    curl -fsSL https://packages.sury.org/php/apt.gpg | gpg --dearmor --yes -o /usr/share/keyrings/sury-php.gpg
    echo "deb [signed-by=/usr/share/keyrings/sury-php.gpg] https://packages.sury.org/php/ ${OS_CODENAME} main" \
      > /etc/apt/sources.list.d/sury-php.list
  fi

  # Redis offizielles Repository (falls für Codename verfügbar, sonst Distro-Redis)
  if curl -fsSL https://packages.redis.io/gpg | gpg --dearmor --yes -o /usr/share/keyrings/redis-archive-keyring.gpg 2>/dev/null; then
    echo "deb [signed-by=/usr/share/keyrings/redis-archive-keyring.gpg] https://packages.redis.io/deb ${OS_CODENAME} main" \
      > /etc/apt/sources.list.d/redis.list
  fi

  apt-get update -y || {
    log_warn "Offizielles Redis-Repo für ${OS_CODENAME} nicht verfügbar — nutze Standard-Distro-Redis."
    rm -f /etc/apt/sources.list.d/redis.list
    apt-get update -y
  }

  log_info "Installiere PHP 8.3, MariaDB, NGINX und Redis..."
  apt-get install -y \
    php8.3 php8.3-common php8.3-cli php8.3-gd php8.3-mysql php8.3-mbstring \
    php8.3-bcmath php8.3-xml php8.3-fpm php8.3-curl php8.3-zip \
    mariadb-server nginx redis-server

  systemctl enable --now mariadb
  systemctl enable --now redis-server
  systemctl enable --now php8.3-fpm

  # Composer v2 installieren
  if ! command -v composer >/dev/null 2>&1; then
    log_info "Installiere Composer v2..."
    curl -sS https://getcomposer.org/installer | php -- --install-dir=/usr/local/bin --filename=composer
  fi

  # Panel herunterladen
  log_info "Lade aktuelles Pterodactyl Panel v1 nach ${PANEL_DIR} herunter..."
  mkdir -p "${PANEL_DIR}"
  cd "${PANEL_DIR}"
  curl -Lo panel.tar.gz https://github.com/pterodactyl/panel/releases/latest/download/panel.tar.gz
  tar -xzvf panel.tar.gz >/dev/null
  rm -f panel.tar.gz
  chmod -R 755 storage/* bootstrap/cache/

  # MariaDB Datenbank & Benutzer anlegen
  DB_PASS="$(openssl rand -hex 20)"
  log_info "Richte MariaDB-Datenbank 'panel' & Benutzer 'pterodactyl' ein..."
  mariadb -u root <<SQL
CREATE USER IF NOT EXISTS 'pterodactyl'@'127.0.0.1' IDENTIFIED BY '${DB_PASS}';
ALTER USER 'pterodactyl'@'127.0.0.1' IDENTIFIED BY '${DB_PASS}';
CREATE DATABASE IF NOT EXISTS panel;
GRANT ALL PRIVILEGES ON panel.* TO 'pterodactyl'@'127.0.0.1' WITH GRANT OPTION;
FLUSH PRIVILEGES;
SQL

  # .env & Composer Dependencies (repariert auch evtl. fehlerhafte APP_TIMEZONE aus einem vorherigen Lauf)
  cp -n .env.example .env
  sed -i "s|^APP_TIMEZONE=.*|APP_TIMEZONE=${TIMEZONE}|" "${PANEL_DIR}/.env"
  rm -f "${PANEL_DIR}/bootstrap/cache/config.php"

  log_info "Installiere PHP-Abhängigkeiten über Composer (kann 1–2 Minuten dauern)..."
  COMPOSER_ALLOW_SUPERUSER=1 composer install --no-dev --optimize-autoloader --no-interaction

  if ! grep -qE '^APP_KEY=base64:.+' "${PANEL_DIR}/.env"; then
    log_info "Generiere APP_KEY..."
    php artisan key:generate --force
  fi

  PANEL_URL="http://${PANEL_FQDN}"
  if [[ "${USE_SSL}" =~ ^[jJyY]$ ]]; then
    PANEL_URL="https://${PANEL_FQDN}"
  fi

  log_info "Konfiguriere Pterodactyl-Umgebung (${PANEL_URL})..."
  php artisan p:environment:setup \
    --author="${ADMIN_EMAIL}" \
    --url="${PANEL_URL}" \
    --timezone="${TIMEZONE}" \
    --cache="redis" \
    --session="redis" \
    --queue="redis" \
    --redis-host="127.0.0.1" \
    --redis-pass="null" \
    --redis-port="6379" \
    --settings-ui=true \
    --telemetry=false \
    --no-interaction

  php artisan p:environment:database \
    --host="127.0.0.1" \
    --port="3306" \
    --database="panel" \
    --username="pterodactyl" \
    --password="${DB_PASS}" \
    --no-interaction

  log_info "Führe Datenbank-Migration & Seeding aus..."
  php artisan migrate --seed --force

  log_info "Erstelle ersten Admin-Benutzer (${ADMIN_USER})..."
  php artisan p:user:make \
    --email="${ADMIN_EMAIL}" \
    --username="${ADMIN_USER}" \
    --name-first="${ADMIN_FIRST}" \
    --name-last="${ADMIN_LAST}" \
    --password="${ADMIN_PASS}" \
    --admin=1 \
    --no-interaction || log_warn "Admin-Benutzer existiert eventuell bereits — fahre fort."

  chown -R www-data:www-data "${PANEL_DIR}"/*

  # Crontab einrichten (idempotent)
  log_info "Richte Pterodactyl Cronjob ein..."
  CRON_LINE="* * * * * php ${PANEL_DIR}/artisan schedule:run >> /dev/null 2>&1"
  (crontab -l 2>/dev/null | grep -Fv "${PANEL_DIR}/artisan schedule:run" || true; echo "${CRON_LINE}") | crontab -

  # Queue Worker systemd Service
  log_info "Richte Queue Worker (pteroq.service) ein..."
  cat > /etc/systemd/system/pteroq.service <<'EOF'
# Pterodactyl Queue Worker File
[Unit]
Description=Pterodactyl Queue Worker
After=redis-server.service

[Service]
User=www-data
Group=www-data
Restart=always
ExecStart=/usr/bin/php /var/www/pterodactyl/artisan queue:work --queue=high,standard,low --sleep=3 --tries=3
StartLimitInterval=180
StartLimitBurst=30
RestartSec=5s

[Install]
WantedBy=multi-user.target
EOF

  systemctl daemon-reload
  systemctl enable --now pteroq.service

  # NGINX Konfiguration erstellen
  log_info "Konfiguriere NGINX Webserver für ${PANEL_FQDN}..."
  rm -f /etc/nginx/sites-enabled/default

  if [[ "${USE_SSL}" =~ ^[jJyY]$ ]]; then
    apt-get install -y certbot python3-certbot-nginx
    systemctl stop nginx || true
    certbot certonly --standalone -d "${PANEL_FQDN}" --non-interactive --agree-tos -m "${ADMIN_EMAIL}" || {
      log_warn "Certbot SSL-Zertifikat fehlgeschlagen (zeigt der DNS A-Record deiner Domain schon auf ${SERVER_IP}?). Falle zurück auf HTTP!"
      USE_SSL="n"
    }
  fi

  if [[ "${USE_SSL}" =~ ^[jJyY]$ ]]; then
    cat > /etc/nginx/sites-available/pterodactyl.conf <<EOF
server_tokens off;

server {
    listen 80;
    server_name ${PANEL_FQDN};
    return 301 https://\$server_name\$request_uri;
}

server {
    listen 443 ssl http2;
    server_name ${PANEL_FQDN};

    root ${PANEL_DIR}/public;
    index index.php;

    access_log /var/log/nginx/pterodactyl.app-access.log;
    error_log  /var/log/nginx/pterodactyl.app-error.log error;

    client_max_body_size 100m;
    client_body_timeout 120s;

    sendfile off;

    ssl_certificate /etc/letsencrypt/live/${PANEL_FQDN}/fullchain.pem;
    ssl_certificate_key /etc/letsencrypt/live/${PANEL_FQDN}/privkey.pem;
    ssl_session_cache shared:SSL:10m;
    ssl_protocols TLSv1.2 TLSv1.3;
    ssl_ciphers "ECDHE-ECDSA-AES128-GCM-SHA256:ECDHE-RSA-AES128-GCM-SHA256:ECDHE-ECDSA-AES256-GCM-SHA384:ECDHE-RSA-AES256-GCM-SHA384";
    ssl_prefer_server_ciphers on;

    add_header X-Content-Type-Options nosniff;
    add_header X-XSS-Protection "1; mode=block";
    add_header X-Robots-Tag none;
    add_header Content-Security-Policy "frame-ancestors 'self'";
    add_header X-Frame-Options DENY;
    add_header Referrer-Policy same-origin;

    location / {
        try_files \$uri \$uri/ /index.php?\$query_string;
    }

    location ~ \.php$ {
        fastcgi_split_path_info ^(.+\.php)(/.+)$;
        fastcgi_pass unix:/run/php/php8.3-fpm.sock;
        fastcgi_index index.php;
        include fastcgi_params;
        fastcgi_param PHP_VALUE "upload_max_filesize = 100M \n post_max_size=100M";
        fastcgi_param SCRIPT_FILENAME \$document_root\$fastcgi_script_name;
        fastcgi_param HTTP_PROXY "";
        fastcgi_intercept_errors off;
        fastcgi_buffer_size 16k;
        fastcgi_buffers 4 16k;
        fastcgi_connect_timeout 300;
        fastcgi_send_timeout 300;
        fastcgi_read_timeout 300;
    }

    location ~ /\.ht {
        deny all;
    }
}
EOF
  else
    # Falls SSL zurückgefallen ist, APP_URL in .env auf http:// aktualisieren
    sed -i "s|^APP_URL=.*|APP_URL=http://${PANEL_FQDN}|" "${PANEL_DIR}/.env"
    php "${PANEL_DIR}/artisan" config:clear >/dev/null 2>&1 || true

    cat > /etc/nginx/sites-available/pterodactyl.conf <<EOF
server_tokens off;

server {
    listen 80;
    server_name ${PANEL_FQDN};

    root ${PANEL_DIR}/public;
    index index.php;

    access_log /var/log/nginx/pterodactyl.app-access.log;
    error_log  /var/log/nginx/pterodactyl.app-error.log error;

    client_max_body_size 100m;
    client_body_timeout 120s;
    sendfile off;

    location / {
        try_files \$uri \$uri/ /index.php?\$query_string;
    }

    location ~ \.php$ {
        fastcgi_split_path_info ^(.+\.php)(/.+)$;
        fastcgi_pass unix:/run/php/php8.3-fpm.sock;
        fastcgi_index index.php;
        include fastcgi_params;
        fastcgi_param PHP_VALUE "upload_max_filesize = 100M \n post_max_size=100M";
        fastcgi_param SCRIPT_FILENAME \$document_root\$fastcgi_script_name;
        fastcgi_param HTTP_PROXY "";
        fastcgi_intercept_errors off;
        fastcgi_buffer_size 16k;
        fastcgi_buffers 4 16k;
        fastcgi_connect_timeout 300;
        fastcgi_send_timeout 300;
        fastcgi_read_timeout 300;
    }

    location ~ /\.ht {
        deny all;
    }
}
EOF
  fi

  ln -sf /etc/nginx/sites-available/pterodactyl.conf /etc/nginx/sites-enabled/pterodactyl.conf
  nginx -t
  systemctl enable --now nginx
  systemctl restart nginx

  APP_KEY_LINE="$(grep '^APP_KEY=' "${PANEL_DIR}/.env" || true)"
  cat > "${CRED_FILE}" <<EOF
================================================================
  SIDETRON PTERODACTYL PANEL — ZUGANGSDATEN (SICHER AUFBEWAHREN!)
================================================================
Panel URL       : $( [[ "${USE_SSL}" =~ ^[jJyY]$ ]] && echo "https://${PANEL_FQDN}" || echo "http://${PANEL_FQDN}" )
Admin Benutzer  : ${ADMIN_USER}
Admin E-Mail    : ${ADMIN_EMAIL}
Admin Passwort  : (dein eingegebenes Passwort)

MariaDB DB      : panel
MariaDB User    : pterodactyl@127.0.0.1
MariaDB Pass    : ${DB_PASS}

WICHTIG — APP_KEY Backup (bei Verlust sind API-Keys verloren!):
${APP_KEY_LINE}
================================================================
EOF
  chmod 600 "${CRED_FILE}"
  log_ok "Pterodactyl Panel v1 erfolgreich installiert!"
}

# ==============================================================================
# FUNKTION: DOCKER & PTERODACTYL WINGS INSTALLIEREN
# ==============================================================================
install_wings() {
  if ! command -v docker >/dev/null 2>&1; then
    log_info "Installiere Docker CE..."
    curl -sSL https://get.docker.com/ | CHANNEL=stable bash
  else
    log_ok "Docker ist bereits installiert."
  fi

  systemctl enable --now docker

  log_info "Lade aktuelles Pterodactyl Wings Binary herunter..."
  mkdir -p /etc/pterodactyl
  WINGS_ARCH="amd64"
  if [[ "${ARCH}" != "x86_64" ]]; then
    WINGS_ARCH="arm64"
  fi
  curl -L -o /usr/local/bin/wings "https://github.com/pterodactyl/wings/releases/latest/download/wings_linux_${WINGS_ARCH}"
  chmod u+x /usr/local/bin/wings

  log_info "Erstelle Wings systemd-Service (/etc/systemd/system/wings.service)..."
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
  log_ok "Wings installiert! (Wird gestartet, sobald du deine Node im Panel angelegt & 'wings configure' ausgeführt hast.)"
}

# ==============================================================================
# FUNKTION: FIREWALL (UFW) & S&BOX EGG BEREITSTELLEN
# ==============================================================================
configure_firewall_and_egg() {
  log_info "Konfiguriere UFW Firewall (SSH + Panel + Wings + s&box Server Ports)..."
  apt-get install -y ufw >/dev/null 2>&1 || true

  # SSH-Port aus aktiver Verbindung/sshd schützen, damit du dich niemals aussperrst!
  SSH_PORT="$(grep -E '^[[:space:]]*Port[[:space:]]+[0-9]+' /etc/ssh/sshd_config 2>/dev/null | awk '{print $2}' | head -n1 || true)"
  SSH_PORT="${SSH_PORT:-22}"
  ufw allow "${SSH_PORT}/tcp" comment "SSH"
  ufw allow 80/tcp comment "Pterodactyl HTTP"
  ufw allow 443/tcp comment "Pterodactyl HTTPS"
  ufw allow 8080/tcp comment "Pterodactyl Wings Daemon"
  ufw allow 2022/tcp comment "Pterodactyl Wings SFTP"
  ufw allow 27015:27030/udp comment "s&box Dedicated Server Game & Query UDP"
  ufw allow 27015:27030/tcp comment "s&box Dedicated Server TCP"
  ufw --force enable
  log_ok "Firewall aktiv! Offene Ports: SSH(${SSH_PORT}), 80, 443, 8080, 2022, 27015-27030."

  if [[ -f "${EGG_SRC}" ]]; then
    cp "${EGG_SRC}" "${EGG_DST}"
    log_ok "s&box Pterodactyl Egg kopiert nach: ${EGG_DST}"
  else
    log_info "Lade s&box Pterodactyl Egg direkt von GitHub nach ${EGG_DST} herunter..."
    if curl -fsSL "https://raw.githubusercontent.com/Sidetron/sidetron-game-hub/main/server-installer/egg-sidetron-sbox-server.json" -o "${EGG_DST}"; then
      log_ok "s&box Pterodactyl Egg heruntergeladen nach: ${EGG_DST}"
    else
      log_warn "Egg konnte nicht automatisch geladen werden — bitte manuell aus dem Repo herunterladen."
    fi
  fi
}

# ---- Ausführung ----
if [[ "${INSTALL_PANEL}" == true ]]; then
  install_panel
fi

if [[ "${INSTALL_WINGS}" == true ]]; then
  install_wings
fi

if [[ "${CONFIGURE_FW}" == true ]]; then
  configure_firewall_and_egg
fi

# ---- Abschluss-Zusammenfassung ----
echo ""
echo -e "${C_GREEN}================================================================${C_RESET}"
echo -e "${C_BOLD}              INSTALLATION ERFOLGREICH ABGESCHLOSSEN!           ${C_RESET}"
echo -e "${C_GREEN}================================================================${C_RESET}"

if [[ "${INSTALL_PANEL}" == true ]]; then
  FINAL_URL="$( [[ "${USE_SSL}" =~ ^[jJyY]$ ]] && echo "https://${PANEL_FQDN}" || echo "http://${PANEL_FQDN}" )"
  echo -e "  Panel URL        : ${C_CYAN}${FINAL_URL}${C_RESET}"
  echo -e "  Admin Login      : ${C_CYAN}${ADMIN_USER}${C_RESET} (${ADMIN_EMAIL})"
  echo -e "  Zugangsdaten     : ${C_YELLOW}${CRED_FILE}${C_RESET} (inkl. APP_KEY Backup!)"
fi

if [[ -f "${EGG_DST}" ]]; then
  echo -e "  s&box Egg JSON   : ${C_CYAN}${EGG_DST}${C_RESET}"
fi

echo ""
echo -e "${C_YELLOW}Nächste Schritte für deinen s&box Server:${C_RESET}"
echo "  1. Öffne das Panel im Browser und klicke oben rechts auf das Zahnrad (Admin)."
echo "  2. Unter 'Locations' eine Location anlegen (z. B. 'DE-Root')."
echo "  3. Unter 'Nodes' -> 'Create New' deine Node anlegen (FQDN = ${PANEL_FQDN:-${SERVER_IP}}, Daemon Port 8080)."
echo "     Danach im Tab 'Configuration' -> 'Generate Token' klicken, den 'wings configure ...'-Befehl"
echo "     hier in SSH ausführen und starten mit:  sudo systemctl enable --now wings"
echo "  4. Unter 'Nodes' -> 'Allocation' deine Server-IP (${SERVER_IP}) mit Ports 27015 und 27016 hinzufügen."
echo "  5. Unter 'Nests' -> 'Import Egg' die Datei 'egg-sidetron-sbox-server.json' hochladen!"
echo "  6. Unter 'Servers' -> 'Create New' deinen s&box Dedicated Server erstellen (mind. 4096 MB RAM) & starten!"
echo ""

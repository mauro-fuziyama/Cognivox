#!/usr/bin/env bash
# Libera a página, a sinalização e o áudio só para os IPs de Implantacao:IpsAutorizados.
set -euo pipefail

raiz="$(cd "$(dirname "$0")/.." && pwd)"
configuracao="$raiz/src/presentation/appsettings.json"
marca="cognivox"

[[ $EUID -eq 0 ]] || { echo "Rode com sudo." >&2; exit 1; }
mapfile -t ips < <(jq -r '.Implantacao.IpsAutorizados[]?' "$configuracao")
[[ ${#ips[@]} -gt 0 ]] || { echo "Preencha Implantacao:IpsAutorizados." >&2; exit 1; }

# Remove só as regras criadas por este script, da última para a primeira.
remover_regras_anteriores() {
    # Na primeira execução não há regras, e o grep sem resultado não pode parar o script.
    { ufw status numbered | grep "# $marca" || true; } | sed -E 's/^\[ *([0-9]+)\].*/\1/' | sort -rn |
        while read -r numero; do ufw --force delete "$numero"; done
}

# Libera o SSH antes de ativar o firewall, para não perder o acesso ao servidor.
for porta_ssh in $(sshd -T | awk '/^port /{print $2}'); do
    ufw allow "$porta_ssh/tcp"
done

remover_regras_anteriores
# A porta 80 fica aberta a todos: o Let's Encrypt valida o IP por ela.
ufw allow 80/tcp comment "$marca"
for ip in "${ips[@]}"; do
    ufw allow from "$ip" to any port 443 proto tcp comment "$marca"
    ufw allow from "$ip" to any port 10000:10100 proto udp comment "$marca"
done
ufw default deny incoming
ufw --force enable
ufw status verbose

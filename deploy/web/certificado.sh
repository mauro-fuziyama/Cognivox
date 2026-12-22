#!/bin/sh
# Usa um certificado provisório até o Certbot emitir o definitivo e recarrega o Nginx a cada renovação.
set -eu

emitido=/etc/letsencrypt/live/cognivox
destino=/etc/nginx/tls
mkdir -p "$destino"

gerar_provisorio() {
    openssl req -x509 -newkey rsa:2048 -nodes -days 1 -subj "/CN=provisorio" \
        -keyout "$destino/privkey.pem" -out "$destino/fullchain.pem"
}

# Devolve sucesso só quando há um certificado emitido diferente do instalado.
instalar_emitido() {
    [ -f "$emitido/fullchain.pem" ] || return 1
    cmp -s "$emitido/fullchain.pem" "$destino/fullchain.pem" && return 1
    cp -L "$emitido/fullchain.pem" "$emitido/privkey.pem" "$destino/"
}

acompanhar_renovacoes() {
    while sleep 60; do
        if instalar_emitido; then nginx -s reload; fi
    done
}

instalar_emitido || gerar_provisorio
acompanhar_renovacoes &

FROM ubuntu:24.04

ARG ASTERISK_VERSION=24.0.0
RUN apt-get update && apt-get install -y --no-install-recommends \
    build-essential ca-certificates curl wget bzip2 patch pkg-config file \
    libedit-dev uuid-dev libjansson-dev libxml2-dev libsqlite3-dev libssl-dev libsrtp2-dev

WORKDIR /usr/src
RUN base=https://github.com/asterisk/asterisk/releases/download/${ASTERISK_VERSION} \
    && curl -fsSLO "$base/asterisk-${ASTERISK_VERSION}.tar.gz" \
    && curl -fsSLO "$base/asterisk-${ASTERISK_VERSION}.sha256" \
    && sha256sum -c "asterisk-${ASTERISK_VERSION}.sha256" \
    && tar xzf "asterisk-${ASTERISK_VERSION}.tar.gz"

WORKDIR /usr/src/asterisk-${ASTERISK_VERSION}
# BUILD_NATIVE desligado: a imagem não pode depender do processador de quem compilou.
RUN ./configure --with-pjproject-bundled \
    && make menuselect.makeopts \
    && menuselect/menuselect --disable BUILD_NATIVE menuselect.makeopts \
    && make -j"$(nproc)" \
    && make install \
    && for modulo in app_audiosocket func_uuid res_srtp res_http_websocket res_pjsip_transport_websocket; do \
         test -f "/usr/lib/asterisk/modules/$modulo.so" || { echo "Módulo ausente: $modulo"; exit 1; }; \
       done

COPY etc/ /etc/asterisk/
CMD ["asterisk", "-f", "-vvv"]

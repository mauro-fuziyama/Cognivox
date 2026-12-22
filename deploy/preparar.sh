#!/usr/bin/env bash
# Gera, a partir do appsettings.json, os arquivos com senhas usados pelos containers.
set -euo pipefail

raiz="$(cd "$(dirname "$0")/.." && pwd)"
configuracao="$raiz/src/presentation/appsettings.json"
gerado="$raiz/deploy/gerado"

falhar() { echo "Erro: $*" >&2; exit 1; }

ler() {
    local valor
    valor="$(jq -r "$1 // empty" "$configuracao")"
    [[ -n "$valor" ]] || falhar "preencha $1 em appsettings.json"
    printf '%s' "$valor"
}

# Os valores vão para arquivos do Asterisk e do MySQL, onde alguns caracteres mudam o sentido.
validar() {
    [[ "$2" =~ ^[A-Za-z0-9._@%+=!-]+$ ]] || falhar "$1: use apenas letras, números e . _ @ % + = ! -"
}

campo_da_conexao() {
    local conexao="$1" nomes="$2"
    tr ';' '\n' <<<"$conexao" | awk -v nomes="$nomes" '
        { posicao = index($0, "="); if (!posicao) next
          chave = tolower(substr($0, 1, posicao - 1)); gsub(/^ +| +$/, "", chave)
          if (chave ~ "^(" nomes ")$") print substr($0, posicao + 1) }'
}

gerar_usuario_mysql() {
    local nome="$1" banco="$2" permissoes="$3" conexao usuario senha
    conexao="$(ler ".ConnectionStrings.$nome")"
    usuario="$(campo_da_conexao "$conexao" 'user|uid|user id|username')"
    senha="$(campo_da_conexao "$conexao" 'password|pwd')"
    [[ "$(campo_da_conexao "$conexao" 'database')" == "$banco" ]] || falhar "$nome deve usar Database=$banco"
    [[ "$(campo_da_conexao "$conexao" 'server|host')" == "127.0.0.1" ]] || falhar "$nome deve usar Server=127.0.0.1"
    [[ "$usuario" != "root" ]] || falhar "$nome não deve usar o usuário root"
    validar "usuário de $nome" "$usuario"
    validar "senha de $nome" "$senha"
    printf "CREATE USER IF NOT EXISTS '%s'@'%%' IDENTIFIED BY '%s';\n" "$usuario" "$senha"
    printf "GRANT %s ON %s.* TO '%s'@'%%';\n" "$permissoes" "$banco" "$usuario"
}

gerar_mysql() {
    local senha_root
    senha_root="$(ler '.Implantacao.MySqlSenhaRoot')"
    validar "Implantacao:MySqlSenhaRoot" "$senha_root"
    printf '%s' "$senha_root" > "$gerado/mysql/senha_root"
    {
        gerar_usuario_mysql banco_transportadora transportador_demo "SELECT"
        gerar_usuario_mysql banco_consulta consulta_demo "SELECT, UPDATE"
    } > "$gerado/mysql/usuarios.sql"
}

gerar_ami() {
    local usuario senha
    usuario="$(ler '.Ami.Username')"
    senha="$(ler '.Ami.Secret')"
    validar "Ami:Username" "$usuario"
    validar "Ami:Secret" "$senha"
    printf '[%s]\nsecret=%s\nread=call,dialplan\nwrite=call,originate\n' "$usuario" "$senha" \
        > "$gerado/asterisk/manager_usuario.conf"
}

gerar_softphone() {
    local ramal senha
    ramal="$(ler '.Implantacao.Softphone.Usuario')"
    senha="$(ler '.Implantacao.Softphone.Senha')"
    validar "Implantacao:Softphone:Usuario" "$ramal"
    validar "Implantacao:Softphone:Senha" "$senha"
    cat > "$gerado/asterisk/pjsip_usuario.conf" <<FIM
[$ramal](softphone)
auth=$ramal
aors=$ramal

[$ramal]
type=auth
auth_type=userpass
username=$ramal
password=$senha

[$ramal]
type=aor
max_contacts=5
remove_existing=yes
FIM
}

command -v jq >/dev/null || falhar "instale o jq: sudo apt install jq"
[[ -f "$configuracao" ]] || falhar "crie $configuracao a partir do appsettings.example.json"

mkdir -p "$gerado/mysql" "$gerado/asterisk" "$raiz/dados/mysql" "$raiz/dados/letsencrypt" "$raiz/dados/acme"
# Só o dono entra na pasta no host; os containers recebem os arquivos por montagem.
chmod 700 "$gerado"
gerar_mysql
gerar_ami
gerar_softphone
printf 'IP_PUBLICO=%s\n' "$(ler '.Implantacao.IpPublico')" > "$raiz/.env"
chmod 644 "$configuracao"
echo "Arquivos gerados em $gerado"

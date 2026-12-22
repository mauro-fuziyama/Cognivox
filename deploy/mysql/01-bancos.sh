# Executado pelo container do MySQL só quando a pasta de dados está vazia.
executar_sql() {
    mysql --default-character-set=utf8mb4 -uroot -p"$MYSQL_ROOT_PASSWORD" "$@"
}

criar_banco() {
    local banco="$1" esquema="$2" dados="$3"
    executar_sql -e "CREATE DATABASE $banco CHARACTER SET utf8mb4"
    executar_sql "$banco" < "/esquema/$esquema"
    executar_sql "$banco" < "/dados_teste/$dados"
}

criar_banco transportador_demo esquema_transportadora.sql dados_teste_transportadora.sql
criar_banco consulta_demo esquema_consulta.sql dados_teste_consulta.sql

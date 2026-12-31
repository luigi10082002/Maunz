#!/bin/sh
# Uso: restaurar.sh <nome-da-cópia | ultima>. Só restaura em bancos vazios e bucket vazio: nada é sobrescrito.
. /usr/local/bin/comum.sh

nome=${1:-}
if [ "$nome" = ultima ]; then
    nome=$(cd "$DESTINO" 2>/dev/null && ls -d 20??????T??????Z 2>/dev/null | sort | tail -n 1) || true
fi
[ -n "$nome" ] && [ -d "$DESTINO/$nome" ] || falhar "informe uma cópia existente. Há: $(ls "$DESTINO" 2>/dev/null | grep -x '[0-9]\{8\}T[0-9]\{6\}Z' || echo nenhuma)"

exigir_vazio() {
    tabelas=$(psql -v ON_ERROR_STOP=1 -tA --dbname="$1" -c "SELECT count(*) FROM pg_class c JOIN pg_namespace n ON n.oid = c.relnamespace WHERE n.nspname = 'public'")
    [ "$tabelas" = 0 ] || falhar "o banco $1 não está vazio."
}
exigir_vazio "$PGDATABASE"
keycloak="$DESTINO/$nome/keycloak.dump.gpg"
if [ -f "$keycloak" ]; then
    [ -n "${KEYCLOAK_BANCO:-}" ] || falhar "a cópia tem o banco do Keycloak: defina KEYCLOAK_BANCO."
    exigir_vazio "$KEYCLOAK_BANCO"
fi
rclone mkdir "arm:$S3_BUCKET"
objetos=$(rclone lsf -R --files-only "arm:$S3_BUCKET")
[ -z "$objetos" ] || falhar "o bucket $S3_BUCKET não está vazio."

# Decifra tudo antes de gravar: senha errada ou arquivo estragado param aqui.
decifrar "$DESTINO/$nome/banco.dump.gpg" > "$TEMP/banco.dump"
[ ! -f "$keycloak" ] || decifrar "$keycloak" > "$TEMP/keycloak.dump"
mkdir "$TEMP/arquivos"
decifrar "$DESTINO/$nome/arquivos.tar.gpg" | tar -C "$TEMP/arquivos" -xf -

pg_restore --exit-on-error --single-transaction --no-owner --dbname="$PGDATABASE" "$TEMP/banco.dump"
[ ! -f "$keycloak" ] || pg_restore --exit-on-error --single-transaction --no-owner --dbname="$KEYCLOAK_BANCO" "$TEMP/keycloak.dump"
rclone copy "$TEMP/arquivos" "arm:$S3_BUCKET"
echo "Restaurado: $nome"

echo "FALTA: rodar a exclusão de fotos (apagar-fotos-vencidas) antes de reabrir o sistema (ver README)."
if [ -s "$DESTINO/anonimizados.txt" ]; then
    psql -v ON_ERROR_STOP=1 -tA -c "SELECT id FROM cliente WHERE anonimizado_em IS NULL" > "$TEMP/ativos.txt"
    if grep -Fxf "$DESTINO/anonimizados.txt" "$TEMP/ativos.txt" > "$TEMP/refazer.txt"; then
        echo "FALTA: anonimizar de novo estes clientes, excluídos depois desta cópia:"
        cat "$TEMP/refazer.txt"
    fi
fi

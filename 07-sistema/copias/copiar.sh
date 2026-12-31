#!/bin/sh
# Faz uma cópia cifrada do banco e das fotos em $DESTINO/AAAAMMDDTHHMMSSZ e apaga as com mais de 29 dias.
. /usr/local/bin/comum.sh

mkdir -p "$DESTINO"
exec 9>"$DESTINO/.trava"
flock -n 9 || falhar "já há uma cópia em andamento."

# 29 e não 30: com uma rodada por dia, a cópia ainda pode viver quase um dia além do corte.
# Antes de copiar: fotos apagadas têm de sair das cópias no prazo (RNF09) mesmo que a cópia de hoje falhe.
corte=$(date -u -d "@$(($(date +%s) - ${COPIAS_DIAS:-29} * 86400))" +%Y%m%dT%H%M%SZ)
rm -rf "${DESTINO:?}"/*.parcial
for pasta in "$DESTINO"/20??????T??????Z; do
    [ -d "$pasta" ] || continue
    if [ "${pasta##*/}" \< "$corte" ]; then
        rm -rf "${pasta:?}"
        echo "Cópia antiga removida: ${pasta##*/}"
    fi
done

nome=$(date -u +%Y%m%dT%H%M%SZ)
parcial="$DESTINO/$nome.parcial"
mkdir "$parcial"

# O banco primeiro: toda foto citada nele já está no armazenamento quando as fotos são copiadas.
pg_dump --format=custom | cifrar > "$parcial/banco.dump.gpg"
if [ -n "${KEYCLOAK_BANCO:-}" ]; then
    pg_dump --format=custom --dbname="$KEYCLOAK_BANCO" | cifrar > "$parcial/keycloak.dump.gpg"
fi
mkdir "$TEMP/arquivos"
rclone copy "arm:$S3_BUCKET" "$TEMP/arquivos"
tar -C "$TEMP/arquivos" -cf - . | cifrar > "$parcial/arquivos.tar.gpg"

# Clientes já anonimizados (só os ids), fora das pastas datadas: a restauração de uma cópia anterior avisa quem refazer.
{ cat "$DESTINO/anonimizados.txt" 2>/dev/null || true
  psql -v ON_ERROR_STOP=1 -tA -c "SELECT id FROM cliente WHERE anonimizado_em IS NOT NULL"
} | sort -u > "$TEMP/anonimizados.txt"
cp "$TEMP/anonimizados.txt" "$DESTINO/anonimizados.txt"

mv "$parcial" "$DESTINO/$nome"
touch "$DESTINO/.ultima-copia"
echo "Cópia feita: $nome"

#!/bin/sh
# Uma cópia ao subir e depois uma por dia. A que falhar é tentada de novo em uma hora.
set -u
trap 'exit 0' INT TERM
while true; do
    if copiar.sh; then espera=${COPIAS_INTERVALO_SEGUNDOS:-86400}; else
        echo "ERRO: a cópia falhou; nova tentativa em 1 hora." >&2
        espera=3600
    fi
    sleep "$espera" &
    wait $!
done

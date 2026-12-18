#!/usr/bin/env bash
# Gera o DOCX e o esquema do banco e os copia para a pasta de cima. Precisa do Word no Windows.
set -euo pipefail
cd "$(dirname "$0")"
SAIDA=../Maunz-documento-de-desenvolvimento.docx
mkdir -p saida
# Não passa por cima de mudanças feitas direto no Word.
if [ -f "$SAIDA" ] && [ "${1:-}" != "--substituir" ] && ! cmp -s "$SAIDA" saida/entregue.docx; then
  echo "O DOCX foi alterado fora das fontes. Traga as mudanças para conteudo.js e rode: bash gerar.sh --substituir"; exit 1
fi
[ -d node_modules ] || npm ci
node diagramas.mjs
node testa-banco.mjs
node build.js
WIN_TEMP=$(powershell.exe -NoProfile -Command '[IO.Path]::GetTempPath()' | tr -d '\r\n')
L=$(mktemp -d "$(wslpath "$WIN_TEMP")/maunz-doc-XXXXXX"); trap 'rm -rf "$L"' EXIT
cp saida/bruto.docx word.ps1 "$L/"
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$(wslpath -w "$L/word.ps1")" -dir "$(wslpath -w "$L")"
cp "$L/final.docx" "$L/final.pdf" saida/
# O Word grava o nome do usuário do Office como "última modificação": troca por Maunz antes de publicar.
python3 - saida/final.docx <<'PY'
import re, shutil, sys, zipfile
caminho = sys.argv[1]; temp = caminho + '.tmp'
with zipfile.ZipFile(caminho) as z, zipfile.ZipFile(temp, 'w', zipfile.ZIP_DEFLATED) as novo:
    for item in z.infolist():
        dados = z.read(item.filename)
        if item.filename == 'docProps/core.xml':
            dados = re.sub(rb'<cp:lastModifiedBy>.*?</cp:lastModifiedBy>', b'<cp:lastModifiedBy>Maunz</cp:lastModifiedBy>', dados)
        novo.writestr(item, dados)
shutil.move(temp, caminho)
PY
node paginas.mjs
cp saida/final.docx "$SAIDA"; cp saida/final.docx saida/entregue.docx; cp saida/esquema.sql ../esquema.sql
chmod 644 "$SAIDA" ../esquema.sql
echo "Pronto. Confira as páginas em saida/paginas/."

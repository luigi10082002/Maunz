# Comum à cópia e à restauração (carregado com ".").
set -euo pipefail
umask 077

falhar() { echo "ERRO: $*" >&2; exit 1; }

DESTINO=${COPIAS_DESTINO_INTERNO:-/copias}
senha=${COPIAS_SENHA:-}
[ "${#senha}" -ge 16 ] || falhar "defina COPIAS_SENHA com 16 caracteres ou mais."
: "${PGHOST:?}" "${PGUSER:?}" "${PGPASSWORD:?}" "${PGDATABASE:?}"
: "${S3_ENDERECO:?}" "${S3_USUARIO:?}" "${S3_SENHA:?}" "${S3_BUCKET:?}"

# O armazenamento é o remoto "arm" do rclone, todo configurado por variável (nada em disco).
export RCLONE_CONFIG=/dev/null
export RCLONE_CONFIG_ARM_TYPE=s3
export RCLONE_CONFIG_ARM_PROVIDER="${S3_PROVEDOR:-Minio}"
export RCLONE_CONFIG_ARM_ENDPOINT="$S3_ENDERECO"
export RCLONE_CONFIG_ARM_REGION="${S3_REGIAO:-us-east-1}"
export RCLONE_CONFIG_ARM_ACCESS_KEY_ID="$S3_USUARIO"
export RCLONE_CONFIG_ARM_SECRET_ACCESS_KEY="$S3_SENHA"

# O que passa em claro (fotos e dump) fica só aqui, dentro do contêiner, e some na saída.
TEMP=$(mktemp -d)
trap 'rm -rf "${TEMP:?}"' EXIT
trap 'exit 1' INT TERM
export GNUPGHOME="$TEMP/gnupg"
mkdir "$GNUPGHOME"

# A senha vai por um descritor, para não aparecer na lista de processos.
gpg_com_senha() {
    gpg --batch --quiet --no-symkey-cache --pinentry-mode loopback --passphrase-fd 3 "$@" 3<<FIM
$senha
FIM
}
cifrar() { gpg_com_senha --symmetric --cipher-algo AES256; }
decifrar() { gpg_com_senha --decrypt "$1"; }

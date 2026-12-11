#!/usr/bin/env bash
# Avisa al usuario sin pasar por el modelo (0 tokens): deja un aviso en la carpeta de avisos del panel,
# que lo convierte en una entrada de la Bandeja y en un push a las apps.
# Uso: [JARVIS_NIVEL=critical|action|info|silent] [JARVIS_URL=/ruta/] bin/avisar.sh "título\ncuerpo"
#      (la primera línea es el título; el resto, el cuerpo). Sin argumento, lee el texto de la entrada estándar.
set -euo pipefail
DIR="$(cd "$(dirname "$0")/.." && pwd)"
TEXTO="${1-}"
[ -n "$TEXTO" ] || TEXTO="$(cat)"
[ -n "$TEXTO" ] || exit 0

carpeta="$DIR/data/control-center/avisos"
mkdir -p -m 700 "$carpeta"
tmp=$(mktemp "$carpeta/.tmp.XXXXXX")
jq -n --arg text "$TEXTO" --arg level "${JARVIS_NIVEL:-info}" --arg url "${JARVIS_URL:-/avisos/}" \
  '{text: $text, level: $level, url: $url}' > "$tmp"
mv "$tmp" "$carpeta/$(date +%s%N)-$$.json"

#!/usr/bin/env bash
# Tools/ignorar-cache-fuentes-tmp.sh — que git deje de ver los glifos que TextMeshPro añade a las fuentes.
#
# Las fuentes de Resources/Fonts/TMP tienen el atlas en modo dinámico: cada vez que el editor dibuja un
# carácter nuevo, TMP lo escribe en el .asset y git lo marca como modificado. Es un caché (el build lo
# limpia: Clear Dynamic Data On Build), así que no hay nada que commitear. Este script marca los dos
# archivos con `skip-worktree`: git ignora sus cambios locales sin dejar de versionarlos.
#
# Es un ajuste por clon: ejecútalo una vez en cada máquina (Windows y Mac).
#   bash Tools/ignorar-cache-fuentes-tmp.sh          # activar (por defecto)
#   bash Tools/ignorar-cache-fuentes-tmp.sh --quitar # volver a ver los cambios (p. ej. al regenerar el atlas)
#
# Si alguna vez regeneras una fuente a propósito (TMP Font Asset Creator), quita la marca, commitea y vuelve
# a ponerla: con la marca puesta, git no verá ese cambio.
set -eu
cd "$(dirname "$0")/.."
FUENTES=(
  "Assets/DescensoCartas3D/Resources/Fonts/TMP/Almendra-Regular SDF.asset"
  "Assets/DescensoCartas3D/Resources/Fonts/TMP/CinzelDecorative-Bold SDF.asset"
)
if [ "${1:-}" = "--quitar" ]; then
  git update-index --no-skip-worktree -- "${FUENTES[@]}"
  echo "skip-worktree quitado: git vuelve a ver los cambios de las fuentes TMP."
else
  git update-index --skip-worktree -- "${FUENTES[@]}"
  echo "skip-worktree puesto: git ignora los glifos que TMP añada a las fuentes."
fi
git ls-files -v -- "${FUENTES[@]}"

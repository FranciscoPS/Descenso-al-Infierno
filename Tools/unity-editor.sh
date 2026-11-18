#!/usr/bin/env bash
# Tools/unity-editor.sh — runs the Unity editor this project is pinned to, on
# whichever machine the repo is checked out on.
#
# `commands.test` and `commands.smoke` in project.yaml go through this script so
# one string works on Windows and macOS: the framework's test-run.sh reads
# `commands.test` as a single scalar, so a per-OS map there would leave it
# without a command. The version comes from ProjectSettings/ProjectVersion.txt,
# which is what the editor itself reads, so the two cannot disagree.
#
# Usage: bash Tools/unity-editor.sh <Unity arguments...>
#   e.g. bash Tools/unity-editor.sh -batchmode -quit -projectPath . -logFile -
# Set UNITY_EDITOR to the editor executable to use a non-Hub install.
#
# Unity cannot open one project in two instances: close the editor first.
set -eu
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
VERSION="$(sed -n 's/^m_EditorVersion: *//p' "$ROOT/ProjectSettings/ProjectVersion.txt" | tr -d '\r')"
[ -n "$VERSION" ] || { echo "unity-editor.sh: no m_EditorVersion in ProjectSettings/ProjectVersion.txt" >&2; exit 2; }

if [ -n "${UNITY_EDITOR:-}" ]; then
  EXE="$UNITY_EDITOR"
else
  case "$(uname -s)" in
    Darwin) EXE="/Applications/Unity/Hub/Editor/$VERSION/Unity.app/Contents/MacOS/Unity" ;;
    Linux)  EXE="$HOME/Unity/Hub/Editor/$VERSION/Editor/Unity" ;;
    *)      EXE="C:/Program Files/Unity/Hub/Editor/$VERSION/Editor/Unity.exe" ;;
  esac
fi

[ -f "$EXE" ] || { echo "unity-editor.sh: no Unity $VERSION at $EXE (install it from Unity Hub, or set UNITY_EDITOR)" >&2; exit 127; }
exec "$EXE" "$@"

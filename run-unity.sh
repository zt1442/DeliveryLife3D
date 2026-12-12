#!/usr/bin/env bash
set -u
PROJECT="$HOME/workspace/unity-games/DeliveryLife3D"
exec "$HOME/workspace/unity-hub/run-editor.sh" -projectPath "$PROJECT" "$@"

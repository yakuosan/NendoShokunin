#!/bin/bash
# Unity をコマンドラインで動かす。決まりにより、プロジェクトのコピー（作業用）で動かす。
#   1. unity/ の Assets・Packages・ProjectSettings を作業用のコピーへ写す
#   2. コピーで Unity を動かす（引数はそのまま渡す。-projectPath は自動）
#   3. Unity が作った .meta と設定を unity/ へ戻す
# 使い方：tools/unity.sh -runTests -testPlatform EditMode -testResults build/test-editmode.xml
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
UNITY="${UNITY:-/Applications/Unity/Hub/Editor/2022.3.62f3/Unity.app/Contents/MacOS/Unity}"
WORK="${NENDO_WORK:-$ROOT/../NendoShokunin_work}"
mkdir -p "$WORK" "$ROOT/build"
for d in Assets Packages ProjectSettings; do
  rsync -a --delete "$ROOT/unity/$d/" "$WORK/$d/"
done
set +e
"$UNITY" -batchmode -projectPath "$WORK" "$@"
CODE=$?
set -e
# Unity が新しく作った .meta と、変えた設定を戻す（中身のファイルは戻さない）
rsync -a --include='*/' --include='*.meta' --exclude='*' "$WORK/Assets/" "$ROOT/unity/Assets/"
rsync -a "$WORK/ProjectSettings/" "$ROOT/unity/ProjectSettings/"
[ -f "$WORK/Packages/packages-lock.json" ] && cp "$WORK/Packages/packages-lock.json" "$ROOT/unity/Packages/"
# Unity が作った物（Settings などのアセット）を戻したいときは NENDO_PULL にパスを入れる（例：Assets/_Project/Settings）
if [ -n "${NENDO_PULL:-}" ]; then
  for p in $NENDO_PULL; do rsync -a "$WORK/$p/" "$ROOT/unity/$p/"; done
fi
exit $CODE

#!/bin/bash
# EditMode と PlayMode のテストを流して、通った数を出す（作業用のコピーで動かす）。
# 使い方：tools/test.sh [EditMode|PlayMode]   （省略すると両方）
set -uo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
mkdir -p "$ROOT/build"
PLATFORMS="${1:-EditMode PlayMode}"
FAIL=0
for P in $PLATFORMS; do
  XML="$ROOT/build/test-$P.xml"
  rm -f "$XML"
  "$ROOT/tools/unity.sh" -runTests -testPlatform "$P" -testResults "$XML" -logFile "$ROOT/build/test-$P.log" >/dev/null 2>&1
  if [ ! -f "$XML" ]; then
    echo "$P: 結果がない（コンパイルエラーの可能性）。build/test-$P.log を見る"
    grep -E "error CS[0-9]+" "$ROOT/build/test-$P.log" | sort -u | head -20
    FAIL=1; continue
  fi
  python3 - "$XML" "$P" <<'PY'
import sys, xml.etree.ElementTree as ET
r = ET.parse(sys.argv[1]).getroot()
total, passed, failed = r.get("total"), r.get("passed"), r.get("failed")
print(f"{sys.argv[2]}: {passed}/{total} 通過（失敗 {failed}）")
for tc in r.iter("test-case"):
    if tc.get("result") != "Passed":
        msg = tc.find("failure/message")
        print("  ✗", tc.get("fullname"), "-", (msg.text or "").strip()[:300] if msg is not None else "")
PY
  [ "$(python3 -c "import xml.etree.ElementTree as E;print(E.parse('$XML').getroot().get('failed'))")" = "0" ] || FAIL=1
done
exit $FAIL

#!/bin/bash
# IMPOSSIBLE LIBRARY の操作を録画する：ライブラリーの写しを作り直し、見本を今の部品の形で入れ直し、LAB の録画で公開した発明を入れて、写しのサイトを撮る。
# 本物のライブラリー（proxy/library）とサーバー（8787）には触らない。
# 録画に写したくない発明があるときは、環境変数 ILAB_HIDE に ID を空白区切りで渡す（写しの中だけで公開をやめた扱いにする）。
#   libshoot.sh <作業フォルダ> <publish-body.json> <見本の書き出し（通し検証の library）> <出力フォルダ> [siterec の追加の引数...]
set -e
W="$1"; BODY="$2"; SAMPLES="$3"; OUT="$4"; shift 4
R=D:/IMPOSSIBLE_LAB
rm -rf "$W/rec_lib" "$W/rec_data" "$W/rec_static"
cp -r $R/proxy/library "$W/rec_lib"; cp -r $R/proxy/data "$W/rec_data"
if [ -n "$ILAB_HIDE" ]; then python -X utf8 - "$W/rec_lib/db.json" $ILAB_HIDE <<'PY'
import json, sys
p, ids = sys.argv[1], sys.argv[2:]
d = json.load(open(p, encoding="utf8"))
for x in d["pubs"]:
    if x["id"] in ids: x["withdrawn"] = True; x["withdrawnBy"] = "creator"; print("hide", x["id"])
json.dump(d, open(p, "w", encoding="utf8"), ensure_ascii=False)
PY
fi
cd $R/proxy
node tools/load-samples.ts --from "$SAMPLES" --to "$W/rec_lib" --static "$W/rec_static" | tail -2 | cut -c1-160
cd $R/docs/presentation/web/tools
PUB=$(node import-pub.ts "$W/rec_lib" "$BODY" --creator-login aoi@sample.invalid mihon-2026 | python -c "import json,sys;print(json.load(sys.stdin)['id'])")
echo "pub $PUB"
(cd $R/proxy && ILAB_STT=off ILAB_ADB_REVERSE=off ILAB_LIBRARY_DIR="$W/rec_lib" ILAB_DATA_DIR="$W/rec_data" ILAB_PORT=8798 exec node --env-file-if-exists=.env src/server.ts > "$W/rec_server.log" 2>&1) &
SRV=$!
for i in $(seq 1 40); do grep -q listening "$W/rec_server.log" 2>/dev/null && break; sleep 1; done
rm -rf "$OUT"
node siterec.mjs "$OUT" "$PUB" "$@" 2>&1 | grep -v "^\s*$" | tail -30 || true
kill $SRV 2>/dev/null || true; sleep 1
for p in $(netstat -ano | grep ":8798 " | grep LISTEN | awk '{print $5}'); do taskkill //F //PID $p >/dev/null 2>&1; done
echo finished

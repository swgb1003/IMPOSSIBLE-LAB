#!/bin/sh
# make.sh 部位…：3D Builds で STL にする
cd /d/IMPOSSIBLE_LAB/ArtSource/cad/human
S=C:/Users/swgb1/AppData/Local/Temp/claude/35777389d92c83e7/ab91b284-3525-41c2-b98a-aaef85a77710/scratchpad
CLI=${CAD_CLI:-$S/artifact-files/e4a686e4-1df8-4530-b646-58e5ccd8a153/artifact-type/cli.mjs}
export PYTHONUTF8=1
for n in "$@"; do
  rm -f out/$n/$n.stl
  node "$CLI" out/$n --stl out/$n/$n.stl > out/$n/cad.log 2>&1
  grep -E "ERROR|^\"" out/$n/cad.log | cut -c1-300; ls -la out/$n/$n.stl | awk '{print $5,$9}'
done

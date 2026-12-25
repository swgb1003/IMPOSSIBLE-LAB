#!/bin/sh
# build.sh 名前 [細かさ]：頭を 3D Builds で作り、STL にして Blender で撮る
cd /d/IMPOSSIBLE_LAB/ArtSource/cad/human_trial
S=C:/Users/swgb1/AppData/Local/Temp/claude/35777389d92c83e7/ab91b284-3525-41c2-b98a-aaef85a77710/scratchpad
CLI=$S/artifact-files/e4a686e4-1df8-4530-b646-58e5ccd8a153/artifact-type/cli.mjs
export PYTHONUTF8=1; rm -f out/main.part.txt out/head.stl; python head.py out ${2:-1.1} && node "$CLI" out --stl out/head.stl > out/cad.log 2>&1; tail -12 out/cad.log | cut -c1-400; ls -la out/head.stl && \
"/c/Program Files/Blender Foundation/Blender 5.2/blender.exe" -b --factory-startup --python-exit-code 1 -P shot.py -- $1 ${3:-clay} 2>&1 | grep -v "^Fra:\|^$" | tail -5

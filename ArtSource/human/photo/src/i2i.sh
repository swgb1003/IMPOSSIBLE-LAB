#!/bin/sh
# i2i.sh 出力 下敷き 強さ 種 指示 [参照…]
o=$1; i=$2; st=$3; s=$4; p=$5; shift 5; r=""; for x in "$@"; do r="$r -r $x"; done
t0=$(date +%s); ./cpu/sd-cli.exe --diffusion-model klein.gguf --vae vae.safetensors --llm llm.gguf -p "$p" --cfg-scale 1.0 --steps ${STEPS:-4} -W ${SZ:-768} -H ${SZ:-768} -s $s -t 8 --mmap --diffusion-fa --vae-tiling -i $i --strength $st $r -o $o > $o.log 2>&1; echo "$o $? $(( $(date +%s)-t0 ))s"

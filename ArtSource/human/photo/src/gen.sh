#!/bin/sh
# gen.sh 出力 幅 高さ 種 指示 [参照画像…]
o=$1; w=$2; h=$3; s=$4; p=$5; shift 5; r=""; for i in "$@"; do r="$r -r $i"; done
t0=$(date +%s); ./cpu/sd-cli.exe --diffusion-model klein.gguf --vae vae.safetensors --llm llm.gguf -p "$p" --cfg-scale 1.0 --steps 4 -W $w -H $h -s $s -t 8 --mmap --diffusion-fa --vae-tiling $r -o $o > $o.log 2>&1; echo "$o $? $(( $(date +%s)-t0 ))s"

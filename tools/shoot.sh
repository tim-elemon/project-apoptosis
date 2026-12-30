#!/bin/bash
# Picture of a scene: tools/shoot.sh <res://scene.tscn> <name> [seconds] [WxH] [-- user args]   -> shots/<name>.png
cd "$(dirname "$0")/.."; . tools/env.sh
scene=$1 name=$2 wait=${3:-2} size=${4:-1920x1080}; shift $(( $# < 4 ? $# : 4 )); [ "$1" = -- ] && shift
mkdir -p shots; rm -f "shots/$name.png"
timeout 60 "$GODOT" $GODOT_ARGS --path "$WIN" res://game/dev/shoot.tscn -- "shoot=$scene" "out=shots/$name.png" "wait=$wait" "size=$size" "$@" 2>&1 | grep -vE "^(Godot Engine|D3D12|Vulkan|$)"
[ -f "shots/$name.png" ] || { echo "no picture"; exit 1; }

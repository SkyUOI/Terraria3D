#!/usr/bin/env bash
set -eu
source_dir=${1:?Provide the directory containing the WAV tracks}
target="$(dirname "$0")/../resources/music"
mkdir -p "$target"
for name in "01 Overworld Night" "03 Overworld Day"; do
    if [[ ! -f "$target/$name.ogg" ]]; then
        ffmpeg -n -loglevel error -i "$source_dir/$name.wav" -c:a libvorbis -q:a 5 "$target/$name.ogg"
    fi
done

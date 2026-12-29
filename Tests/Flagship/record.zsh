#!/bin/zsh
# Two short HUD captures, plus a free-flight control. Run only on the Mac test host.
# zsh Tests/Flagship/record.zsh 0.1.163 footage
# Requires the local Review ffmpeg installation. Guest pilots never write records.
set -euo pipefail
cd "${0:A:h}/../.."
version="$1"; name="$2"
[[ "$version" == <->.<->.<-> && -n "$name" && "$name" != *[^a-z0-9-]* ]] || exit 2
app="$PWD/Builds/$version/ALTITUDE.app"
base="$PWD/Evidence/$version/$name"
[[ -x "$app/Contents/MacOS/ALTITUDE" && ! -e "$base" ]] || exit 3
bins=(.work/Review/vendor/imageio_ffmpeg/binaries/ffmpeg-macos-*(N))
ff="${bins[1]:-$(command -v ffmpeg)}"
[[ -x "$ff" ]] || exit 4
mkdir "$base"

capture_player(){
    local label="$1" race="$2"
    shift 2
    local proof="$base/$label"
    mkdir "$proof"
    /usr/bin/open -n -g -W "$app" --args -logFile "$proof/player.log" -altOut "$proof" \
        -screen-fullscreen 0 -screen-width 1280 -screen-height 720 -altRun "$race" \
        -altGuest 1 -altSilent 1 -altRecord 1 -altTell 1 "$@"
    python3 -B Tools/Review/player_exit.py "$proof" "$race" "$version"
    if [[ "$label" == free ]]; then
        grep -q 'mode=free .*profile=test' "$proof/events.tsv"
        grep -q $'\troll-link\t' "$proof/events.tsv"
    else
        grep -E $'\tfilm\tencoded=[1-9][0-9]* dropped=0 error=none' "$proof/events.tsv"
        python3 -B Tools/Review/encode.py "$proof"
    fi
}
capture_player r2 ui -altVehicle r2 -altSkill drift -altLimit 9 \
    -altShots 3.85,4.32,5.95 -altMovie 0.25-8.25 -altFps 30
capture_player falcon ui -altVehicle falcon -altSkill left -altLimit 14 \
    -altShots 2.23,2.52,4.1,6.9,8.5,11.55 -altMovie 0.25-13.25 -altFps 30
capture_player free plane -altFree 1 -altSkill left -altLimit 8 \
    -altShots 1.35,2.25,3.32,4.1,4.75,6.3
grep -q $'\tdrift-bank\t' "$base/r2/events.tsv"
grep -q $'\troll-link\t' "$base/falcon/events.tsv"
grep -q $'\tbridge\tline=under' "$base/falcon/events.tsv"
printf "file 'r2/film-00.mp4'\nfile 'falcon/film-00.mp4'\n" >"$base/footage.ffconcat"
"$ff" -nostdin -v error -n -f concat -safe 1 -i "$base/footage.ffconcat" \
    -map 0:v:0 -c:v copy -an -movflags +faststart "$base/ALTITUDE-gameplay.mp4"
# Preserve sub-frame timing. The null muxer's default time base rounds
# variable-rate frames to the same integer tick even for a clean input.
"$ff" -nostdin -hide_banner -xerror -i "$base/ALTITUDE-gameplay.mp4" -vf showinfo \
    -fps_mode passthrough -enc_time_base:v 1:1000000 -f null - >"$base/verify.log" 2>&1
python3 -B - "$base/verify.log" <<'PY'
import re, sys
from pathlib import Path
log=Path(sys.argv[1]).read_text()
pts=[float(v) for v in re.findall(r'\bn:\s*\d+\s+pts:\s*\d+\s+pts_time:\s*([\d.]+)',log)]
if len(pts)!=630 or not 20.85<pts[-1]<21.15 or not all(a<b for a,b in zip(pts,pts[1:])):
    raise SystemExit("unexpected frame count, duration or timeline")
print(len(pts),"frames, strictly increasing timestamps, last",pts[-1])
PY
echo "Decoded $base/ALTITUDE-gameplay.mp4"

#!/usr/bin/env bash
# Measures what Animal Xenogerms costs. Runs the benchmark in Source/Bench.cs off-screen:
#   1. once without the mod, to make a save with a herd of 600 animals on a mild map (kept in BENCH_OUT),
#   2. then loads that save without the mod and with it, several times in turn, and prints the comparison.
#
#   tools/bench/run.sh [rounds]     default 3 rounds; each round is one run without and one with the mod
#
# Needs xvfb-run and the lavapipe Vulkan driver. The game must not be running. While it runs, the script points
# Mods/AnimalXenogerms at this repository and adds Mods/_axgtest_bench; on exit it puts everything back, including
# the player's log files. Settings (environment):
#   BENCH_OUT    where profiles, the save and results go (default: a new folder under /tmp); reuse the same
#                folder to compare a later build against the same save
#   BENCH_CPUS   CPU list for taskset, e.g. 0-15 to stay on the fast cores of a hybrid CPU (default: no pinning)
#   BENCH_ARGS   extra game arguments, e.g. "-axg_bench_ticks=3000"
#   BENCH_MODS   extra package ids for both mod lists, space separated, loaded before Animal Xenogerms
#   BENCH_ONLY   "with" or "without": run only that side (results of the other side are kept)
#   BENCH_PROFILE  seconds: instead of measuring, tick the whole herd that long on each side and record a CPU
#                profile with dotnet-trace (BENCH_TRACE = its path, default "dotnet-trace"); open the resulting
#                results/profile-*.speedscope.json at https://www.speedscope.app or summarize it with profile.py
#   BENCH_DUBS   1: instead of measuring, let the save run at speed 3 with Dubs Performance Analyzer open (needs the
#                Workshop mod) and capture its views on each side: screenshots results/dubs/<side>-N-<view>.png and
#                the Analyzer's rows as .tsv next to them (dubs.py summarizes them). Settings: BENCH_DUBS_ENTRIES
#                (Analyzer translation keys, comma separated), BENCH_DUBS_SECONDS (per view, default 45),
#                BENCH_SCREEN (default 1920x1080 in this mode)
#   BENCH_REAL_DISPLAY  an X display such as :1: run the game there on the real graphics card instead of off-screen
#                (the software renderer makes FPS and TPS meaningless). The test profiles get full screen at
#                BENCH_WINDOW_POS (x,y of the monitor to use, default 0,0), no sound, no edge scrolling and
#                "run in background", so the game keeps its speed while another window has the focus
set -euo pipefail

ROUNDS="${1:-3}"
BENCH="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
REPO="$(cd "$BENCH/../.." && pwd)"
GAME="${RIMWORLD_DIR:-$HOME/.steam/steam/steamapps/common/RimWorld}"
MODS="$GAME/Mods"
PLAYER="$HOME/.config/unity3d/Ludeon Studios/RimWorld by Ludeon Studios"
WORKSHOP="$HOME/.steam/steam/steamapps/workshop/content/294100"
HARMONY_ID=2009463077
OUT="${BENCH_OUT:-$(mktemp -d /tmp/axg-bench.XXXXXX)}"
ICD=/usr/share/vulkan/icd.d/lvp_icd.json

if ps -eo args | grep -q "[R]imWorld/RimWorld"; then
	echo "RimWorld is running; close it first." >&2
	exit 1
fi
[ -f "$ICD" ] || { echo "lavapipe ($ICD) not found." >&2; exit 1; }

dotnet build -c Release "$REPO/Source/AnimalXenogerms" --nologo -v quiet >/dev/null
dotnet build -c Release "$BENCH/Source" --nologo -v quiet >/dev/null

mkdir -p "$OUT/results" "$OUT/saved"
VERSION="$(sed -n 's:.*<version>\(.*\)</version>.*:\1:p' "$PLAYER/Config/ModsConfig.xml" | head -1)"
EXPANSIONS=(royalty ideology biotech anomaly odyssey)

mods_config() { # $1 = profile folder, rest = package ids
	local dir="$1"; shift
	mkdir -p "$dir/Config"
	{
		echo '<?xml version="1.0" encoding="utf-8"?>'
		echo "<ModsConfigData><version>$VERSION</version><activeMods>"
		for id in "$@"; do echo "<li>$id</li>"; done
		echo '</activeMods><knownExpansions>'
		for e in "${EXPANSIONS[@]}"; do if [ -d "$GAME/Data/${e^}" ]; then echo "<li>ludeon.rimworld.$e</li>"; fi; done
		echo '</knownExpansions></ModsConfigData>'
	} > "$dir/Config/ModsConfig.xml"
}

OFFICIAL=(ludeon.rimworld)
for e in "${EXPANSIONS[@]}"; do if [ -d "$GAME/Data/${e^}" ]; then OFFICIAL+=("ludeon.rimworld.$e"); fi; done
read -r -a EXTRA_MODS <<< "${BENCH_MODS:-}"
DUBS_ID=dubwise.dubsperformanceanalyzer.steam
if [ -n "${BENCH_DUBS:-}" ]; then
	[ -d "$WORKSHOP/2038874626" ] || { echo "Dubs Performance Analyzer (Workshop 2038874626) is not subscribed." >&2; exit 1; }
	EXTRA_MODS=("$DUBS_ID" "${EXTRA_MODS[@]}")
fi
mods_config "$OUT/profile-without" brrainz.harmony "${OFFICIAL[@]}" "${EXTRA_MODS[@]}" jk.animalxenogerms.bench
mods_config "$OUT/profile-with" brrainz.harmony "${OFFICIAL[@]}" "${EXTRA_MODS[@]}" jk.animalxenogerms jk.animalxenogerms.bench

# ---- everything below changes the player's folders; restore() undoes it whatever happens.
OLD_LINK="$(readlink "$MODS/AnimalXenogerms" 2>/dev/null || true)"
HAD_FALLBACK=0; [ -f "$PLAYER/VulkanFallbackStage.txt" ] && HAD_FALLBACK=1
HAD_PENDING=0; [ -f "$PLAYER/VulkanInit.pending" ] && HAD_PENDING=1
for f in Player.log Player-prev.log; do if [ -f "$PLAYER/Logs/$f" ]; then cp -p "$PLAYER/Logs/$f" "$OUT/saved/$f"; fi; done

restore() {
	rm -f "$MODS/_axgtest_bench" "$MODS/_axgtest_harmony" "$MODS/_axgtest_dubs"
	if [ -n "$OLD_LINK" ]; then ln -sfn "$OLD_LINK" "$MODS/AnimalXenogerms"; else rm -f "$MODS/AnimalXenogerms"; fi
	for f in Player.log Player-prev.log; do if [ -f "$OUT/saved/$f" ]; then cp -p "$OUT/saved/$f" "$PLAYER/Logs/$f"; fi; done
	if [ "$HAD_FALLBACK" != 1 ]; then rm -f "$PLAYER/VulkanFallbackStage.txt"; fi
	if [ "$HAD_PENDING" != 1 ]; then rm -f "$PLAYER/VulkanInit.pending"; fi
}
trap restore EXIT

if [ -e "$MODS/AnimalXenogerms" ] && [ ! -L "$MODS/AnimalXenogerms" ]; then
	echo "$MODS/AnimalXenogerms is a real folder, not a link; not touching it." >&2
	exit 1
fi
ln -sfn "$REPO" "$MODS/AnimalXenogerms"
ln -sfn "$BENCH" "$MODS/_axgtest_bench"
# Without Steam running the game does not see Workshop mods.
if ! pgrep -x steam >/dev/null; then
	ln -sfn "$WORKSHOP/$HARMONY_ID" "$MODS/_axgtest_harmony"
	if [ -n "${BENCH_DUBS:-}" ]; then ln -sfn "$WORKSHOP/2038874626" "$MODS/_axgtest_dubs"; fi
fi
SCREEN="${BENCH_SCREEN:-}"
if [ -z "$SCREEN" ]; then if [ -n "${BENCH_DUBS:-}" ]; then SCREEN=1920x1080x24; else SCREEN=1280x720x24; fi; fi
# The Dubs mode takes screenshots, so it needs to know the display; the other modes take any free one.
XVFB=(-a)
if [ -n "${BENCH_DUBS:-}" ]; then
	DISPLAY_NO="${BENCH_DISPLAY:-97}"
	XVFB=(-n "$DISPLAY_NO")
fi

SAVE=axgbench
# On the player's screen Steam itself starts the game (steam -applaunch): started any other way, the NVIDIA driver
# crashes in Vulkan init (a jump to a null pointer in libnvidia-eglcore, also inside Steam's runtime container).
real_display_prefs() { # $1 = profile folder; sets the prefs a run on the player's screen needs
	local pos="${BENCH_WINDOW_POS:-0,0}"
	mkdir -p "$1/Config"
	python3 -I - "$1/Config/Prefs.xml" "${pos%,*}" "${pos#*,}" "${SCREEN%x*x*}" "$(echo "$SCREEN" | cut -dx -f2)" <<'EOF'
import os, re, sys
path, x, y, w, h = sys.argv[1:]
text = open(path, encoding="utf-8-sig").read() if os.path.exists(path) else '<?xml version="1.0" encoding="utf-8"?>\n<PrefsData>\n</PrefsData>\n'
for key, value in (("volumeMaster", "0"), ("screenWidth", w), ("screenHeight", h), ("windowPositionX", x),
                   ("windowPositionY", y), ("fullscreen", "True"), ("runInBackground", "True"),
                   ("edgeScreenScroll", "False"), ("pauseOnError", "False"),
                   ("automaticPauseMode", "Never")):
    if re.search(f"<{key}>.*?</{key}>", text):
        text = re.sub(f"<{key}>.*?</{key}>", f"<{key}>{value}</{key}>", text)
    else:
        text = text.replace("</PrefsData>", f"  <{key}>{value}</{key}>\n</PrefsData>")
open(path, "w", encoding="utf-8").write(text)
EOF
}
launch() { # $1 = profile, $2 = log name, rest = game arguments
	local profile="$1" name="$2"; shift 2
	local pin=()
	if [ -n "${BENCH_CPUS:-}" ]; then pin=(taskset -c "$BENCH_CPUS"); fi
	if [ -n "${BENCH_REAL_DISPLAY:-}" ]; then
		real_display_prefs "$OUT/profile-$profile"
		local marker="-savedatafolder=$OUT/profile-$profile"
		steam -applaunch 294100 "$marker" -axg_bench "$@" ${BENCH_ARGS:-} > "$OUT/results/$name.stdout" 2>&1 &
		# The game's own processes, not the short-lived "steam -applaunch" that carries the same arguments.
		marker="RimWorld/RimWorld.*$marker"
		local waited=0 limit="${BENCH_TIMEOUT:-900}"
		until pgrep -f -- "$marker" >/dev/null || [ $waited -ge 120 ]; do sleep 1; waited=$((waited + 1)); done
		[ $waited -lt 120 ] || echo "  (Steam did not start the game)"
		while pgrep -f -- "$marker" >/dev/null; do
			sleep 1; waited=$((waited + 1))
			if [ $waited -ge "$limit" ]; then echo "  (timeout, stopping the game)"; pkill -f -- "$marker"; sleep 5; fi
		done
		cp "$PLAYER/Logs/Player.log" "$OUT/results/$name.log" 2>/dev/null || true
		return
	fi
	echo 3 > "$PLAYER/VulkanFallbackStage.txt"
	( cd "$GAME" && SteamAppId=294100 SteamGameId=294100 VK_ICD_FILENAMES="$ICD" VK_DRIVER_FILES="$ICD" \
		timeout "${BENCH_TIMEOUT:-900}" "${pin[@]}" xvfb-run "${XVFB[@]}" -f "$OUT/xauth" -s "-screen 0 $SCREEN" \
		./RimWorld -savedatafolder="$OUT/profile-$profile" -axg_bench "$@" ${BENCH_ARGS:-} \
		> "$OUT/results/$name.stdout" 2>&1 ) || echo "  (game exit code $?)"
	cp "$PLAYER/Logs/Player.log" "$OUT/results/$name.log" 2>/dev/null || true
}

echo "Results in $OUT"
if [ ! -f "$OUT/$SAVE.rws" ]; then
	for try in 1 2 3 4 5 6 7 8 9 10; do
		rm -f "$OUT/results/prepare.tsv"
		launch without prepare -quicktest -axg_bench_prepare="$SAVE" -axg_bench_out="$OUT/results/prepare.tsv"
		if grep -q "^prepare.saved" "$OUT/results/prepare.tsv" 2>/dev/null && [ -f "$OUT/profile-without/Saves/$SAVE.rws" ]; then
			cp "$OUT/profile-without/Saves/$SAVE.rws" "$OUT/$SAVE.rws"
			echo "  save prepared: $(grep '^#biome' "$OUT/results/prepare.tsv" | cut -f2), $(grep '^prepare.animals' "$OUT/results/prepare.tsv" | cut -f2) animals"
			break
		fi
		echo "  map $try not suitable ($(grep '^#biome' "$OUT/results/prepare.tsv" 2>/dev/null | cut -f2)), trying another"
	done
fi
[ -f "$OUT/$SAVE.rws" ] || { echo "Could not prepare a save; see $OUT/results/prepare.log" >&2; exit 1; }
for side in without with; do mkdir -p "$OUT/profile-$side/Saves"; cp "$OUT/$SAVE.rws" "$OUT/profile-$side/Saves/$SAVE.rws"; done

if [ -n "${BENCH_DUBS:-}" ]; then
	SHOTS="$OUT/results/dubs"
	mkdir -p "$SHOTS"
	DUBS_ARGS=(-axg_bench_load="$SAVE" -axg_bench_dubs="$SHOTS")
	if [ -n "${BENCH_DUBS_ENTRIES:-}" ]; then DUBS_ARGS+=(-axg_bench_dubs_entries="$BENCH_DUBS_ENTRIES"); fi
	if [ -n "${BENCH_DUBS_SECONDS:-}" ]; then DUBS_ARGS+=(-axg_bench_dubs_seconds="$BENCH_DUBS_SECONDS"); fi
	export BENCH_TIMEOUT="${BENCH_TIMEOUT:-1800}"
	for side in without with; do
		if [ -n "${BENCH_ONLY:-}" ] && [ "$BENCH_ONLY" != "$side" ]; then continue; fi
		rm -f "$SHOTS/$side"-* "$SHOTS/$side.finished" "$SHOTS/$side.failed"
		launch "$side" "dubs-$side" "${DUBS_ARGS[@]}" -axg_bench_dubs_tag="$side" &
		game=$!
		while kill -0 "$game" 2>/dev/null; do
			for request in "$SHOTS/$side"-*.request; do
				[ -e "$request" ] || continue
				shot="${request%.request}"
				if [ -n "${BENCH_REAL_DISPLAY:-}" ]; then
					wid="$(DISPLAY="$BENCH_REAL_DISPLAY" xdotool search --onlyvisible --pid "$(pgrep -x RimWorld | tail -1)" 2>/dev/null | tail -1)"
					DISPLAY="$BENCH_REAL_DISPLAY" import -window "${wid:-root}" "$shot.png" 2>/dev/null || echo "  screenshot failed: $shot"
				else
					XAUTHORITY="$OUT/xauth" import -display ":$DISPLAY_NO" -window root "$shot.png" 2>/dev/null || echo "  screenshot failed: $shot"
				fi
				rm -f "$request"
				touch "$shot.done"
				echo "  $side: $(basename "$shot").png"
			done
			sleep 1
		done
		wait "$game" || true
		if [ -f "$SHOTS/$side.finished" ]; then echo "  $side: done"; else echo "  $side: DID NOT FINISH, see $OUT/results/dubs-$side.log"; fi
	done
	if [ -f "$BENCH/dubs.py" ]; then python3 -I "$BENCH/dubs.py" "$SHOTS"; fi
	exit 0
fi

if [ -n "${BENCH_PROFILE:-}" ]; then
	TRACE="${BENCH_TRACE:-dotnet-trace}"
	for side in without with; do
		if [ -n "${BENCH_ONLY:-}" ] && [ "$BENCH_ONLY" != "$side" ]; then continue; fi
		out="$OUT/results/profile-$side.tsv"
		rm -f "$out" "$out.started"
		launch "$side" "profile-$side" -axg_bench_load="$SAVE" -axg_bench_out="$out" -axg_bench_profile="$BENCH_PROFILE" &
		game=$!
		until [ -f "$out.started" ] || ! kill -0 "$game" 2>/dev/null; do sleep 1; done
		if [ -f "$out.started" ]; then
			"$TRACE" collect -p "$(pgrep -x RimWorld | tail -1)" --profile dotnet-sampled-thread-time \
				--duration "00:00:00:$((BENCH_PROFILE - 6))" --format Speedscope \
				-o "$OUT/results/profile-$side.nettrace" > "$OUT/results/profile-$side.trace.txt" 2>&1 || true
		fi
		wait "$game" || true
		echo "  profile $side: $OUT/results/profile-$side.speedscope.json"
	done
	exit 0
fi

run() { # $1 = without|with, $2 = round
	if [ -n "${BENCH_ONLY:-}" ] && [ "$BENCH_ONLY" != "$1" ]; then return 0; fi
	local out="$OUT/results/$1-$2.tsv"
	rm -f "$out"
	launch "$1" "$1-$2" -axg_bench_load="$SAVE" -axg_bench_out="$out"
	if [ -f "$out" ]; then echo "  $1 round $2: done"; else echo "  $1 round $2: NO RESULT, see $OUT/results/$1-$2.log"; fi
}

for round in $(seq 1 "$ROUNDS"); do
	run without "$round"
	run with "$round"
done

python3 -I "$BENCH/compare.py" "$OUT/results"

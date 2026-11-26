#!/usr/bin/env python3
"""Summarizes the CPU profiles recorded by `BENCH_PROFILE=40 tools/bench/run.sh`.

Usage: profile.py <results folder> [number of rows]
Reads profile-without*.speedscope.json and profile-with*.speedscope.json, takes the thread that runs the game ticks,
and prints, in microseconds per tick:
  1. the functions whose share of a tick grew the most with the mod,
  2. everything from the mod's own code (namespace AnimalXenogerms) and from Harmony-patched methods.
"Total" is time in the function including what it calls, "self" is the function's own code only.
"""
import glob
import json
import os
import sys

TICK = "Verse.TickManager.DoSingleTick"


def short(name):
    name = name.replace("[Optimized]", "").replace("[OptimizedTier1]", "").replace("[QuickJitted]", "")
    name = name.replace("[PreJIT]", "").replace("[ReadyToRun]", "").replace("[OSR]", "").replace("[Tier0]", "")
    name = name.strip()
    # Drop module prefix "Assembly!" and parameter lists.
    if "!" in name:
        name = name.split("!", 1)[1]
    if "(" in name:
        name = name.split("(", 1)[0]
    return name.strip()


def load(path, tick_ms):
    with open(path, encoding="utf-8") as handle:
        data = json.load(handle)
    frames = [short(f["name"]) for f in data["shared"]["frames"]]
    best = None
    for profile in data["profiles"]:
        total, own = {}, {}
        stack = []  # [frame index, start, time spent in children]
        depth = {}
        for event in profile.get("events", []):
            frame, at = event["frame"], event["at"]
            if event["type"] == "O":
                stack.append([frame, at, 0.0])
                depth[frame] = depth.get(frame, 0) + 1
            else:
                while stack:
                    top, start, children = stack.pop()
                    span = at - start
                    depth[top] -= 1
                    own[top] = own.get(top, 0.0) + span - children
                    if depth[top] == 0:  # recursion: count the outermost call only
                        total[top] = total.get(top, 0.0) + span
                    if stack:
                        stack[-1][2] += span
                    if top == frame:
                        break
        tick = sum(t for f, t in total.items() if frames[f].endswith(TICK))
        if best is None or tick > best[0]:
            best = (tick, total, own)
    tick, total, own = best
    if tick <= 0:
        sys.exit("No game ticks found in " + path)
    scale = tick_ms * 1000.0 / tick  # microseconds of an average tick per unit of profile time
    result = {}
    for index, name in enumerate(frames):
        if index in total or index in own:
            entry = result.setdefault(name, [0.0, 0.0])
            entry[0] += total.get(index, 0.0) * scale
            entry[1] += own.get(index, 0.0) * scale
    return result


def tick_ms(folder, side):
    with open(os.path.join(folder, f"profile-{side}.tsv"), encoding="utf-8") as handle:
        for line in handle:
            key, _, value = line.rstrip("\n").partition("\t")
            if key == "profile.mean_ms":
                return float(value)
    sys.exit("No profile.mean_ms for " + side)


def main():
    folder = sys.argv[1]
    rows = int(sys.argv[2]) if len(sys.argv) > 2 else 40
    sides = {}
    for side in ("without", "with"):
        paths = glob.glob(os.path.join(folder, f"profile-{side}.speedscope.json"))
        if not paths:
            sys.exit("No profile for " + side)
        ms = tick_ms(folder, side)
        sides[side] = (ms, load(paths[0], ms))
    (ms_a, a), (ms_b, b) = sides["without"], sides["with"]
    print(f"average tick: {ms_a * 1000:.0f} us without the mod, {ms_b * 1000:.0f} us with it "
          f"({(ms_b - ms_a) * 1000:+.0f} us)\n")

    print(f"Functions that grew the most (us per tick)\n{'total without':>14} {'total with':>11} {'diff':>8} "
          f"{'self diff':>10}  function")
    names = set(a) | set(b)
    grown = sorted(names, key=lambda n: b.get(n, [0, 0])[0] - a.get(n, [0, 0])[0], reverse=True)
    for name in grown[:rows]:
        ta, sa = a.get(name, [0.0, 0.0])
        tb, sb = b.get(name, [0.0, 0.0])
        print(f"{ta:14.1f} {tb:11.1f} {tb - ta:+8.1f} {sb - sa:+10.1f}  {name}")

    print(f"\nThe mod's own code and patched methods, with the mod (us per tick)\n{'total':>8} {'self':>8}  function")
    mine = [n for n in b if "AnimalXenogerms" in n or "DMD<" in n or "_Patch" in n]
    for name in sorted(mine, key=lambda n: b[n][0], reverse=True)[:rows]:
        print(f"{b[name][0]:8.1f} {b[name][1]:8.1f}  {name}")

    print(f"\nLargest self time with the mod (us per tick)\n{'self with':>10} {'self without':>13}  function")
    for name in sorted(b, key=lambda n: b[n][1], reverse=True)[:rows]:
        print(f"{b[name][1]:10.1f} {a.get(name, [0, 0])[1]:13.1f}  {name}")


if __name__ == "__main__":
    main()

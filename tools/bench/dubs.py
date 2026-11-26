#!/usr/bin/env python3
"""Summarizes the Dubs Performance Analyzer captures of run.sh (BENCH_DUBS=1).

Usage: dubs.py <results/dubs folder> [rows]

Each capture <side>-N-<view>.tsv holds the Analyzer's rows at the moment of its screenshot. For every view this
prints the run's conditions, the time per mod (the sum of the rows' own time, so nested rows count once), the
Animal Xenogerms rows, and for views captured on both sides the rows that differ most between them.
"""
import glob
import os
import re
import sys

AXG = "Animal Xenogerms"


def load(path):
    meta, rows, header = {}, [], None
    with open(path, encoding="utf-8") as handle:
        for line in handle:
            line = line.rstrip("\n")
            if line.startswith("#"):
                key, _, value = line[1:].partition("\t")
                meta[key] = value
            elif header is None:
                header = line.split("\t")
            elif line:
                cells = dict(zip(header, line.split("\t")))
                for key in ("average_ms", "self_ms", "percent", "max_ms", "total_ms", "calls"):
                    cells[key] = float(cells.get(key) or 0)
                rows.append(cells)
    return meta, rows


def per_mod(rows):
    mods = {}
    for row in rows:
        entry = mods.setdefault(row["mod"] or "?", [0.0, 0.0, 0])
        entry[0] += row["self_ms"]
        entry[1] += row["percent"] * 100
        entry[2] += 1
    return sorted(mods.items(), key=lambda item: -item[1][0])


def main():
    folder = sys.argv[1]
    limit = int(sys.argv[2]) if len(sys.argv) > 2 else 12
    captures = {}
    for path in sorted(glob.glob(os.path.join(folder, "*.tsv"))):
        match = re.match(r"(with|without)-(\d+)-(.+)\.tsv$", os.path.basename(path))
        if match:
            captures.setdefault(match.group(3), {})[match.group(1)] = load(path)

    for view, sides in captures.items():
        print("=" * 100)
        any_meta = next(iter(sides.values()))[0]
        print(f"{any_meta.get('entry', view)}")
        for side in ("without", "with"):
            if side not in sides:
                continue
            meta, rows = sides[side]
            ticks, secs = float(meta.get("ticks_run", 0)), float(meta.get("seconds_run", 1))
            print(f"  {side:8} {meta.get('mods')} mods, {meta.get('animals')} animals, {len(rows)} rows, "
                  f"{int(ticks)} ticks in {secs:.0f} s ({ticks / secs:.0f} TPS real, Analyzer {meta.get('analyzer_tps')} TPS "
                  f"{meta.get('analyzer_fps')} FPS)")
        for side in ("without", "with"):
            if side not in sides:
                continue
            meta, rows = sides[side]
            print(f"\n  [{side}] time per mod (own time of its rows, ms per tick/frame, share of the root):")
            for mod, (ms, pct, count) in per_mod(rows)[:limit]:
                mark = "  <==" if mod == AXG else ""
                print(f"    {ms:9.4f} ms  {pct:6.2f}%  {count:4} rows  {mod}{mark}")
            axg = [row for row in rows if row["mod"] == AXG]
            if axg:
                print(f"\n  [{side}] {AXG} rows:")
                for row in sorted(axg, key=lambda r: -r["average_ms"])[:limit]:
                    per_call = row["total_ms"] / row["calls"] * 1000 if row["calls"] else 0
                    print(f"    {row['average_ms']:9.4f} ms  {row['percent'] * 100:6.2f}%  {per_call:8.3f} us/call  {row['label']}")
        if "with" in sides and "without" in sides:
            before = {row["label"]: row for row in sides["without"][1]}
            after = {row["label"]: row for row in sides["with"][1]}
            diffs = []
            for label in set(before) | set(after):
                a = before.get(label, {}).get("average_ms", 0.0)
                b = after.get(label, {}).get("average_ms", 0.0)
                diffs.append((b - a, a, b, label))
            diffs.sort(key=lambda d: -abs(d[0]))
            print("\n  largest differences (ms per tick/frame, without -> with):")
            for diff, a, b, label in diffs[:limit]:
                print(f"    {diff:+9.4f}  {a:9.4f} -> {b:9.4f}  {label}")
        print()


if __name__ == "__main__":
    main()

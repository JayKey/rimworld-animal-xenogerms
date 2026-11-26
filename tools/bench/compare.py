#!/usr/bin/env python3
"""Compares benchmark runs without and with Animal Xenogerms.

Usage: compare.py <results folder with without-N.tsv and with-N.tsv>
For every measured value it prints the median over the runs of each kind, the difference and the spread of the
single runs, so a difference smaller than the spread can be told from a real one.
"""
import glob
import os
import statistics
import sys


def load(folder, kind):
    runs = []
    for path in sorted(glob.glob(os.path.join(folder, kind + "-*.tsv"))):
        values = {}
        with open(path, encoding="utf-8") as handle:
            for line in handle:
                key, _, value = line.rstrip("\n").partition("\t")
                if value and not key.startswith("#"):
                    values[key] = float(value)
        runs.append(values)
    return runs


def fmt(value):
    if value is None:
        return "-"
    if abs(value) >= 1000:
        return f"{value:,.0f}"
    if abs(value) >= 10:
        return f"{value:.1f}"
    return f"{value:.3f}"


def main():
    folder = sys.argv[1]
    without, with_mod = load(folder, "without"), load(folder, "with")
    if not without or not with_mod:
        sys.exit("No results in " + folder)
    print(f"runs: {len(without)} without the mod, {len(with_mod)} with it\n")
    keys = []
    for run in without + with_mod:
        for key in run:
            if key not in keys:
                keys.append(key)
    header = f"{'value':52} {'without':>12} {'with':>12} {'diff':>12} {'diff %':>8}   single runs (without | with)"
    print(header)
    print("-" * len(header))
    for key in keys:
        if key == "mod_active":
            continue
        a = [run[key] for run in without if key in run and run[key] >= 0]
        b = [run[key] for run in with_mod if key in run and run[key] >= 0]
        ma = statistics.median(a) if a else None
        mb = statistics.median(b) if b else None
        diff = mb - ma if a and b else None
        percent = f"{diff / ma * 100:+.1f}%" if diff is not None and ma else "-"
        spread = " ".join(fmt(x) for x in a) + " | " + " ".join(fmt(x) for x in b)
        print(f"{key:52} {fmt(ma):>12} {fmt(mb):>12} {fmt(diff):>12} {percent:>8}   {spread}")


if __name__ == "__main__":
    main()

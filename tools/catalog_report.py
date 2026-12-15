"""Summarize final economic definitions by package, optionally with one decisions session."""
import argparse
import csv
import sys
from collections import Counter, defaultdict
from pathlib import Path


COLUMNS = {
    ("item", "raw"): "raw",
    ("item", "manufactured"): "manufactured",
    ("item", "protected"): "protected",
    ("animal", "pack"): "packKinds",
    ("animal", "pasture"): "pastureKinds",
    ("crop", "candidate"): "crops",
    ("deposit", "candidate"): "deposits",
    ("recipe", "candidate"): "recipes",
    ("recipe", "equipmentPath"): "equipmentPath",
}
ACTIVITY = {
    "workshopStart": ("recipe", "starts"),
    "workshopFinish": ("item", "completions"),
    "workshopMining": ("item", "mining"),
    "workshopCargo": ("item", "loads"),
}


def rows(path):
    with path.open(encoding="utf-8-sig", newline="") as stream:
        for row in csv.DictReader(stream):
            if None not in row and None not in row.values():
                yield row


def report(catalog, decisions=None):
    counts = defaultdict(Counter)
    owners = {}
    for row in rows(catalog):
        package = row["package"] or "(unknown)"
        kind, status = row["kind"], row["classification"]
        owners[kind, row["defName"]] = package
        key = COLUMNS.get((kind, status))
        if key:
            counts[package][key] += 1
        elif kind == "recipe":
            counts[package]["excludedRecipes"] += 1
        else:
            counts[package]["other"] += 1

    columns = [*COLUMNS.values(), "excludedRecipes", "other"]
    if decisions is not None:
        # The catalog is a snapshot. Never combine events from earlier loads or replays.
        session = None
        events = Counter()
        for row in rows(decisions):
            if session != row["session"]:
                session = row["session"]
                events.clear()
            if row["event"] in ACTIVITY:
                kind, event = ACTIVITY[row["event"]]
                package = owners.get((kind, row["result"]), "(unmatched)")
                events[package, event] += 1
        for (package, event), count in events.items():
            counts[package][event] += count
        columns += [event for _, event in ACTIVITY.values()]
    for package in sorted(counts):
        result = {"package": package}
        if decisions is not None:
            result["session"] = session or ""
        result.update({key: counts[package][key] for key in columns})
        yield result


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("catalog", type=Path)
    parser.add_argument("--decisions", type=Path)
    args = parser.parse_args()
    writer = None
    for item in report(args.catalog, args.decisions):
        if writer is None:
            writer = csv.DictWriter(sys.stdout, fieldnames=list(item), lineterminator="\n")
            writer.writeheader()
        writer.writerow(item)

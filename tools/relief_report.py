"""Screen a decisions CSV for local shortages around unsuccessful relief searches."""
import argparse
import csv
import sys
from bisect import bisect_left
from collections import Counter, defaultdict
from pathlib import Path

DAY = 60000


def analyze(path):
    # Never infer a continuous shortage across a reload or an observation gap.
    histories = defaultdict(list)
    searches = defaultdict(list)
    counts = defaultdict(Counter)
    affected = defaultdict(set)
    with path.open(encoding="utf-8-sig", newline="") as stream:
        for r in csv.DictReader(stream):
            if None in r or None in r.values() or r["event"] != "relief":
                continue
            group = (r["session"], r["faction"])
            town = r["townId"]
            shortage = r["needsRelief"] == "1"
            tick = int(r["tick"])
            histories[group, town].append((tick, shortage, r["town"]))
            c = counts[group]
            c["checks"] += 1
            c["below8"] += shortage
            c["hungry"] += int(r["hungryDays"]) > 0
            c[r["result"]] += 1
            if shortage:
                affected[group].add(town)
            if r["result"] == "NoTarget":
                searches[group].append((tick, town, r["town"]))
                # Estimate only. Hold consumption fixed even when porters leave.
                days, reserve = float(r["foodDays"]), float(r["reserveDays"])
                if days < reserve:
                    c["alreadyBelowReserve"] += 1
                if days * 0.7 < reserve:
                    c["riskAt30pct"] += 1

    overlaps = defaultdict(set)
    pairs = Counter()
    for (group, town), history in histories.items():
        if not searches[group] or town not in affected[group]:
            continue
        times = [t for t, _, _ in history]
        for tick, source, label in searches[group]:
            if source == town:
                continue
            i = bisect_left(times, tick)
            if not 0 < i < len(times) or times[i] == tick:
                continue
            if times[i] - times[i-1] > DAY or not (history[i-1][1] and history[i][1]):
                continue
            overlaps[group].add((tick, source))
            pairs[group + (source, label, town, history[i-1][2])] += 1

    summary = []
    for group, c in counts.items():
        row = dict(session=group[0], faction=group[1], affectedTowns=len(affected[group]),
                   bracketedSearches=len(overlaps[group]))
        for key in ("checks", "below8", "hungry", "Reserve", "Workers", "Waiting",
                    "OutOfRange", "Unreachable", "Covered",
                    "NoTarget", "NoPorters", "Sent", "alreadyBelowReserve", "riskAt30pct"):
            row[key] = c[key]
        summary.append(row)
    return summary, pairs


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("csv", type=Path)
    parser.add_argument("--pairs", action="store_true", help="Show candidate pairs instead of faction summaries")
    args = parser.parse_args()
    summary, pairs = analyze(args.csv)
    out = csv.writer(sys.stdout, lineterminator="\n")
    if args.pairs:
        out.writerow(["session", "faction", "sourceId", "source", "townId", "town", "searches"])
        for pair, n in pairs.most_common():
            out.writerow([*pair, n])
    elif summary:
        out.writerow(summary[0])
        out.writerows(row.values() for row in summary)

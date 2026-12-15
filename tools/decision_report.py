"""Read one RimCiv decisions CSV. Never count missing delivery evidence as loss."""
import argparse
import csv
from collections import Counter
from pathlib import Path


def analyze(path):
    # Keep sessions separate. Match across reloads only on a forward timeline.
    sessions = {}
    sent = {}
    matched = []
    unmatched = 0
    previous = -1
    with path.open(encoding="utf-8-sig", newline="") as stream:
        for row in csv.DictReader(stream):
            if None in row or None in row.values():
                continue
            tick = int(row["tick"])
            if tick < previous:
                sent.clear()
            previous = tick
            session = row["session"]
            counts = sessions.setdefault(session, Counter())
            event, result = row["event"], row["result"]
            counts[event, result] += 1
            if event == "relief" and row["needsRelief"] == "1":
                counts["need", "Below8Days"] += 1
            if not row["bandId"]:
                continue
            key = (row["bandId"], row["originId"], row["destinationId"])
            if event == "dispatch" or (event == "relief" and result == "Sent"):
                sent[key] = row
            elif event in ("delivery", "barter"):
                source = sent.pop(key, None)
                if source is None:
                    unmatched += 1
                    continue
                matched.append((source, row))
    return sessions, matched, len(sent), unmatched


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("csv", type=Path)
    args = parser.parse_args()
    sessions, matched, pending, unknown = analyze(args.csv)
    for session, counts in sessions.items():
        print(session)
        for (event, result), count in sorted(counts.items()):
            print(f"  {event}.{result} {count}")
    print(f"matched={len(matched)} open={pending} without_dispatch={unknown}")
    for source, end in matched:
        duration = (int(end["tick"]) - int(source["tick"])) / 60000
        print(f'{source["bandId"]} {source["origin"]} -> {source["destination"]} '
              f'{source["result"]} {source["nutrition"]} -> {end["nutrition"]} '
              f'{duration:.2f}d')

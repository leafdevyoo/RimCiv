"""Read a RimCiv stats CSV without touching the running game or its settings."""
import argparse
import csv
from pathlib import Path


def report(path, days):
    # Sessions can overlap after reloading. Prefer the most recently written
    # snapshot of each world day, never sum replays of the same day.
    snapshots = {}
    last = None
    with path.open(encoding="utf-8-sig", newline="") as stream:
        rows = csv.DictReader(stream)
        for row in rows:
            if None in row or None in row.values():
                continue  # Incomplete write at the end of a live file.
            day = float(row["day"])
            if last is not None and day < last:
                snapshots = {d: v for d, v in snapshots.items() if d < day}
            last = day
            if day not in snapshots or snapshots[day][0] != row["session"]:
                snapshots[day] = (row["session"], [])
            snapshots[day][1].append(row)
    if not snapshots:
        return []
    selected = sorted(snapshots)[-days:]
    groups = {}
    for d in selected:
        for row in snapshots[d][1]:
            groups.setdefault((row["faction"], row["kind"]), []).append(row)
    result = []
    for (name, kind), history in groups.items():
        end = history[-1]
        hungry = [r for r in history if int(r["hungrySettlements"]) > 0]
        # An aggregate surplus cannot prove food was reachable by the hungry town.
        def with_stock(threshold):
            return sum(float(r["foodStock"]) >= threshold * float(r["foodNeed"]) > 0 for r in hungry)

        result.append(dict(faction=name, kind=kind, lastDay=end["day"], days=len(history),
                           hungryDays=len(hungry), hungryWith15dStock=with_stock(15),
                           hungryWith30dStock=with_stock(30),
                           hungryNow=int(end["hungrySettlements"]), towns=int(end["settlements"]),
                           foodTradesSent=sum(int(r["foodTradesSent"]) for r in history),
                           recordedSupplySent=round(sum(float(r["supplyFoodSent"]) for r in history), 1)))
    return sorted(result, key=lambda r: (-r["hungryDays"], -r["hungryNow"], r["faction"]))


if __name__ == "__main__":
    import sys
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("csv", type=Path)
    parser.add_argument("--days", type=int, default=30)
    args = parser.parse_args()
    if args.days < 1:
        parser.error("--days must be positive")
    data = report(args.csv, args.days)
    if data:
        writer = csv.DictWriter(sys.stdout, fieldnames=list(data[0]), lineterminator="\n")
        writer.writeheader()
        writer.writerows(data)

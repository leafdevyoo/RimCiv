import tempfile
import unittest
from pathlib import Path

from relief_report import analyze


class ReliefReportTests(unittest.TestCase):
    def test_one_search_two_towns_and_partial_write(self):
        self.check("""a,1,A,1,X,1,Reserve
a,1,A,2,Y,1,Reserve
a,2,A,3,Z,0,NoTarget
a,60001,A,1,X,1,Reserve
a,60001,A,2,Y,1,Reserve""", 1, 2)

    def test_no_crossing_sessions_factions_or_gaps(self):
        self.check("""a,1,A,1,X,1,Reserve
a,1,A,2,Y,1,Reserve
a,1,B,4,W,1,Reserve
a,2,A,3,Z,0,NoTarget
a,3,B,4,W,1,Reserve
a,60002,A,2,Y,1,Reserve
b,3,A,1,X,1,Reserve""", 0, 0)

    def test_intervening_recovery(self):
        self.check("""a,1,A,1,X,1,Reserve
a,2,A,1,X,0,Reserve
a,3,A,3,Z,0,NoTarget
a,4,A,1,X,1,Reserve""", 0, 0)

    def check(self, sample, expected, pair_count):
        with tempfile.TemporaryDirectory() as directory:
            path = Path(directory) / "test.csv"
            header = "session,tick,faction,townId,town,needsRelief,result,event,hungryDays,foodDays,reserveDays"
            rows = [r + ",relief,0,35,26" for r in sample.splitlines()]
            path.write_text("\n".join([header, *rows, "b,4,A"]), encoding="utf8")
            summary, pairs = analyze(path)
            self.assertEqual(sum(r["bracketedSearches"] for r in summary), expected)
            self.assertEqual(len(pairs), pair_count)
            self.assertEqual(sum(r["riskAt30pct"] for r in summary), 1)
            self.assertEqual(sum(r["alreadyBelowReserve"] for r in summary), 0)

import csv
import unittest
from pathlib import Path
from tempfile import TemporaryDirectory

from catalog_report import report


class CatalogTest(unittest.TestCase):
    def setUp(self):
        temp = TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.catalog = Path(temp.name) / "catalog.csv"
        self.decisions = Path(temp.name) / "decisions.csv"
        with self.catalog.open("w", newline="", encoding="utf-8-sig") as stream:
            csv.writer(stream).writerows([
                ("package", "kind", "defName", "classification", "detail"),
                ("mine", "recipe", "Cord", "candidate", "2 WoodLog -> 1 Cord"),
                ("mine", "recipe", "Bulk", "candidate", "5 Steel -> 4 Cord"),
                ("mine", "recipe", "Loop", "selfInput", ""),
                ("mine", "recipe", "Tunic", "equipmentPath", ""),
                ("goods", "item", "Cord", "manufactured", ""),
                ("goods", "crop", "NewFruit", "regrowth", ""),
                ("goods", "animal", "Carrier", "pack", ""),
            ])

    def test_distinguishes_candidates_from_equipment_and_exclusions(self):
        goods, mine = report(self.catalog)
        self.assertEqual((2, 1, 1), (mine["recipes"], mine["equipmentPath"], mine["excludedRecipes"]))
        self.assertEqual((1, 0, 1), (goods["packKinds"], goods["crops"], goods["other"]))
        self.assertNotIn("starts", goods)

    def test_only_last_session_and_correct_definition_owner(self):
        self.decisions.write_text(
            "session,event,result\na,workshopStart,Bulk\nb,workshopStart,Cord\n"
            "b,workshopFinish,Cord\nb,workshopMining,Missing\nc,unfinished", encoding="utf-8")
        missing, goods, mine = report(self.catalog, self.decisions)
        self.assertEqual(("b", 1, 0), (mine["session"], mine["starts"], mine["completions"]))
        self.assertEqual(1, goods["completions"])
        self.assertEqual(1, missing["mining"])


if __name__ == "__main__":
    unittest.main()

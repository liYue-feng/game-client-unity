import json
import tempfile
import unittest
from decimal import Decimal
from pathlib import Path

from tools.art.imagegen_budget import BudgetError, reserve_budget, reserve_redraw


class RedrawBudgetTests(unittest.TestCase):
    def test_redraw_cap_is_separate_from_the_twenty_dollar_ledger(self):
        with tempfile.TemporaryDirectory() as directory:
            ledger = Path(directory) / "budget.json"
            ledger.write_text(
                '{"hard_limit_usd":"20.00","reservations":[],"redraw":{"hard_limit_usd":"60.00","max_calls":250,"reservations":[]}}',
                encoding="utf-8",
            )
            reserve_redraw(ledger, "player-idle-1", "high")
            reserve_budget(ledger, "legacy-op", Decimal("0.28"))
            stored = json.loads(ledger.read_text(encoding="utf-8"))
            self.assertEqual(stored["hard_limit_usd"], "20.00")
            self.assertEqual(stored["reservations"][0]["estimate_usd"], "0.28")
            self.assertEqual(stored["redraw"]["reservations"][0]["estimate_usd"], "0.25")
            self.assertEqual(stored["redraw"]["prices_usd"]["low"], "0.03")

    def test_redraw_stops_at_call_count_and_dollars(self):
        with tempfile.TemporaryDirectory() as directory:
            ledger = Path(directory) / "budget.json"
            ledger.write_text(
                '{"hard_limit_usd":"20.00","reservations":[],"redraw":{"hard_limit_usd":"0.03","max_calls":1,"reservations":[]}}',
                encoding="utf-8",
            )
            reserve_redraw(ledger, "only-call", "low")
            with self.assertRaisesRegex(BudgetError, "call limit"):
                reserve_redraw(ledger, "second-call", "low")

            ledger.write_text(
                '{"hard_limit_usd":"20.00","reservations":[],"redraw":{"hard_limit_usd":"0.03","max_calls":250,"reservations":[]}}',
                encoding="utf-8",
            )
            with self.assertRaisesRegex(BudgetError, "hard limit"):
                reserve_redraw(ledger, "too-expensive", "medium")


if __name__ == "__main__":
    unittest.main()

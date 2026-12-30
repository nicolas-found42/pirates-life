"""Positive and previously escaped negative controls for #158 (WLD-101) mission menu checks."""

from __future__ import annotations

import copy
import unittest

import rendered


class AmnestyProbeTests(unittest.TestCase):
    def setUp(self):
        self.nearest_menu = {
            "buttons": [
                {
                    "text": "Ask Abbot Ignacio to intercede with Spain · 180 pesos\n"
                    "Letter takes one day and clears heat at Veracruz",
                    "enabled": True,
                    "inView": True,
                },
                {
                    "text": "Dispatch an amnesty priest to Spain · 220 pesos\n"
                    "Voyage to Veracruz. Arrival clears crown-wide heat. A lost vessel grants no amnesty.",
                    "enabled": True,
                    "inView": True,
                },
            ]
        }
        self.expected_nearest = {
            "voyages": 1,
            "selectable": 1,
            "on_screen": 1,
            "quoted_220": 1,
            "local_letters": 1,
            "local_letters_valid": 1,
            "fixture": dict(rendered.AMNESTY_FIXTURES["nearest"]),
        }

    def test_positive_nearest_control_matches(self):
        observed = rendered.evaluate_amnesty_menu(self.nearest_menu, rendered.AMNESTY_FIXTURES["nearest"])
        self.assertEqual(observed, self.expected_nearest)

    def test_rejects_inflated_1220_peso_quote(self):
        mutated = copy.deepcopy(self.nearest_menu)
        mutated["buttons"][1]["text"] = mutated["buttons"][1]["text"].replace("220 pesos", "1220 pesos")
        observed = rendered.evaluate_amnesty_menu(mutated, rendered.AMNESTY_FIXTURES["nearest"])
        self.assertEqual(observed["quoted_220"], 0)
        self.assertNotEqual(observed, self.expected_nearest)

    def test_rejects_disabled_hidden_or_seven_day_local_letter(self):
        for mutator in (
            lambda m: m["buttons"][0].update(enabled=False),
            lambda m: m["buttons"][0].update(inView=False),
            lambda m: m["buttons"][0].update(
                text=m["buttons"][0]["text"].replace("one day", "seven days")
            ),
            lambda m: m["buttons"][0].update(
                text=m["buttons"][0]["text"].replace("180 pesos", "1180 pesos")
            ),
        ):
            mutated = copy.deepcopy(self.nearest_menu)
            mutator(mutated)
            observed = rendered.evaluate_amnesty_menu(mutated, rendered.AMNESTY_FIXTURES["nearest"])
            self.assertEqual(observed["local_letters_valid"], 0)
            self.assertNotEqual(observed, self.expected_nearest)

    def test_rejects_swapped_nearest_and_negative_fixtures(self):
        swapped = rendered.evaluate_amnesty_menu(self.nearest_menu, rendered.AMNESTY_FIXTURES["negative"])
        self.assertNotEqual(swapped, self.expected_nearest)
        self.assertEqual(swapped["fixture"]["spain_standing"], -1)
        self.assertEqual(swapped["fixture"]["veracruz_heat"], 0)


if __name__ == "__main__":
    unittest.main()

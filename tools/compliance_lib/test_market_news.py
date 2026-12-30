"""Guard the limits of the gold trace and the positive and negative town controls."""

import json
from pathlib import Path
import tempfile
import unittest
from unittest.mock import patch

import market_news as news
import research


def screen(*labels):
    return {"labels": [{"text": text, "inView": True} for text in labels]}


class MarketNewsTests(unittest.TestCase):
    def test_raw_gold_types_and_missing_controls_invalidate_the_trace(self):
        writers = {"0x03": ["0x44d755", "0x460b6f"], "0x05": ["0x44db86", "0x44dc26", "0x460b25"]}
        for key in ("0x0c", "0x8c", "0x03", "0x05"):
            with self.subTest(key=key), self.assertRaisesRegex(ValueError, "writer"):
                research._gold_reports(None, None, {**writers, key: ["0x45e018"]})
        parts = {0x43C965: b"\x08", 0x43C8CC: bytes.fromhex("02 bb 43 00"),
                 0x43BB02: bytes.fromhex("8d 0c 7f 8d 14 8d 08 bd 8d 00") + bytes(18)
                           + bytes.fromhex("68 a0 0a 70 00"),
                 0x43B825: b"\x08", 0x43B78C: bytes.fromhex("2e ac 43 00"), 0x43AC2E: bytes(33)}
        with patch.object(research, "_matched_bytes", side_effect=lambda a, b, site, size: parts[site][:size]):
            with self.assertRaisesRegex(ValueError, "news city and format"):
                research._gold_reports(None, None, writers)
            parts[0x43C8CC] = parts[0x43B78C]
            with self.assertRaisesRegex(ValueError, "journal switch"):
                research._gold_reports(None, None, writers)

    def test_neutral_visit_requires_real_panels_and_unambiguous_values(self):
        title = {"buttons": [{"text": "Continue\n" + news.LATEST, "enabled": True, "inView": True}]}
        port = screen("Havana  ·  4 March 1690")
        merchant = screen("4 March 1690", "The merchant", "Sugar", "Your purse 700 · Merchant 6,600 pesos · 35.1 t free",
                          "In your hold 0 t · At the merchant 124.83 t", "Next full ton · Buy 33.50 · Sell 29.34 pesos")
        governor = screen("4 March 1690", "El alcalde", "11,300 people   ·   Wealth 6,600 pesos")
        log = screen("Log", "You anchor at Havana.")
        trial = [title, port, merchant, governor, log, log]
        self.assertTrue(all(news.visit("neutral", trial).values()))
        title["buttons"].append(dict(title["buttons"][0], text="Continue\n" + news.DATED))
        merchant["labels"].extend(screen("Next full ton · Buy 1.00 · Sell 0.50 pesos")["labels"])
        governor["labels"].extend(screen("Expanded sugar plantations (+0.50 t/day).")["labels"])
        trial[-1] = screen()
        self.assertEqual({key for key, ok in news.visit("neutral", trial).items() if not ok},
                         {"slot", "quote", "production", "repeat"})

    def test_date_belongs_to_the_one_visible_delivery(self):
        entry = news.ENTRIES["seedling"]
        base = ["Log", "You anchor at Havana."]
        self.assertTrue(news.log_matches(base + ["4 Mar 1690", entry], entry))
        for rows in ([entry, "4 Mar 1690"], ["3 Mar 1690", entry], ["4 Mar 1690", entry, entry]):
            self.assertFalse(news.log_matches(base + rows, entry))
        self.assertFalse(news.log_matches(base + [entry], None))

    def test_same_day_does_not_imply_same_world_tick(self):
        with tempfile.TemporaryDirectory() as tmp:
            slot = Path(tmp) / "snapshot.career"
            career = dict(ports={}, log=[], inPort="havana", calendar={}, company={}, notebook={})
            snapshots = []
            for tick in (0, 1):
                slot.write_text(json.dumps({"world": {"day": 3.5, "tick": tick}, "career": career}))
                snapshots.append(news.saved_state(slot))
            self.assertNotEqual(*snapshots)

    def test_matching_report_keys_do_not_establish_a_correct_dated_price(self):
        local = dict(population=11300, wealth=6600, governor="El alcalde")
        report = dict(local, origin="havana", source="Your own visit", approximate=False, day=3,
                      prices=news.DAY_THREE.copy(), event="")
        sample = dict(day=3.5, report=report, local=dict(local, tidings="", quotes=dict.fromkeys(news.DAY_THREE)))
        self.assertTrue(news.local_report(sample, news.DAY_THREE))
        report["prices"]["Munitions"] = 0
        self.assertFalse(news.local_report(sample, news.DAY_THREE))

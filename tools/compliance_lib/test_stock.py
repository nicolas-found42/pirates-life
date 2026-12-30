"""Synthetic controls for the private GOG journal reader. No original game files needed."""

import struct
import unittest
from unittest.mock import Mock

from stock import PROFILE, VIEWPORT, Replay, parse_save


class StockFramingTests(unittest.TestCase):
    def test_only_dispatch_to_the_full_four_by_three_game_client(self):
        self.assertEqual((1600, 1200), VIEWPORT)
        self.assertIn("WindowWidth = 1600\nWindowHeight = 1200", PROFILE)
        game = Mock()
        game.send.side_effect = ["hwnd=001A w=1600 h=1200 title=Pirates!", "ok key"]
        Replay.input(game, "burst F4@0.16")
        game.send.assert_called_with("burst F4@0.16")
        for size in ("w=3024 h=1964", "w=1600 h=12000", "w=16000 h=1200"):
            game.send = Mock(return_value=f"hwnd=001A {size} title=Pirates!")
            with self.assertRaises(RuntimeError):
                Replay.input(game, "burst F4@0.16")
            game.send.assert_called_once_with("status")


def checkpoint(events, count, destination=0xffffffff):
    title = b"Incognito|(Journeyman)|near Guadeloupe|11 January, 1660"
    header = struct.pack("<I", len(title)) + title + struct.pack("<5I", 0, 0, 100, 1, 13)
    ports = b"".join(struct.pack("<I", len(name)) + name + bytes(8)
                     for name in [b"Origin", b"Report", b"Destination"] + [b""] * 125)
    world = struct.pack("<3I", 0, 2119, 0) + bytes(0xd8 + 256 * 0x45c + 128 * 32 + 0x4a00)
    rows = b"".join(struct.pack("<7I", raw, city, 0, 0, ticks, 0, 0) for raw, city, ticks in events)
    journal = rows.ljust(1000 * 28, b"\0") + bytes(0x200 + 0x100 + 4 + 0x800 + 0xc0)
    maps = bytes(0x4218c + 2 * 0x210c6 + 0x520 + 0xc00)
    return header + ports + world + journal + struct.pack("<I", count) + maps + struct.pack("<I", destination)


class StockJournalTests(unittest.TestCase):
    def test_saved_report_is_distinct_from_live_destination_and_unwritten_slots(self):
        data = checkpoint([(0x23, 0, 11), (0x0140, 1, 110), (0x41, 2, 125)], 2, 2)
        state = parse_save(data)
        self.assertEqual("Destination", state["fleetDestination"])
        self.assertEqual(2, state["journalCount"])
        self.assertEqual([{"index": 1, "rawType": "0x40", "cityId": 1, "city": "Report", "ticks": 110}],
                         state["silverReports"])

    def test_train_and_high_bit_codes_are_preserved_for_investigation(self):
        data = checkpoint([(0x41, 1, 100), (0xc1, 2, 200), (0xc0, 0, 300)], 3)
        state = parse_save(data)
        self.assertIsNone(state["fleetDestination"])
        self.assertEqual(["0x41", "0xc1", "0xc0"], [r["rawType"] for r in state["silverReports"]])

    def test_incomplete_or_invalid_journal_cannot_pass_as_empty_news(self):
        for data in (checkpoint([], 0)[:-1], checkpoint([], 1000), checkpoint([], 0, 128),
                     checkpoint([(0x41, 128, 10)], 1)):
            with self.assertRaises(ValueError):
                parse_save(data)

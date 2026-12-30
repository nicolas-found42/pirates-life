"""SYT-031 separates device delivery from the response of the visible flagship."""

from pathlib import Path
import struct
import unittest
from unittest.mock import patch

from catalog import Catalog
import engine
import rendered
import research


class ControllerTests(unittest.TestCase):
    def test_loader_must_reach_the_same_winmm_symbol_as_the_address_table(self):
        header = bytearray(256)
        struct.pack_into("<I", header, 0x3C, 64)
        struct.pack_into("<II", header, 64 + 24 + 104, 0x314D18, 0x118)
        descriptor = struct.pack("<5I", 0x315250, 0, 0, 0x316BA4, 0x2C0420)
        lookup = struct.pack("<6I", 1, 2, 3, 4, 5, 0x316B42)
        parts = {0x714D18: descriptor * 13 + bytes(20), 0x716BA4: b"WINMM.dll\0",
                 0x715250: lookup, 0x6C0420: lookup, 0x716B44: b"joyGetPosEx\0"}
        with patch.object(research.reference, "_pe_section", side_effect=lambda _, site, size: parts[site][:size]):
            research._joystick_import(header)
            for site, mutation in [(0x714D18, bytes(20) + parts[0x714D18][20:]),
                                   (0x715250, lookup[:-4] + bytes(4)), (0x716BA4, b"OTHER.dll\0"),
                                   (0x716B44, b"timeGetTime\0")]:
                with self.subTest(site=hex(site)), patch.dict(parts, {site: mutation}), self.assertRaises(ValueError):
                    research._joystick_import(header)
            early_end = bytes(4) + lookup[4:]
            with patch.dict(parts, {0x715250: early_end, 0x6C0420: early_end}), self.assertRaises(ValueError):
                research._joystick_import(header)

    def test_each_windows_joystick_call_requires_device_zero(self):
        sites = [0x468221, 0x47763F, 0x4F0BD5]
        text = bytearray(sites[-1] + 12 - research.TEXT)
        for site in sites:
            offset = site - research.TEXT
            text[offset - 2:offset + 6] = bytes.fromhex("6a 00 ff 15 34 04 6c 00")
        text[0x4681FE - research.TEXT:sites[0] - research.TEXT] = bytes.fromhex(
            "33 c0 c7 44 24 44 34 00 00 00 c7 44 24 48 ff 00 00 00 "
            "b9 0b 00 00 00 8d 7c 24 4c f3 ab 8d 4c 24 44 51 50")
        self.assertEqual(research._joystick_calls(text), sites)
        for address in [0x4681FE, *(site - 1 for site in sites), *(site + 2 for site in sites)]:
            with self.subTest(address=hex(address)), self.assertRaises(ValueError):
                bad = text.copy()
                bad[address - research.TEXT] ^= 1
                research._joystick_calls(bad)
        with self.assertRaises(ValueError):
            research._joystick_calls(text + bytes.fromhex("ff 15 34 04 6c 00"))

    def setUp(self):
        self.log = """pad-event 17 DpadDown down
pad-event 17 DpadDown up
pad-event 29 DpadUp down
pad-event 29 DpadUp up
pad-event 29 disconnected
pad-event 17 DpadDown down
pad-event 17 DpadDown up
pad-event 29 connected
pad-event 29 DpadUp down
pad-event 29 DpadUp up"""
        self.frames = [
            {"controller": i > 0,
             "labels": [{"inView": True, "text": "Good Intent"},
                        {"inView": True, "text": f"{sail} sail  ·  Slow"}]}
            for i, sail in enumerate("Full Reduced Changing Full Reduced Changing Full".split())
        ]

    def evaluate(self):
        observations = list(rendered.shared_helm(self.frames, self.log))
        contract = engine.contract(observations, Catalog(Path(__file__).resolve().parents[2]))
        return [row["regression"] for row in engine.evaluate("rendered", observations, contract, contract)]

    def test_identical_sails_cannot_hide_lost_device_ids_or_connection_edges(self):
        self.assertEqual(self.evaluate(), ["UNCHANGED", "UNCHANGED"])
        original = self.log
        for before, after in [("29", "17"), ("29 disconnected", ""), ("29 connected", ""),
                              ("17 DpadDown up", ""), ("29 connected", "17 connected")]:
            with self.subTest(before=before, after=after):
                self.log = original.replace(before, after)
                self.assertEqual(self.evaluate(), ["REGRESSED", "UNCHANGED"])

    def test_received_events_cannot_hide_an_inactive_or_different_flagship(self):
        for index, label, field, value in [(4, 1, "text", "Full sail  ·  Slow"), (5, 0, "text", "Another ship"),
                                            (6, 1, "inView", False)]:
            with self.subTest(frame=index):
                row = self.frames[index]["labels"][label]
                previous = row[field]
                row[field] = value
                self.assertEqual(self.evaluate(), ["UNCHANGED", "REGRESSED"])
                row[field] = previous

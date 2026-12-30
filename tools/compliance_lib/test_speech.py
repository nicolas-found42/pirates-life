"""SYT-030 controls for the original dispatch and the current conversation."""

import struct
import unittest
from pathlib import Path

import engine
import research
import speech
from catalog import Catalog


def screen(labels=(), buttons=()):
    return {"labels": [{"inView": True, "text": text} for text in labels],
            "buttons": [{"inView": True, "enabled": True, "text": text} for text in buttons]}


class SpeechTests(unittest.TestCase):
    def test_static_initializers_must_fill_each_slot_in_order(self):
        start, base = 0x1000, 0x2000
        block = bytearray()
        for i in range(32):
            if i != 13:
                block += struct.pack("<BI", 0xBB, 0x3000 + i)
            block += struct.pack("<BIBi", 0xB8, base + 4 * i, 0xE8, 0x412CB0 - (start + len(block) + 10))
        pointers = research._speech_table(block, start, base)
        self.assertEqual(len(pointers), 32)
        self.assertEqual(pointers[12:15], [0x300C, 0x300C, 0x300E])
        duplicate_slot = block.copy()
        struct.pack_into("<I", duplicate_slot, 6, base + 4)
        for bad in (block[5:], block[:-1], block + b"x", duplicate_slot):
            with self.assertRaises(ValueError):
                research._speech_table(bad, start, base)

    def test_same_advice_after_reload_does_not_excuse_a_wrong_destination(self):
        actual = {"advice": {"port": "curacao", "text": speech.ADVICE},
                  "journal": True, "unchanged": True, "repeated": True}
        catalog = Catalog(Path(__file__).resolve().parents[2])
        lock = engine.contract([speech.conversation(actual)], catalog)

        def evaluate():
            checks = [speech.conversation(actual)]
            current = engine.contract(checks, catalog)
            return engine.evaluate("content", checks, current, lock)[0]["regression"]

        self.assertEqual(evaluate(), "UNCHANGED")
        actual["advice"]["port"] = "antigua"
        self.assertEqual(evaluate(), "REGRESSED")

    def test_choice_must_be_visible_actionable_and_open_the_requested_port_first(self):
        greeting = screen([speech.GREETING])
        choice = screen(buttons=[speech.CHOICE])
        chart = screen(["Chart"], [speech.TARGET])
        self.assertTrue(all(speech.visit(greeting, choice, chart).values()))
        for field in ("enabled", "inView"):
            choice["buttons"][0][field] = False
            self.assertFalse(speech.visit(greeting, choice, chart)["choice"])
            choice["buttons"][0][field] = True
        choice["buttons"][0]["text"] = speech.CHOICE.replace("your shore", "yer shore")
        greeting["labels"][0]["text"] = speech.CAPTAIN
        chart["buttons"].insert(0, screen(buttons=["Antigua\nYou are here."])["buttons"][0])
        self.assertFalse(any(speech.visit(greeting, choice, chart).values()))

    def test_both_visible_rows_and_stored_events_must_match(self):
        log = [{"day": 0, "text": "You set out."}, {"day": 0, "text": "You anchor at St John’s · Antigua."}]
        frame = screen(["Log", log[1]["text"], log[0]["text"]])
        self.assertTrue(speech.journal_matches(frame, log, log))
        self.assertFalse(speech.journal_matches(frame, log, [dict(log[0], day=1), log[1]]))
        frame["labels"][2]["text"] = "Ye set out."
        self.assertFalse(speech.journal_matches(frame, log, log))

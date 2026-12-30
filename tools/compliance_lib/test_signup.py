"""A present but hidden choice, stale description or wrong landing must fail the signup checks."""

import unittest

import signup


def frame(*labels, buttons=()):
    return {"labels": [{"text": value, "inView": True} for value in labels],
            "buttons": [{"text": value, "inView": True, "enabled": True} for value in buttons]}


class SignupTests(unittest.TestCase):
    def test_fresh_choices_and_effects_must_be_visible_and_enabled(self):
        frames = {
            "defaults": frame("Tortuga, 1690 · Gunnery · Able Seaman\nSloop", "A new career", buttons=[signup.WAR]),
            "Historical era": frame(buttons=["1600", "1620", "1640", "1660", "1680", "1690 — " + signup.WAR]),
            "Specialty": frame(buttons=["Gunnery", "Navigation", "Medicine", "Charm", "Cunning"]),
            "Difficulty": frame(buttons=[
                f"{rank}\nEnemy aim and reload ×{factor}. Boarding and shore pressure {step} points."
                for rank, factor, step in (("Landsman", "0.8", "-10"), ("Able Seaman", "1", "0"),
                                           ("Sea Dog", "1.16", "+8"), ("Terror", "1.32", "+16"))
            ]),
        }
        current = list(signup.first_visit(frames))
        self.assertEqual(current[0]["expected"], [1660, "Fencing", "Apprentice"])
        self.assertTrue(all(c["actual"] == c["design"] for c in current))
        frames["defaults"]["labels"][0]["text"] = "Tortuga, 1660 · Gunnery · Able Seaman\nSloop"
        frames["Historical era"]["buttons"][0]["enabled"] = False
        frames["Specialty"]["buttons"][-1]["inView"] = False
        terror = frames["Difficulty"]["buttons"][-1]
        terror["text"] = terror["text"].replace("+16", "+8")
        failed = [c for c in signup.first_visit(frames) if c["actual"] != c["design"]]
        self.assertEqual(len(failed), 4)
        self.assertFalse(failed[-1]["actual"]["Terror"])

    def test_papers_and_both_arrivals_are_required(self):
        ready = frame("Tortuga, 1660 · Charm · Landsman\nBrigantine · 46 hands, 20 guns, 1,500 pesos",
                      buttons=["Read embarkation papers", "Set sail"])
        port = frame("Tortuga  ·  1 March 1660", "Your purse 1,500 pesos · 46 hands · 10/70 t")
        paper = frame("Embarkation papers", "Tom Blackwood · Tortuga · 1 March 1660",
                      "England · +5 standing at departure.", "You sign on at a free port.",
                      "Brigantine · 46 hands · 20 guns · 10 tons of provisions",
                      "1,500 pesos in your purse including 500 for Landsman.",
                      "Charm · Landsman · Your last day at sea is 31 December 1692.")
        confirm = frame(buttons=["Confirm and begin the career"])
        frames = {"preview": dict(ready=ready, papers=paper, confirm=confirm, port=port),
                  "direct": dict(ready=ready, port=port)}
        self.assertTrue(all(signup.routes(frames, "Tortuga", "Landsman", 1500).values()))
        for screen, text, failures in (
            (paper, "Charm · Terror · Royal papers", {"profile"}),
            (ready, "Bridgetown · Barbados, 1660 · Charm · Terror\nSloop · 30 hands, 10 guns, 900 pesos",
             {"direct summary", "preview summary"}),
            (paper, "You sign on at a yard under your home flag.", {"allegiance"}),
            (port, "Bridgetown · Barbados  ·  1 March 1660", {"direct arrival", "preview arrival"}),
        ):
            with self.subTest(contradiction=text):
                screen["labels"].append({"text": text, "inView": True})
                results = signup.routes(frames, "Tortuga", "Landsman", 1500)
                screen["labels"].pop()
                self.assertEqual({key for key, ok in results.items() if not ok}, failures)
        self.assertTrue(all(signup.routes(frames, "Tortuga", "Landsman", 1500).values()))
        profile = paper["labels"][-1]
        profile["text"] = profile["text"].replace("1692", "1693")
        self.assertFalse(signup.routes(frames, "Tortuga", "Landsman", 1500)["profile"])
        profile["text"] = profile["text"].replace("1693", "1692")
        paper["labels"].append({"text": "900 pesos in your purse.", "inView": True})
        ready["buttons"][1]["enabled"] = False
        results = signup.routes(frames, "Tortuga", "Landsman", 1500)
        self.assertEqual({key for key, ok in results.items() if not ok}, {"direct summary", "purse"})
        paper["labels"].pop()
        ready["buttons"][1]["enabled"] = True
        paper["labels"][5]["text"] = "1,500 pesos in your purse."
        confirm["buttons"][0]["inView"] = False
        frames["direct"]["port"] = frame("Bridgetown · Barbados  ·  1 March 1660",
                                         "Your purse 1,500 pesos · 46 hands · 10/70 t")
        results = signup.routes(frames, "Tortuga", "Landsman", 1500)
        self.assertEqual({key for key, ok in results.items() if not ok}, {"direct arrival", "purse", "confirm"})

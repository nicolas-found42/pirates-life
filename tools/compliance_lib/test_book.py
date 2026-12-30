"""Controls for SYT-027. Synthetic articles exercise the readers without a private installation."""

import unittest
from pathlib import Path

import content
import engine
import research
from catalog import Catalog

ROOT = Path(__file__).resolve().parents[2]


class BookTests(unittest.TestCase):
    def test_link_lookup_checks_source_order_anchor_and_marked_key(self):
        headings = {1: "Story%", 2: "Port", 4: "Guide"}
        lines = ["%Story%", "%Port", "<L:guide>Map</L><L:STORY>.</L>", "%Guide"]

        def route(name, position, anchor, target):
            return research._book_route(lines, headings, name, 3, position, anchor, target)

        self.assertEqual("story%", route("Port", 2, ".", "Story%")["key"])
        self.assertEqual("guide", route("Port", 1, "Map", "Guide")["key"])
        for bad in [("Other", 2, ".", "Story%"), ("Port", 1, ".", "Story%"),
                    ("Port", 2, "!", "Story%"), ("Port", 2, ".", "Story")]:
            with self.subTest(bad=bad), self.assertRaises(ValueError):
                route(*bad)
        lines[2] = "<L:story>.</L>"
        with self.assertRaises(ValueError):
            route("Port", 2, ".", "Story%")

    def test_target_must_be_linked_and_readable(self):
        article = {"hasText": True, "resolves": True, "title": "Story"}
        port = dict(article, title="Campeche", links=[])
        articles = {"port:campeche": port, "bonus": article}

        def accessible():
            return next(content.book_link_checks(articles, {"line": 7, "title": "Story"}))["actual"]

        self.assertFalse(accessible())
        port["links"].append("bonus")
        self.assertTrue(accessible())
        article["resolves"] = False
        self.assertFalse(accessible())

    def test_removing_an_ordinary_link_is_a_regression_even_if_no_links_dangle(self):
        catalog = Catalog(ROOT)
        links = ["nation:spain", "good:logwood", "good:cloth", "term:divide-the-plunder"]
        pages = {
            key: {"id": key, "title": key, "links": [], "hasText": True, "resolves": True}
            for key in ["port:campeche", *links, "ship:barque", "sea:points"]
        }
        pages["port:campeche"]["links"] = links
        pages["ship:barque"]["links"] = ["sea:points"]

        def measure():
            rows = list(content.article_checks(ROOT, {"articles": list(pages.values())}))
            selected = [r for r in rows if r["id"].endswith(
                (".port-links-7", ".barque-sailing-link", ".broken-book-links"))]
            return selected, engine.contract(selected, catalog)

        baseline, lock = measure()
        self.assertEqual(3, len(baseline))
        self.assertTrue(all(row["actual"] == row["design"] for row in baseline))
        for page in ("port:campeche", "ship:barque"):
            for link in list(pages[page]["links"]):
                with self.subTest(link=link):
                    pages[page]["links"].remove(link)
                    rows, current = measure()
                    results = engine.evaluate("content", rows, current, lock)
                    failed = [r["id"] for r in results if r["regression"] == "REGRESSED"]
                    expected = "port-links-7" if page == "port:campeche" else "barque-sailing-link"
                    self.assertEqual(["SYT-027.content." + expected], failed)
                    pages[page]["links"].append(link)

    def test_sailing_guide_requires_a_real_heading_and_a_return(self):
        def frame(*labels):
            return {"labels": [{"text": s, "inView": True} for s in labels], "buttons": []}

        source = frame("Barque")
        source["buttons"].append({"text": "Points of sail\nGuide", "inView": True, "enabled": True})
        guide = frame("Points of sail", "through a beam reach")
        sloop = frame("Sloop")
        self.assertTrue(all(content.book_route([source, guide, sloop, guide]).values()))
        failed = content.book_route([source, source, sloop, sloop])
        self.assertFalse(failed["sailing_guide"])
        self.assertFalse(failed["back_to_guide"])
        source["buttons"][0]["enabled"] = False
        self.assertFalse(content.book_route([source, guide, sloop, guide])["sailing_link"])

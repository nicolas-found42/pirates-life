"""Independent controls for the inventory, comparison logic, reporting and ratchet."""

import json
import os
import sys
import tempfile
import unittest
from contextlib import redirect_stdout
from io import StringIO
from pathlib import Path
from unittest.mock import patch

import engine
import report
from catalog import Catalog, load

ROOT = Path(__file__).resolve().parents[2]


class ComplianceTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.catalog = Catalog(ROOT)
        cls.locks, cls.bindings = engine.locks_for(cls.catalog, ROOT)

    def setUp(self):
        self.case = {
            "id": "NAV-002.test.hold",
            "actual": 45,
            "expected": 40,
            "source": "independent hull table",
        }
        self.lock = engine.contract([self.case], self.catalog)

    def compare(self, obs):
        current = engine.contract([obs], self.catalog)
        return engine.evaluate("unit", [obs], current, self.lock)[0]

    def test_existing_divergence_and_regression_are_distinct(self):
        observed = self.compare(self.case)
        self.assertEqual(("DIFFERENT", "UNCHANGED"), (observed["parity"], observed["regression"]))
        self.assertEqual("REGRESSED", self.compare(dict(self.case, actual=50))["regression"])
        self.assertEqual("IMPROVED", self.compare(dict(self.case, actual=40))["regression"])
        self.lock["differences"].clear()
        self.assertEqual("REGRESSED", self.compare(self.case)["regression"])

    def test_reference_match_cannot_waive_a_current_correctness_failure(self):
        self.case.update(design=45)
        self.lock = engine.contract([self.case], self.catalog)
        x = self.compare(dict(self.case, actual=40))
        self.assertEqual(("MATCH", "VIOLATION", "REGRESSED"), (x["parity"], x["compliance"], x["regression"]))

    def test_unknown_original_is_not_a_match(self):
        self.case.update(design=45, expected=None)
        self.lock = engine.contract([self.case], self.catalog)
        self.assertEqual("UNKNOWN", self.compare(self.case)["parity"])

    def test_invalid_observations_and_weakened_rules_fail(self):
        for records in (
            [],
            [self.case] * 2,
            [dict(self.case, actual=None)],
            [dict(self.case, expected=None)],
            [dict(self.case, tolerance=-1)],
            [dict(self.case, actual=float("nan"))],
            [dict(self.case, id="XYZ-333.unknown")],
        ):
            with self.assertRaises(ValueError):
                engine.contract(records, self.catalog)
        with self.assertRaisesRegex(ValueError, "tolerance"):
            self.compare(dict(self.case, tolerance=10))
        with self.assertRaisesRegex(ValueError, "expectation"):
            self.compare(dict(self.case, expected=45))

    def test_boolean_and_numeric_results_cannot_be_confused(self):
        self.assertFalse(engine.matches(1, True))
        self.assertFalse(engine.matches({"launched": 1}, {"launched": True}))
        self.assertTrue(engine.matches(0.991, 1, 0.01))
        self.assertFalse(engine.matches(0.989, 1, 0.01))

    def test_missing_scenarios_are_visible_and_support_never_inflates_parity(self):
        self.case["actual"] = 40
        self.lock = engine.contract([self.case], self.catalog)
        case = self.compare(self.case)
        cases = dict.fromkeys([case["id"], "NAV-002.test.crew"], "unit")
        rows = list(report.aggregate(self.catalog, {"NAV-002", "COM-019"}, [case], cases))
        self.assertIn(rows[0]["regression"], ("NOT_RUN", "STALE"))
        self.assertEqual("PARTIAL", rows[1]["parity"])
        self.assertFalse(rows[1]["complete"])

    def test_no_exception_can_be_silently_added_to_the_lock(self):
        with tempfile.TemporaryDirectory() as tmp:
            old, new = Path(tmp) / "old", Path(tmp) / "new"
            engine.dump(old / "naval.json", self.lock)
            promoted = dict(self.lock, differences={})
            engine.dump(new / "naval.json", promoted)
            engine.compare_history(old, new, {"naval": promoted})
            with self.assertRaisesRegex(ValueError, "review changes"):
                engine.compare_history(new, old, {"naval": self.lock})
            engine.dump(new / "naval.json", dict(promoted, ids=[]))
            with self.assertRaisesRegex(ValueError, "removed"):
                engine.compare_history(old, new, {"naval": promoted})

    def test_unmeasured_records_must_retain_their_evidence_plan(self):
        with patch.object(self.catalog, "outstanding", {}):
            with self.assertRaisesRegex(ValueError, "evidence routes"):
                engine.locks_for(self.catalog, ROOT)

    def test_every_criterion_resolves_to_its_correct_issue(self):
        counts = {k: len(z["criteria"]) for k, z in self.catalog.issues.items()}
        self.assertEqual(440, sum(counts.values()))
        self.assertEqual({"WLD-101"}, self.catalog.select(issue=158))
        self.assertIn("NAV-002", self.catalog.select(area="naval"))
        self.assertEqual(769, len(self.catalog.paths))
        self.assertTrue(all(self.catalog.paths.values()))
        with self.assertRaises(ValueError):
            self.catalog.select("NAV-002", issue=158)

    def test_criterion_cannot_pass_on_a_filtered_subset(self):
        case = self.compare(self.case)
        data = report.summarize(
            ROOT, self.catalog, {"NAV-002"}, ["unit"], [case], {**self.bindings, case["id"]: "unit"}, []
        )
        issue = data["issues"]["200"]
        self.assertFalse(issue["readyForReview"])
        partial = [c for c in issue["outcomes"].values() if "NAV-002" in c["records"]]
        self.assertTrue(partial)
        self.assertTrue(all(c["status"] == "PARTIAL" for c in partial))
        self.assertTrue(any(len(c["records"]) > 1 for c in partial))

    def test_render_errors_survive_successful_capture_and_summary_truncation(self):
        from rendered import run

        script = (
            "import sys; print('Build succeeded.' * 20); "
            "print('ERROR: timeout waiting for fence', file=sys.stderr); "
            "print('captured 2, 4 frames per second')"
        )
        with tempfile.TemporaryDirectory() as tmp:
            with self.assertRaises(RuntimeError) as failure:
                run(ROOT, [sys.executable, "-u", "-c", script], Path(tmp) / "nearest.log")
        summary = report.compact(f"rendered — {failure.exception}")
        self.assertIn("nearest", summary)
        self.assertIn("timeout waiting for fence", summary)

    def test_render_groups_share_prepared_fixtures_and_fail_on_a_worker_error(self):
        import threading

        ready = threading.Event()
        overlap = threading.Barrier(2, timeout=5)

        def scene(name, concurrent=False):
            def capture(root, output, *args):
                self.assertTrue(ready.is_set())
                if concurrent:
                    overlap.wait()
                yield name
            return capture

        with (
            tempfile.TemporaryDirectory() as tmp,
            patch("subprocess.run"),
            patch("os.cpu_count", return_value=2),
            patch("content.simulation", side_effect=lambda *_: ready.set()) as setup,
            patch("rendered.observe", scene("helm")),
            patch("signup.visual", scene("signup", concurrent=True)),
            patch("market_news.visual", scene("market", concurrent=True)),
            patch("speech.visual", scene("speech")) as speech_capture,
            patch("content._menus", scene("menus")),
            patch("encounters.visual", scene("encounters")),
            patch("presentation.visual", scene("presentation")),
            patch("footage.collect", return_value={}) as collect,
            patch.object(engine, "contract", return_value={}),
        ):
            observations, _ = engine.measure("rendered", ROOT, Path(tmp), self.catalog)
            self.assertCountEqual(observations, ["helm", "signup", "market", "speech", "menus", "encounters", "presentation"])
            setup.assert_called_once()
            collect.assert_called_once()

            def fail(*args):
                yield from speech_capture(*args)
                raise RuntimeError("speech capture failed at exit")

            with patch("speech.visual", fail), self.assertRaisesRegex(RuntimeError, "failed at exit"):
                engine.measure("rendered", ROOT, Path(tmp), self.catalog)
            collect.assert_called_once()

    def test_every_rendered_check_has_current_frame_and_trace_links(self):
        from footage import SCENES, collect

        with tempfile.TemporaryDirectory() as tmp:
            folder = Path(tmp)
            output = folder / "results"
            for scene in SCENES:
                engine.dump(
                    folder / (scene + ".json"),
                    [dict(buttons=[], labels=[], controller=False, purse=None, dispatches=[])],
                )
                (folder / (scene + "-1.png")).write_bytes(b"frame")
            cases = [{"id": k} for k in self.locks["rendered"]["ids"]]
            media = collect(folder, output, cases)
            for case in cases:
                links = media[case["id"]]
                self.assertTrue(links[0].endswith(".json") and links[1].endswith(".png"))
                self.assertTrue(all((output / name).exists() for name in links))
            self.assertNotEqual(media["WLD-101.ui.farther.menu"], media["WLD-101.ui.clear.menu"])

    def test_report_escapes_observed_strings_and_keeps_run_history(self):
        with tempfile.TemporaryDirectory() as tmp:
            out = Path(tmp)
            bad = self.compare(dict(self.case, actual="</script><script>bad()</script>"))
            data = report.summarize(ROOT, self.catalog, {"NAV-002"}, ["unit"], [bad], {bad["id"]: "unit"}, [])
            self.assertEqual("FAILED", data["gate"])
            with patch.dict(os.environ, {"GITHUB_STEP_SUMMARY": ""}), redirect_stdout(StringIO()):
                report.save(data, out)
            self.assertNotIn(b"<script>bad()", (out / "index.html").read_bytes())
            self.assertEqual(1, len(load(out / "history.json")))
            self.assertEqual(data["checks"], json.loads((out / "results.json").read_text())["checks"])

    def test_report_rejects_duplicate_and_unknown_rows_and_separates_research(self):
        case = self.compare(self.case)
        with self.assertRaisesRegex(ValueError, "duplicate check result"):
            list(report.aggregate(self.catalog, {"NAV-002"}, [case, dict(case)], {case["id"]: "unit"}))
        with self.assertRaisesRegex(ValueError, "unknown check result"):
            report.summarize(ROOT, self.catalog, {"NAV-002"}, ["unit"], [case], {}, [])

        # Research records (Unverified) must stay excluded from gameplay delivery denominators.
        summary = report.summarize(
            ROOT,
            self.catalog,
            set(self.catalog.records),
            ["unit"],
            [case],
            {**self.bindings, case["id"]: "unit"},
            [],
        )
        self.assertEqual(summary["totals"]["primary"], 738)
        self.assertEqual(summary["totals"]["gameplay"]["total"], 733)
        self.assertEqual(summary["totals"]["research"]["total"], 5)
        self.assertEqual(summary["totals"]["automation"]["executed"], 1)
        md = report.markdown(summary)
        self.assertIn("Gameplay delivery scope (excluding research):", md)
        self.assertIn("Research scope (tracked separately):", md)
        self.assertIn("Automation:", md)

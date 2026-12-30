"""Inventory trials use real mappings. Approval and merge tests use isolated synthetic receipts."""

import copy
import hashlib
import json
import os
import tempfile
import unittest
from pathlib import Path
from unittest.mock import patch

import acceptance as matrix
import acceptance_live as live
import engine
from catalog import Catalog, digest, load

ROOT = Path(__file__).resolve().parents[2]


def proposal(row, positive, negative):
    """Only for these fixtures. No production GitHub or private evidence is used."""
    fields = lambda keys: {k: f"synthetic {k}" for k in keys}
    return dict(scope=row["scope"], disposition="research_resolved" if row["research"] else "verified_existing",
                original=fields(matrix.ORIGINAL), current=fields(matrix.CURRENT),
                conditions={k: fields(("method", "result")) for k in matrix.DIMENSIONS},
                controls={c:dict(positive=positive,negative=negative,restored=positive,
                                  fault="altered displayed value",expectedFailure=c,observedFailure=c)
                          for c in row["checks"] or [row["id"]]},
                trials=dict.fromkeys(row["trials"], positive),
                observations=dict.fromkeys(row["checks"], 5), commands=["run synthetic fixture"],
                artifacts=[positive,negative], date="2025-04-01",environment="synthetic test host")


class MatrixTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.catalog = Catalog(ROOT)
        cls.locks, cls.bindings = engine.locks_for(cls.catalog, ROOT)
        cls.data = load(cls.catalog.base / "acceptance.json")
        cls.rows = matrix.inventory(cls.catalog, cls.bindings)

    def setUp(self):
        self.manifest = copy.deepcopy(self.data)
        self.temp = tempfile.TemporaryDirectory()
        self.addCleanup(self.temp.cleanup)
        self.folder = Path(self.temp.name)
        self.control = self.store({"test":"control"})
        self.fault = self.store({"test":"fault"})

    def store(self, data):
        raw = json.dumps(data).encode()
        sha = hashlib.sha256(raw).hexdigest()
        (self.folder / sha).write_bytes(raw)
        return sha

    def validate(self):
        return matrix.inventory(self.catalog, self.bindings, self.manifest)

    def propose(self,key):
        record = proposal(self.rows[key],self.control,self.fault)
        self.manifest["proposals"][key] = record
        return record

    def test_full_join_and_pilot_claims(self):
        rows = self.validate()
        self.assertEqual(len(rows),440)
        self.assertEqual({x for r in rows.values() for x in r["primary"]+r["supporting"]},self.catalog.records.keys())
        self.assertEqual({x for r in rows.values() for x in r["registered"]},self.bindings.keys())
        for key,r in rows.items():
            self.assertEqual(r["requirement"], self.catalog.issues[str(r["issue"])]["criteria"][key.split(".")[1]])
        for n,count in [(158,32),(159,6),(165,6)]:
            cases = [r for r in rows.values() if r["issue"]==n]
            assigned = [k for r in cases for k in r["checks"]]
            self.assertEqual(len(assigned),count)
            self.assertEqual(set(assigned),set(k for r in cases for k in r["registered"]))
            self.assertFalse(any(r["prReady"] or r["closureEligible"] for r in cases))
        self.assertEqual(rows["159.1"]["checks"],[])
        self.assertIn("95",rows["165.5"]["plan"]["observed"])
        self.assertIn("WLD-107",rows["164.1"]["supporting"])
        self.assertTrue(all(r["requiredEvidence"] for r in rows.values()))

    def test_machine_pr_and_closure_use_same_pending_rows(self):
        self.manifest["blockers"]["165.5"] = dict(reason="wrong price", attempts="paired purchases",
                                      owner="#165",next="correct visible quote",revisit="after fix")
        rows = {"165.5":self.validate()["165.5"]}
        matrix.render(rows,self.folder,165)
        self.assertEqual(load(self.folder/"acceptance.json")["rows"], rows)
        for name in ("acceptance","pr","closure"):
            text=(self.folder/(name+".md")).read_text()
            self.assertIn("165.5",text)
            self.assertIn("wrong price",text)
            self.assertNotIn("[x]",text)

    def test_swaps_or_duplicate_owners_are_rejected(self):
        plans=self.manifest["plans"]
        a,b=plans["158.1"],plans["159.2"]
        a["checks"],b["checks"]=b["checks"],a["checks"]
        with self.assertRaisesRegex(ValueError,"unrelated"):
            self.validate()
        a["checks"],b["checks"]=b["checks"],a["checks"]
        a["checks"].append(plans["158.2"]["checks"][0])
        with self.assertRaisesRegex(ValueError,"repeated"):
            self.validate()
        bad=self.folder/"bad.json"
        bad.write_text('{"158.1":null,"158.1":null}')
        with self.assertRaisesRegex(ValueError,"duplicate"):
            load(bad)

    def test_missing_evidence_stale_scope_and_wrong_reasons(self):
        current=self.propose("158.1")
        self.assertEqual(self.validate()["158.1"]["support"],"proposed")
        for field,v,why in [("scope",self.rows["158.2"]["scope"],"scope"),
                            ("conditions",{},"applicability"),("trials",{},"trials"),
                            ("controls",{},"controls"),("observations",{},"asserted checks"),
                            ("disposition","bounded_inconclusive","unsupported disposition")]:
            with self.subTest(field=field), patch.dict(current,{field:v}), self.assertRaisesRegex(ValueError,why):
                self.validate()
        current["conditions"]["audio"]={"inapplicable":""}
        with self.assertRaisesRegex(ValueError,"inapplicable"):
            self.validate()
        current["conditions"]["audio"]={"inapplicable":"no audio claim on this screen"}
        self.validate()
        check=next(iter(current["controls"].values()))
        with patch.dict(check,negative=self.control),self.assertRaisesRegex(ValueError,"distinct negative"):
            self.validate()
        with patch.dict(check,observedFailure="unrelated timeout"),self.assertRaisesRegex(ValueError,"wrong failure"):
            self.validate()

    def test_research_requires_specific_permission_completed_trials_and_next_test(self):
        claim=self.propose("159.1")
        claim["disposition"]="bounded_inconclusive"
        self.assertFalse(self.validate()["159.1"]["prReady"])
        with patch.dict(claim["original"],nextTest="TBD"),self.assertRaisesRegex(ValueError,"nextTest"):
            self.validate()
        with patch.dict(claim,trials={}),self.assertRaisesRegex(ValueError,"trials"):
            self.validate()
        with patch.dict(claim,disposition="implemented"),self.assertRaisesRegex(ValueError,"unsupported disposition"):
            self.validate()
        self.propose("159.2")["disposition"]="bounded_inconclusive"
        with self.assertRaisesRegex(ValueError,"no bounded"):
            self.validate()

    def example(self):
        for key in self.rows:
            if key.startswith("158."):
                self.propose(key)
        self.case={k:v for k,v in self.validate().items() if v["issue"]==158}
        self.info=dict(head="ab"*20,tree="cd"*20,base="ef"*20,baseTree="12"*20,
                       merge="34"*20,pr=123,author="creator",reviewers=["independent"])
        checks=[dict(id=cid,suite=self.bindings[cid],actual=5,design=5,expected=None,
                     source="synthetic probe",parity="UNKNOWN",compliance="COMPLIANT",regression="UNCHANGED")
                for r in self.case.values() for cid in r["checks"]]
        self.suite_locks=copy.deepcopy(self.locks)
        for suite in ("actions","rendered"):
            raw=[{f:c[f] for f in engine.FIELDS if f in c} for c in checks if c["suite"]==suite]
            self.suite_locks[suite]=engine.contract(raw,self.catalog)
        self.run=dict(build=self.info["head"],gate="PASSED",errors=[],suites=["actions","rendered"],
                      contracts={s:self.suite_locks[s]["assertions"] for s in ("actions","rendered")},
                      checks=checks)
        verdicts={}
        for k,row in self.case.items():
            prop=row["proposal"]
            verdicts[k]=dict(claim=digest([k,prop]),result="supported",evidence=sorted(prop["artifacts"]),
                             controls={cid:digest(c) for cid,c in prop["controls"].items()})
        self.review=dict(version=1,issue=158,verifier="independent",method="isolated mutation and restoration",
                         at="2025-04-02T00:00:00Z",objections=[],outcomes=verdicts,locks=digest(self.suite_locks),
                         evidence=sorted([self.control,self.fault]),results=self.store(self.run),
                         **{k:self.info[k] for k in ("pr","head","tree","base","baseTree")})
        self.final=dict(review=digest(self.review),merge=self.info["merge"],tree=self.info["tree"],
                        at="2025-04-03T00:00:00Z",results=self.store(dict(self.run,build=self.info["merge"])))

    def verify(self,closing=False):
        engine.dump(self.folder/"review.json",self.review)
        if closing:
            engine.dump(self.folder/"merged.json",self.final)
        with patch.dict(os.environ,CI=""), patch.object(live,"_github",return_value=self.info):
            return live.reconcile(ROOT,self.case,self.folder,closing,self.suite_locks,catalog=self.catalog)

    def test_reuse_is_valid_but_review_and_closure_are_separate(self):
        self.example()
        self.assertTrue(all(not row["prReady"] for row in self.case.values()))
        passed=self.verify()
        self.assertTrue(all(row["prReady"] and not row["closureEligible"] for row in passed.values()))
        with patch.dict(self.final,results=self.review["results"]),self.assertRaisesRegex(ValueError,"stale"):
            self.verify(True)
        with patch.dict(self.final,review="bad"),self.assertRaisesRegex(ValueError,"final receipt"):
            self.verify(True)
        final=self.verify(True)
        self.assertTrue(all(r["closureEligible"] for r in final.values()))
        self.assertFalse(any(r["closureEligible"] for r in self.case.values()))
        matrix.render(final,self.folder,158)
        self.assertIn(self.info["merge"],(self.folder/"closure.md").read_text())

    def test_stale_review_different_tree_objection_and_unsupported_approval(self):
        self.example()
        for key,value,why in [("head",self.info["base"],"stale head"),("tree",self.info["head"],"stale tree"),
                              ("base",self.info["head"],"stale base"),("verifier","creator","self review"),
                              ("verifier","unrelated-bot","missing current independent review identity"),
                              ("locks","changed","changed suite"),("objections",["retry"],"objection")]:
            with self.subTest(key=key),patch.dict(self.review,{key:value}),self.assertRaisesRegex(ValueError,why):
                self.verify()
        with patch.dict(self.review["outcomes"]["158.1"],result="READY_FOR_REVIEW"),self.assertRaisesRegex(ValueError,"unsupported"):
            self.verify()
        with patch.dict(self.review["outcomes"]["158.2"],controls={}),self.assertRaisesRegex(ValueError,"independent challenge"):
            self.verify()
        with patch.dict(os.environ,CI="1"),self.assertRaisesRegex(ValueError,"unavailable to CI"):
            live.reconcile(ROOT,self.case,self.folder,False,self.suite_locks,catalog=self.catalog)
        with self.assertRaisesRegex(ValueError,"private external"):
            with patch.dict(os.environ,CI=""):
                live.reconcile(ROOT,self.case,ROOT,False,self.suite_locks,catalog=self.catalog)

    def test_wrong_or_incomplete_results_are_rejected_even_if_report_is_green(self):
        self.example()
        all_checks=self.run["checks"]
        for bad,why in [(dict(self.run,checks=all_checks[:-1]+all_checks[:1]),"repeated"),
                        (dict(self.run,suites=["actions"]),"suites"),
                        (dict(self.run,checks=[dict(all_checks[0],design=-100000,expected=-100000,tolerance=100005,parity="MATCH"),*all_checks[1:]]),"mismatched assertion contract"),
                        (dict(self.run,checks=[dict(all_checks[0],source="rewritten source"),*all_checks[1:]]),"mismatched assertion contract"),
                        (dict(self.run,gate="FAILED"),"failed"),
                        (dict(self.run,checks=[dict(all_checks[0],actual=6),*all_checks[1:]]),"contradicts"),
                        (dict(self.run,checks=[dict(all_checks[0],design=4),*all_checks[1:]]),"mismatched assertion contract")]:
            with self.subTest(why=why), patch.dict(self.review,results=self.store(bad)),self.assertRaisesRegex(ValueError,why):
                self.verify()
        (self.folder/self.control).write_bytes(b"incorrect scene")
        with self.assertRaisesRegex(ValueError,"artifact bytes"):
            self.verify()
        self.store({"test":"control"})
        # Full-report reconciliation (--all) with extra unrelated passing suites is accepted.
        extra_id = self.suite_locks["support"]["ids"][0]
        full_run = dict(
            self.run,
            suites=["actions", "rendered", "support"],
            checks=[
                *all_checks,
                dict(id=extra_id, suite="support", actual=1, design=1, expected=None,
                     source="unrelated suite", parity="UNKNOWN", compliance="COMPLIANT", regression="UNCHANGED"),
            ],
        )
        with patch.dict(self.review, results=self.store(full_run)):
            self.assertTrue(all(r["prReady"] for r in self.verify().values()))
        self.verify(True)

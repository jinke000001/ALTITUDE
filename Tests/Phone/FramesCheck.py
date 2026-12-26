#!/usr/bin/env python3
"""Artificial frame numbers only. No real camera test is performed here."""
import csv
import io
from pathlib import Path
import sys
import unittest

root = Path(__file__).resolve().parents[2]
sys.path.insert(0,str(root / "Tools" / "Phone"))
from frames import FIELDS, ObservationError, classify, summarize, template


def row(**kw):
    r=dict(course="lab",trial="1",turn="R",clip="fixture",camera_fps="240",playback_fps="30",hand="100",
           applied="123",applied_turn="R",body="128",body_turn="R",through="180")
    r.update(kw)
    return r


def stream(*rows):
    s=io.StringIO()
    w=csv.DictWriter(s,FIELDS,lineterminator="\n")
    w.writeheader()
    w.writerows(rows)
    s.seek(0)
    return s


class TestFrames(unittest.TestCase):
    def test_exact_boundary(self):
        s=classify(row())
        self.assertEqual(s["upper_ms"],100)
        self.assertEqual(s["result"],"within")
        self.assertEqual(classify(row(camera_fps="240000/1001"))["result"],"uncertain")
        self.assertEqual(classify(row(applied="124"))["result"],"uncertain")
        self.assertEqual(classify(row(applied="126"))["result"],"late")

    def test_body_and_direction(self):
        self.assertEqual(classify(row(body_turn="L"))["body"],"wrong_direction")
        self.assertEqual(classify(row(applied_turn="L"))["result"],"wrong_direction")
        self.assertEqual(classify(row(applied_turn="none",applied=""))["result"],"no_response")
        self.assertEqual(classify(row(body="",body_turn=""))["body"],"pending")

    def test_incomplete(self):
        s=io.StringIO()
        template(s)
        s.seek(0)
        for g in summarize(s).values():
            self.assertIsNone(g["observed_threshold"])
            self.assertEqual(g["pending"],40)
        for blank in ["hand","applied","clip","camera_fps","playback_fps","applied_turn"]:
            self.assertEqual(classify(row(**{blank:""}))["result"],"pending")

    def test_duplicate_or_impossible(self):
        for s in [stream(row(),row()),stream(row(),row(trial="2")),stream(row(hand="150")),
                  stream(row(camera_fps="0")),stream(row(through="110"))]:
            with self.assertRaises(ObservationError):
                summarize(s)

    def test_balanced(self):
        records=[]
        for i in range(40):
            side="LR"[i%2]
            records.append(row(clip=str(i),trial=str(i+1),turn=side,applied_turn=side,body_turn=side,
                               applied="123" if i<38 else "130"))
        report=summarize(stream(*records))
        self.assertTrue(report["lab"]["observed_threshold"])
        self.assertIsNone(report["rally"]["observed_threshold"])
        records[1]["turn"]="L"
        self.assertIsNone(summarize(stream(*records))["lab"]["observed_threshold"])


if __name__=="__main__":
    unittest.main(verbosity=2)

#!/usr/bin/env python3
"""Regression tests for parser, replay and time grouping. Only in-memory test rows."""
import csv
import io
import subprocess
import sys
import unittest
from pathlib import Path

root = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(root / "Tools" / "Phone"))
from analyze import HEADER, TraceError, analyze, quantiles


def row(n, at, **kwargs):
    fields = dict(index=n, connection=1, receive_ms=at, seq=n, sample_us=n*16667, raw=1, motion=1, echo_ms=8,
                  x=-1, y=0, z=0, steer=0, pitch=0, throttle=0, brake=0, action=0, screen=2, sport=0, flags=3, sensitivity=1)
    fields.update(kwargs)
    return fields


def trace(*rows):
    stream = io.StringIO()
    w = csv.DictWriter(stream, fieldnames=HEADER, lineterminator="\n")
    w.writeheader()
    w.writerows(rows)
    stream.seek(0)
    return stream


class Metrics(unittest.TestCase):
    def test_vehicle_intent(self):
        for sport in (0, 3):
            for flags in (1, 3):
                valid=row(1, 16, screen=0, sport=sport, flags=flags, motion=0, x=0, action=12)
                analyze(trace(valid))
                for invalid in (dict(sport=4),dict(flags=5),dict(screen=2),dict(motion=1),dict(raw=0),
                                dict(sample_us=0),dict(x=.2),dict(brake=1),dict(action=13)):
                    with self.assertRaises(TraceError):
                        analyze(trace({**valid, **invalid}))

    def test_rank(self):
        self.assertEqual(quantiles(range(100, 0, -1)), dict(n=100, p50=50, p95=95, p99=99, max=100))
        self.assertIsNone(quantiles([]))

    def test_raw_only(self):
        s = trace(row(1, 1), row(2, 6, raw=0, sample_us=16667, throttle=1),
                  row(3, 19, throttle=1), row(4, 119), row(5, 219.001))
        a = analyze(s, "simulation")["captures"][0]
        self.assertEqual(a["reception_ms"]["n"], 3)
        self.assertEqual(a["reception_ms"]["p50"], 100)
        self.assertEqual(a["distinct_samples"], 4)
        self.assertEqual(a["throttle_transitions"], [1, 1])
        self.assertEqual(len(a["gaps_over_100_ms"]), 1)
        self.assertEqual(a["gaps_over_100_ms"][0]["index"], 5)

    def test_multiple_captures(self):
        s = trace(row(1, 1), row(2, 23), row(1, 34, motion=0), row(2, 48, motion=0))
        groups = analyze(s)["captures"]
        self.assertEqual([g["channel"] for g in groups], ["motion","touch"])
        self.assertEqual([g["observed_ms"] for g in groups], [22,14])
        s.seek(0)
        selected = analyze(s, begin=40, capture=2)["captures"][0]
        self.assertEqual(selected["rows"], 1)
        self.assertEqual(selected["missing_trace_rows"], 0)
        self.assertIsNone(selected["reception_ms"])

    def test_reconnect_and_lock(self):
        s = trace(row(1, 1), row(2, 333, connection=2, seq=1, sample_us=1, flags=5),
                  row(3, 350, connection=2, seq=2, flags=5, throttle=1))
        a = analyze(s)["captures"][0]
        self.assertEqual(a["connection_changes"], 1)
        self.assertEqual(a["lost_lock_entries"], 1)
        self.assertEqual(a["control_rows_while_locked"], 1)
        self.assertEqual(a["sample_ms"]["n"], 1)
        self.assertIsNone(a["gaps_over_100_ms"][0]["sample_gap_ms"])

    def test_steady_window(self):
        s = trace(row(1, 1000, flags=1),row(2, 3100, action=8),row(3, 3117, steer=-.017, pitch=.005))
        a = analyze(s)["captures"][0]
        self.assertEqual(a["first_center_in_window_ms"], 3100)
        self.assertEqual(a["first_center_since_first_sample_ms"], 2100)
        self.assertFalse(a["first_sample_already_centered"])
        self.assertEqual(a["peak_abs_steer"], .017)
        self.assertEqual(a["peak_abs_pitch"], .005)
        s.seek(0)
        a = analyze(s,end=1500)["captures"][0]
        self.assertIsNone(a["peak_abs_steer"])
        self.assertIsNone(a["first_center_in_window_ms"])

    def test_recenter_in_truncated_capture(self):
        s = trace(row(1, 105), row(2, 555), row(3, 570, sport=5, flags=1), row(4, 771, sport=5, action=8))
        a = analyze(s, begin=200)["captures"][0]
        self.assertTrue(a["first_sample_already_centered"])
        self.assertEqual(a["first_center_in_window_ms"], 771)
        self.assertEqual(a["first_center_since_first_sample_ms"], 216)
        self.assertEqual(a["sport_changes"], 1)
        self.assertEqual(a["sport_ids"], [0,5])
        s.seek(0)
        a = analyze(s, end=550)["captures"][0]
        self.assertTrue(a["first_sample_already_centered"])
        self.assertIsNone(a["first_center_since_first_sample_ms"])
        self.assertIsNone(a["first_center_in_window_ms"])
        s.seek(0)
        a = analyze(s, begin=771)["captures"][0]
        self.assertFalse(a["first_sample_already_centered"])
        self.assertEqual(a["first_center_since_first_sample_ms"], 0)

    def test_capture_holes(self):
        a = analyze(trace(row(3, 45), row(8, 85, seq=9)))["captures"][0]
        self.assertEqual(a["missing_trace_rows"], 6)
        self.assertEqual(a["absent_sequence_numbers"], 5)

    def test_sequence_holes_during_state_changes(self):
        s=trace(row(1, 4),row(2, 11, seq=4, screen=0, sport=1),row(3, 28, seq=6, screen=0, sport=1))
        a=analyze(s)["captures"][0]
        self.assertEqual(a["absent_sequence_numbers"], 3)
        self.assertEqual(a["absent_during_state_change"], 2)
        self.assertEqual([g["skipped"] for g in a["sequence_gaps"]],[2,1])

    def test_invalid_data_omits_content(self):
        for bad in [trace(), io.StringIO("invalid text"), trace(row(1, 1), row(2, 2, seq=1)),
                    trace(row(1, 1, x=float("nan"))), trace(row(1, 1, x="do-not-print")),
                    trace(row(1, 1, z=9)), trace(row(1, 10),row(2, 8))]:
            with self.assertRaises(TraceError) as error:
                analyze(bad)
            self.assertNotIn("do-not-print", str(error.exception))

    def test_replay_detects_wrong_axis(self):
        replay = root / ".work" / "Phone" / "replay"
        source = trace(row(1, 0, action=8), row(2, 20, steer=.4))
        result = subprocess.run([str(replay)],input=source.getvalue(),capture_output=True,text=True)
        self.assertEqual(result.returncode, 2)
        self.assertIn("projected turn or pitch differs", result.stdout)


if __name__=="__main__":
    unittest.main(verbosity=2)

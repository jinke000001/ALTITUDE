#!/usr/bin/env python3
"""Read a PhoneLink log. Reports receiver timing only, with no automatic device verdict."""
import argparse
import csv
import json
import math
from collections import Counter
from pathlib import Path

HEADER = "index,connection,receive_ms,seq,sample_us,raw,motion,echo_ms,x,y,z,steer,pitch,throttle,brake,action,screen,sport,flags,sensitivity".split(",")
INTS = "index connection seq sample_us raw motion throttle brake action screen sport flags".split()
SOURCES = ("unknown", "simulation", "iphone", "browser")


class TraceError(Exception):
    pass


def quantiles(values):
    """Nearest rank in milliseconds, no interpolation."""
    if not values:
        return None
    ordered = sorted(values)
    def at(p):
        return round(ordered[math.ceil(len(ordered) * p) - 1], 4)
    return dict(n=len(ordered), p50=at(.50), p95=at(.95), p99=at(.99), max=at(1))


def records(stream):
    rows = csv.reader(stream)
    if next(rows, []) != HEADER:
        raise TraceError("表头与 PhoneLink.TraceHeader 不一致")
    for line, raw in enumerate(rows, 2):
        fail = TraceError(f"第 {line} 行字段不完整或超出取值范围")
        if len(raw) != len(HEADER):
            raise fail
        try:
            r = {k: float(v) for k, v in zip(HEADER, raw)}
        except ValueError:
            raise fail from None
        if not all(math.isfinite(v) for v in r.values()):
            raise fail
        for k in INTS:
            if r[k] != int(r[k]) or abs(r[k]) > 2**53 - 1:
                raise fail
            r[k] = int(r[k])
        if (min(r["index"], r["connection"], r["seq"]) < 1
                or r["sample_us"] < 0 or r["receive_ms"] < 0 or r["echo_ms"] < -1
                or any(r[k] not in [0, 1] for k in ("raw", "motion", "throttle", "brake"))
                or any(abs(r[k]) > 1.01 for k in ("x", "y", "z"))
                or any(abs(r[k]) > 1 for k in ("steer", "pitch"))
                or not 0 <= r["screen"] <= 5 or not 0 <= r["sport"] <= 6
                or r["flags"] not in (1, 3, 5) or not (0 <= r["action"] <= 9 or
                    (r["action"] == 11 and r["screen"] == 0 and r["sport"] < 5 and r["flags"] == 1 and
                     all(r[k] == 0 for k in ("steer","pitch","throttle","brake"))) or
                    (r["action"] == 12 and r["screen"] == 0 and r["sport"] in (0, 3) and
                     r["flags"] in (1, 3) and r["raw"] == 1 and r["sample_us"] > 0 and
                     all(r[k] == 0 for k in ("motion","x","y","z","steer","pitch","throttle","brake"))))
                or not .6 <= r["sensitivity"] <= 1.401):
            raise fail
        yield line, r


class Stats:
    def __init__(self, number, first):
        self.first = first
        self.number = number
        self.prev = self.raw = None
        self.n = self.samples = self.holes = self.seq_holes = self.joins = 0
        self.lock_entries = self.switches = self.unexpected = 0
        self.seq_gaps = []
        self.gas = [0, 0]
        self.brake = [0, 0]
        self.edges = Counter()
        self.center_at = None
        self.sports = set()
        self.peak_steer = self.peak_pitch = None
        self.rx, self.sensor, self.echo, self.gaps = [], [], [], []

    def add(self, r):
        prev = self.prev
        self.sports.add(r["sport"])
        self.n += 1
        if prev:
            self.holes += r["index"] - prev["index"] - 1
            if prev["connection"] != r["connection"]:
                self.joins += 1
            else:
                skipped = r["seq"] - prev["seq"] - 1
                if skipped:
                    self.seq_holes += skipped
                    self.seq_gaps.append(dict(previous_index=prev["index"],index=r["index"],
                        skipped=skipped,previous_screen=prev["screen"],screen=r["screen"],
                        previous_sport=prev["sport"],sport=r["sport"],previous_action=prev["action"],
                        state_changed=prev["screen"] != r["screen"] or prev["sport"] != r["sport"]))
            if prev["sport"] != r["sport"]:
                self.switches += 1
            for key, counts in (("throttle", self.gas), ("brake", self.brake)):
                if prev[key] != r[key]:
                    counts[0 if r[key] else 1] += 1
        if r["flags"] & 4 and (not prev or not prev["flags"] & 4):
            self.lock_entries += 1
        if r["flags"] != 3 and any(r[k] for k in ("steer", "pitch", "throttle", "brake")):
            self.unexpected += 1
        if r["action"]:
            self.edges[str(r["action"])] += 1
        if r["action"] == 8 and self.center_at is None:
            self.center_at = r["receive_ms"]
        self.prev = r
        if not r["raw"]:
            return
        if r["flags"] == 3:
            self.peak_steer = max(self.peak_steer or 0, abs(r["steer"]))
            self.peak_pitch = max(self.peak_pitch or 0, abs(r["pitch"]))
        if r["echo_ms"] >= 0:
            # This is the most recent heartbeat observation available at the
            # sample, so the same echo can occur on multiple successive rows.
            self.echo.append(r["echo_ms"])
        if self.raw:
            old = self.raw
            d = r["receive_ms"] - old["receive_ms"]
            self.rx.append(d)
            sensor = None
            if r["connection"] == old["connection"]:
                sensor = (r["sample_us"] - old["sample_us"]) / 1000
                self.sensor.append(sensor)
            if d > 100:
                self.gaps.append(dict(previous_index=old["index"], index=r["index"],
                      receive_ms=round(r["receive_ms"], 4), gap_ms=round(d, 4),
                      sample_gap_ms=sensor, screen=r["screen"], sport=r["sport"],
                      reconnect=r["connection"] != old["connection"]))
        self.raw = r
        self.samples += 1

    def output(self):
        # Action 8 on the first row means the calibration itself was observed.
        # A calibrated first row without that action cannot date the original center.
        centered_before = self.first["flags"] == 3 and self.first["action"] != 8
        offset = self.center_at - self.first["receive_ms"] if self.center_at is not None else None
        return dict(capture=self.number, channel="motion" if self.first["motion"] else "touch",
                    observed_ms=round(self.prev["receive_ms"] - self.first["receive_ms"], 4),
                    first_index=self.first["index"], last_index=self.prev["index"],
                    first_received_ms=round(self.first["receive_ms"],4),
                    first_sample_already_centered=centered_before,
                    # Backwards-compatible timestamp: first observed action in
                    # the window, measured from the start of the capture.
                    first_center_in_window_ms=round(self.center_at, 4) if self.center_at is not None else None,
                    first_center_since_first_sample_ms=round(offset, 4) if offset is not None else None,
                    peak_abs_steer=self.peak_steer, peak_abs_pitch=self.peak_pitch,
                    rows=self.n, distinct_samples=self.samples, missing_trace_rows=self.holes,
                    absent_sequence_numbers=self.seq_holes, sequence_gaps=self.seq_gaps,
                    absent_during_state_change=sum(i["skipped"] for i in self.seq_gaps if i["state_changed"]),
                    connection_changes=self.joins,
                    lost_lock_entries=self.lock_entries, sport_changes=self.switches,
                    sport_ids=sorted(self.sports),
                    control_rows_while_locked=self.unexpected, actions=dict(self.edges),
                    throttle_transitions=self.gas, brake_transitions=self.brake,
                    reception_ms=quantiles(self.rx), sample_ms=quantiles(self.sensor),
                    last_echo_ms=quantiles(self.echo), gaps_over_100_ms=self.gaps)


def analyze(stream, source="unknown", begin=0., end=math.inf, capture=None, allow_switch=False):
    if not (0 <= begin < end and source in SOURCES):
        raise TraceError("无效来源或时间范围")
    groups = []
    n, prev, current = 0, None, None
    segment=1
    mode_edges=[]
    for line, r in records(stream):
        changed=prev is not None and r['index']!=1 and r["motion"]!=prev["motion"]
        if prev is None or r["index"] == 1:
            n += 1
            segment = 1
            current = None
        elif (r["index"] <= prev["index"] or r["receive_ms"] < prev["receive_ms"]
                or (changed and not allow_switch) or r["connection"] < prev["connection"]
                or r["connection"] == prev["connection"] and
                   (r["seq"] <= prev["seq"] or not changed and r["sample_us"] < prev["sample_us"])):
            raise TraceError(f"第 {line} 行的采样序号、时刻或来源不连续")
        if changed:
            if (r["flags"]==3 or any(r[k] for k in ("steer","pitch","throttle","brake")) or
                r["index"]!=prev["index"]+1 or r["connection"]!=prev["connection"] or r["screen"] in (1,2)):
                raise TraceError(f"第 {line} 行无法确认同连接内的中立切换")
            segment+=1
            current=None
            if begin<=r["receive_ms"]<=end and (capture is None or n==capture):
                mode_edges.append(dict(capture=n,index=r["index"],connection=r["connection"],
                                       motion=r["motion"],receive_ms=r["receive_ms"],
                                       previous_index=prev["index"],previous_motion=prev["motion"],
                                       rx_gap_ms=r["receive_ms"]-prev["receive_ms"],
                                       skipped_seq=r["seq"]-prev["seq"]-1,
                                       previous_lost=bool(prev["flags"]&4),lost=bool(r["flags"]&4)))
        prev = r
        if not begin <= r["receive_ms"] <= end or capture is not None and n != capture:
            continue
        if current is None:
            current = Stats(n, r)
            current.segment=segment
            if begin == 0 and segment==1:
                current.holes += r["index"] - 1
            groups.append(current)
        current.add(r)
    if not groups:
        raise TraceError("选定范围内没有完整样本")
    return dict(source=source, source_declared_by_operator=True,
                interpretation="Recorded packets only. Last-echo includes scheduling. No hand-to-display or real-device verdict.",
                captures=[dict(g.output(),input_segment=g.segment) for g in groups],
                input_mode_changes=mode_edges,
                input_switch_gaps_over_100_ms=[edge for edge in mode_edges if edge["rx_gap_ms"]>100],
                absent_during_input_switches=sum(edge["skipped_seq"] for edge in mode_edges))


def text_report(summary):
    print("输入来源由测试者指定，当前为", summary["source"])
    print("只统计 Mac 收到的有效样本。网络回声含调度等待，无法判断手到画面延迟。")
    if summary["input_mode_changes"]:
        print("同连接内输入方式切换",len(summary["input_mode_changes"]),"次。段内独立计算传感器间隔。")
        print("切换边界的 Mac 接收间隔超过 100 ms 共",len(summary["input_switch_gaps_over_100_ms"]),
              "次，缺序",summary["absent_during_input_switches"],"个。")
        for edge in summary["input_mode_changes"]:
            if edge["rx_gap_ms"]>100 or edge["skipped_seq"] or edge["lost"] or edge["previous_lost"]:
                print(f"  采集 {edge['capture']} 行 {edge['index']} 切换接收间隔 {edge['rx_gap_ms']:.3f} ms，"
                      f"缺序 {edge['skipped_seq']}，锁定 {edge['previous_lost']} → {edge['lost']}")
    for g in summary["captures"]:
        channel = "体感" if g["channel"] == "motion" else "触控"
        print(f"采集 {g['capture']} 第 {g['input_segment']} 段 · {channel} · {g['observed_ms']/1000:.3f} 秒 · "
              f"{g['rows']} 行 · {g['distinct_samples']} 次不同采样")
        if g["first_sample_already_centered"]:
            print("  本段首帧已回正，无法据此确定此前的回正时刻。")
        if g["first_center_in_window_ms"] is not None:
            action = "再次回正" if g["first_sample_already_centered"] else "回正"
            print(f"  本段首次记录到{action}动作，距首帧 {g['first_center_since_first_sample_ms']/1000:.3f} 秒，"
                  f"距该次采集起点 {g['first_center_in_window_ms']/1000:.3f} 秒。")
        if g["peak_abs_steer"] is not None:
            print(f"  已回正样本的峰值，转向 {g['peak_abs_steer']:.2%}  俯仰 {g['peak_abs_pitch']:.2%}")
        for key, label in (("reception_ms", "Mac 接收间隔"), ("sample_ms", "同连接发送端采样间隔"), ("last_echo_ms", "每次采样对应的最近回声耗时")):
            s = g[key]
            if not s:
                print(f"  {label} 暂无数据")
            else:
                print(f"  {label} P50 {s['p50']:.3f}  P95 {s['p95']:.3f}  P99 {s['p99']:.3f}  最大 {s['max']:.3f} ms")
        print(f"  缺失日志行 {g['missing_trace_rows']}  接收序号缺口 {g['absent_sequence_numbers']}  "
              f"连接变更 {g['connection_changes']}  失联锁定 {g['lost_lock_entries']}  项目变更 {g['sport_changes']}  "
              f"项目编号 {g['sport_ids']}")
        if g["absent_sequence_numbers"]:
            print(f"  其中 {g['absent_during_state_change']} 个缺号出现在状态切换两边，详情见 --json。")
        print(f"  右键按下/松开 {g['throttle_transitions']}  左键按下/松开 {g['brake_transitions']}  "
              f"锁定期间非零输入 {g['control_rows_while_locked']}  超过 100 ms 的接收间断 {len(g['gaps_over_100_ms'])}")
        for gap in g["gaps_over_100_ms"]:
            send = gap["sample_gap_ms"]
            detail = "跨重连" if send is None else f"发送端采样间隔 {send:.3f} ms"
            print(f"    第 {gap['previous_index']} 至 {gap['index']} 个记录间隔 {gap['gap_ms']:.3f} ms，"
                  f"{detail}，状态 {gap['screen']}，项目 {gap['sport']}")
    print("计数只覆盖日志首尾间的变化。末尾断流或未重连需结合游戏事件判断。")


def main():
    ap = argparse.ArgumentParser(description="汇总 phone.csv，保留全部超过 100 ms 的接收间隔。")
    ap.add_argument("file", type=Path)
    ap.add_argument("--source", choices=SOURCES, default="unknown")
    ap.add_argument("--from-ms", type=float, default=0.)
    ap.add_argument("--to-ms", type=float, default=math.inf)
    ap.add_argument("--capture", type=int)
    ap.add_argument("--json", action="store_true")
    ap.add_argument("--allow-switch",action="store_true",help="仅用于支持原生加密触控与体感切换的新版手柄")
    args = ap.parse_args()
    try:
        if "synthetic" in str(args.file).lower() and args.source == "iphone":
            raise TraceError("模拟文件不得标为真机数据")
        with args.file.open("r", newline="", encoding="utf-8-sig") as f:
            summary = analyze(f, args.source, args.from_ms, args.to_ms, args.capture,args.allow_switch)
    except TraceError as e:
        ap.error(str(e))
    except (OSError, UnicodeError, csv.Error):
        ap.error("无法读取指定 CSV")
    if args.json:
        print(json.dumps(summary, ensure_ascii=False, indent=2, allow_nan=False))
    else:
        text_report(summary)


if __name__ == "__main__":
    main()

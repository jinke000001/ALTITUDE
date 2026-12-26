#!/usr/bin/env python3
"""Conservative hand-to-display intervals from manual same-camera observations.
No images or video are opened. Requires original sequential capture frames.
"""
import argparse
import csv
from collections import Counter
from fractions import Fraction
import json
from pathlib import Path
import sys

FIELDS = "course,trial,turn,clip,camera_fps,playback_fps,hand,applied,applied_turn,body,body_turn,through".split(",")
COURSES = ("lab", "rally")


class ObservationError(Exception):
    pass


def template(out):
    w = csv.DictWriter(out, FIELDS, lineterminator="\n")
    w.writeheader()
    for course in COURSES:
        for n in range(1, 41):
            w.writerow(dict(course=course, trial=n, turn="LR"[(n-1) % 2]))


def number(text):
    if not text:
        return None
    if not text.isdecimal() or len(text)>10:
        raise ObservationError("帧号必须为非负整数")
    return int(text)


def rate(text):
    if not text:
        return None
    try:
        if len(text)>24:
            raise ValueError()
        value = Fraction(text)
        if value<=0:
            raise ValueError()
        return value
    except (ValueError,ZeroDivisionError):
        raise ObservationError("帧率应为正数或精确分数") from None


def classify(r):
    # First visible hand motion and first visible applied signal each have one
    # frame of uncertainty. This is not an end-to-end bound on camera skew.
    side = r["turn"]
    h,a,b,end = [number(r[k]) for k in ("hand","applied","body","through")]
    app_side, body_side = r["applied_turn"],r["body_turn"]
    fps = rate(r["camera_fps"])
    playback = rate(r["playback_fps"])
    out=dict(result="pending", body="pending", lower_ms=None, upper_ms=None,
             body_after_hand_ms=None, camera_fps=str(fps) if fps else None,
             playback_fps=str(playback) if playback else None)
    if any(s not in ("","L","R","none") for s in (app_side,body_side)):
        raise ObservationError("反馈方向应填 L、R 或 none")
    if (app_side=="none" and a is not None) or (body_side=="none" and b is not None):
        raise ObservationError("已填响应帧时不能同时填无响应")
    if h is None or h<1 or not r["clip"] or fps is None or playback is None:
        return out
    if any(n is not None and n<h for n in (a,b,end)):
        raise ObservationError("响应或观察终点早于首次转向")
    if end is not None and any(n is not None and n>end for n in (a,b)):
        raise ObservationError("响应晚于观察终点")
    dt = Fraction(1000,1) / fps
    if app_side == "none":
        if end is not None and (end-h)*dt>100:
            out["result"]="no_response"
    elif app_side and a is not None:
        lo=max(0,(a-h-1)*dt)
        hi=(a-h+1)*dt
        out.update(lower_ms=round(float(lo),5),upper_ms=round(float(hi),5))
        if app_side!=side:
            out["result"]="wrong_direction"
        elif hi<=100:
            out["result"]="within"
        elif lo>100:
            out["result"]="late"
        else:
            out["result"]="uncertain"
    if body_side=="none" and end is not None:
        out["body"]="unseen"
    elif body_side in ("L","R") and b is not None:
        out.update(body="matched" if body_side==side else "wrong_direction",
                   body_after_hand_ms=round(float((b-h)*dt),5))
    return out


def summarize(stream):
    reader = csv.DictReader(stream)
    if reader.fieldnames!=FIELDS:
        raise ObservationError("请先用 --template 生成空表")
    samples={key:{} for key in COURSES}
    seen=set()
    rates={}
    for n,r in enumerate(reader,2):
        if None in r or None in r.values():
            raise ObservationError(f"第 {n} 行缺列或多列")
        r = {k:v.strip() for k,v in r.items()}
        course=r["course"]
        trial=number(r["trial"])
        if course not in COURSES or not trial or trial>40 or r["turn"] not in ("L","R"):
            raise ObservationError(f"第 {n} 行场次、次数或方向有误")
        if trial in samples[course]:
            raise ObservationError(f"第 {n} 行与已记录试次重复")
        try:
            rec=classify(r)
        except ObservationError as e:
            raise ObservationError(f"第 {n} 行，{e}") from None
        if r["clip"] and r["hand"]:
            key=(r["clip"],number(r["hand"]))
            if key in seen:
                raise ObservationError(f"第 {n} 行重复使用同一画面的动作")
            seen.add(key)
            if r["camera_fps"] and r["playback_fps"]:
                pair=(rate(r["camera_fps"]),rate(r["playback_fps"]))
                if rates.setdefault(r["clip"],pair)!=pair:
                    raise ObservationError(f"第 {n} 行同一素材帧率有冲突")
        samples[course][trial]=dict(trial=trial,turn=r["turn"],**rec)
    result={}
    for course,obs in samples.items():
        rows=[obs[i] for i in sorted(obs)]
        dirs=Counter(r["turn"] for r in rows)
        groups=Counter(r["result"] for r in rows)
        bodies=Counter(r["body"] for r in rows)
        pending=40-len(rows)+groups["uncertain"]+groups["pending"]
        complete=len(rows)==40 and dirs["L"]==dirs["R"]==20 and pending==0
        result[course]=dict(planned_slots=len(rows), directions=dict(dirs),within=groups["within"],
                        outside=groups["late"]+groups["no_response"]+groups["wrong_direction"],
                        pending=pending, body_confirmed=bodies["matched"],
                        observed_threshold=groups["within"]>=38 if complete else None,
                        rows=rows)
    return result


def main():
    ap=argparse.ArgumentParser(description="汇总同框摄影的手到画面反馈。请使用原始逐帧序列。")
    ap.add_argument("file",nargs="?",type=Path)
    ap.add_argument("--template",action="store_true")
    ap.add_argument("--source",choices=("simulation","camera","unknown"),default="unknown")
    ap.add_argument("--json",action="store_true")
    args=ap.parse_args()
    if args.template:
        template(sys.stdout)
        return
    if not args.file:
        ap.error("缺少记录文件")
    try:
        with args.file.open(encoding="utf-8-sig",newline="") as f:
            report=summarize(f)
    except ObservationError as e:
        ap.error(str(e))
    except (OSError,UnicodeError,csv.Error):
        ap.error("无法读取记录文件")
    if args.json:
        print(json.dumps(dict(source=args.source, courses=report),indent=2,allow_nan=False))
        return
    print("依据人工标记的同框摄影帧号，来源由测试者声明为",args.source)
    print("仅适用于拍摄帧逐帧保留的素材。按拍摄帧率精确换算，播放帧率只供核对。")
    for key, title in (("lab","简易场"),("rally","回声公路")):
        c=report[key]
        print(f"{title} · 100 ms 内 {c['within']}/40 · 超时或方向错误 {c['outside']} · "
              f"待核 {c['pending']} · 已核对车身同向响应 {c['body_confirmed']}/40")
        if c["observed_threshold"] is None:
            print("  本组证据不完整，请核对左、右各 20 次，逐项复核跨过阈值的帧。")
        for item in c["rows"]:
            if item["result"] not in ("within","pending") or item["body"] in ("unseen","wrong_direction"):
                print(f"  试次 {item['trial']} 方向 {item['turn']} 反馈 {item['result']} 车身 {item['body']}")
    print("帧号误差按两帧观测的相对差 ±1 帧估计。仍需人工核实录制方式、方向、构建和画质相同。")


if __name__=="__main__":
    main()

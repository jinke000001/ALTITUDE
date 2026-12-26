#!/usr/bin/env python3
"""Offline source consistency and simulation. No app launch, pairing or signing."""
import argparse
import ast
import hashlib
import plistlib
import re
import subprocess
import sys
import tempfile
from pathlib import Path


def require(ok, message):
    if not ok:
        raise ValueError(message)


def plist(app):
    with app.open("rb") as f:
        return plistlib.load(f)


def check_menu(root):
    game = root / "Assets/Altitude"
    mapping = (game / "Core/Trailhead.cs").read_text()
    bridge = (game / "Phone/PhoneLink.cs").read_text()
    core = (game / "Core/AltitudeGame.cs").read_text()
    ios = (root / "Tools/Phone/iOS/AltitudePad/PadViews.swift").read_text()
    web = (root / "Tools/Phone/Web/Controller.html").read_text()
    def table(name):
        values = re.search(r"\b" + name + r"\s*=\s*{([^{}]+)}", mapping)
        require(values, "missing Mac table " + name)
        return [v.strip().strip('"') for v in values[1].split(",")]
    ids = {k: int(v) for k, v in re.findall(r"\b(\w+)\s*=\s*(\d+)", re.search(r"const int\s+([^;]+);", mapping)[1])}
    routes = [ids[k] for k in table("Routes")]
    route_names, sports = table("Names"), table("Events")
    buttons = re.findall(r'SportLabel\("([^"]+)","([^"]+)","([^"]+)","([^"]+)"', ios)
    labels = ast.literal_eval(re.search(r"const sports\s*=\s*(\[[^;]+\]);", web)[1])
    require(len(route_names) == len(sports) == len(buttons) == len(labels) == len(ids) == 7, "label count")
    for i, launch in enumerate(buttons):
        require(launch[:2] == (sports[i], route_names[i]), "native label mismatch")
        require(launch == tuple(labels[i][:4]), "touch and native mapping mismatch")
    require(len(set(routes)) == len(routes) and set(routes) <= set(ids.values()), "Mac route order")
    require("menu && display.sport<5" in ios and "!menu||sport>=5" in web and "if(sport>=PadLab)return" in mapping, "mode guard")
    require("Math.Abs(values[0]) <= .03f && Math.Abs(values[1]) <= .03f" in bridge, "new reset thresholds")
    require("Mathf.Abs(a.Turn)>.05f||Mathf.Abs(a.Pitch)>.05f" in core, "new start thresholds")
    reports_route = "public void SetState(string screen, int sport, bool full)" in bridge
    report = "phone.SetState(Phase,sport,Full)" if reports_route else "phone.SetState(Phase,sport)"
    require("NeedCenter" in mapping and "if(NeedCenter)" in mapping and report in core, "selection gating")
    print("PASS current Mac source route order", " -> ".join(route_names[i] for i in routes))
    print("Layouts only (not selectable in this Mac source)", [route_names[i] for i in range(len(sports)) if i not in routes])
    print("PASS seven native/touch labels and both pedals, mode only on sports, 3% and 5% centre checks")
    return routes


def check_ios(folder):
    info = plist(folder / "Info.plist")
    require(info.get("CFBundleDisplayName") == "折云山手柄", "wrong iOS project")
    require(info.get("MinimumOSVersion") == "17.0", "minimum iOS changed")
    require(all(info.get("NS" + kind + "UsageDescription") for kind in ("Camera", "LocalNetwork", "Motion")), "iOS privacy strings")
    require(all("UIInterfaceOrientationLandscape" + s in info.get("UISupportedInterfaceOrientations", []) for s in ("Left", "Right")), "iOS landscape")
    require(not (folder / "embedded.mobileprovision").exists(), "only inspect local unprovisioned developer builds")
    require("arm64" in subprocess.check_output(["file", "-b", str(folder / "AltitudePad")],text=True), "expected arm64 executable")
    print("PASS iOS artifact", folder.parent.name, "arm64 iOS 17 both landscape orientations, 3 privacy descriptions, no provisioning profile. Not installed.")


def main():
    args = argparse.ArgumentParser()
    args.add_argument("--mac", type=Path)
    args.add_argument("--ios", type=Path, nargs="+")
    args.add_argument("--root", default=Path(__file__).resolve().parents[2], type=Path)
    args = args.parse_args()
    root = args.root.resolve()
    routes = check_menu(root)
    if args.mac:
        require(plist(args.mac/"Contents/Info.plist").get("NSLocalNetworkUsageDescription"), "missing Mac local network description")
        print("PASS Mac local network privacy description")
    for ios in args.ios or []:
        check_ios(ios)
    gate = root / "Tools/Phone/Mac/InputGate.swift"
    fixture = Path(__file__).with_name("GripCheck.swift")
    out = root / ".work/Phone"
    out.mkdir(exist_ok=True, parents=True)
    for f in (gate,fixture):
        print(f.name,"sha256",hashlib.sha256(f.read_bytes()).hexdigest())
    sys.stdout.flush()
    with tempfile.TemporaryDirectory(dir=out) as tmp:
        exe = Path(tmp) / "grip"
        subprocess.run(["swiftc","-swift-version","5","-O","-whole-module-optimization","-o",exe,gate,fixture],check=True)
        subprocess.run([exe, *map(str,routes)], check=True)


if __name__ == "__main__":
    main()

#!/usr/bin/env python3
"""Build and run the route authorization and delayed-consumption probes without sockets."""
from pathlib import Path
import argparse
import hashlib
import subprocess
import sys
import tempfile

HERE=Path(__file__).resolve().parent
ROOT=HERE.parents[3]
sys.path.insert(0,str(ROOT/"Tests/Phone/Offline"))
from package_hook import source,version_key


def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--revision",help="fixed commit, defaults to the current checkout")
    args=parser.parse_args()
    rev=version_key(args.revision)
    scratch=ROOT/".work/Phone"
    scratch.mkdir(exist_ok=True,parents=True)
    with tempfile.TemporaryDirectory(dir=scratch) as tmp:
        work=Path(tmp)
        def export(name):
            file=work/Path(name).name
            data=source("Tools/Phone/"+name,rev)
            print(file.name,hashlib.sha256(data).hexdigest(),flush=True)
            file.write_bytes(data)
            return file

        gate=export("Mac/InputGate.swift")
        names=["Pending","Boundary","ChoiceGate"]
        if "wing: Bool = false" in gate.read_text():
            names.append("WingGate")
        if "var selectedRoutes: Int?" in gate.read_text():
            names.append("Report09")
        failed=[]
        for name in names:
            sources=[gate,HERE/(name+".swift")]
            if name in {"WingGate","Report09"}:
                sources.extend([export("Shared/LinkTransport.swift"),export("iOS/AltitudePad/MotionSession.swift")])
            exe=work/name
            subprocess.run(["swiftc","-swift-version","5","-parse-as-library","-O",
                            "-whole-module-optimization",*sources,"-o",exe],check=True)
            if subprocess.run([exe]).returncode:
                failed.append(name)
        if failed:
            raise SystemExit("FAILED "+", ".join(failed))
        print("PASS",len(names),"offline route probes. No game, socket or iPhone.")


if __name__=="__main__":main()

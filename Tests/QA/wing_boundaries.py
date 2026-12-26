"""Isolated fixed-source flight contact, canopy and launch tests. No Unity, app or real device."""
import argparse
import hashlib
from pathlib import Path
import re
import subprocess
import tempfile

from arch_review import REPO,BASE,build
from world_review import member
from wing_reference import PIN

SOURCES={
    'Assets/Altitude/Motion/WingMotion.cs': PIN['Tests/Wing/Revision/WingMotion.cs'],
    'Assets/Altitude/Adapted/WingsuitPhysics.cs': PIN['Assets/Altitude/Adapted/WingsuitPhysics.cs'],
    'Tests/Reuse/Mountain/MathShim.cs':'dd1738f6736bcf92ca633872b9fac6feeb318aa2e191c6b2e2659c40bb7038f5',
}


def run(label):
    output=REPO/'Evidence/QA'/label
    if output.resolve()!=output or not re.fullmatch('[A-Za-z0-9_-]+',label):
        raise ValueError('New QA label required')
    files={}
    for name,sha in SOURCES.items():
        source=REPO/name
        if source.resolve()!=source or hashlib.sha256(source.read_bytes()).hexdigest()!=sha:
            raise ValueError('The fixed candidate changed')
        files[source.name]=source.read_text()
    files['WingBoundary.cs']=(BASE/'WingBoundary.cs').read_text()
    files['Contact.cs']='''using UnityEngine;
using Suit=Mountain.WingsuitPhysics;
using static UnityEngine.Mathf;
public class Contact {
        public bool Finished=>Landed||Crashed;
        public bool Landed,Crashed,Canopy;
        public float Impact,bank,TouchSink,TouchSpeed;
        public float Speed=>Velocity.magnitude;
        public Vector3 Velocity,Position;
        void Clear(){}
'''+member(files['WingMotion.cs'],'public bool Touch(')+'}\n'
    output.mkdir()
    with tempfile.TemporaryDirectory(dir=output) as tmp:
        with (output/'hashes.sha256').open('x') as f:
            for name,data in files.items():
                print(hashlib.sha256(data.encode()).hexdigest(),name,file=f)
                (Path(tmp)/name).write_text(data)
        build(Path(tmp),output,files,[])


if __name__=='__main__':
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('label')
    try:
        run(parser.parse_args().label)
    except subprocess.CalledProcessError:
        raise SystemExit('See the isolated build and result logs in Evidence/QA.')

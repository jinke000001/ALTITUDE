#!/usr/bin/env python3
"""Isolated first-gate wind experiment on locked app geometry and flight sources."""
import argparse
import hashlib
from pathlib import Path
import re
import tempfile

from arch_review import REPO,BASE,build
from wing_boundaries import SOURCES
from wing_reference import PIN

GRIDS={
    '0.1.22/coast-c':('acfbb8d979df7038584dc8326f90399c9e7302d166d360a59b9230cf039e8f02',
                       '3eeecd7654184893c2011bc7a7edec51e9850a42bbf439de083d1a769ef74717'),
    '0.1.23/ridges':('3d4e9f2e78d94c0126d3c133c920a9560a0a7ad59fe1a8957e1a42533fce192b',
                     '5d403f01413a54dbc7063caf4a094382cfd456a9e613eb3d09df2649377b6e3f')
}


def run(label,case,winds):
    output=REPO/'Evidence/QA'/label
    if output.resolve()!=output or not re.fullmatch(r'[A-Za-z0-9_-]+',label):
        raise ValueError('New QA label required')
    files={}
    sources={**SOURCES,'Assets/Altitude/Motion/WingPilot.cs':PIN['Tests/Wing/Candidate/WingPilot.cs']}
    grids=[REPO/'Evidence'/case/name for name in ('surface.bin','obstacles.bin')]
    for path,sha in zip(grids,GRIDS[case]):
        if path.resolve()!=path or hashlib.sha256(path.read_bytes()).hexdigest()!=sha:
            raise ValueError('The fixed grid changed')
    for name,sha in sources.items():
        source=REPO/name
        if source.resolve()!=source or hashlib.sha256(source.read_bytes()).hexdigest()!=sha:
            raise ValueError('The fixed candidate changed')
        files[source.name]=source.read_text()
    files['WingLift.cs']=(BASE/'WingLift.cs').read_text()
    for peak,start,full,fade,stop in winds:
        if not 0<=peak<=24 or not 1170>=start>full>=fade>stop>=700:
            raise ValueError('Use a falling Z range for each thermal')
    output.mkdir()
    with tempfile.TemporaryDirectory(dir=output) as tmp:
        with (output/'hashes.sha256').open('x') as f:
            for path,sha in zip(grids,GRIDS[case]):
                print(sha,path.relative_to(REPO),file=f)
            for name,data in files.items():
                print(hashlib.sha256(data.encode()).hexdigest(),name,file=f)
                (Path(tmp)/name).write_text(data)
        build(Path(tmp),output,files,[*map(str,grids),str(output/'trials.csv'),*[str(v) for wind in winds for v in wind]])


if __name__=='__main__':
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('label')
    parser.add_argument('--case',choices=GRIDS,default='0.1.23/ridges')
    parser.add_argument('--wind',nargs=5,type=float,action='append',default=[],
                        metavar=('PEAK','START','FULL','FADE','END'))
    args=parser.parse_args()
    run(args.label,args.case,args.wind)

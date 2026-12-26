#!/usr/bin/env python3
"""Inject bad first steps in memory, after a full pinned replay review."""
from pathlib import Path
from bisect import bisect_left
from collections import Counter
from functools import lru_cache
from contextlib import redirect_stdout
from unittest.mock import patch
import io,sys,re
import Review

def check(folder):
    require=Review.require
    require(folder.parent==Review.ROOT/'Evidence/Phone' and re.fullmatch('player-[a-zA-Z0-9-]+-synthetic',folder.name),
            'pinned synthetic run required')
    # Cache file hashes during this in-memory mutation loop only.
    with patch.object(Review,'sha',lru_cache(maxsize=None)(Review.sha)):
        raw,changes=Review.trace(folder)
        with redirect_stdout(io.StringIO()):
            events=Review.player(folder,raw,changes)
            axes=Review.read_table(folder,'axes.csv')
        starts=[int(r['frame']) for r in events if r['type']=='phase' and r['value'].startswith('play ')]
        require(len(starts)==16,'use non-manual five-sport fixture')
        frames=[int(a['frame']) for a in axes]
        indices=[bisect_left(frames,f) for f in starts]
        require(len(set(indices))==16 and indices[-1]<len(axes),'missing play step')
        prior=[i for i in indices if i>0 and axes[i-1]['sport']==axes[i]['sport'] and axes[i-1]['source']==axes[i]['source']]
        require(len(prior)==1,'one same-input reconnection expected')
        print('Testing',len(starts),'entries. Same-input reconnection at frame',frames[prior[0]])
        rejected=Counter()
        accepted=[]
        def table(p,name):
            require(p==folder and name in ('events.tsv','axes.csv'),'only mutate in-memory rows')
            return axes if name=='axes.csv' else events
        with patch.object(Review,'read_table',table):
            for i in indices:
                for k,x in [('throttle',1),('brake',1),('steer',-.55),('pitch',.37),('applied',-.45595),('clear',0)]:
                    old=axes[i][k]
                    axes[i][k]=str(x)
                    try:
                        with redirect_stdout(io.StringIO()):Review.player(folder,raw,changes)
                    except ValueError as e:
                        rejected[str(e)]+=1
                    else:accepted.append((frames[i],k,x))
                    finally:axes[i][k]=old
        print('Rejected',sum(rejected.values()),dict(rejected),'missed',len(accepted))
        if accepted:print('Examples',accepted[:10])
        require(not accepted and sum(rejected.values())==96,'missed stale input')
        print('PASS 16 clean entries and 96 stale cases. Original files never modified.')

if __name__=='__main__':
    if len(sys.argv)!=2:raise SystemExit('Resume.py Evidence/Phone/player-...-synthetic')
    check(Path(sys.argv[1]).resolve())

"""Measure the Player's conservative airframe / chassis bounds, never GUI timings."""
import csv,sys
from pathlib import Path
failed=False
for name in sys.argv[1:]:
    path=Path(name)
    with path.joinpath("view.csv").open() as data:
        rows=[r for r in csv.DictReader(data) if r['phase']=='play']
    assert rows
    margins=[min(float(r['min_y']),1-float(r['max_y']),float(r['min_x']),1-float(r['max_x'])) for r in rows]
    bad=sum(i<0 for i in margins)
    print(name,'frames',len(rows),'clipped',bad,'min margin %.2f%%'%(100*min(margins)),'max yaw %.1f'%max(abs(float(r['relative_yaw'])) for r in rows))
    failed |= bad>0
sys.exit(int(failed))

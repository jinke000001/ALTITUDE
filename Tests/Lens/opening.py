"""Report subject clearance and far mountain slopes during the timed rollout.
Crest gap is in 1080p pixels. A negative value means the top of
the mountain lies outside the screen. No FPS or gameplay rating is assigned.
"""
from pathlib import Path
import numpy as np,csv,sys,json
root=Path(__file__).resolve().parents[2]
sys.path.insert(0,str(root/'Tests/Range'))
from sight import clip,lens,outline
from survey import mesh
def compare(base,runs):
    kind,v,t=next(mesh(root/'Evidence'/base))
    assert kind==1
    for trial in runs:
        folder=root/'Evidence'/trial
        with (folder/'view.csv').open() as f:
            poses=[r for r in csv.DictReader(f) if r['phase']=='play']
        with (folder/'axes.csv').open() as f:
            progress={int(r['tick']):float(r['s_m']) for r in csv.DictReader(f)}
        name,eye=lens(folder,'r01-000-')
        edge=outline(eye,v,t)
        y=edge[(edge[:,0]>.38)&(edge[:,0]<.578),1]
        series=[r for r in poses if progress.get(int(r['tick']),1e5)<140]
        def values(key):return np.array([float(r[key]) for r in series])
        bottom=values('min_y');height=values('max_y')-bottom;width=values('max_x')-values('min_x')
        delta=np.diff(values('screen_y'))*1080
        details=dict(run=trial,vertical_fov=eye[9].round(2),frames=len(series),
                     bottom_px=int(bottom.min()*1080),top_px=int((1-values('max_y').max())*1080),
                     initial_width_px=int(width[0]*1920),initial_height_px=int(height[0]*1080),
                     crest_gap_px=int(1080*y.min()),crest_fraction=float((y>.03).mean().round(3)),
                     vertical_step_p95_px=np.percentile(abs(delta),95).round(2),
                     vertical_step_max_px=abs(delta).max().round(2),
                     vertical_second_diff_px=np.percentile(abs(np.diff(delta)),99).round(2))
        print(json.dumps(details))
if __name__=='__main__':compare(sys.argv[1],sys.argv[2:])

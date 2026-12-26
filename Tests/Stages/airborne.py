"""One flight integration pass over the six recorded valley routes.
Use after a full exit. This does not measure display, mobile or real-player result.
All geometry used to check flight clearance must come from the same run.
"""
from pathlib import Path
import json,csv,sys
sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'QA'))
from air_tracks import inspect
from sports import STORE,fields
tracks={'arch':(8,'under'),'canyon':(44,'over'),'bed-stone':(3,None),
        'bed-east-ledge':(5,'east'),'bed-west-ledge':(5,'west'),'bed-sprint-ledge':(5,'west')}

def verify(version):
    hashes={}
    for label,(n,route) in tracks.items():
        case=version+'/'+label
        record=inspect(case)
        assert record['status']=='review' and not record['issues'] and record['offscreen'],(label,record['issues'])
        row,=record['runs']
        assert row['completed'] and row['steps']>0 and not row['review'],(label,row['review'])
        assert row['credited']==n and not any(row[k] for k in ['contacts','teleports','missed_core'])
        assert row['independently_checked_clearances']==row['steps'] and row['sources']=={'replay':row['steps']}
        assert record['render_mesh']['holes']==0 and row['worst_probe']['error_m']<.035 and row['max_step_residual_m']<.003
        current=dict(record['sha256'])
        current['app']=record['identity']['manifest_sha256']
        for k in ('app','surface.bin','obstacles.bin',*(['shore.bin'] if label!='canyon' else [])):
            assert current[k]==hashes.setdefault(k,current[k]),(label,k)
        with (STORE/case/'events.tsv').open() as f:
            events=[(e['type'],fields(e['value'])) for e in csv.DictReader(f,delimiter='\t')]
        def entries(key):return [d for k,d in events if k==key]
        finish,=entries('finish')
        assert finish['written']==finish['eligible']=='False' and entries('replay-check')[0]['same']=='True'
        if row['sport']==3:
            assert finish['bridge']==route
        else:
            assert row['sport']==4 and row['bank_route']==route and finish['landed']=='True'
            if route:
                assert finish['bank']==route
                if entries('wing-bank'):
                    marker,=entries('wing-bank')
                    assert marker['bank']==route and marker['tick']==entries('wing-gate')[2]['tick']
        yield dict(label=label,route=route,steps=row['steps'],gates=n,s=float(finish['time']),
                   max_mm=round(row['worst_probe']['error_m']*1000,4),canopy=row['canopy_velocity_checks'],
                   evidence=current)

if __name__=='__main__':
    if not __debug__:raise RuntimeError('verification requires Python assertions')
    for result in verify(sys.argv[1]):print(json.dumps(result),flush=True)

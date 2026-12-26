"""Independently seat the logged outer forest against the rendered terrain."""
from pathlib import Path
from collections import Counter
from math import floor
import sys,numpy as np
from survey import root
sys.path.insert(0,str(root/'Tests/QA'))
from river_mesh import RiverMesh,CELL

def audit(folder):
    xyz=np.fromfile(folder/'treeline.bin','<f4').reshape(-1,4)
    assert np.isfinite(xyz).all()
    trees=xyz.astype(float)
    x,y,z,h=trees.T
    if len(set(zip(x,z)))!=len(x) or len(x)<1:raise ArithmeticError('empty or duplicated roots')
    assert np.all((abs(x)>1125)|(z< -900)) and min(y)>5
    assert min(h)>0 and max(h)<40
    mesh=RiverMesh(folder/'river-triangles.bin',{(floor(a/CELL),floor(b/CELL)) for a,b in zip(x,z)})
    result=[]
    # The logged position is the point on the triangle before the canopy
    # artist lowers the trunk 1.11 metres to hide the alpha edge in the soil.
    for i,(px,py,pz,height) in enumerate(trees):
        floor_y=mesh.floor((px,py,pz))
        if floor_y is None:
            print('terrain hole',i,trees[i])
            continue
        result.append(py-floor_y)
    print('trees',len(trees),'height queries',mesh.queries,'holes',mesh.holes,'sources',dict(mesh.sources))
    print('maximum unseated and buried depth',max(result),min(result))
    print('duplicates',len(x)-len(set(zip(x,z))),'level range',min(y),max(y))
    print('trunk height p10/50/90',*np.percentile(h,[10,50,90]).round(2))
    print('beyond west',int(sum(x< -1125)),'beyond south',int(sum(z< -900)),'beyond east',int(sum(x>1125)))
    assert mesh.holes==0 and max(result)<.025 and min(result)>-.025
if __name__=='__main__':audit(root/'Evidence'/sys.argv[1])

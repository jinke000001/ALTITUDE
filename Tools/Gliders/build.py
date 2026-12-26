import sys, importlib, re
from pathlib import Path
sys.dont_write_bytecode=True
sys.path.insert(0,str(Path(__file__).resolve().parent))
actor,rev=sys.argv[sys.argv.index('--')+1:]
if not re.fullmatch(r'[a-zA-Z0-9-]{1,24}',rev):raise ValueError('simple revision expected')
if actor not in ('Alpine','Swift','Chute'):raise ValueError(actor)
importlib.import_module(actor.lower()).build(rev)
# The hand-authored control points are cheap to retain for every candidate.
from shutil import copy2
src=Path(__file__).resolve().parent
out=src.parents[1]/'.work/Gliders/stage'/actor/rev
for file in [src/(actor.lower()+'.py'),src/'studio.py',src.parent/'Actors'/'kit.py']:
    copy2(file,out/file.name)

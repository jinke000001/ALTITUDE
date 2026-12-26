"""Run with Blender in background, --factory-startup -t 6 -b -P build.py -- bike 001"""
import sys
from pathlib import Path
sys.dont_write_bytecode=True
sys.path.insert(0,str(Path(__file__).resolve().parent))
mode,rev=sys.argv[sys.argv.index('--')+1:]
if mode=='bike': import bike as actor
elif mode=='plane': import plane as actor
else: raise ValueError(mode)
actor.build(rev)

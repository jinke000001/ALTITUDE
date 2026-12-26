"""Deterministic offline controls. Tick 0 is the first step after Reset(0,0,10,0)."""
from pathlib import Path
import csv
import math

def rows():
    for case in ('straight','lean','tuck','brake','carve','reverse','mirror','early','late','tuck-turn'):
        for tick in range(1440):
            seconds=tick/120
            steer=pitch=push=brake=0.
            if case=='lean': pitch=-1.
            if case in ('tuck','tuck-turn'): push=1.
            if case=='brake' and seconds>=4: brake=1.
            if case in ('carve','tuck-turn') and 2<=seconds<10:
                steer=.52*math.sin((seconds-2)*math.pi/2)
            if case in ('reverse','mirror','early','late'):
                delay={'early':-.25,'late':.25}.get(case,0)
                sign=-1 if case=='mirror' else 1
                if 2<=seconds<3+delay: steer=.65*sign
                if 3+delay<=seconds<5+delay: steer=-.65*sign
                if 5+delay<=seconds<6: steer=.65*sign
            yield [case,tick,round(steer,7),pitch,push,brake,.28,0]

def generate(dest):
    dest.parent.mkdir(parents=True,exist_ok=True)
    with dest.open('x') as out:
        w=csv.writer(out,lineterminator='\n')
        w.writerow('scenario,tick,steer,pitch,push,brake,slope,kick'.split(','))
        w.writerows(rows())


if __name__=='__main__':
    generate(Path(__file__).resolve().parents[3]/'Evidence/Reuse/Mountain/input-v1.csv')

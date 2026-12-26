"""Build isolated offline alternatives. Never writes to Assets or the default Unity project."""
from pathlib import Path
from subprocess import run
import sys, os, hashlib
ROOT=Path(__file__).resolve().parents[3]
os.chdir(ROOT)
LAB=Path('.work/Driving/keys')
PROJ='Tests/Driving/Keys/KeyBench.csproj'
SRC=Path('Assets/Altitude/Driving/RallyCar.cs')
ROUTE=Path('Assets/Altitude/Core/EchoRoute.cs')
DOT='Tools/dotnet.sh'
BASE=SRC.read_text()
# Also permit an exact r24 checkout. Invert the known two-line edit only in memory.
if hashlib.sha256(BASE.encode()).hexdigest().startswith('e66cf8b06d57'):
    BASE=BASE.replace('double pace = Unit((u - 12)/8);\n                double rate = steer == 0 ? 7.4 + 16.6 * pace : 4.1 + 1.5 * pace;', 'double rate = steer == 0 ? 7.4 : 4.1;')
assert hashlib.sha256(BASE.encode()).hexdigest()=='d1db7aa3bf83f700b1b23c9b97691fe1f88c1a52a9db177a1aac75b88dc3161c'
assert hashlib.sha256(ROUTE.read_bytes()).hexdigest().startswith('bda23011e751')
RATE='double rate = steer == 0 ? 7.4 : 4.1;'
REV='if (steer*yaw < -.15 && Abs(key)<.45) rate = 10;'
RETURN='if (key*steer < 0) rate = 24;'
SCRUB='resistance += 17 * scrub * Unit(u/15);'
DRAG='(.32 + .018*along)'
DECAY='scrub = Max(0, scrub - dt/1.56);'
VARIANTS={
    'current':[],
    'noBoost':[(REV,'')],
    'gentle':[(REV,'if (steer*yaw < -.15 && Abs(key)<.45) rate = 6;')],
    'quickRelease':[(RATE,'double rate = steer == 0 ? 12 : 4.1;')],
    'release16':[(RATE,'double rate = steer == 0 ? 16 : 4.1;')],
    'release20':[(RATE,'double rate = steer == 0 ? 20 : 4.1;')],
    'snappy':[(RATE,'double rate = steer == 0 ? 14 : 5.5;')],
    'direct':[(RATE,'double rate = steer == 0 ? 18 : 6.5;')],
    'short':[(RATE,'double rate = steer == 0 ? 22 : 7.5;')],
    'brisk':[(RATE,'double rate = steer == 0 ? 12 : 4.8;')],
    'damp':[(REV,'if (steer*yaw < -.15 && Abs(key)<.55) rate = 14;')],
    'speed':[(RATE,'double rate = steer == 0 ? 7.4 + 8 * Unit((u - 12)/10) : 4.1;')],
    'neutral': [('yawAcc += 6.0', 'if (digital && steer == 0) yawAcc -= 3 * yaw;\n            yawAcc += 6.0')],
    'slower':[(RATE,'double rate = steer == 0 ? 7.4 : 3.0;')],
    'faster':[(RATE,'double rate = steer == 0 ? 9.5 : 5.0;')],
    'slowOn':[(RATE,'double rate = steer == 0 ? 10 : 3.1;'),(REV,'')],
    'harder':[(SCRUB,'resistance += 23 * scrub * Unit(u/15);')],
    'tire':[(DECAY,'scrub = Max(0, scrub - dt/2.15);')],
    'rail':[(DRAG,'(.49 + .024*along)')],
}
# Gradually sharpen key response above 43 km/h. Preserve the low-speed launch.
for label,press,release in [('r16',4.1,16),('r18',4.8,18),('r20',5.1,20),('r22',5.3,22),('r24',5.6,24),('r14',5.0,14),('high',7.5,22),('split',6.1,20)]:
    add=round(press-4.1,2)
    expression='4.1' if not add else f'4.1 + {add} * pace'
    VARIANTS[label]=[(RATE,f'double pace = Unit((u - 12)/8);\n                double rate = steer == 0 ? 7.4 + {round(release-7.4,2)} * pace : {expression};')]
for knee in (30,34,38,42,46):
    VARIANTS['k'+str(knee)]=[('Unit((closing - .3)/5.2)',f'Unit((closing - .3)/{knee/10:.1f})')]
VARIANTS['drag20']=[(SCRUB,'resistance += 20 * scrub * Unit(u/15);')]
VARIANTS['recover']=[(DECAY,'scrub = Max(0, scrub - dt/1.86);')]
def select(name):
    edits=sum([VARIANTS[k] for k in name.split('+')],[])
    revised=BASE
    for needle,replacement in edits:
        assert revised.count(needle)==1,(needle,replacement)
        revised=revised.replace(needle,replacement)
    return revised

def trial(parent,name,mode='sample'):
    out=LAB/parent/name
    out.mkdir(parents=True,exist_ok=False)
    src=SRC
    if name!='current' or SRC.read_text()!=BASE:
        src=out/'RallyCar.cs'
        src.write_text(select(name))
    print(name,hashlib.sha256(src.read_bytes()).hexdigest(),flush=True)
    arg=[DOT,'build',PROJ,'-c','Release','-t:Rebuild','-v:q','-p:CarSource='+str(src.resolve())]
    with (out/'build.log').open('w') as fd:run(arg,stdout=fd,stderr=fd,check=True)
    sim=[DOT,str(LAB/'bin/Release/net10.0/KeyBench.dll'),str(out)]
    if mode!='sample':sim.append(mode)
    with (out/'result.txt').open('w') as fd:run(sim,stdout=fd,stderr=fd,check=True)
    for row in (out/'result.txt').read_text().splitlines():
        if row.startswith(('Floor ','Lift ','Brake ','Quick ','Late ','Rush ','paired ')):print(row,flush=True)
if __name__=='__main__':
    group,mode,*names=sys.argv[1:]
    for name in (names or list(VARIANTS)):
        trial(group,name,mode)

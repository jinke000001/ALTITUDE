"""Stage only a copy of the existing model. Production sources stay untouched."""
from pathlib import Path
import hashlib

root=Path(__file__).resolve().parents[2]
src=root/'Assets/Altitude/Slalom/SkiRun.cs'
dest=root/'.work/Slalom/CandidateSki.cs'
baseline='176befa1e01c81bac1295a2c3b2bc19d60e96e4d9f91393c34d94f0bd75ce10c'
release='dabe2fd8efb02ee2aafe756d971242d788bf0fecf8435506c3b8fc6da029a6e7'
digest=hashlib.sha256(src.read_bytes()).hexdigest()
assert digest in (baseline,release), 'Verify the snow model before comparing different drag laws'
content=src.read_text()
marker='        public float Landing { get; private set; }'
assert content.count(marker)==1
content=content.replace(marker,marker+'\n        public float SnowDrag { get; set; } // Isolated trial only, m/s²')
marker='            double resistance = '+('' if digest==baseline else 'trailDrag+')+'.37+'
assert content.count(marker)==1
content=content.replace(marker,'            double resistance = Limit(SnowDrag,0,4)+.37+')
dest.write_text(content)

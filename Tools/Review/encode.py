#!/usr/bin/env python3
"""Encode only the completed Unity readbacks and their captured in-game mix. No synthesis."""
from pathlib import Path
import subprocess,sys,wave,statistics,shutil,re
base=Path(__file__).resolve().parents[2]
ff=next((base/'.work/Review/vendor/imageio_ffmpeg/binaries').glob("ffmpeg-macos-*"),shutil.which("ffmpeg"))
if not ff: raise SystemExit('Install imageio-ffmpeg via pip --target .work/Review/vendor')
job=Path(sys.argv[1]).resolve()
if not job.is_relative_to(base/'Evidence'):raise SystemExit("Expected a review folder")
if not (job/'events.tsv').is_file():raise SystemExit("No run")
def run(*args):subprocess.run([ff,'-hide_banner','-loglevel','error','-n',*args],check=True,cwd=job)
def emit(p,data):
 if p.exists():
  if p.read_text()!=data:raise ValueError("Already exists, changed inputs")
 else:p.write_text(data)
tests=sorted([p for p in job.glob('film-*') if p.is_dir() and re.fullmatch(r'film-\d\d',p.name)])
if not tests:raise SystemExit("No game frames")
for folder in tests:
 imgs=sorted(folder.glob('*.jpg'))
 if not imgs or not (folder/'game.wav').is_file():raise ValueError("Waiting for completed clip "+folder.name)
 times=[int(f.stem)*1e-6 for f in imgs]
 assert times[0]==0
 intervals=[b-a for a,b in zip(times,times[1:])]
 with wave.open(str(folder/'game.wav'),'rb') as w:
  seconds=w.getnframes()/w.getframerate()
 durs=intervals+[max(.001,seconds-times[-1])]
 source=['ffconcat version 1.0']
 for image,sec in zip(imgs,durs):
  source.extend(["file "+image.name,"option framerate 1000",f"duration {sec:.6f}"])
 manifest=folder/'readback.ffconcat'
 emit(manifest,'\n'.join(source)+'\n')
 output=folder.with_suffix('.mp4')
 print(folder.name,len(imgs),round(seconds,3),'s audio,',round(times[-1],3),'s last video, mean gap',round(statistics.mean(intervals)*1000,2),'ms, max',round(max(intervals)*1000,2),'ms',flush=True)
 if not output.exists():
  run('-f','concat','-safe','0','-i',manifest,'-i',folder/'game.wav','-map','0:v:0','-map','1:a:0','-vf','vflip,scale=in_range=pc:out_range=tv:out_color_matrix=bt709,format=yuv420p','-colorspace','bt709','-color_trc','bt709','-color_primaries','bt709','-threads','4','-c:v','libx264','-preset','veryfast','-crf','16','-g','45','-fps_mode','vfr','-enc_time_base:v','1:1000','-c:a','aac','-b:a','192k','-movflags','+faststart',output)
 run('-xerror','-i',output,'-fps_mode','passthrough','-enc_time_base:v','1:1000000','-f','null','-')
if len(tests)>1:
 clips=job/'segments.ffconcat'
 emit(clips,'ffconcat version 1.0\n'+''.join('file '+folder.name+'.mp4\n' for folder in tests))
 movie=job/'ALTITUDE.mp4'
 if not movie.exists():run('-f','concat','-safe','0','-i',clips,'-c','copy','-movflags','+faststart',movie)
 run('-xerror','-i',movie,'-fps_mode','passthrough','-enc_time_base:v','1:1000000','-f','null','-')
 print('Verified',movie)

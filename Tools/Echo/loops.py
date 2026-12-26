"""Cut and equal-power crossfade generated Sound recordings for seamless in-game playback."""
from pathlib import Path
import wave,numpy as np
root=Path(__file__).resolve().parents[2]
dest=root/'Assets/Altitude/Resources/Audio'
dest.mkdir(parents=True,exist_ok=True)
for name,start,end,fade in [('Engine',4.91,5.95,.115),('Rain',0,9,.5),('Air',4.94,6.98,.4),('Slip',1.95,2.92,.16),('Barrier',0,2.4,0),
    ('Scout',.41,9.58,.55),('Creek',.1,8.94,.41),('Woods',.2,9.94,.9),
    ('Hub',1.62,6.66,.21),('Scree',1.88,4.21,.26),('Boards',.6,5.79,.22),
    ('Ice',2.66,6.37,.36),('Bite',.03,1.82,.23),('Buffet',.19,9.84,.75),
    ('Deploy',.24,2.19,0),('Land',.31,1.43,0)]:
    src=next((root/'.work/Sound'/name).glob('*.wav'))
    with wave.open(str(src),'rb') as w:
        rate=w.getframerate()
        assert w.getsampwidth()==2 and w.getnchannels()==2
        s=np.frombuffer(w.readframes(w.getnframes()),'<i2').astype(float).reshape(-1,2)/32768.
    x=s[int(start*rate):int(end*rate)]
    n=int(fade*rate)
    if n:
        if name=='Engine':
            # Align the overlap with the already recorded engine cycles.
            length=len(x)
            a=x[:n,0]
            def corr(j):return float(a @ x[j-n:j,0]/np.linalg.norm(x[j-n:j,0]))
            x=x[:max(range(length-540,length+1),key=corr)]
        t=np.linspace(0,np.pi/2,n).reshape(-1,1)
        join=x[-n:]*np.cos(t)+x[:n]*np.sin(t)
        x=np.concatenate([x[n:-n],join])
    x=x*(.81/max(np.abs(x).max(),.01))
    with wave.open(str(dest/(name+'.wav')),'wb') as f:
        f.setparams((2,2,rate,0,'NONE','NONE'))
        f.writeframes(np.rint(x*32767).astype('<i2').tobytes())
    print(name,len(x)/rate,'rms',np.std(x),'seam',np.max(np.abs(x[0]-x[-1])))

from pathlib import Path
import sys,csv
root=Path(__file__).resolve().parents[2]
for tag in sys.argv[1:]:
    wd=root/'Evidence'/'WingView'/tag
    for key in ['course','courseKeys']:
        rows=[{k:float(v) for k,v in row.items()} for row in csv.DictReader((wd/(key+'.csv')).open())][1:]
        print(tag,key)
        print('      t   pitch     FOV  sky%  gateX  gateY   gap%   body%')
        def printrow(r):
            fields=['seconds','viewDown','fov','skyFrac','gateX','gateY','gateGap','actorH']
            print(' '.join(('%6.2f'%(r[f]*(100 if i in [3,6,7] else 1))) for i,f in enumerate(fields)))
        for t in [0,.1,.4,1.4,2.7,3.5,5,7,10,15,17,18,19,20,21,23,24,27,31,34,37,38,39,40,42,45,50,58,59,60,61]:
            printrow(min(rows,key=lambda r:abs(r['seconds']-t)))
        for label,a,b in [('launch',0,5),('vista',15,24),('open',43,59)]:
            window=[r for r in rows if a<=r['seconds']<b]
            print(label,len(window),'sky %.3f..%.3f'%tuple(fun(r['skyFrac'] for r in window) for fun in (min,max)))
            window=[r for r in window if r['gateDistance']>45]
            print('gate Y %.3f..%.3f'%tuple(fun(r['gateY'] for r in window) for fun in (min,max)),'gap %.3f'%min(r['gateGap'] for r in window))

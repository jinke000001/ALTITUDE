"""Verify newly generated cards and estimate box-filtered alpha coverage. Does not edit images."""
import sys,struct,zlib,json,math
from pathlib import Path
root=Path(__file__).resolve().parents[2]
source=root/'Models'/'Understory'

def png(path):
    raw=path.read_bytes()
    assert raw[:8]==b'\x89PNG\r\n\x1a\n'
    i=8; chunks={}
    while i<len(raw):
        size,tag=struct.unpack('>I4s',raw[i:i+8])
        val=raw[i+8:i+8+size]
        crc,=struct.unpack('>I',raw[i+8+size:i+12+size])
        assert zlib.crc32(tag+val)==crc
        chunks[tag]=chunks.get(tag,b'')+val
        i+=size+12
    w,h,bits,color,compress,filt,interlace=struct.unpack('>IIBBBBB',chunks[b'IHDR'])
    assert (bits,color,compress,filt,interlace)==(8,6,0,0,0)
    assert chunks[b'sRGB']==b'\0' and b'IEND' in chunks
    decompressed=zlib.decompress(chunks[b'IDAT'])
    assert len(decompressed)==(4*w+1)*h and max(decompressed[::4*w+1])==0
    runs=[decompressed[i*(4*w+1)+1:(i+1)*(4*w+1)] for i in range(h)]
    return w,h,runs

def half(a):
    n=len(a)
    return [bytes((a[y][x]+a[y+1][x]+a[y][x+1]+a[y+1][x+1]+2)//4
                for x in range(0,n,2)) for y in range(0,n,2)]

def verify(f,target=None):
    name=f.stem
    w,h,rows=png(f)
    info=json.loads(f.with_suffix('.json').read_text())
    assert w==h==info['width']==info['height']==(1024 if 'Spray' in name else 512)
    assert f.with_suffix('.blend').stat().st_size>10000
    if target:
        assert f.read_bytes()==(target/f.name).read_bytes(),name
    black=sum(1 for row in rows for x in range(0,4*w,4) if (row[x]|row[x+1]|row[x+2])==0)
    assert black==0
    alpha=[r[3::4] for r in rows]
    assert alpha[-1][w//2]>=250 and max(alpha[0])==0
    assert all(max(line[:3]+line[-3:])==0 for line in alpha)
    assert max(alpha[-1][:w//4])==0 and max(alpha[-1][w*3//4:])==0
    coverage={}
    while len(alpha)>=32:
        n=len(alpha)
        m=sum(1 for row in alpha for a in row if a>=74)
        coverage[n]=m/(n*n)
        assert .10<coverage[n]<.75
        if n==w:assert abs(coverage[n]-info['coverage'])<.001
        alpha=half(alpha)
    print(f'{name:13} {w:4} rgba {info["aspect"]:.3f} root 255 border clean; opaque % at native / 128 / 64 / 32 px '+
           ' / '.join(f'{100*coverage[d]:.1f}' for d in [w,128,64,32]))
    return w*w
if __name__=='__main__':
    cards=sorted(source.glob('*.png'))
    assert len(cards)==9
    target=root/'.work'/'Understory'/sys.argv[1] if len(sys.argv)>1 else None
    total=sum(verify(f,target) for f in cards)
    print('PASS 9 cards. Original .blend files present. Exported PNG bytes:',sum(f.stat().st_size for f in cards))
    print('Est. memory for all 9, incl. mipmaps: %.1f MiB uncompressed, %.1f MiB at 8 bits/texel. Not captured GPU data.'%
          (total*4*4/3/2**20,total*4/3/2**20))
    if target:print('All nine regenerated PNG files exactly match the delivered ones.')

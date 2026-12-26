"""Sightline audit of the rally start against a real Player grid."""
import math,struct,sys,array
from pathlib import Path
def trace(file):
    with Path(file).open("rb") as f:
        origin_x,origin_z,width,height,step=struct.unpack("<iiiii",f.read(20))
        grid=array.array("f")
        grid.fromfile(f,width*height)
    # Default parked rear camera, approximate level in the horizontal plane.
    for u in [i/20 for i in range(0,15,1)]:
        yaw=math.radians(-51)+math.atan((2*u-1)*.7635)
        best=(-1000,None,None,None)
        for i in range(45,4501,3):
            x=542+math.sin(yaw)*i
            z=-237+math.cos(yaw)*i
            k=round((x-origin_x)/step)
            j=round((z-origin_z)/step)
            if not 0<=j<height or not 0<=k<width:break
            y=grid[j*width+k]
            best=max(best,(math.degrees(math.atan((y-136)/i)),x,y,z))
        print("%4.2f   %4d°   max %4.1f°     (%5d,%5d,%5d)"%(u,round(math.degrees(yaw)),*best))
if __name__=="__main__":trace(sys.argv[1])

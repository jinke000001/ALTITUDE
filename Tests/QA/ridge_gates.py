"""Independent RidgeCourse survey. Coordinates are in metres. No event data drives the path."""
from math import atan2, cos, hypot, radians, sin, tan
from air_geometry import DT, Portal, bridge_at, smooth, stone_line


def _shoulder(stone,shift,rise,half):
    x,y,z=stone.center
    dx,dz=stone.normal
    scale=shift/hypot(dx,dz)
    return Portal('shoulder'+stone.name[-1],(x+dz*scale,y+rise,z-dx*scale),
                  stone.normal,half,-42,39,False)


A,B,_=stone_line()
WEST=Portal('west',(-105,254,171),(0,-1),32,-32,32,False)
MARKS=(_shoulder(A,194,65,34),_shoulder(B,98,38,30),
       Portal('east',(115,254,171),(0,-1),32,-32,32,False),
       Portal('redbow',(-42,184,0),(0,-1),41,-32,32,False),
       Portal('bend',(-137,133,-92),(-.81,-.59),32,-32,32,False))


def passage(a,b,stage,tick,deployed):
    """Only the current plane can earn credit. The third plane has two centres."""
    if stage==len(MARKS):
        return stage,[]
    gate=MARKS[stage]
    h=gate.cross(a,b)
    if h is None:
        return stage,[]
    if stage==2:
        west=WEST.cross(a,b)
        if abs(west['side_m'])<abs(h['side_m']):
            h,gate=west,WEST
    y=h['relative_y_m']
    outer=min(gate.width+43-abs(h['side_m']),y-gate.low+34,gate.high+49-y)
    h.update(n=stage+1,tick=tick,time_s=(tick+h['fraction'])*DT,ordered=True,
             core=h['inside'],outer_edge_m=outer,
             credit=h['forward'] and outer>=-1e-9 and (stage<2 or deployed))
    if stage==3:
        h['channel']=bridge_at(h['point'])
    return stage+int(h['credit']),[h]


def rescue(stage,passed,launch):
    if stage==0:
        return launch
    if stage==3 and passed[2]['gate']=='west':
        return WEST.center
    return MARKS[stage-1].center


def clamp(x,lo,hi):
    return max(lo,min(hi,x))


class Canopy:
    """One-step prediction from filtered axes, previous velocity and current roll.

    Ridge exports the settled pose and zero velocity on contact. Reconstruct the
    incoming speed and position independently of wing-touch and the hit flags.
    """
    def __init__(self):
        self.brake=self.pitch=self.turn=0.

    def update(self,turn,pitch,brake,clear):
        if clear:
            self.__init__()
        self.pitch+=clamp(pitch-self.pitch,-8*DT,8*DT)
        self.brake+=clamp(brake-self.brake,-5*DT,5*DT)
        self.turn+=clamp(turn-self.turn,-5.5*DT,5.5*DT)

    def velocity(self,v,bank,z):
        x,y,d=v
        wind=9*smooth(1170-z,0,30)*smooth(z,870,1030)
        yaw=radians(clamp(bank,-40,40))
        h=hypot(x,d)
        if h<.01:
            raise ValueError('Missing canopy heading')
        course=atan2(x,d)+9.81*tan(yaw)*DT/max(6,h)
        pull,dive=max(0,self.pitch),max(0,-self.pitch)
        trim=max(5.8,13.4+3.7*dive-2.1*pull-6.15*self.brake)
        flare=min(1,.88*self.brake+.54*pull)*clamp((h-trim)/5.2,0,1)
        sink=4.28+1.9*dive-1.1*pull+.42*self.brake+1.9*abs(sin(yaw))-2.45*flare
        speed=max(0,h+DT*clamp((trim-h)*1.82,-25,4.4))
        vertical=y+DT*clamp(2.5*(wind-y-sink),-9.81,35-9.81)
        return speed*sin(course),vertical,speed*cos(course)

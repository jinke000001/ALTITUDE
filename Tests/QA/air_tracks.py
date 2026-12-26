#!/usr/bin/env python3
"""Read-only independent flight reconstruction. Use a closed Evidence/version/session."""
import argparse
import csv
import itertools
import json
import math
import re
import struct
import sys
from collections import Counter,defaultdict
from pathlib import Path

from air_events import check_events
import river_gates
import ridge_gates
from river_mesh import RiverMesh,corridor
from air_geometry import (DT, LAUNCH, MEADOW, Grid, DEPLOY_HOLD, INFLATE, WING_SPEED, bridge_at,
                          bridge_envelope, plane_portals, stone_line, plane_probe, wing_probe)
from sports import (STORE, REAL, GENERATED, controlled, digest, fields, identity, locate, num, rows, safe,
                    flight_recovery_fee)

FLIGHT='run tick sport x y z vx vy vz bank clearance next flags'
AXES='run tick sport source steer pitch throttle brake speed_mps impact resets clear'
JUMP,OPEN,GROUND,HIT=1,2,4,8
PLANE_START=(7,32,-692)
GATES={3:plane_portals(),4:stone_line()}


def classify(gate,hit,sport,index):
    """Report transit direction, route credit and precision separately."""
    if sport==3:
        levels=[gate.center[1]]
        if index==1:
            levels.append(94)
        if index==2:
            levels.append(103)
        height=hit['point'][1]
        goal=min(levels,key=lambda h:abs(h-height))
        hit['aim_y_m']=goal
        hit['core_edge_m']=min(18-abs(hit['side_m']),21-abs(height-goal))
        hit['core']=hit['inside'] and hit['core_edge_m']>=-1e-9
        hit['credit']=hit['forward'] and hit['inside']
    else:
        # The interactive course lets a pilot go around the pillars.
        hit['core']=hit['inside']
        hit['credit']=bool(hit['forward'] and abs(hit['side_m'])<=(121 if index==2 else 242)
                           and hit['point'][1]>=(75 if index==2 else 114))
    if gate.name=='redbow':
        hit['channel']=bridge_at(hit['point'])
    return hit


def passages(a,b,sport,next_index,tick,river=False,upper=False):
    """Order actual plane intersections, including backwards crossings and alternative lines."""
    out=[]
    if river:
        if next_index==len(river_gates.VALLEY):
            return next_index,out
        gate,hit=river_gates.transit(a,b,next_index,upper)
        if hit:
            classify(gate,hit,sport,next_index)
            hit.update(n=next_index+1,tick=tick,time_s=(tick+hit['fraction'])*DT,ordered=True)
            out.append(hit)
            next_index+=int(hit['credit'])
        return next_index,out
    for index,gate in enumerate(GATES[sport]):
        hit=gate.cross(a,b)
        if not hit:
            continue
        classify(gate,hit,sport,index)
        hit.update(n=index+1,tick=tick,time_s=(tick+hit['fraction'])*DT)
        out.append(hit)
    prior=-1
    for hit in sorted(out,key=lambda r:r['fraction']):
        hit['ordered']=hit['n']==next_index+1 and hit['fraction']>prior
        hit['credit']&=hit['ordered']
        if hit['credit']:
            next_index+=1
            prior=hit['fraction']
    return next_index,out


class Grip:
    """Reconstruct the release and hold barrier from sampled input, independent of flags."""
    def __init__(self):
        self.released=self.held=0
        self.opened=None

    def step(self,tick,unlocked,gas,clear=False):
        if self.opened is not None:
            return
        if clear or not unlocked:
            self.released=self.held=0
        if not unlocked:
            return
        if self.released<3:
            self.released=self.released+1 if gas<.1 else 0
            return
        self.held=self.held+1 if gas>=(.45 if self.held else .68) else 0
        if self.held==DEPLOY_HOLD:
            self.opened=tick


def same_seconds(events):
    """No merging by second. Keep individual events for seeing near-simultaneous faults."""
    groups=defaultdict(list)
    for event in events:
        groups[math.floor(event['time_s'])].append(event)
    return [sorted(group,key=lambda x:x['time_s']) for group in groups.values() if len(group)>1]


def rescue_origin(sport,stage,passed,river=False,upper=False,falls=False):
    if sport==4:
        return (LAUNCH,(212,450,704),(97,329,388),(-46,177,0))[stage]
    if not stage:
        return PLANE_START
    if river and stage>=8:
        x,y,z=river_gates.target(stage-1,upper).center
        return x,y+9,z
    x,y,z=GATES[sport][stage-1].center
    if stage==2:
        return (0,23 if passed[1]['channel']=='under' else 97,38)
    if falls and stage==3:
        return x,y+3,z
    return x,y+11,z


def inspect_run(run,pairs,events=(),grid=None,reference=False,recovery_fee=0,falls=False,foil=False):
    events=list(events)
    get=lambda name:[fields(v) for k,v in events if k==name]
    begins=get('begin')
    mode=begins[0].get('mode') if len(begins)==1 else None
    river=bool(len(begins)==1 and begins[0].get('sport')=='3' and begins[0].get('full')=='True')
    ridge=bool(len(begins)==1 and begins[0].get('sport')=='4' and begins[0].get('full')=='True')
    wing_finish=5 if ridge else 3
    unlock=2 if ridge else 3
    canopy=ridge_gates.Canopy()
    canopy_checks=0
    max_canopy_error=0.
    upper=False
    finishes=get('finish')
    issues={}
    review=set()
    gates=[]
    near=[]
    incidents=[]
    src=Counter()
    grip=Grip()
    min_clear=min_surface=min_box=None
    max_position=peak_speed=bank_limit=0
    inverted=backward=stage=hits=jumps=reset_count=steps=0
    landing=opening=previous=last_vel=sport=None
    end=None
    probes=0
    mesh_min=river_min=None
    worst_probe=None
    first=None
    awaiting=None
    rounds=[]
    full_ticks=[]
    touchdowns=[]
    resets_by_step=[]
    measured={}
    event_ticks={int(fields(v)['tick'])-1 for k,v in events
                 if k in ('air-fault','wing-fault','air-gate','wing-pull','wing-open')}
    def flag(problem):
        issues.setdefault(problem,i)
    def incident(tick,name,**values):
        incidents.append(dict(tick=tick,time_s=(tick+1)*DT,type=name,**values))
    for i,(f,r) in enumerate(pairs):
        if f is None or r is None:
            raise ValueError('The flight and axes streams have different lengths')
        if sport is None:
            sport=int(f['sport'])
            if sport not in (3,4):
                raise ValueError('Flight logs must contain sport 3 or 4')
            if begins and (len(begins)!=1 or int(begins[0]['sport'])!=sport):
                flag('flight_begin_mismatch')
            previous=PLANE_START if sport==3 else LAUNCH
        if any((int(row['run']),int(row['tick']),int(row['sport']))!=(run,i,sport) for row in (r,f)):
            raise ValueError('Expected one contiguous (run, tick, sport) trace')
        if landing is not None:
            flag('advanced_after_landing')
        steps=i+1
        p=tuple(num(f[k]) for k in 'xyz')
        v=tuple(num(f['v'+k]) for k in 'xyz')
        bank,clearing=num(f['bank']),num(f['clearance'])
        if i in event_ticks:
            measured[i]=(clearing,math.hypot(p[0]-MEADOW[0],p[2]-MEADOW[2]))
        reported,flags=int(f['next']),int(f['flags'])
        if flags<0 or flags>15:
            flag('unknown_flags')
        if not 0<=reported<=(44 if river else wing_finish if sport==4 else len(GATES[sport])):
            flag('invalid_next')
        jump,open_now,ground,hit=(bool(flags&m) for m in (JUMP,OPEN,GROUND,HIT))
        if i==0:
            first=dict(flags=flags,next=reported,clear=int(r['clear']),resets=int(r['resets']),
                       turn=num(r['steer']),pitch=num(r['pitch']),gas=num(r['throttle']))
        if awaiting is not None and not jump:
            flag('failed_recovery_after_contact_or_miss')
        awaiting=None
        if sport==3 and (open_now or ground):
            flag('unexpected_plane_landing_or_canopy')
        if ground and hit:
            flag('landed_and_crashed')
        if not reference and hit and clearing>.0001:
            flag('contact_above_surface')
        if hit:
            hits+=1
            incident(i,'contact')
            awaiting=i
        if jump:
            jumps+=1
            passed=[h for h in gates if h['credit']]
            previous=(ridge_gates.rescue(stage,passed,LAUNCH) if ridge else
                      rescue_origin(sport,stage,passed,river,upper,falls))
            incident(i,'reset',previous_gate=stage)
        reset=int(r['resets'])
        if reset<reset_count or (reset>reset_count)!=jump:
            flag('reset_series_disagrees')
        if jump and (not int(r['clear']) or (r['source'] in REAL and any(controlled(r)))):
            flag('manual_input_retained_on_reset')
        if hit!=(num(r['impact'])>.04):
            flag('impact_flag_disagrees')
        reset_count=reset
        resets_by_step.append(reset)
        turn,pitch,gas,brake=controlled(r)
        cleared=bool(int(r['clear']))
        if sport==4:
            if jump:
                grip=Grip()
                # Bank or later recovery includes a fully inflated, unscored pre-roll.
                opening=i-INFLATE if ridge and stage>=3 else None
                grip.opened=opening
            grip.step(i,stage>=unlock,gas,cleared)
            if open_now and opening is None:
                opening=i
                incident(i,'canopy')
                rounds.append(i)
            if open_now and i-opening+1==INFLATE:
                full_ticks.append(i)
            if open_now!=(grip.opened is not None):
                flag('canopy_release_or_hold_timing')
        # Audit the exported state independently of input. A corrupt trigger
        # and a corrupt landing flag must each be reported, even in one run.
        deployed=open_now and opening is not None and i-opening+1>=INFLATE
        settled=ridge and (ground or hit)
        if ridge:
            canopy.update(turn,pitch,brake,cleared or jump)
            if abs(num(r['applied'])-(0 if settled else canopy.turn))>.0001:
                flag('ridge_steering_disagrees')
            if settled and (any(v) or num(r['speed_mps'])!=0):
                flag('nonzero_after_ridge_contact')
            if deployed and last_vel and not jump:
                prediction=canopy.velocity(last_vel,bank,previous[2])
                if settled:
                    # Preserve observed X/Z for the integration test. Only Y was
                    # snapped to the landing surface, before the log was written.
                    height=previous[1]+prediction[1]*DT
                    if grid:
                        floor=grid.floor(p)
                        if floor is None or abs(p[1]-floor-.96)>.003:
                            flag('wrong_settled_height')
                    # On the level part of the grass pad the final centre is
                    # lower than either half-step or shoulder, so it must set
                    # the signed clearance, even in traces without a survey.
                    if (ground and math.hypot(p[0]-MEADOW[0],p[2]-MEADOW[2])<38 and
                        (abs(p[1]-(MEADOW[1]+.96))>.003 or abs(height-p[1]-clearing)>.003)):
                        flag('ridge_contact_projection')
                    v=prediction
                    p=(p[0],height,p[2])
                else:
                    canopy_checks+=1
                    residual=math.dist(prediction,v)
                    max_canopy_error=max(residual,max_canopy_error)
                    if residual>.001:
                        flag('canopy_velocity_mismatch')
            elif settled:
                flag('unverifiable_ridge_impact')
        speed=math.hypot(*v)
        peak_speed=max(speed,peak_speed)
        if speed>(77 if sport==3 else WING_SPEED)+.001:
            flag('speed_limit')
        bank_limit=max(abs(bank),bank_limit)
        if abs(bank)>=90:
            inverted+=1
            flag('inverted_attitude')
        elif abs(bank)>(61.881 if sport==3 else 84.001):
            flag('bank_limit_or_units')
        if river and stage>=8 and stage<44:
            nx,nz=river_gates.target(stage,upper).normal
            if nx*v[0]+nz*v[2]<-.001:
                backward+=1
        elif v[2]*(1 if sport==3 else -1)<-.001:
            backward+=1
        if not reference or (not hit and not ground):
            expected=tuple(q+u*DT for q,u in zip(previous,v))
            error=math.dist(expected,p)
            max_position=max(max_position,error)
            if error>.003:
                flag('wrong_rescue_position' if jump else 'unmarked_teleport_or_velocity_mismatch')
            if not settled and abs(num(r['speed_mps'])-speed)>.008:
                flag('speed_disagrees_with_axes')
            if clearing<-.001 and not (hit or ground):
                flag('penetration_without_contact')
        if min_clear is None or clearing<min_clear['m']:
            min_clear=dict(tick=i,m=clearing)
        if grid:
            height=grid.floor(p,reference=reference)
            if height is None:
                review.add('outside_elevation_field')
            elif min_surface is None or p[1]-height<min_surface['m']:
                min_surface=dict(tick=i,m=p[1]-height)
            if height is not None and p[1]<height-.15 and not (hit or ground):
                flag('below_measured_surface')
            if grid.obstacles:
                since=i-opening+1 if opening is not None and open_now else int(open_now)
                d=plane_probe(p,v,bank,grid,foil) if sport==3 else wing_probe(previous,p,v,since,grid)
                if d is not None:
                    probes+=1
                    if mesh_min is None or d<mesh_min['m']:
                        mesh_min=dict(tick=i,m=d)
                    if river and stage>=8 and (river_min is None or d<river_min['m']):
                        river_min=dict(tick=i,m=d)
                    err=abs(d-clearing)
                    if worst_probe is None or err>worst_probe['error_m']:
                        worst_probe=dict(tick=i,error_m=err,expected_m=d,recorded_m=clearing)
                    if err>.035:
                        review.add('surface_grid_or_clearance_disagrees')
                    if d<-.04 and not hit and not ground:
                        flag('negative_measured_probe_without_hit')
        if r['source'] not in REAL|GENERATED:
            raise ValueError('Unexpected control source')
        src[r['source']]+=1
        if not jump and not hit:
            expected,found=(ridge_gates.passage(previous,p,stage,i,deployed) if ridge else
                            passages(previous,p,sport,stage,i,river,upper))
            for h in found:
                if h['gate']=='redbow' and h['channel']=='conflict':
                    flag('bridge_center_conflict')
                if min(abs(h.get(key,1)) for key in ('edge_m','core_edge_m','outer_edge_m'))<.05:
                    near.append({'tick':i,'gate':h['gate'],'edge_m':h['edge_m'],'core_edge_m':h.get('core_edge_m')})
                if not h['forward']:
                    incident(i,'reverse',gate=h['gate'])
                if h['ordered'] and h['forward'] and not h['credit']:
                    incident(i,'outside',gate=h['gate'])
                    awaiting=i
                if h['credit']:
                    if river and h['n']==20:
                        upper=h['gate']=='ridge20'
                    incidents.append(dict(tick=i,time_s=h['time_s'],type='transit',gate=h['gate']))
                gates.append(h)
            if expected!=reported:
                flag('gate_order_direction_or_credit')
            stage=expected
        elif reported!=stage:
            flag('teleport_or_collision_awarded_gate')
        if not jump and not hit:
            env=bridge_envelope(p,v,bank,sport)
            if env is not None and (min_box is None or env['safe_box_m']<min_box['safe_box_m']):
                min_box=dict(tick=i,**env)
        if sport==4:
            if 'sector' in r and int(r['sector'])!=int(stage>=2)+int(stage>=(4 if ridge else 3)):
                flag('wing_sector_disagrees')
            if ground or hit:
                radius=math.hypot(p[0]-MEADOW[0],p[2]-MEADOW[2])
                sink=max(0,-v[1])
                expected_success=(stage==wing_finish and radius<=42 and deployed
                                  and open_now and abs(bank)<30 and 0<sink<6.8 and speed<16.6)
                touchdowns.append(dict(tick=i,radius_m=radius,speed_mps=speed,sink_mps=sink,bank_deg=bank,
                                       success=ground,expected_success=expected_success))
                if not reference and expected_success!=ground:
                    flag('landing_condition_mismatch')
                if clearing>.0001:
                    flag('contact_above_surface')
            if ground:
                landing=dict(tick=i,radius_m=radius,previous_speed_mps=math.hypot(*last_vel) if last_vel else None,
                         previous_sink_mps=-last_vel[1] if last_vel else None)
                incident(i,'landed')
                if stage!=wing_finish or not deployed or not open_now:
                    flag('landing_without_full_canopy')
                if radius>42.01 or abs(bank)>=30:
                    flag('landing_not_in_meadow_or_overbanked')
                end=True
        if sport==3 and stage==(44 if river else 8):
            if end is not None:
                flag('advanced_after_finish')
            end=True
        if abs(bank)>1 and (last_vel is not None) and not (jump or hit or ground):
            # A heading change is independent of the rendered attitude.
            old=math.atan2(last_vel[0],last_vel[2])
            yaw=math.atan2(v[0],v[2])-old
            if sport==3 and speed>=19:
                expected_bank=math.degrees(math.atan(math.remainder(yaw,math.tau)*math.hypot(*last_vel)/(1.52*9.81*DT)))
                if abs(expected_bank-bank)>.1:
                    flag('plane_bank_heading_or_units')
        previous,last_vel=p,v
    if not steps:
        raise ValueError('No flight samples')
    if min_box and min_box['safe_box_m']<=0:
        review.add('broad_phase_envelope_needs_mesh_check')
    if grid is None:
        review.add('no_same_run_terrain_grid')
    elif not reference and not grid.obstacles:
        review.add('missing_obstacle_mask')
    elif not reference and probes!=steps:
        review.add('incomplete_clearance_coverage')
    if near:
        review.add('near_gate_edge')
    if not mode:
        review.add('no_mode')
    if finishes and not end:
        flag('result_without_flight_completion')
    if end and not finishes and not reference:
        review.add('no_finish_record')
    if hits:
        review.add('contacts_present')
    passed=[g for g in gates if g['credit']]
    misses=sum(not h['core'] for h in passed)
    if len(finishes)==1:
        penalty=misses*1.5+reset_count*recovery_fee if mode=='timed' else 0
        if abs(num(finishes[0]['penalty'])-penalty)>.001:
            flag('precision_penalty')
    if not reference:
        check_events(events,sport,gates,incidents,measured,touchdowns,rounds,full_ticks,
                     mode,recovery_fee,resets_by_step,peak_speed,min_clear,issues,review,river,ridge)
    if river and (not isinstance(grid,RiverMesh) or grid.shore):
        review.add('missing_river_triangles')
    return dict(run=run,sport=sport,steps=steps,sources=dict(src),completed=bool(end),credited=stage,
            minimum_reconstructed_clearance=mesh_min,minimum_upstream_clearance=river_min,
            tributary=('ridge' if upper else 'river') if river and stage>=20 else None,
            bank_route=passed[2]['gate'] if ridge and stage>=3 else None,
            canopy_velocity_checks=canopy_checks,max_canopy_velocity_residual_mps=max_canopy_error,
            missed_core=misses,crossings=gates,near_edges=near,contacts=hits,teleports=jumps,
            inverted_steps=inverted,opposing_steps=backward,canopy_steps=rounds,landing=landing,first_sample=first,
            full_canopy_steps=full_ticks,touchdowns=touchdowns,
            independently_checked_clearances=probes,worst_probe=worst_probe,
            minimum_clearance=min_clear,minimum_grid_center=min_surface,bridge_box_minimum=min_box,
            peak_speed_mps=peak_speed,peak_abs_bank_deg=bank_limit,max_step_residual_m=max_position,
            incidents=incidents,same_second_events=same_seconds(incidents),first_issue_tick=issues,
            issues=sorted(issues),review=sorted(review))


def analyze_files(directory,simulated=False,version=None):
    locked=['trace.csv','inputs.csv'] if simulated else ['fly.csv','axes.csv','events.tsv','frames.csv']
    offscreen=False
    if not simulated:
        markers=[e for e in rows(directory/'events.tsv','frame run type value') if e['type']=='offscreen']
        offscreen=bool(markers)
        if offscreen:
            if (len(markers)!=1 or 'not a performance sample' not in markers[0]['value']
                    or (directory/'frames.csv').exists()):
                raise ValueError('Ambiguous offscreen evidence')
            locked[-1]='logic.csv'
            if next(rows(directory/'logic.csv','frame run input phase'),None) is None:
                raise ValueError('Missing offscreen data')
        elif (directory/'logic.csv').exists():
            raise ValueError('Unexpected logic file')
    terrain=STORE/'0.1.18/firn-b/surface.bin' if simulated else directory/'surface.bin'
    if not simulated:
        locked.extend(k for k in ('surface.bin','obstacles.bin','river-triangles.bin','shore.bin')
                      if safe(directory/k).is_file())
    manifest={k:digest(directory/k) for k in locked}
    token=None if simulated else re.match(r'(\d+)\.(\d+)\.(\d+)',version or directory.parent.name)
    revision=tuple(map(int,token.groups())) if token else (0,0,0)
    charge=0 if simulated else flight_recovery_fee(version or directory.parent.name)
    grid=Grid(terrain) if safe(terrain).is_file() else None
    if grid and 'obstacles.bin' in locked:
        grid.obstacles=Grid(directory/'obstacles.bin',True)
    if grid and ('river-triangles.bin' in locked or 'shore.bin' in locked):
        shore='river-triangles.bin' not in locked
        cells=corridor(tuple(num(r[k]) for k in 'xyz') for r in rows(directory/'fly.csv',FLIGHT))
        grid=RiverMesh(directory/('shore.bin' if shore else 'river-triangles.bin'),cells,grid,shore=shore)
        if not shore and revision>=(0,1,43) and not grid.kinds[4]:
            raise ValueError('Expected rock and ice triangles')
    evidence=defaultdict(list)
    if not simulated:
        for e in rows(directory/'events.tsv','frame run type value'):
            if e['type'] in ('begin','finish','split','air-gate','air-miss','air-fault','bridge','min-clearance','tributary',
                              'wing-gate','wing-miss','wing-pull','wing-open','wing-fault','wing-touch','hit','reset'):
                evidence[int(e['run'])].append((e['type'],e['value']))
    flights=itertools.groupby(rows(directory/locked[0],FLIGHT),lambda r:int(r['run']))
    controls=itertools.groupby((r for r in rows(directory/locked[1],AXES) if int(r['sport']) in GATES
                        and r['source']!='tour'),lambda r:int(r['run']))
    trials=[]
    foil=not simulated and any(e['type']=='airframe' and e['value']=='scout-wing-2'
                               for e in rows(directory/'events.tsv','frame run type value'))
    for a,b in itertools.zip_longest(flights,controls):
        if a is None or b is None or a[0]!=b[0] or (trials and a[0]<=trials[-1]['run']):
            raise ValueError('Missing or duplicate flight runs')
        trial=inspect_run(a[0],itertools.zip_longest(a[1],b[1]),evidence[a[0]],grid,simulated,charge,
                          falls=revision>=(0,1,42),foil=foil)
        trials.append(trial)
    if not trials or any(digest(directory/k)!=h for k,h in manifest.items()):
        raise ValueError('Missing flights or evidence changed during review')
    issues=sorted({x for r in trials for x in r['issues']})
    mesh=None
    if isinstance(grid,RiverMesh):
        mesh=dict(source='ZHS1 near water' if grid.shore else 'ZHY1 full river',
                  groups=dict(grid.kinds),triangles=dict(grid.summary),queries=grid.queries,holes=grid.holes,
                  first_hole=grid.first_hole,topmost_sources=dict(grid.sources),
                  key=['near grid','horizon','river','lake or falls','rocks, ice or structures','obstacle mask'])
    return dict(session=directory.name,simulation_fixture=simulated,offscreen=offscreen,
                performance_verified=False,sha256=manifest,render_mesh=mesh,
                status='fail' if issues else 'review' if all(r['completed'] for r in trials) else 'partial',
                issues=issues,runs=trials,physical_iphone_verified=False)


def inspect(case):
    version,root=locate(case)
    result=analyze_files(root,version=version)
    result['identity']=identity(version)
    return result


def main():
    ap=argparse.ArgumentParser(description=__doc__)
    choice=ap.add_mutually_exclusive_group(required=True)
    choice.add_argument('session',nargs='?',help='version/session within Evidence, use after app exit')
    choice.add_argument('--wing-reference',action='store_true')
    choice.add_argument('--fixture',action='store_true',help='offline locked 120 Hz flight samples')
    args=ap.parse_args()
    try:
        if args.wing_reference:
            from wing_reference import reference
            result=reference()
        elif args.fixture:
            result=analyze_files(STORE/'QA/air-model-b',True)
        else:
            result=inspect(args.session)
    except (ValueError,KeyError,IndexError,ArithmeticError,EOFError,OSError,csv.Error,struct.error) as e:
        print('Incomplete flight evidence ('+type(e).__name__+').',file=sys.stderr)
        return 2
    print(json.dumps(result,indent=2,ensure_ascii=False,allow_nan=False))
    return {'fail':1,'partial':2,'review':3,'reference_review':3}[result['status']]


if __name__=='__main__':
    sys.exit(main())

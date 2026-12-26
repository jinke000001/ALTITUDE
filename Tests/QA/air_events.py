"""Cross-check app event claims against independently reconstructed flights."""
from math import dist
from sports import fields,num


def check_events(events,sport,crossings,incidents,measured,touches,opens,full,mode,charge,
                 reset_steps,peak,min_clear,issues,review,river=False,ridge=False):
    get=lambda key:[fields(value) for name,value in events if name==key]
    def bad(key,tick=-1):
        issues.setdefault(key,tick)
    if not events:
        review.add('no_event_claims')
        return
    prefix='air' if sport==3 else 'wing'
    seen=[(k,fields(v)) for k,v in events if k in (prefix+'-gate',prefix+'-miss')]
    # Ridge records a failed transit as wing-fault only, with no wing-miss.
    actual=[h for h in crossings if h['ordered'] and h['forward'] and (not ridge or h['credit'])]
    passed=[h for h in actual if h['credit']]
    if len(seen)!=len(actual):
        bad('crossing_count_mismatch')
    for (tag,e),h in zip(seen,actual):
        k=h['tick']
        if (int(e['tick'])!=k+1 or int(e['n'])!=h['n'] or tag.endswith('-gate')!=h['credit']
             or e['inside']!=str(h['inside']) or sport==3 and e['core']!=str(h['core'])
             or dist(tuple(num(e[c]) for c in 'xyz'),h['point'])>(.01 if river and h['n']>8 else .001)):
            bad('gate_event_geometry_or_timing',k)
    if river:
        fork=[v for k,v in events if k=='tributary']
        expected=['ridge' if h['gate']=='ridge20' else 'river' for h in passed if h['n']==20]
        if fork!=expected:
            bad('branch_choice_mismatch')
    split_at=(8,23) if river else (2,4) if sport==3 or ridge else (2,3)
    splits=get('split')
    if len(splits)!=sum(n<=len(passed) for n in split_at):
        bad('split_count')
    def counts(e,n,t):
        absent=sum(not h['core'] for h in passed[:n])
        if (int(e['gates']),int(e['core']),int(e['misses']))!=(n,n-absent,absent):
            bad('cumulative_gate_counts',t)
        if sport==3 and n>=2 and len(passed)>=2 and e.get('bridge')!=passed[1]['channel']:
            bad('bridge_line',t)
        if ridge and e.get('bank')!=('none' if n<3 or len(passed)<3 else passed[2]['gate']):
            bad('bank_route_mismatch',t)
        due=(absent*1.5+reset_steps[t]*charge) if mode=='timed' else 0
        if abs(num(e['time'])-(t+1)/120)>.00061 or abs(num(e['score'])-((t+1)/120+due))>.00061:
            bad('flight_clock_or_fee',t)
    for i,(e,n) in enumerate(zip(splits,split_at)):
        if len(passed)<n:
            break
        t=passed[n-1]['tick']
        if int(e['n'])!=i+1 or int(e['tick'])!=t+1:
            bad('split_wrong_gate_or_tick',t)
        counts(e,n,t)
    fault_rows=get(prefix+'-fault')
    jumps={r['tick'] for r in incidents if r['type']=='reset'}
    fault_ticks={int(e['tick'])-1 for e in fault_rows}
    if len(fault_rows)!=len(fault_ticks) or not fault_ticks.issubset(measured):
        bad('duplicate_or_invalid_fault')
    for e in fault_rows:
        t=int(e['tick'])-1
        if t in measured and abs(num(e['clearance'])-measured[t][0])>.001:
            bad('fault_clearance_mismatch',t)
    if any(r['tick'] not in fault_ticks for r in incidents if r['type'] in ('contact','outside')):
        bad('unreported_contact_or_failed_transit')
    for tick in fault_ticks:
        if tick+1 not in jumps:
            if tick+1<len(reset_steps):
                bad('missing_post_fault_reset',tick)
            else:
                review.add('trace_ends_immediately_after_fault')
    if sport==3:
        bridge=get('bridge')
        if len(passed)>=2:
            h=passed[1]
            if (len(bridge)!=1 or bridge[0].get('line')!=h['channel']
                    or abs(num(bridge[0]['altitude'])-h['point'][1])>.0052):
                bad('bridge_channel_or_altitude',h['tick'])
            elif h['tick'] not in measured or abs(num(bridge[0]['clearance'])-measured[h['tick']][0])>.0052:
                bad('bridge_clearance_mismatch',h['tick'])
        elif bridge:
            bad('premature_bridge_claim')
        minima=[num(v) for k,v in events if k=='min-clearance']
        if minima and (len(minima)!=1 or abs(minima[0]-min_clear['m'])>.0052):
            bad('minimum_clearance_mismatch',min_clear['tick'])
    else:
        for name,observed in (('wing-pull',opens),('wing-open',full)):
            if [int(e['tick'])-1 for e in get(name)]!=observed:
                bad(name+'_timing')
            for e in get(name):
                t=int(e['tick'])-1
                if t not in measured or abs(num(e['range'])-measured[t][1])>.001:
                    bad('canopy_range_mismatch',t)
        logged=get('wing-touch')
        if len(logged)!=len(touches):
            bad('touch_event_count')
        for e,h in zip(logged,touches):
            if (int(e['tick'])!=h['tick']+1 or e['success']!=str(h['success']) or
                    any(abs(num(e[key])-h[metric])>.001 for key,metric in
                        [('speed','speed_mps'),('sink','sink_mps'),('bank','bank_deg'),('r','radius_m')])):
                bad('approach_data_mismatch',h['tick'])
    endings=get('finish')
    if len(endings)>1:
        bad('duplicate_finish')
    for e in endings:
        t=len(reset_steps)-1
        counts(e,44 if river else 8 if sport==3 else 5 if ridge else 3,t)
        if (int(e['reset'])!=reset_steps[-1] or int(e['hits'])!=sum(r['type']=='contact' for r in incidents)):
            bad('finish_contact_or_recovery_count',t)
        if sport==3 and abs(num(e['exit'])-peak*1.94384)>.051:
            bad('peak_airspeed_metric',t)
        if ridge and (num(e['speed'])!=0 or not touches or abs(num(e['offset'])-touches[-1]['radius_m'])>.0051):
            bad('ridge_finish_pose',t)
        if sport==4 and (not touches or e.get('landed')!='True' or
                abs(num(e['exit'])-touches[-1]['radius_m'])>.051 or
                abs(num(e['sink'])-touches[-1]['sink_mps'])>.0051):
            bad('landing_summary_mismatch',t)

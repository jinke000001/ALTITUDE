"""Analysis of filtered Metal signposts. Treat missing samples as unknown, never zero."""
import bisect
import csv
from datetime import datetime
import gzip
import json
import math
import re
from collections import defaultdict, namedtuple
from statistics import median

Frame = namedtuple("Frame","start_ms end_ms dt_ms begin_tick end_tick layer drawable gpu_ms detached")
GOALS = {"fps_min":58, "p95_ms_max":18.5, "p99_ms_max":33.5, "stall_ms":50}
SOURCE = "macOS com.apple.FramePacing OnGlassDrawableInterval"
USAGE = "Independent process-local Metal signposts; gameplay phase boundaries from player clocks"
SPORTS = {'rally':('0','rally'), 'ski':('1','ski'), 'bike':('2','bike'),
          'bike-tour':('2','bike','bike-tour'), 'plane':('3','plane'),
          'plane-tour':('3','plane','plane-tour'), 'wing':('4','wing','wings'),
          'wings':('4','wing','wings'), 'lab':('6','lab')}


def num(v):
    val = float(v)
    if not math.isfinite(val):
        raise ValueError("Non-finite number")
    return val


def field(text, pattern, conv=int, default=None):
    match = re.search(pattern, text)
    return conv(match[1]) if match else default


def json_stream(path):
    # macOS 27.3 reports pretty-printed records even though the CLI advertises NDJSON.
    content = path.read_text()
    decoder = json.JSONDecoder()
    pos = 0
    while pos < len(content):
        if content[pos].isspace():
            pos += 1
        else:
            value, pos = decoder.raw_decode(content, pos)
            yield value


def read_events(root, meta, issues):
    scale = meta['timebase'][0]/meta['timebase'][1]*1e-6  # ms per Mach tick
    layers = defaultdict(list)
    metadata = defaultdict(list)
    missed = []
    with gzip.open(root/'events.ndjson.gz','rt') as src:
        for line in src:
            event = json.loads(line)
            if event['processID'] != meta['pid']:
                raise ValueError("PID mismatch")
            name = event['signpostName']
            message = event['eventMessage']
            layer = event['signpostID']
            if name == 'CAMetalLayerClientSystemResourceUsage':
                continue
            if name == 'SkippedFrameStats':
                missed.append({"layer":layer, "timestamp":event["timestamp"],
                               "skipped":field(message, r"Frames \(count, frames\)\s*=\s*(\d+)")})
                continue
            if name not in ('OnGlassDrawableInterval','CAMetalLayerMetadata'):
                continue
            try:
                emitted = datetime.strptime(event['timestamp'],'%Y-%m-%d %H:%M:%S.%f%z').timestamp()*1000
                begin, end = map(int,re.findall(r'(?:begin|end)_time\D+(\d+)',message))
                if end+1 < begin:
                    raise ValueError('invalid ticks')
                start_ms = emitted + (begin-event['machTimestamp'])*scale
                end_ms = emitted + (end+1-event['machTimestamp'])*scale
                if name=='CAMetalLayerMetadata':
                    size = [field(message,r'Width[^\n]*?:\s*(\d+)'),
                            field(message,r'Height[^\n]*?:\s*(\d+)')]
                    metadata[layer].append(dict(start_ms=start_ms,end_ms=end_ms,size=size))
                    continue
                drawable = field(message, r'Drawable ID\s*=\s*(\w+)', lambda x:int(x,0))
                gpu = field(message, r'Total On-GPU Time\s*=\s*([0-9.]+)ms',num)
                detached = field(message,r'Detached\s*=\s*(\d+)')
                layers[layer].append(Frame(start_ms,end_ms,(end+1-begin)*scale,
                                            begin,end,layer,drawable,gpu,detached))
            except (KeyError,TypeError,ValueError):
                issues.append('unreadable_frame_signpost')
    for rows in layers.values():
        rows.sort(key=lambda x:(x.begin_tick,x.end_tick))
    return layers, metadata, missed


def read_pixel_sizes(root, meta):
    samples, error = [], None
    src = root/'metal.jsonstream'
    try:
        for data in json_stream(src):
            if data.get("PID") != meta['pid']:
                raise ValueError("PID mismatch")
            for layer in data["Layers"]:
                cfg = layer['Configuration']
                stats = layer['Performance Stats']
                samples.append({"start_ms":datetime.fromisoformat(stats['Start Date'].replace('Z','+00:00')).timestamp()*1000,
                                "end_ms":datetime.fromisoformat(stats['End Date'].replace('Z','+00:00')).timestamp()*1000,
                                "size":[cfg["Width (pixels)"],cfg["Height (pixels)"]]})
    except (OSError, ValueError, KeyError, TypeError) as e:
        error = type(e).__name__
    return samples, error


def quantile(seq, p):
    # Nearest rank. Assess raw values before any formatting or rounding.
    return seq[math.ceil(p*len(seq))-1]


def timing(milliseconds):
    if not milliseconds:
        return None
    seq = sorted(milliseconds)
    seconds = math.fsum(seq)/1000
    if seconds<=0:
        return None
    result = dict(count=len(seq), duration_s=seconds, fps=len(seq)/seconds,
                  p50_ms=quantile(seq,0.5),p95_ms=quantile(seq,0.95),p99_ms=quantile(seq,0.99),
                  max_ms=seq[-1],ge50ms=sum(x>=GOALS['stall_ms'] for x in seq))
    result["thresholds_met"] = (result['fps']>=GOALS['fps_min'] and
                               result['p95_ms']<=GOALS['p95_ms_max'] and
                               result['p99_ms']<=GOALS['p99_ms_max'])
    return result


def continuity(frames):
    return [{"after_tick":a.end_tick, "next_tick":b.begin_tick, "at_ms":a.end_ms,
             "clock_gap_ms":b.start_ms-a.end_ms}
            for a,b in zip(frames,frames[1:])
            if a.end_tick+1 != b.begin_tick or abs(b.start_ms-a.end_ms)>1]


def probe_summary(root, layers):
    with (root/'probe.csv').open() as f:
        all_rows = list(csv.DictReader(f))
    presented = sorted((num(x['presented_s']), int(x['drawable']),
                        num(x['callback_unix_ms'])-1000*(num(x['callback_s'])-num(x['presented_s'])))
                       for x in all_rows if num(x['presented_s'])>0)
    frames = next(iter(layers.values())) if len(layers)==1 else []
    ref = [(x[1], (y[0]-x[0])*1000, y[2]) for x,y in zip(presented,presented[1:])]
    pairs = list(zip(frames,ref))
    id_mismatch = sum(x.drawable!=y[0] for x,y in pairs)
    dt_error = max((abs(x.dt_ms-y[1]) for x,y in pairs),default=None)
    wall_error = max((abs(x.end_ms-y[2]) for x,y in pairs),default=None)
    gaps = continuity(frames)
    stalls = [x.dt_ms for x in frames if x.dt_ms>=50]
    ok = (len(all_rows)==300 and len(frames)==len(ref)>0 and not id_mismatch and not gaps
          and dt_error<0.01 and wall_error<1.0 and len(stalls)>=2 and max(stalls)>=170)
    return dict(status="pass" if ok else "fail", callbacks=len(all_rows),presented=len(presented),
                intervals=len(frames),reference_intervals=len(ref),drawable_mismatches=id_mismatch,
                max_dt_error_ms=dt_error,max_clock_error_ms=wall_error, discontinuities=gaps,
                injected_gap_check_ms=stalls,comparison='MTLDrawable.presentedTime vs external tick duration')


def read_gameplay(path):
    required = {'frame','unix_ms','realtime_s','dt_ms','sport','distance_m','speed_mps','run','input','phase'}
    spans, active, total = [], None, 0
    first_logged, countdown = None, None
    with path.open(encoding='utf-8-sig') as src:
        reader = csv.DictReader(src)
        if not required.issubset(reader.fieldnames or []):
            raise ValueError('Missing columns: '+','.join(sorted(required-set(reader.fieldnames or []))))
        for row in reader:
            total+=1
            now = num(row['unix_ms'])
            if first_logged is None:
                first_logged=now
            phase = row['phase'].strip().lower()
            if phase != 'play':
                if active:
                    active['exit_phase']=phase
                    active['exit_ms']=now
                if phase=='countdown' and countdown is None:
                    countdown=now
                elif phase!='countdown':
                    countdown=None
                active = None
                continue
            for key in ('unix_ms','realtime_s','dt_ms','distance_m','speed_mps'):
                row[key] = num(row[key])
            row['frame'] = int(row['frame'])
            key = row['sport'],row['run']
            if active is None or active['key'] != key:
                active = {'key':key, 'rows':[], 'first_logged':first_logged,'countdown_ms':countdown}
                spans.append(active)
                countdown=None
            active['rows'].append(row)
    return spans, total


def launch_timing(meta, spans, layers):
    # Process launch is not a guarantee of cold system or shader caches.
    ready=meta.get('monitor',{}).get('filter_before_exec',False)
    launch=meta.get('start_unix_ms')
    first=min((f.start_ms for fs in layers.values() for f in fs),default=None)
    first_logged=spans[0]['first_logged'] if spans else None
    control=spans[0]['rows'][0]['unix_ms'] if spans else None
    def delta(t):
        return t-launch if t is not None and launch is not None and t>=launch else None
    services = meta.get('launch_method') == 'launchservices'
    return {'filter_before_exec':ready and not services,'cache_state':'unknown',
            'to_first_observed_metal_ms':delta(first),
            'to_first_logged_frame_ms':delta(first_logged),'to_first_play_ms':delta(control),
            'first_observed_metal_unix_ms':first,
            'scope':('Launch Services request to first observed presentation. PID filter attaches after launch. '
                     'Early frames may be missing.' if services else
                     'Process exec to earliest observed Metal layer. May be splash or gameplay.')}


def actual_sizes(entries, lo, hi):
    return sorted({tuple(row["size"]) for row in entries
                   if row["end_ms"]>lo and row["start_ms"]<hi and all(row["size"])})


def reported_sizes(rows,prefix):
    a,b = prefix+'_w',prefix+'_h'
    return sorted({(int(r[a]),int(r[b])) for r in rows if r.get(a) and r.get(b)
                   and int(r[a])>0 and int(r[b])>0})


def memory_stats(samples, start, end):
    group = [(ms,foot/(1024**2)) for ms,foot in samples if start <= ms <= end]
    if not group:
        return None
    span = min(5000, (end-start)/2)
    return dict(count=len(group), start_mib=group[0][1], end_mib=group[-1][1],
                max_mib=max(x[1] for x in group),
                first_median_mib=median([v for t,v in group if t <= start+span] or [group[0][1]]),
                last_median_mib=median([v for t,v in group if t >= end-span] or [group[-1][1]]))


def evaluate_span(rows, index, meta, layers, metadata, pixels, memory, writer, boundary=None):
    times = [r['unix_ms'] for r in rows]
    lo,hi = times[0],times[-1]
    issues, warnings = [], []
    path=meta.get('path')
    if path in SPORTS and str(rows[0]['sport']).lower() not in SPORTS[path]:
        issues.append('actual_sport_does_not_match_requested_path')
    if boundary:
        # The transition frame is labelled "result" by LateUpdate even when its
        # simulation crossed the finish line. Include the last controlled gap.
        hi=boundary.get('exit_ms',hi)
        if path!='manual':
            if str(rows[0]['run'])!=str(index):
                issues.append('run_index_not_1_based_in_order')
            if boundary.get('exit_phase')!='result':
                issues.append('no_result_transition_after_controlled_run')
    if hi <= lo or any(b<a for a,b in zip(times,times[1:])):
        issues.append("gameplay_clock_not_monotonic")
    if meta.get('path')=='rally' and not 60000<=hi-lo<=90000:
        warnings.append("rally_outside_60_to_90_seconds")
    if meta.get('path') in ('bike-tour','plane-tour') and hi-lo < 60000-1000/GOALS['fps_min']:
        warnings.append("tour_shorter_than_60_seconds_check_completeness")
    if any(b['frame']-a['frame'] != 1 for a,b in zip(rows,rows[1:])):
        warnings.append("nonconsecutive_game_frame_ids")
    output, internal = reported_sizes(rows,'output'),reported_sizes(rows,'internal')
    result = dict(index=index, attempt="first" if index==1 else "repeat", sport=rows[0]['sport'],
                  run=rows[0]['run'],input=sorted({r['input'] for r in rows}), gameplay_rows=len(rows),
                  from_unix_ms=lo, until_unix_ms=hi, gameplay_s=(hi-lo)/1000,issues=issues,warnings=warnings,
                  internal_pixels=internal,player_output=output,footprint=memory_stats(memory,lo,hi),
                  engine_only=timing([x['dt_ms'] for x in rows]),stalls=[],on_glass=None)
    if boundary:
        result['exit_phase']=boundary.get('exit_phase')
        result['countdown_to_control_ms']=lo-boundary['countdown_ms'] if boundary.get('countdown_ms') is not None else None
        result['control_to_first_observed_presentation_ms']=None
    # Include each entire interval touching player control, including crossing boundary stalls.
    matched = {lid:[f for f in frames if f.end_ms>lo and f.start_ms<=hi]
               for lid,frames in layers.items()}
    active = {lid:seq for lid,seq in matched.items() if seq}
    result['active_layers']={str(k):len(v) for k,v in active.items()}
    if len(active)!=1:
        issues.append("missing_or_ambiguous_metal_layer")
        result['status']="incomplete"
        return result
    lid, frames = next(iter(active.items()))
    # This measures the first presentation *after* the timestamp, not end-to-end input latency.
    if boundary:
        result['control_to_first_observed_presentation_ms']=frames[0].end_ms-lo
    # A zero-width signpost (inclusive end + 1 == begin) represents no visible
    # duration. Preserve its ID and tick in the raw evidence, never count it as
    # an additional visual frame or let it improve the percentiles.
    result['zero_width_events'] = [{'drawable':f.drawable, 'tick':f.begin_tick}
                                  for f in frames if f.dt_ms==0]
    frames = [f for f in frames if f.dt_ms>0]
    if not frames:
        issues.append('no_positive_presentation_intervals')
        result['status']='incomplete'
        return result
    ms = [x.dt_ms for x in frames]
    result['on_glass']=timing(ms)
    result['coverage_edges_ms'] = [lo-frames[0].start_ms, frames[-1].end_ms-hi]
    if min(result['coverage_edges_ms']) < 0:
        issues.append("partial_metal_coverage")
    discontinuities = continuity(frames)
    if discontinuities:
        result['discontinuities'] = discontinuities
        issues.append("missing_or_discontinuous_ticks")
    # displaySyncEnabled=NO can produce Detached=1 on every valid interval.
    # Verified against 154/154 MTLDrawable.presentedTime pairs in 15-probe-unsynced.
    result['detached_flag_count']=sum(bool(x.detached) for x in frames)
    if not result['footprint']:
        warnings.append("no_memory_samples")
    sizes = actual_sizes(pixels, lo, hi)
    layer_dims = actual_sizes(metadata[lid], lo, hi)
    result['metal_output_pixels']=sizes
    result['metal_layer_metadata']=layer_dims
    if not sizes:
        issues.append('unknown_metal_output')
    elif (not meta['fullscreen'] and sizes != [(1920,1080)]) or len(sizes)!=1:
        issues.append("output_resolution_changed_or_not_1080p")
    elif (output and output!=sizes) or (layer_dims and layer_dims!=sizes):
        issues.append("reported_and_actual_resolution_differ")
    if meta['fullscreen']:
        builtin = [tuple(s['mode_px']) for s in meta.get('before',{}).get('displays',[]) if s['builtin']]
        if sizes != builtin:
            warnings.append('check_fullscreen_backing_size_on_internal_display')
    if not internal:
        warnings.append("unknown_internal_size")
    elif len(internal)!=1 or (meta['quality']=='native' and sizes and internal!=sizes):
        issues.append("unexpected_internal_resolution")
    elif meta['quality']=='scaled' and sizes and any(i>=s for i,s in zip(internal[0],sizes[0])):
        issues.append("scaled_not_lower_than_output")
    running_slow = longest = 0
    left = 0
    max_dt_sum = -1
    for n,f in enumerate(frames):
        frame_index = max(0, bisect.bisect_right(times,f.start_ms)-1)
        state = rows[frame_index]
        writer.writerow([index,state['sport'],state['run'],f.layer,f.drawable,f.begin_tick,f.end_tick,
                         f'{f.start_ms:.4f}',f'{f.end_ms:.4f}',f'{f.dt_ms:.7f}',f.gpu_ms,
                         state['frame'],state['distance_m'],state['speed_mps'],state['input']])
        if f.dt_ms>=GOALS['stall_ms']:
            result['stalls'].append(dict(at_s=(f.start_ms-lo)/1000,duration_ms=f.dt_ms,
                                      estimated_distance_m=state['distance_m'],speed_mps=state['speed_mps'],
                                      nearest_prior_frame=state['frame'],drawable=f.drawable,
                                      crossing_segment_edge=bool(f.start_ms<lo or f.end_ms>hi)))
        running_slow = running_slow+1 if f.dt_ms>GOALS['p95_ms_max'] else 0
        longest = max(longest,running_slow)
        # Worst contiguous region at least 5 s, keeping pauses in the data.
        while left<n and f.end_ms-frames[left+1].start_ms>=5000:
            left+=1
        duration = f.end_ms-frames[left].start_ms
        if duration>=5000 and duration/(n+1-left)>max_dt_sum:
            max_dt_sum = duration/(n+1-left)
            result['worst_5s'] = dict(from_s=(frames[left].start_ms-lo)/1000,
                                      to_s=(f.end_ms-lo)/1000,fps=1000/max_dt_sum)
    result['longest_consecutive_over_18_5ms']=longest
    result['status']=('incomplete' if issues else 'fail' if not result['on_glass']['thresholds_met']
                      else 'review' if result['stalls'] or warnings else 'pass')
    return result


def repeat_candidates(runs):
    # Nearest previous stall per run pair. Avoid a quadratic list at a standstill.
    # The complete original events remain in each run's stalls list.
    suspects = []
    for n,run in enumerate(runs):
        for prior in runs[:n]:
            if run['sport']!=prior['sport']:
                continue
            distances=sorted(s['estimated_distance_m'] for s in prior['stalls'])
            for stall in run['stalls']:
                a=stall['estimated_distance_m']
                lo,hi=bisect.bisect_left(distances,a-10),bisect.bisect_right(distances,a+10)
                if lo==hi:
                    continue
                mid=bisect.bisect_left(distances,a,lo,hi)
                b=min(distances[max(lo,mid-1):min(hi,mid+1)],key=lambda d:abs(d-a))
                suspects.append(dict(indices=[prior['index'],run['index']],
                                     estimated_distance_m=[b,a],nearby_prior_events=hi-lo))
    return suspects


def long_session(runs, layers, memory):
    """Five-minute windows. Never include menu/transition frames in timing statistics."""
    if not runs:
        return None
    start,end = runs[0]['from_unix_ms'],runs[-1]['until_unix_ms']
    if end-start < 1800000:
        return None
    result = {"wall_s":(end-start)/1000, "play_s":sum(r['gameplay_s'] for r in runs),
              "same_route_requires_manual_check":True}
    for key,lo,hi in (('first_5m',start,start+300000),('last_5m',end-300000,end)):
        active = [r for r in runs if r['from_unix_ms'] < hi and r['until_unix_ms']>lo]
        windows = [(max(lo,r['from_unix_ms']),min(hi,r['until_unix_ms'])) for r in active]
        ms = [f.dt_ms for rows in layers.values() for f in rows if f.dt_ms>0 and lo<=f.start_ms<hi
              and any(l<=f.start_ms<h for l,h in windows)]
        mem = [v/1024**2 for t,v in memory if lo<=t<hi]
        result[key] = {"timing":timing(ms) if all(not r['issues'] for r in active) else None,
                       "sports":sorted({r['sport'] for r in active}),
                       "controlled_s":sum(h-l for l,h in windows)/1000,
                       "memory_median_mib":median(mem) if mem else None}
    result['each_minute_median_mib']=[]
    for i in range(int((end-start)//60000)):
        batch = [v/1024**2 for t,v in memory if start+i*60000 <= t < start+(i+1)*60000]
        result['each_minute_median_mib'].append(median(batch) if batch else None)
    return result


def analyze(root):
    meta = json.loads((root/'capture.json').read_text())
    suffix = ''
    n=0
    while (root/('summary'+suffix+'.json')).exists() or (root/('presented'+suffix+'.csv')).exists():
        n+=1
        suffix=f'-review-{n}'
    issues, warnings = [], []
    report = {"kind":meta['kind'],"source":SOURCE,"method":USAGE,"goals":GOALS,
              "issues":issues, "warnings":warnings, "runs":[],
              "run_config":{k:v for k,v in meta.items() if k not in ('command','app')}}
    if meta.get('exit')!=0 or meta.get('timeout') or meta.get('executable_changed'):
        issues.append("invalid_exit_or_changed_binary")
    if meta.get('preflight_sha256') and meta.get('app_sha256')!=meta['preflight_sha256']:
        issues.append('preflight_and_exit_hashes_differ')
    mon = meta['monitor']
    if mon.get('malformed_events') or mon.get('write_error') or mon.get('pid_reused'):
        issues.append('invalid_event_stream')
    if not mon.get('finished') or mon.get('ignored_events') or mon.get('other_lines'):
        warnings.append('inspect_monitor_counters')
    before,after = meta.get('before',{}),meta.get('after',{})
    if before.get('power')!='AC Power' or after.get('power')!='AC Power':
        warnings.append('check_power_source')
    if not before.get('displays') or any(before.get(k)!=after.get(k) for k in ('modes','displays','low_power_mode')):
        warnings.append('display_or_power_mode_changed_or_unknown')
    try:
        layers, metadata, skipped = read_events(root,meta,issues)
        report['reported_skips']=skipped
        report['layer_samples']={str(k):len(v) for k,v in layers.items()}
        if not layers:
            issues.append("no_per_frame_presentations")
        samples, pixel_error=read_pixel_sizes(root,meta)
        if pixel_error:
            warnings.append("metal_summary_"+pixel_error)
        if meta['kind']=='probe':
            report['probe']=probe_summary(root,layers)
            report['probe']['pixel_sizes']=actual_sizes(samples,0,1e20)
            report['status']='incomplete' if issues else report['probe']['status']
        else:
            spans, report['player_csv_rows'] = read_gameplay(root/'frames.csv')
            report['startup']=launch_timing(meta,spans,layers)
            if not report['startup']['filter_before_exec']:
                warnings.append('initial_presentation_may_have_been_missed')
            with (root/'memory.csv').open() as f:
                memory = [(num(x['unix_ms']),int(x['phys_footprint_bytes'])) for x in csv.DictReader(f)]
            if not spans:
                issues.append('no_controlled_play')
            if meta['path']=='manual':
                warnings.append('manual_session_check_input_and_routes_separately')
            elif len(spans)!=meta['loops'] or len({s['key'] for s in spans})!=meta['loops']:
                issues.append('expected_one_play_segment_per_requested_run')
            elif meta['loops']<4:
                warnings.append('short_diagnostic_not_one_plus_three_runs')
            with (root/('presented'+suffix+'.csv')).open('x') as target:
                writer = csv.writer(target)
                writer.writerow(['attempt','sport','run','layer','drawable','begin_tick','end_tick_inclusive',
                                 'start_unix_ms','end_unix_ms','interval_ms','gpu_ms','prior_player_frame',
                                 'estimated_distance_m','speed_mps','input'])
                for i,span in enumerate(spans,1):
                    run=evaluate_span(span["rows"],i,meta,layers,metadata,samples,memory,writer,span)
                    run['previous_exit_to_control_ms']=(
                        run['from_unix_ms']-report['runs'][-1]['until_unix_ms'] if i>1 else None)
                    report['runs'].append(run)
                    if meta['path']=='manual':
                        report['runs'][-1]['attempt']='manual_play_segment'
            report['suspected_repeat_stalls_within_10m']=repeat_candidates(report['runs'])
            report['one_plus_three_complete']=(meta['path']!='manual' and len(report['runs'])==4
                and meta['loops']==4 and not issues and all(not r['issues'] for r in report['runs']))
            report['long_session']=long_session(report['runs'],layers,memory)
            statuses={r['status'] for r in report['runs']}
            report['status']=('incomplete' if issues or 'incomplete' in statuses else 'fail' if 'fail' in statuses
                              else 'review' if warnings or 'review' in statuses else 'pass')
    except (OSError, EOFError, KeyError, ValueError, TypeError) as e:
        issues.append(type(e).__name__+': '+str(e))
        report["status"]="incomplete"
    report['summary_file']='summary'+suffix+'.json'
    with (root/report['summary_file']).open('x') as out:
        out.write(json.dumps(report,indent=2,ensure_ascii=False,allow_nan=False)+'\n')
    return report


def print_summary(data):
    print(data['kind'],data['status'],data['issues'],data['warnings'],data['summary_file'])
    if data.get('probe'):
        print(data['probe'])
    for run in data['runs']:
        m = run.get("on_glass")
        print(f"{run['index']} {run['sport']} {run['status']}",(f"{m['fps']:.2f} FPS, "
              f"P95 {m['p95_ms']:.3f} ms, P99 {m['p99_ms']:.3f} ms, >=50 ms: {m['ge50ms']}")
              if m else "Metal data incomplete",run['issues'],run['warnings'])

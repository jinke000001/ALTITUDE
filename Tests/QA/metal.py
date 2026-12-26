#!/usr/bin/env python3
"""Per-process macOS 27 Metal QA. Never starts Unity Editor or changes system settings."""
import sys
sys.dont_write_bytecode = True
import argparse
import ctypes as C
import csv
import gzip
import hashlib
import json
import math
import os
from pathlib import Path
import platform
import plistlib
import re
import select
import signal
import subprocess as sp
import threading
import time

from qa_report import analyze, print_summary

ROOT = Path(__file__).resolve().parents[2]
VERSION = re.compile(r"[0-9]+\.[0-9]+\.[0-9]+(?:[.-][A-Za-z0-9_-]+)*")
IDENTIFIER = "local.zheyun.altitude"
PROBE_SRC = Path(__file__).with_name("MetalPulse.m")
PROBE = ROOT / ".work/QA/MetalPulse"
NAMES = ("OnGlassDrawableInterval", "CAMetalLayerMetadata", "SkippedFrameStats",
         "CAMetalLayerClientSystemResourceUsage")
PREDICATE = 'subsystem == "com.apple.FramePacing" AND (' + " OR ".join(
    'signpostName == "' + name + '"' for name in NAMES) + ')'
LIB = C.CDLL(None, use_errno=True)

def output(*cmd):
    return sp.check_output(cmd, text=True, timeout=12, stderr=sp.DEVNULL).strip()


def build_probe():
    if PROBE.exists() and PROBE.stat().st_mtime_ns >= PROBE_SRC.stat().st_mtime_ns:
        return
    PROBE.parent.mkdir(parents=True, exist_ok=True)
    sp.run(["xcrun", "clang", "-fobjc-arc", "-Wall", "-O2", "-framework", "Cocoa",
            "-framework", "QuartzCore", "-framework", "Metal", str(PROBE_SRC),
            "-o", str(PROBE)], check=True)


def environment():
    # Filter pmset output at source to avoid preserving battery or device IDs.
    info = {"unix_ms": time.time_ns()/1e6}
    try:
        info.update(json.loads(output(str(PROBE), "--display")))
        power = output("/usr/bin/pmset", "-g", "batt").splitlines()
        info["power"] = re.search("'([^']+)'", power[0])[1]
        modes = {}
        for line in output("/usr/bin/pmset", "-g", "custom").splitlines():
            if line.endswith(':'):
                kind = line.strip()[:-1]
            elif m := re.fullmatch(r"\s*((?:high|low)?powermode)\s+(\d+)\s*", line):
                modes.setdefault(kind, {})[m[1]] = int(m[2])
        info["modes"] = modes
    except (OSError, ValueError, sp.SubprocessError, TypeError) as e:
        info["error"] = type(e).__name__
    return info


def resource_usage(pid):
    # Apple's rusage_info_v0, sys/resource.h. UUID (16 bytes) then ten uint64_t.
    data = (C.c_uint64 * 12)()
    if LIB.proc_pid_rusage(pid, 0, C.byref(data)):
        return None
    return (round(time.time_ns()/1e6, 3), data[9], data[8], data[10])


def local_path(path, parent):
    """Constrain all reads and writes. Reject even in-tree symlink aliases."""
    path = Path(path).absolute()
    if ('..' in path.parts or not path.is_relative_to(parent) or path == parent or
            any(p.is_symlink() for p in (path,*path.parents) if p.is_relative_to(ROOT)) or
            path.resolve() != path):
        raise ValueError(f"Expected an unaliased project path below {parent}")
    return path


def evidence_path(path):
    return local_path(path, ROOT/'Evidence/QA')


def app_hash(path, expected=None):
    """Keep the historical digest encoding. Optionally check the complete file set."""
    h = hashlib.sha256()
    seen = set()
    for p in sorted(path.rglob('*')) if path.is_dir() else [path]:
        if expected is not None:
            if p.is_symlink() or not (p.is_file() or p.is_dir()):
                raise ValueError("Non-regular app entry")
            if p.is_file() and p not in expected:
                raise ValueError(f"Not in app.sha256: {p.name}")
        if not p.is_file() and not p.is_symlink():
            continue
        h.update(str(p.relative_to(path.parent)).encode() + b'\0')
        if p.is_symlink():
            h.update(b'L' + os.readlink(p).encode() + b'\0')
            continue
        part = hashlib.sha256()
        with p.open('rb') as f:
            for chunk in iter(lambda: f.read(1024*1024), b''):
                part.update(chunk)
        if expected is not None and part.hexdigest()!=expected[p]:
            raise ValueError(f"App file changed: {p.name}")
        seen.add(p)
        h.update(b'F' + part.digest())
    if expected is not None and seen != set(expected):
        raise ValueError("Missing app files")
    return h.hexdigest()


def verify_app(path):
    app = local_path(path, ROOT/'Builds')
    version = app.parent.name
    if (not VERSION.fullmatch(version) or app!=ROOT/'Builds'/version/'ALTITUDE.app'
            or not app.is_dir()):
        raise ValueError("Expected Builds/<version>/ALTITUDE.app")
    manifest = local_path(ROOT/'Evidence'/version/'app.sha256', ROOT/'Evidence')
    if not manifest.is_file():
        raise ValueError("Missing fixed build manifest")
    data = manifest.read_bytes()
    expected = {}
    for line in data.decode().splitlines():
        sha, sep, name = line.partition('  ')
        file = Path(name)
        if (not sep or not re.fullmatch('[0-9a-f]{64}',sha) or file in expected or
                '..' in file.parts or not file.is_relative_to(app)):
            raise ValueError("Invalid build manifest")
        expected[file] = sha
    digest = app_hash(app, expected)
    exe = app/'Contents/MacOS/ALTITUDE'
    plist = app/'Contents/Info.plist'
    if exe not in expected or plist not in expected or not os.access(exe, os.X_OK):
        raise ValueError("Missing player executable or plist")
    info = plistlib.loads(plist.read_bytes())
    if (info.get('CFBundleIdentifier')!=IDENTIFIER or info.get('CFBundleExecutable')!='ALTITUDE'
            or info.get('CFBundleShortVersionString')!=version):
        raise ValueError("Unexpected ALTITUDE app identity")
    return app, dict(bundle_identifier=IDENTIFIER, product_version=version,
                     bundle_version=info.get('CFBundleVersion'), app_sha256=digest,
                     manifest_sha256=hashlib.sha256(data).hexdigest(), file_count=len(expected))


def target(args, dest):
    if args.action == "probe":
        cmd = [str(PROBE), str(dest/'probe.csv')]
        if args.no_vsync:
            cmd.append('--no-vsync')
        return PROBE, cmd, {"kind": "probe", "display_sync":not args.no_vsync}
    app, identity = verify_app(args.app)
    if getattr(args,'expected_identity',identity)!=identity:
        raise ValueError("Fixed app identity changed. Use a new matrix.")
    exe = app/'Contents/MacOS/ALTITUDE'
    course = 'wing' if args.path == 'wings' else args.path
    manual = course == 'manual'
    phone_session = getattr(args, 'phone_session', False)
    if phone_session:
        version = re.match(r'^(\d+)\.(\d+)\.(\d+)',identity.get('product_version',''))
        if not manual or not version or tuple(map(int, version.groups())) < (0,1,14):
            raise ValueError("Phone sessions require manual play and an ALTITUDE build supporting guest mode (0.1.14+).")
    cmd = [str(exe)]
    if not manual:
        cmd += ['-altRun', course]
    if phone_session:
        cmd += ['-altGuest', '1', '-altRecord', '1']
    cmd += ['-altOut', str(dest)]
    if not manual:
        cmd += ['-altLoops', str(args.loops)]
    cmd += ['-altQuality',args.quality]
    pace = getattr(args,'pace',None)
    if pace:
        cmd += ['-altPace',pace]
    mirror = getattr(args,'mirror',None)
    coat = getattr(args,'coat',None)
    for option,value,minor in (('Mirror',mirror,29),('Coat',coat,31)):
        if value is None:
            continue
        version = re.fullmatch(r'(\d+)\.(\d+)\.(\d+)',identity.get('product_version',''))
        if value!='off' or course!='rally' or not version or tuple(map(int,version.groups()))<(0,1,minor):
            raise ValueError(f"{option} comparisons require a rally run on 0.1.{minor}+")
        cmd += ['-alt'+option,value]
    if not args.fullscreen:
        cmd += ['-screen-width', '1920', '-screen-height', '1080']
    cmd += ['-screen-fullscreen', '1' if args.fullscreen else '0', '-logFile', str(dest/'player.log')]
    return app, cmd, {"kind": "player", "path": course,
                      "loops": None if manual else args.loops,
                      "phone_session": phone_session,
                      "mirror": mirror or "default",
                      "coat": coat or "default",
                      "quality": args.quality, "fullscreen": args.fullscreen,
                      "pace": pace or "default",
                      "preflight_read_all_files":True,
                      "preflight_sha256":identity.pop("app_sha256"), **identity}


def filter_events(src, dest, pid, stats, ready):
    """Keep numeric timing messages only from a single PID. Preserve ticks for audit."""
    total = 0
    try:
        with gzip.open(dest/"events.ndjson.gz", 'xt', compresslevel=2) as gz:
            for raw in src:
                if not raw.startswith(b'{'):
                    if b'Filtering the log' in raw:
                        ready.set()
                    elif raw.strip():
                        stats['other_lines'] += 1
                    continue
                try:
                    row = json.loads(raw)
                    if row.get("finished"):
                        stats["finished"] = True
                        continue
                    if row.get("processID") != pid or row.get("signpostName") not in NAMES:
                        stats["ignored_events"] += 1
                        continue
                    event = {k:row[k] for k in ('processID','timestamp','machTimestamp',
                             'signpostID','signpostName','eventMessage')}
                    gz.write(json.dumps(event, separators=(',', ':')) + '\n')
                    total += 1
                    if total % 120 == 0:
                        gz.flush()
                except (KeyError, ValueError, UnicodeError):
                    stats["malformed_events"] += 1
    except OSError as e:
        stats["write_error"] = str(e)
    stats["events"] = total


def write_json(path, data):
    content=json.dumps(data, indent=2, ensure_ascii=False, allow_nan=False)+'\n'
    with path.open('x', encoding='utf-8') as out:
        out.write(content)


def stop_monitor(proc):
    if proc.poll() is None:
        proc.send_signal(signal.SIGINT)
    try:
        proc.wait(timeout=5)
    except sp.TimeoutExpired:
        proc.terminate()
        proc.wait(timeout=5)
    return proc.returncode


def gated_process(cmd, env):
    # Get a PID before exec. The shell reads exactly one line from the parent pipe,
    # then replaces itself with the unmodified player using the original argv.
    return sp.Popen(['/bin/sh','-c','IFS= read -r go && exec "$@"','altitude-qa',*cmd],
                    stdin=sp.PIPE,stdout=sp.DEVNULL,stderr=sp.DEVNULL,env=env)


class LaunchedProcess:
    """Observe just the new LaunchServices PID, including its exit status."""
    NOTE_EXITSTATUS = 0x04000000  # Darwin sys/event.h

    def __init__(self, pid):
        self.pid = pid
        self.identity = resource_usage(pid)
        if pid <= 1 or not self.identity:
            raise RuntimeError("Player disappeared before attachment")
        self.returncode = None
        self.watch = select.kqueue()
        self.watch.control([select.kevent(pid, filter=select.KQ_FILTER_PROC,
            flags=select.KQ_EV_ADD|select.KQ_EV_ONESHOT,
            fflags=select.KQ_NOTE_EXIT | self.NOTE_EXITSTATUS)], 0, 0)

    def wait(self, timeout):
        if self.returncode is None:
            events = self.watch.control([], 1, timeout)
            if not events:
                raise sp.TimeoutExpired("LaunchServices player", timeout)
            event = events[0]
            self.watch.close()
            if event.ident != self.pid or not (event.fflags & self.NOTE_EXITSTATUS):
                self.returncode = -256  # no exit status evidence
            elif os.WIFEXITED(event.data):
                self.returncode = os.WEXITSTATUS(event.data)
            elif os.WIFSIGNALED(event.data):
                self.returncode = -os.WTERMSIG(event.data)
            else:
                self.returncode = -256
        return self.returncode

    def poll(self):
        try:
            return self.wait(0)
        except sp.TimeoutExpired:
            return None

    def terminate(self):
        if self.poll() is None:
            row = resource_usage(self.pid)
            if row and row[-1] == self.identity[-1]:
                try:
                    os.kill(self.pid, signal.SIGTERM)
                except ProcessLookupError:
                    pass


def launch_services(app, cmd, meta, errors):
    proc = sp.run([str(PROBE), '--launch', str(app), *cmd[1:]],
                  stdout=sp.PIPE, stderr=errors, check=True)
    reply = json.loads(proc.stdout)
    meta['start_unix_ms'] = reply['request_ms']
    meta['launch_callback_unix_ms'] = reply['callback_ms']
    return LaunchedProcess(reply['pid'])


def capture(args):
    if platform.system() != "Darwin":
        raise RuntimeError("Metal capture requires macOS")
    dest = evidence_path(args.out)
    if dest.exists():
        raise FileExistsError("Use a new directory for each run. Existing evidence will not be replaced.")
    app, cmd, meta = target(args, dest)
    build_probe()
    dest.mkdir(parents=True)
    timebase = (C.c_uint32*2)()
    if LIB.mach_timebase_info(C.byref(timebase)) or not all(timebase):
        raise OSError("mach_timebase_info failed")
    stats = {"malformed_events":0, "ignored_events":0, "other_lines":0, "finished":False}
    meta.update(command=cmd, app=str(app), architecture=platform.machine(),
                cpu=output('sysctl','-n','machdep.cpu.brand_string'),
                physical_memory_bytes=int(output('sysctl','-n','hw.memsize')),
                os=platform.mac_ver()[0], os_build=output('sw_vers','-buildVersion'),
                timebase=list(timebase), before=environment(), monitor=stats)
    meta["available_architectures"] = output('xcrun','lipo','-archs',cmd[0]).split()
    meta["qa_sha256"] = {name:hashlib.sha256(Path(__file__).with_name(name).read_bytes()).hexdigest()
                         for name in ("metal.py","qa_report.py","MetalPulse.m")}
    services = getattr(args, 'launchservices', False)
    meta['launch_method'] = 'launchservices' if services else 'direct'
    write_json(dest/'launch.json', meta)
    # No global toggles. The environment flag only affects this child.
    env = dict(os.environ, METAL_PERFORMANCE_PER_FRAME_SIGNPOSTS="1")
    app_mtime = Path(cmd[0]).stat().st_mtime_ns
    with (dest/'monitor.log').open('xb') as errors, (dest/'memory.csv').open('x') as fp, \
            (dest/'metal.jsonstream').open('xb') as live:
        mem = csv.writer(fp)
        mem.writerow(['unix_ms','phys_footprint_bytes','resident_bytes','proc_start_abstime'])
        player = launch_services(app, cmd, meta, errors) if services else gated_process(cmd, env)
        meta["pid"] = player.pid
        meta['monitor_start_unix_ms'] = time.time_ns()/1e6
        print(f"PID {player.pid}  {dest}", flush=True)
        try:
            attached = resource_usage(player.pid)
            write_json(dest/'attached.json',dict(pid=player.pid,
                    proc_start_abstime=attached[-1] if attached else None))
            log = sp.Popen(['/usr/bin/log','stream','--process',str(player.pid),'--signpost',
                            '--level','debug','--style','ndjson','--predicate',PREDICATE],
                           stdout=sp.PIPE, stderr=errors)
            ready = threading.Event()
            thread = threading.Thread(target=filter_events,args=(log.stdout,dest,player.pid,stats,ready))
            thread.start()
            stream = None
            try:
                # Per-second summaries provide explicit pixel sizes, separate from intervals.
                if Path('/usr/bin/metalperftrace').exists():
                    stream = sp.Popen(['/usr/bin/metalperftrace','listen','--pid',
                                       str(player.pid),'--json'], stdout=live, stderr=errors)
                stats['filter_confirmed'] = ready.wait(timeout=1)
                stats['filter_before_exec'] = stats['filter_confirmed'] and not services
                stats['filter_checked_unix_ms'] = time.time_ns()/1e6
                if not services:
                    meta['start_unix_ms'] = time.time_ns()/1e6
                    player.stdin.write(b'go\n')
                    player.stdin.close()
                first_start = None
                t0 = time.monotonic()
                # The very first read could still see the brief waiting shell.
                # Sample the target only after the first 100 ms.
                try:
                    player.wait(timeout=0.10)
                except sp.TimeoutExpired:
                    pass
                while player.poll() is None:
                    if row := resource_usage(player.pid):
                        if first_start is None:
                            first_start = row[-1]
                        if row[-1] != first_start:
                            stats["pid_reused"] = True
                            break
                        mem.writerow(row)
                        fp.flush()
                    if args.timeout and time.monotonic()-t0 > args.timeout:
                        meta["timeout"] = True
                        player.terminate()
                        break
                    try:
                        player.wait(timeout=1)
                    except sp.TimeoutExpired:
                        pass
                meta["end_unix_ms"] = time.time_ns()/1e6
                meta["exit"] = player.wait(timeout=10)
            finally:
                # Allow the stream to deliver the last application events after exit.
                time.sleep(0.35)
                stats["log_exit"] = stop_monitor(log)
                if stream:
                    stats["metal_exit"] = stop_monitor(stream)
                thread.join()
                log.stdout.close()
        finally:
            if player.poll() is None:
                player.terminate()
            meta["after"] = environment()
            try:
                meta["app_sha256"] = app_hash(app)
                meta["executable_changed"] = (Path(cmd[0]).stat().st_mtime_ns != app_mtime or
                    meta.get('preflight_sha256',meta['app_sha256'])!=meta['app_sha256'])
            except OSError:
                meta['executable_changed']=True
            write_json(dest/'capture.json',meta)
    return dest


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    actions = parser.add_subparsers(dest="action",required=True)
    for action in ('run','probe','report'):
        p = actions.add_parser(action)
        p.add_argument('--out',required=True,type=Path,
                       help='new evidence directory (existing directory for report)')
        if action!='report':
            p.add_argument('--timeout',type=float,default=0,help="seconds, 0 means no timeout")
        if action=='probe':
            p.add_argument('--no-vsync', action='store_true',
                           help='Disable displaySync on this probe layer only')
        if action=='run':
            p.add_argument('--app',required=True,type=Path)
            p.add_argument('--path',required=True,choices=('manual','rally','bike-tour','plane-tour',
                                                          'ski','bike','plane','wing','wings','lab'))
            p.add_argument('--quality',default="native",choices=('native','scaled'))
            p.add_argument('--pace',choices=('software','swap1','swap2'),
                           help='Pass the specified -altPace setting, default uses the app setting')
            p.add_argument('--mirror',choices=('off',),
                           help='0.1.29+ rally diagnostic only. Disable wet reflections. Never include in the release matrix.')
            p.add_argument('--coat',choices=('off',),
                           help='0.1.31+ rally diagnostic only. Disable the rear camera for car paint reflections.')
            p.add_argument('--loops',type=int,default=4)
            p.add_argument('--fullscreen',action='store_true')
            p.add_argument('--phone-session',action='store_true',
                           help='Manual only. Use guest records and save phone and input samples locally. No images or video.')
            p.add_argument('--launchservices', action='store_true',
                           help='Launch a new foreground app via macOS. Early display frames may be missed.')
    args = parser.parse_args()
    if getattr(args,'phone_session',False) and args.path!='manual':
        parser.error("--phone-session requires --path manual")
    if not 1<=getattr(args, 'loops', 1)<=400 or not 0<=getattr(args, 'timeout', 0)<math.inf:
        parser.error("loops must be 1..400 and timeout finite/nonnegative")
    path = evidence_path(args.out) if args.action == 'report' else capture(args)
    data = analyze(path)
    print_summary(data)
    return {"pass":0, "fail":1, "incomplete":2, "review":3}[data['status']]


if __name__ == "__main__":
    sys.exit(main())

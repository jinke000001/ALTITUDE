"""Promote one verified revision. Optionally advance from a known, preserved source revision."""
from pathlib import Path
import hashlib, sys, os, tempfile, fcntl
root=Path(__file__).resolve().parents[2]
name,rev,*args=sys.argv[1:]
if args and (len(args)!=2 or args[0]!='--from' or not args[1].isdigit() or args[1]==rev):
    raise ValueError('expected --from <earlier revision>')
previous=args[1] if args else None
if not __debug__:raise RuntimeError("Verification must be enabled")
assert name in ('Enduro','Scout') and rev.isdigit()
path=root/'.work/Actors/stage'/name/rev
logs=[p.read_text() for p in (root/'Evidence/Actors').glob(f'{name}-{rev}-rt*.log')]
# Serialize only the actor being installed. Keep old-stage artifacts intact.
with (path.parent/'.install.lock').open('a+b') as guard:
    fcntl.flock(guard,fcntl.LOCK_EX|fcntl.LOCK_NB)
    targets=[]
    for ext in ('blend','json','fbx'):
        src=path/(name+'.'+ext)
        destination=root/('Assets/Altitude/Resources/Actors' if ext=='fbx' else 'Models/Actors')/src.name
        content=src.read_bytes()
        digest=hashlib.sha256(content).hexdigest()
        assert any(f'PASS {name} {rev}' in l and digest in l for l in logs),src
        prior=destination.read_bytes() if destination.exists() else None
        if prior is not None and prior!=content:
            if not previous:raise FileExistsError(destination)
            old=path.parent/previous/src.name
            receipt=root/'Evidence/Actors'/f'{name}-{previous}-installed.sha256'
            oldsum=hashlib.sha256(prior).hexdigest()
            assert old.read_bytes()==prior and f'{oldsum}  {destination.relative_to(root)}' in receipt.read_text().splitlines(),destination
        targets.append((destination,content,digest,prior))
    updates=[t for t in targets if t[1]!=t[3]]
    for dest,_,_,_ in updates:
        if dest.is_symlink():raise FileExistsError(dest)
        stale=path/(dest.name+'.promote')
        if os.path.lexists(stale):raise FileExistsError(str(stale))
        dest.parent.mkdir(parents=True,exist_ok=True)
    if updates:
        # Save the previous set and preflight every candidate before the first swap.
        # A forced quit still leaves the old source revision and this recovery folder.
        journal=Path(tempfile.mkdtemp(prefix='install-'+rev+'-',dir=path.parent))
        def persist(file,content):
            with file.open('xb') as out:
                out.write(content);out.flush();os.fsync(out.fileno())
            if file.read_bytes()!=content:raise IOError('copy verification failed '+str(file))
        for dest,content,digest,prior in updates:
            if prior is not None:persist(journal/(dest.name+'.prior'),prior)
            persist(journal/(dest.name+'.ready'),content)
        print('recovery directory',journal.relative_to(root),file=sys.stderr)
        replaced=[]
        try:
            for dest,content,digest,prior in updates:
                if dest.is_symlink() or (dest.read_bytes() if dest.exists() else None)!=prior:raise FileExistsError(dest)
                os.replace(journal/(dest.name+'.ready'),dest)
                replaced.append((dest,content,prior))
            for dest,content,digest,prior in targets:
                if dest.read_bytes()!=content:raise IOError('installed bytes changed '+str(dest))
        except BaseException:
            failures=[]
            for dest,content,prior in reversed(replaced):
                try:
                    if dest.is_symlink() or dest.read_bytes()!=content:raise IOError('concurrent edit')
                    if prior is None:os.replace(dest,journal/(dest.name+'.reverted'))
                    else:
                        os.replace(journal/(dest.name+'.prior'),dest)
                        if dest.read_bytes()!=prior:raise IOError('restore check failed')
                except OSError:failures.append(str(dest))
            if failures:raise IOError('inspect preserved revisions at '+str(journal)+' for '+str(failures))
            raise
    for dest,content,digest,prior in targets:
        print(digest,dest.relative_to(root),sep='  ')

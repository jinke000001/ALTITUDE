"""Compile only the reviewed fixed controller methods against memory-only QA stand-ins."""
import argparse
import hashlib
import re
import subprocess
import tempfile
from pathlib import Path
from world_review import member
from arch_review import BASE,REPO,build

REVISIONS={'0.1.16':'491e296028a250f94e86c82e7282c02b6f8e32b3',
           '0.1.17':'fa04e95cb5f6395036718882ccac705f43c8edf3',
           '0.1.18':'b32a42c8ac97a6de9642312a2f464b02d1b07369',
           '0.1.23':'acaa6a05d9d669c8cd920c981a981b00c586122a',
           '0.1.24':'c1898dc206793d8e0902d4e5927fd2131f4ae724',
           '0.1.25':'239babfc8fe6df60c73696983cf47ee34b9e121c',
           '0.1.26':'97e66c7dfe267ee1e0ccb19c359af844ae88fba3',
           '0.1.27':'206fb2cf9c951ba89ef5715203f91be97cfef2b2',
           '0.1.28':'d9197f7584a49c3f1de3fa42fb519687065d9685',
           '0.1.29':'437f5f2416037fc0b795aed41b29d82eb86d1f45',
           '0.1.30':'4a1e434fe108879cd574da02ec5f9479560d18b4',
           '0.1.31':'27842d602eaa508376e52145432cc3f2dfc6c13d',
           '0.1.32':'75673d47c60011e96d188c8524141fd35464fb3d',
           '0.1.33':'685b13d5b256cfe0d28ad08d203e8b9a7f98cfd4',
           '0322224':'03222243d422b4d0a2001d4f5ac6a184703343ca',
           '3e91cc2':'3e91cc2ec8df52e42f0d902e855c5aff73ed8d93',
           '0.1.34':'e2db9db8427bf2d55fb9a39364bb2e872557dd20',
           '0.1.35':'d0d86c38fb0f51b98d2dee352b66df202ec09db6',
           '0.1.36':'d5e721b4b4ab621ffdbeab09b925f6dee91c2dff',
           '547427e':'547427e83b836839baf5de9bfc9a6dc64f6efd61',
           '0.1.37':'1cfb4da1e24558394617b8cdd1d86bedb7f2a685',
           '0.1.38':'dbd2f70a80a25f1a2b3946dae85809e11c2d30e9',
           '0.1.39':'38d7cdefdd330731ac65dec7bce607cadb6fb3f1',
           '0.1.40':'31cd2a291cac564b7a4603dafe7ce69882539a28',
           '0.1.41':'3a7a7df21a1fd888ac6ba8982b0891de99d381bb',
           '4cf31d0':'4cf31d07dc0ab8109081b3213d4748666ae4732b',
           '0.1.42':'50e7ad606d0fd9ed78dd2e79f0c8bc4025289b2e',
           '0.1.43':'68d64fed265368e9dfe492130b542b83b4e1b66e',
           '0.1.44':'a7006a173040b1b032d3c5b3a0871dc61adc1c86',
           '0.1.45':'2de7ced214b8d7ddca601806f280d46ab0d8778d',
           '0.1.46':'d742a67486bf1df88830cf33a5d5e86a949ae570',
           '0.1.47':'ca44e76e55eb646aae072d3148574111a21b25eb',
           '0.1.48':'a9f9a5bc79dd6a262aa5a86ca1fdb12237fb0351',
           '0.1.49':'ba06701e3a56a47eca8d7775d60bba63ddf23a06',
           '0.1.54':'a581d7a7e6c5481d402d15f12696738f7aa08b28',
           'cd0026b':'cd0026b920f75b14ef56e8884fd8a2b8d5bf9cb3',
           '99ce13a':'99ce13a7aad8f0eff565541804b65ffb85345a47'}


def run(version,label,probe=False,focus=False,activation=False):
    focus=focus or activation
    pin=REVISIONS[version]
    output=REPO/'Evidence/QA'/label
    if not re.fullmatch(r'[A-Za-z0-9_-]+',label) or output.resolve()!=output:
        raise ValueError('Use a new QA label')
    def read(name):
        return subprocess.check_output(['git','show',pin+':Assets/Altitude/'+name+'.cs'],cwd=REPO,text=True)
    game=read('Core/AltitudeGame')
    portal=read('Core/Trailhead')
    evidence=read('Core/RunEvidence')
    ski=read('Slalom/Skiing')
    lines=[next(x for x in game.splitlines() if token in x) for token in
           ('public const float Dt=','public enum ScreenState','static readonly string[] Phases=','void Alert(string')]
    lines.extend(next(x for x in portal.splitlines() if token in x) for token in
                 ('const int Rally=','static readonly int[] Routes='))
    lines.extend(member(game,x) for x in ('float Penalty=>','float Score=>','string RunCounts=>',
        'string Phase=>','float Velocity=>','float Metres=>','float Applied=>',
        'void Change(ScreenState','void Restart(bool','void ResetCar()','void Pause(bool',
        'void Resume()','void FinishRun()','void HandleAction(string action)=>','void Controls()','Axes ReadAxes()',
        'void Update()','void OnApplicationFocus(bool'))
    lines.extend(member(portal,x) for x in ('bool IsTimed=>','bool NewRecord=>','int ScoreRules=>',
        'string ScoreID=>','bool CanSave=>','bool NeedCenter=>','void LoadBest()','bool SaveBest()',
        'void LoadRoute(int','void Select(int','void BeginSelected()','void ToggleMode()','void AcceptInput(string'))
    lines.extend((member(read('Core/SummitRun'),'void SportStep()'),member(read('Interface/SummitUI'),'void Sector(')))
    if 'int ScoreTicks=>' in game:
        lines.extend((member(game,'int ScoreTicks=>'),member(game,'static int Ticks(float seconds)=>')))
    lines.extend((member(read('Interface/SummitUI'),'static string Delta('),
                  member(read('Interface/Cockpit'),'static int Cs(float t)=>')))
    length='full={Full}' in game
    if length:
        passes=read('Core/Passes')
        lines.append(next(x for x in passes.splitlines() if 'readonly bool[] fullLength=' in x))
        lines.extend(x for x in passes.splitlines() if 'const int RouteMask=' in x)
        lines.extend(member(passes,x) for x in ('bool HasLongRoute(int id)=>','bool LongRoute(int id)=>',
                     'bool Full=>','void ToggleLength()','void ReadLength()'))
    axes='public struct Axes'+evidence.split('    public struct Axes',1)[1].split('\n}',1)[0]
    ski_values=[next(x for x in ski.splitlines() if token in x) for token in ('const float Extra=','string Counts=>')]
    body='using System;\nnamespace Altitude {\n'+axes+'\npartial class Skiing {\n'+'\n'.join(ski_values)+'\n}\n'
    body+='partial class AltitudeGame {\n'+'\n'.join(lines)+'\n}}'
    files={'Locked.cs':body,'RecordBoundary.cs':(BASE/'RecordBoundary.cs').read_text()}
    if 'MenuEdges navigation;' in game:
        init=next(line.strip() for line in game.splitlines() if 'navigation=new MenuEdges(' in line)
        files['RecordBoundary.cs']='#define QA_MENU_EDGES\n'+files['RecordBoundary.cs']
        files['Attach.cs']=('namespace Altitude { partial class AltitudeGame { void AttachTestMenu(){'
                            +init+'} } }')
        files['MenuEdges.cs']=read('Core/MenuEdges')
        files['MenuBoundary.cs']=(BASE/'MenuBoundary.cs').read_text()
        files['FocusBoundary.cs']=(BASE/'FocusBoundary.cs').read_text()
        if 'window.CanPlay' in game:
            gate=member(read('Core/WindowStats'),'public bool CanPlay')
            files['FocusBoundary.cs']='#define QA_WINDOW_STATE\n'+files['FocusBoundary.cs'].replace('/* CAN_PLAY_PROPERTY */',gate)
    elif focus:
        raise ValueError('Focus checks require the MenuEdges control path')
    if length:
        files['RecordBoundary.cs']='#define QA_LENGTH\n'+files['RecordBoundary.cs']
        files['LengthBoundary.cs']=(BASE/'LengthBoundary.cs').read_text()
        if version=='0.1.54':
            files['LengthBoundary.cs']='#define QA_BROOK\n'+files['LengthBoundary.cs']
        if 'void SetState(string screen, int sport, bool full)' in read('Phone/PhoneLink'):
            files['LengthBoundary.cs']='#define QA_CONFIRMED\n'+files['LengthBoundary.cs']
    if 'StartPursuit();' in game:
        files['RecordBoundary.cs']='#define QA_PURSUIT\n'+files['RecordBoundary.cs']
        source=read('Core/Pursuit')
        files['PassTimes.cs']=read('Core/PassTimes')
        files['Pursuit.cs']=source[source.index('namespace Altitude'):source.index('        void PaceLine()')]+'    }\n}\n'
        files['PursuitBoundary.cs']=(BASE/'PursuitBoundary.cs').read_text()
    output.mkdir()
    with tempfile.TemporaryDirectory(dir=output) as tmp:
        with (output/'inputs.sha256').open('x') as log:
            print(pin,file=log)
            for name,data in files.items():
                print(hashlib.sha256(data.encode()).hexdigest(),name,file=log)
                (Path(tmp)/name).write_text(data)
        flags=(['--probe'] if probe else [])+(['--focus'] if focus else [])
        if activation:flags.append('--activation')
        build(Path(tmp),output,files,flags)


if __name__=='__main__':
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument('label')
    p.add_argument('--version',choices=REVISIONS,default='99ce13a')
    p.add_argument('--probe',action='store_true',help='also exercise competing save snapshots and simultaneous commands')
    p.add_argument('--focus',action='store_true',help='exercise blocked starts and resumes without focus or visibility')
    p.add_argument('--activation',action='store_true',help='include first-frame keyboard edges on return from a hidden race')
    a=p.parse_args()
    try:
        run(a.version,a.label,a.probe,a.focus,a.activation)
    except subprocess.CalledProcessError as error:
        print('Isolated check failed. Preserve the build and results logs under Evidence/QA/'+a.label)
        raise SystemExit(error.returncode)

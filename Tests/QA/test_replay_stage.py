"""A wrong-length input must fail even if the process exits successfully."""
from pathlib import Path
from tempfile import TemporaryDirectory
import contextlib, io, sys, unittest
from unittest.mock import patch
sys.path.insert(0,str(Path(__file__).resolve().parents[2]/'Tools/Review'))
import player_exit
from replay_stage import stage

class Stage(unittest.TestCase):
    def setUp(self):
        t=TemporaryDirectory()
        self.addCleanup(t.cleanup)
        self.folder=Path(t.name)
        self.a=self.folder/'axes.csv'
        self.a.write_text('')
        self.log=self.folder/'events.tsv'
        (self.folder/'player.log').write_text('')
        self.args=['-altReplay',str(self.a)]

    def events(self,*rows):
        self.log.write_text('unix_ms\tframe\trun\ttype\tvalue\n'+''.join(
            '1100\t%d\t%d\t%s\t%s\n'%(i,r,k,v) for i,(r,k,v) in enumerate(rows)))

    def test_match(self):
        for sport,commands in enumerate([('rally','east'),('ski','north'),('bike','west'),('plane','river'),('wing','ridge')]):
            self.events((1,'begin',f'sport={sport} full=False'),(2,'begin',f'sport={sport} full=True'))
            for i,cmd in enumerate(commands):
                self.assertIn('matches',stage(cmd,self.args+['-altReplayRun',str(i+1)]))
                with self.assertRaises(ValueError):
                    stage(cmd,self.args+['-altReplayRun',str(2-i)])
            with self.assertRaises(ValueError):stage('lab',self.args)
        self.events((1,'begin','sport=6 full=False'))
        self.assertIn('matches',stage('lab',self.args))
        self.assertFalse(stage('manual',[]))

    def test_bad_selector(self):
        self.events((1,'begin','sport=1 full=False'))
        for extra in (['-altReplayRun','0'],['-altReplayRun','2'],self.args,['-altReplayRun'],
                      ['-altReplayRun','1','-altReplayRun','1']):
            with self.assertRaises(ValueError):stage('ski',self.args+extra)
        self.events((1,'begin','sport=1 full=True'),(1,'begin','sport=1 full=False'))
        with self.assertRaises(ValueError):stage('ski',self.args)
        for value in ('sport=1 full=yes','sport=1 full=True full=False','sport=5 full=False','sport=x'):
            self.events((1,'begin',value))
            with self.assertRaises(ValueError):stage('ski',self.args)

    def test_legacy(self):
        self.assertIn('Legacy',stage('ski',self.args))
        self.events((1,'begin','sport=1'))
        self.assertIn('Legacy',stage('ski',self.args))
        with self.assertRaises(ValueError):stage('bike',self.args)

    def test_outcome(self):
        header=[(1,'build','0.1.95 / Unity'),(1,'replay-open','selector=1'),(1,'begin','sport=4 full=False')]
        def result(*end):
            self.events(*header,*end)
            return player_exit.inspect(self.folder,'wing','0.1.95')
        with patch.dict('os.environ',ALT_REPLAY_EXPERIMENT='0'),contextlib.redirect_stdout(io.StringIO()):
            self.assertIn('diverged',result((1,'replay-check','same=False steps=10/10'),(1,'replay-end','partial')))
            self.assertIn('missing replay',result((1,'finish','')))
            self.assertFalse(result((1,'partial','requested=2')))
            self.assertFalse(result((1,'finish',''),(1,'replay-check','same=True steps=10/10')))
            with patch.dict('os.environ',ALT_REPLAY_EXPERIMENT='1'):
                self.assertFalse(result((1,'finish',''),(1,'replay-check','same=False steps=10/10')))
if __name__=='__main__':unittest.main()

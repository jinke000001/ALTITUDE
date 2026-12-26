using System;
using System.IO;
using System.Collections;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Threading;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Experimental.Rendering;
using System.Globalization;
namespace Altitude
{
    public sealed partial class AltitudeGame
    {
        FieldFilm film;
        void PrepareFilm()
        {
            string ranges=RunEvidence.Arg("-altMovie");
            if(!log.Auto||string.IsNullOrEmpty(log.Folder)||string.IsNullOrEmpty(ranges))return;
            film=new FieldFilm(log,ranges,chase);StartCoroutine(RollFilm());
        }
        IEnumerator RollFilm()
        {
            var end=new WaitForEndOfFrame();
            while(film!=null){
                yield return end;
                // Never capture pairing, manual sessions, other applications or extra displays.
                if(showCode||phoneActive||!log.Auto)continue;
                if(state==ScreenState.Play&&log.Run==1)film.Frame(elapsed);
                if(state==ScreenState.Result){film.Frame(elapsed+clockInState);if(clockInState>2.15f)film.FinishMix();}
            }
        }
    }

    public sealed class FieldFilm:IDisposable
    {
        sealed class Strip
        {
            public string path;
            public float start,stop;
            public double zero;
            public int captured,first=-1;
            public bool done;
        }
        readonly RunEvidence log;
        readonly List<Strip> strips=new List<Strip>();
        readonly FrameSound mix;
        readonly ConcurrentBag<byte[]> pool=new ConcurrentBag<byte[]>();
        readonly BlockingCollection<Job> jobs=new BlockingCollection<Job>();
        readonly Thread[] workers=new Thread[2];
        readonly int fps;
        struct Job
        {
            public string path;
            public byte[] bytes;
            public uint width,height;
        }
        RenderTexture rt;
        int dropped,queued,completed;
        string error;
        bool done;
        public FieldFilm(RunEvidence run,string ranges,Camera cam)
        {
            log=run;
            fps=Mathf.Clamp(int.Parse(RunEvidence.Arg("-altFps","30")),12,60);
            float last=0;
            foreach(string part in ranges.Split(',')){
                string[] points=part.Split('-');
                float start=float.Parse(points[0],CultureInfo.InvariantCulture);
                float stop=float.Parse(points[1],CultureInfo.InvariantCulture);
                if(!float.IsFinite(start)||!float.IsFinite(stop)||start<last||stop<=start||stop>150)throw new InvalidDataException("Invalid review times");
                string p=Path.Combine(run.Folder,$"film-{strips.Count:D2}");
                Directory.CreateDirectory(p);
                strips.Add(new Strip{path=p,start=start,stop=stop});
                last=stop;
            }
            mix=cam.gameObject.AddComponent<FrameSound>();
            mix.Prepare(last+17);
            foreach(int id in new[]{0,1}){
                workers[id]=new Thread(Encode){IsBackground=true,Name="ALTITUDE review "+id};
                workers[id].Start();
            }
        }
        void Encode()
        {
            foreach(var job in jobs.GetConsumingEnumerable()){
                try{
                    var jpg=ImageConversion.EncodeArrayToJPG(job.bytes,GraphicsFormat.R8G8B8A8_UNorm,job.width,job.height,0,92);
                    File.WriteAllBytes(job.path,jpg);
                    Interlocked.Increment(ref completed);
                }catch(Exception e){error=e.Message;}
                finally{pool.Add(job.bytes);Interlocked.Decrement(ref queued);}
            }
        }
        void Finish(Strip a)
        {
            if(a.done||a.first<0)return;
            a.done=true;
            int count=mix.Samples-a.first;
            bool synced=mix.Write(Path.Combine(a.path,"game.wav"),a.first,count);
            log.Event("film-segment",$"{Path.GetFileName(a.path)} frames={a.captured} sound={synced} samples={count}");
        }
        public void Frame(float seconds)
        {
            if(done)return;
            foreach(var a in strips){
                if(seconds>=a.stop){Finish(a);continue;}
                if(seconds<a.start)break;
                double now=Time.realtimeSinceStartupAsDouble;
                if(a.first<0){a.first=mix.Samples;a.zero=now;}
                if(now-a.zero+.004<a.captured/(double)fps)return;
                if(Volatile.Read(ref queued)>=7){dropped++;return;}
                if(!rt){
                    rt=new RenderTexture(Screen.width,Screen.height,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
                    rt.Create();
                }
                ScreenCapture.CaptureScreenshotIntoRenderTexture(rt);
                var job=new Job{width=(uint)rt.width,height=(uint)rt.height,
                    path=Path.Combine(a.path,$"{(long)Math.Round((now-a.zero)*1000000):D10}.jpg")};
                a.captured++;
                Interlocked.Increment(ref queued);
                AsyncGPUReadback.Request(rt,0,TextureFormat.RGBA32,request=>{
                    if(request.hasError){
                        Interlocked.Decrement(ref queued);dropped++;return;
                    }
                    var data=request.GetData<byte>();
                    if(!pool.TryTake(out job.bytes)||job.bytes.Length!=data.Length)job.bytes=new byte[data.Length];
                    data.CopyTo(job.bytes);jobs.Add(job);
                });
                return;
            }
        }
        public void FinishMix()
        {
            if(done)return;
            foreach(var a in strips)Finish(a);
            done=true;
        }
        public void Dispose()
        {
            FinishMix();
            AsyncGPUReadback.WaitAllRequests();
            jobs.CompleteAdding();
            foreach(var worker in workers)worker.Join();
            jobs.Dispose();
            if(rt){rt.Release();UnityEngine.Object.Destroy(rt);}
            log.Event("film",$"encoded={completed} dropped={dropped} error={error??"none"}");
        }
    }
}

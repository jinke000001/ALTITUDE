using System;
using System.IO;
using System.Text;
using System.Threading;
using UnityEngine;
namespace Altitude
{
    // QA only. Copies the game's own output mix at the AudioListener.
    // No microphone, external audio or operating-system recording is used.
    public sealed class FrameSound : MonoBehaviour
    {
        float[] sample;
        int position,channels,rate;
        public int Samples=>Volatile.Read(ref position);
        public void Prepare(float duration)
        {
            rate=AudioSettings.outputSampleRate;
            sample=new float[2*rate*(int)Math.Ceiling(duration+2)];
        }
        void OnAudioFilterRead(float[] data,int ch)
        {
            var dest=sample;
            if(dest==null||position+data.Length>dest.Length||ch>2)return;
            channels=ch;
            Array.Copy(data,0,dest,position,data.Length);
            Volatile.Write(ref position,position+data.Length);
        }
        public bool Write(string file,int first,int count)
        {
            if(channels<=0||count<256||first<0||first+count>Samples)return false;
            using var stream=new BinaryWriter(new FileStream(file,FileMode.CreateNew,FileAccess.Write,FileShare.Read,65536));
            void Tag(string s)=>stream.Write(Encoding.ASCII.GetBytes(s));
            Tag("RIFF");stream.Write(36+2*count);Tag("WAVE");Tag("fmt ");stream.Write(16);
            stream.Write((short)1);stream.Write((short)channels);stream.Write(rate);
            stream.Write(2*channels*rate);stream.Write((short)(channels*2));stream.Write((short)16);
            Tag("data");stream.Write(count*2);
            for(int i=first;i<first+count;i++)stream.Write((short)Mathf.Clamp(sample[i]*32767,-32768,32767));
            return true;
        }
    }
}

using UnityEngine;
namespace Altitude
{
    /// All clips are local, generated sound effects and contain no player audio.
    public sealed class FieldAudio
    {
        readonly AudioSource source;
        readonly bool mute;
        public FieldAudio(Transform anchor,string name,bool loop=true)
        {
            mute=RunEvidence.Arg("-altSilent")=="1";
            source=anchor.gameObject.AddComponent<AudioSource>();
            source.clip=Resources.Load<AudioClip>("Audio/"+name);
            if(!source.clip)throw new System.InvalidOperationException("Missing effect "+name);
            source.spatialBlend=0;source.loop=loop;source.volume=0;source.playOnAwake=loop&&!mute;
            if(loop&&!mute)source.Play();
        }
        public void Level(float level,float pitch,float dt,float response=12)
        {
            if(mute)return;
            source.pitch=pitch;
            source.volume=Mathf.Lerp(source.volume,level,1-Mathf.Exp(-dt*response));
        }
        public void Play(float amp,float pitch=1)
        {
            if(mute)return;
            source.volume=amp;source.pitch=pitch;source.Play();
        }
    }
}

using System;

namespace Altitude
{
    // A personal reference contains only first crossing times on a fixed
    // course. No sensor, identity, position, heading or input data is stored.
    public sealed class PassTimes
    {
        public const int Step=10;
        const int Capacity=2048;
        readonly int[] current=new int[Capacity];
        int[] reference;
        int count;
        int recent;
        bool jumped;
        public int Count=>count;
        public int Total=>reference?.Length??0;
        public void Start(int bestTicks,string saved)
        {
            count=recent=0;
            jumped=false;
            reference=Decode(bestTicks,saved);
        }

        // Call after applying penalties for this step. Rewinding or reaching a
        // marker for the second time never overwrites the original crossing.
        public void StepTo(float metres,int scoreTicks)
        {
            if(!(metres>=0&&metres<=Step*Capacity)||scoreTicks<=0)return;
            int marker=(int)(metres/Step);
            if(marker<=count)return;
            if(marker!=count+1||count>0&&scoreTicks<=current[count-1]){
                jumped=true;
                return;
            }
            current[count++]=recent=scoreTicks;
        }
        public bool Delta(float metres,int scoreTicks,out int delta)
        {
            delta=0;
            if(reference==null||jumped||count<2||count>reference.Length||
                scoreTicks<recent||scoreTicks-recent>180||metres<count*Step||metres>=(count+1)*Step)return false;
            delta=recent-reference[count-1];
            return true;
        }
        public string Encode(int finish)
        {
            if(jumped||count<2||current[count-1]>finish)return "";
            int[] values=new int[count+3];
            values[0]=1;values[1]=finish;values[2]=count;
            Array.Copy(current,0,values,3,count);
            byte[] buffer=new byte[values.Length*4];
            Buffer.BlockCopy(values,0,buffer,0,buffer.Length);
            return Convert.ToBase64String(buffer);
        }
        static int[] Decode(int finish,string saved)
        {
            if(finish<=0||string.IsNullOrEmpty(saved)||saved.Length>(Capacity+3)*6)return null;
            byte[] raw;
            try{raw=Convert.FromBase64String(saved);}catch(FormatException){return null;}
            int length=raw.Length/4-3;
            if(length<2||length>Capacity||raw.Length%4!=0||BitConverter.ToInt32(raw,0)!=1||
               BitConverter.ToInt32(raw,4)!=finish||BitConverter.ToInt32(raw,8)!=length)return null;
            var marks=new int[length];
            Buffer.BlockCopy(raw,12,marks,0,length*4);
            int previous=0;
            foreach(int t in marks){
                if(t<=previous||t>finish)return null;
                previous=t;
            }
            return marks;
        }
    }
}

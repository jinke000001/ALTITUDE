using System;
using System.IO;
using System.Text;
using System.Globalization;
namespace Altitude
{
    public sealed class PadEvidence : IDisposable
    {
        readonly double[] buffer=new double[32*PhoneLink.TraceWidth];
        readonly StreamWriter trace;
        readonly StringBuilder line=new StringBuilder(280);
        public PadEvidence(RunEvidence run)
        {
            if(!string.IsNullOrEmpty(run.Folder)&&RunEvidence.Arg("-altRecord")=="1"){
                trace=new StreamWriter(new FileStream(Path.Combine(run.Folder,"phone.csv"),FileMode.CreateNew,FileAccess.Write,FileShare.Read,65536),new UTF8Encoding(false),65536);
                trace.WriteLine(PhoneLink.TraceHeader);
            }
        }
        public void Begin(PhoneLink phone){if(trace!=null)phone.Capture(true);}
        public void Drain(PhoneLink phone)
        {
            if(trace==null)return;
            int rows;do{
            rows=phone.ReadSamples(buffer);
            for(int j=0;j<rows;j++){
                line.Clear();
                for(int k=0;k<PhoneLink.TraceWidth;k++){
                    if(k>0)line.Append(',');
                    line.Append(buffer[j*PhoneLink.TraceWidth+k].ToString("R",CultureInfo.InvariantCulture));
                }
                trace.WriteLine(line.ToString());
            }
            }while(rows==32);
        }
        public void Dispose(){trace?.Dispose();}
    }
}

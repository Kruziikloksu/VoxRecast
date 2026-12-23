using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NAudio.Wave;

namespace VoxRecast
{
    // The self-test feeds PCM through the same event handlers as the microphone.
    internal static class RecordingChecks
    {
        sealed class Input : IWaveIn
        {
            public WaveFormat WaveFormat { get; set; } = new WaveFormat(16000,16,1);
            public event EventHandler<WaveInEventArgs> DataAvailable;
            public event EventHandler<StoppedEventArgs> RecordingStopped;
            public bool Running { get; private set; }
            public void StartRecording() => Running=true;
            public void Send(byte[] pcm)
            {
                if(!Running) throw new Exception("Recording ended prematurely");
                DataAvailable(this,new WaveInEventArgs(pcm,pcm.Length));
            }
            public void StopRecording()
            {
                Running=false;
                RecordingStopped(this,new StoppedEventArgs());
            }
            public void Dispose() => Running=false;
        }

        public static void Run(TextWriter log,byte[] phrase)
        {
            // Ten simulated minutes of 40 ms callbacks reusing a single buffer.
            var input=new Input();
            int position=0,parts=0;
            var frame=new byte[1280];
            new Random(42).NextBytes(frame);
            Task<string> Verify(byte[] pcm)
            {
                if(pcm.Length>14*32000) throw new Exception("Segment too large");
                for(int i=0;i<pcm.Length;i++)
                    if(pcm[i]!=frame[position++%frame.Length]) throw new Exception("PCM discontinuity");
                return Task.FromResult((++parts).ToString());
            }
            using(var recording=new Recording(input,Verify,CancellationToken.None))
            {
                for(int i=0;i<600*25;i++) input.Send(frame);
                string result=recording.Finish().GetAwaiter().GetResult();
                if(position!=600*32000 || input.Running || result!=string.Join(" ",Enumerable.Range(1,parts)))
                    throw new Exception("Missing or out-of-order audio");
            }
            log.WriteLine($"PASS 600 s simulated capture, {parts} segments, all PCM bytes preserved");

            var pending=new TaskCompletionSource<string>();
            using(var cancel=new CancellationTokenSource())
            using(var recording=new Recording(input,_=>pending.Task,cancel.Token))
            {
                input.Send(new byte[30*32000]);
                var result=recording.Finish();
                cancel.Cancel();
                pending.SetResult("discard");
                try { result.GetAwaiter().GetResult(); throw new Exception("Stale text after cancellation"); }
                catch(OperationCanceledException) {}
            }
            string text=new string('字',179)+"🎤"+string.Concat(Enumerable.Repeat("继续朗读。Hello world! ",70));
            var pieces=Synthesis.Parts(text).ToArray();
            if(string.Concat(pieces)!=text || pieces.Any(p=>p.Length>180 || char.IsHighSurrogate(p[p.Length-1])))
                throw new Exception("Long text corrupted");
            log.WriteLine("PASS cancellation and long text splitting");

            var audio=new byte[36*32000];
            foreach(int second in new[]{1,16,30}) Buffer.BlockCopy(phrase,0,audio,second*32000,phrase.Length);
            int recognized=0;
            using(var recording=new Recording(input,async pcm=>{
                string part=await Dictation.Decode(pcm,Dictation.Chinese);
                if(part.Length>1) recognized++;
                return part;
            },CancellationToken.None))
            {
                input.Send(audio);
                var result=recording.Finish().GetAwaiter().GetResult();
                log.WriteLine("36 s SenseVoice: "+result);
                if(recognized!=3) throw new Exception("Long recording lost speech");
            }
        }
    }
}

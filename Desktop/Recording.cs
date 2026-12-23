using System;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NAudio.Wave;

namespace VoxRecast
{
    // The recognizers receive short utterances even when the key is held for minutes.
    internal sealed class SegmentedDictation
    {
        const int BytesPerSecond = 16000 * 2;
        const int Frame = BytesPerSecond / 50;
        readonly byte[] buffer = new byte[14 * BytesPerSecond];
        readonly Func<byte[],Task<string>> decode;
        readonly CancellationToken cancellation;
        readonly StringBuilder text = new StringBuilder();
        Task tail = Task.CompletedTask;
        int used;

        internal SegmentedDictation(Func<byte[],Task<string>> decode, CancellationToken cancellation)
        {
            this.decode=decode;
            this.cancellation=cancellation;
        }

        // Called serially by the recorder. Copy only valid PCM, since WinMM reuses its buffers.
        internal void Write(byte[] bytes, int count)
        {
            for(int offset=0;offset<count;)
            {
                int take=Math.Min(count-offset,buffer.Length-used);
                Buffer.BlockCopy(bytes,offset,buffer,used,take);
                used+=take;
                offset+=take;
                if(used==buffer.Length) Submit(FindPause());
            }
        }

        int FindPause()
        {
            // Split in the middle of the quietest 200 ms, retaining at least one second
            // for the next utterance even when the user releases right after the split.
            const int width=10*Frame;
            int start=8*BytesPerSecond, best=start;
            long energy=0, lowest=long.MaxValue;
            for(int i=start;i<13*BytesPerSecond;i+=2)
            {
                int sample=BitConverter.ToInt16(buffer,i);
                energy+=sample*sample;
                if(i>=start+width)
                {
                    int old=BitConverter.ToInt16(buffer,i-width);
                    energy-=old*old;
                }
                if(i+2>=start+width && (i+2)%Frame==0 && energy<=lowest)
                {
                    best=i+2-width/2;
                    lowest=energy;
                }
            }
            return best;
        }

        void Submit(int length)
        {
            var pcm=new byte[length];
            Buffer.BlockCopy(buffer,0,pcm,0,length);
            used-=length;
            Buffer.BlockCopy(buffer,length,buffer,0,used);
            var previous=tail;
            tail=Task.Run(async () => {
                await previous.ConfigureAwait(false);
                cancellation.ThrowIfCancellationRequested();
                string part=(await decode(pcm).ConfigureAwait(false)).Trim();
                if(part.Length==0 || cancellation.IsCancellationRequested) return;
                if(text.Length>0)
                {
                    char last=text[text.Length-1];
                    if(last<=127 && part[0]<=127 && !char.IsPunctuation(part[0])) text.Append(' ');
                }
                text.Append(part);
            });
        }

        internal async Task<string> Complete()
        {
            if(used>0) Submit(used);
            await tail.ConfigureAwait(false);
            cancellation.ThrowIfCancellationRequested();
            return text.ToString();
        }
    }

    internal sealed class Recording : IDisposable
    {
        readonly IWaveIn recorder;
        readonly SegmentedDictation segments;
        readonly TaskCompletionSource<bool> stopped =
            new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        int ending, disposed;
        volatile int level;
        public int Level => level;
        public bool Ended => stopped.Task.IsCompleted;

        public Recording(int device, string language, CancellationToken cancellation)
            : this(new WaveInEvent {
                DeviceNumber=device, WaveFormat=new WaveFormat(16000,16,1),
                BufferMilliseconds=40, NumberOfBuffers=4
            }, pcm=>Dictation.Decode(pcm,language),cancellation) {}

        internal Recording(IWaveIn input, Func<byte[],Task<string>> decode, CancellationToken cancellation)
        {
            segments=new SegmentedDictation(decode,cancellation);
            recorder=input;
            recorder.DataAvailable+=Capture;
            recorder.RecordingStopped+=(_,e)=>{
                if(e.Exception!=null) stopped.TrySetException(e.Exception);
                else stopped.TrySetResult(true);
            };
            try { recorder.StartRecording(); }
            catch { Dispose(); throw; }
        }

        void Capture(object sender, WaveInEventArgs e)
        {
            if(Volatile.Read(ref disposed)!=0) return;
            segments.Write(e.Buffer,e.BytesRecorded);
            int peak=0;
            for(int i=0;i+1<e.BytesRecorded;i+=2)
                peak=Math.Max(peak,Math.Abs((int)BitConverter.ToInt16(e.Buffer,i)));
            level=Math.Min(100,peak/200);
        }

        void Stop()
        {
            if(Interlocked.Exchange(ref ending,1)!=0)return;
            try { recorder.StopRecording(); }
            catch(Exception ex) { stopped.TrySetException(ex); }
        }

        public async Task<string> Finish()
        {
            try
            {
                Stop();
                if(await Task.WhenAny(stopped.Task,Task.Delay(2500))!=stopped.Task)
                    throw new TimeoutException("麦克风停止超时");
                await stopped.Task;
            }
            finally { Dispose(); }
            return await segments.Complete();
        }

        public void Dispose()
        {
            if(Interlocked.Exchange(ref disposed,1)!=0)return;
            Stop();
            recorder.Dispose();
        }
    }
}

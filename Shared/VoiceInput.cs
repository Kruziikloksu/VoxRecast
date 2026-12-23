using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Speech.AudioFormat;
using System.Speech.Recognition;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NAudio.Wave;

namespace VoxRecast
{
    // One recording per key press. No open audio device between presses.
    internal sealed class Clip : IDisposable
    {
        public const int Seconds = 15;
        const int Limit = 32000 * Seconds;
        readonly MemoryStream data = new MemoryStream();
        readonly WaveInEvent recorder;
        readonly TaskCompletionSource<bool> stopped =
            new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        readonly Timer watchdog;
        int ending, disposed;
        public int Level { get; private set; }
        public bool Ended => stopped.Task.IsCompleted;

        public Clip(int device)
        {
            recorder = new WaveInEvent {
                DeviceNumber = device, WaveFormat = new WaveFormat(16000, 16, 1),
                BufferMilliseconds = 40, NumberOfBuffers = 4
            };
            recorder.DataAvailable += Capture;
            recorder.RecordingStopped += (s,e) => {
                if (e.Exception != null) stopped.TrySetException(e.Exception);
                else stopped.TrySetResult(true);
            };
            watchdog = new Timer(_ => Stop(), null, Timeout.Infinite, Timeout.Infinite);
            try
            {
                recorder.StartRecording();
                watchdog.Change(Seconds * 1000, Timeout.Infinite);
            }
            catch { Dispose(); throw; }
        }

        void Capture(object sender, WaveInEventArgs e)
        {
            lock(data)
            {
                if (disposed != 0) return;
                int n = Math.Min(e.BytesRecorded, Limit - (int)data.Length);
                data.Write(e.Buffer, 0, n);
                int peak = 0;
                for (int i=0;i+1<n;i+=2) peak = Math.Max(peak, Math.Abs((int)BitConverter.ToInt16(e.Buffer,i)));
                Level = Math.Min(100, peak / 200);
            }
        }

        void Stop()
        {
            if (Interlocked.Exchange(ref ending,1) != 0) return;
            try { recorder.StopRecording(); }
            catch(Exception ex) { stopped.TrySetException(ex); }
        }

        public async Task<byte[]> Finish()
        {
            Stop();
            if (await Task.WhenAny(stopped.Task, Task.Delay(2500)) != stopped.Task)
                throw new TimeoutException("麦克风停止超时");
            await stopped.Task;
            lock(data) return data.ToArray();
        }

        public void Dispose()
        {
            if (Interlocked.Exchange(ref disposed,1) != 0) return;
            watchdog.Dispose();
            Stop();
            recorder.Dispose();
            lock(data) data.Dispose();
        }
    }

    internal static partial class Dictation
    {
        public static string[] Languages() => SpeechRecognitionEngine.InstalledRecognizers()
            .Select(r => r.Culture.Name).Distinct().OrderByDescending(s => s == "zh-CN").ToArray();

        public static Task<string> Decode(byte[] pcm, string language)
            => Task.Run(() => DecodeLocal(pcm, language));

        public static string Recognize(byte[] pcm, string language, bool wave = false)
        {
            if (!wave && pcm.Length < 6400) return "";
            if (!Languages().Contains(language)) throw new InvalidOperationException("缺少系统语音识别包 " + language);
            using (var stream = new MemoryStream(pcm, false))
            using (var done = new ManualResetEvent(false))
            using (var engine = new SpeechRecognitionEngine(CultureInfo.GetCultureInfo(language)))
            {
                var text = new StringBuilder();
                Exception error = null;
                engine.LoadGrammar(new DictationGrammar());
                engine.InitialSilenceTimeout = TimeSpan.FromSeconds(15);
                engine.BabbleTimeout = TimeSpan.FromSeconds(15);
                engine.SpeechRecognized += (_,e) => {
                    string segment = e.Result.Text.Trim();
                    if (segment.Length == 0) return;
                    if (text.Length > 0) text.Append(language.StartsWith("zh") ? "，" : " ");
                    text.Append(segment);
                };
                engine.RecognizeCompleted += (_,e) => { error = e.Error; done.Set(); };
                if (wave) engine.SetInputToWaveStream(stream);
                else engine.SetInputToAudioStream(stream,
                    new SpeechAudioFormatInfo(16000, AudioBitsPerSample.Sixteen, AudioChannel.Mono));
                engine.RecognizeAsync(RecognizeMode.Multiple);
                if (!done.WaitOne(25000))
                {
                    engine.RecognizeAsyncCancel();
                    throw new TimeoutException("语音识别超时");
                }
                if (error != null) throw error;
                return text.ToString().Trim();
            }
        }
    }
}

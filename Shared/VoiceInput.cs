using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Speech.AudioFormat;
using System.Speech.Recognition;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace VoxRecast
{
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

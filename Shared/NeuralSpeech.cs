using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using SherpaOnnx;

namespace VoxRecast
{
    internal static partial class Dictation
    {
        public const string Chinese = "SenseVoice 中文";
        public const string English = "SenseVoice 英语";
        public const string Auto = "SenseVoice 自动";
        const string WindowsPrefix = "Windows ";
        static readonly object gate = new object();
        static readonly string folder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"SenseVoice");
        static OfflineRecognizer engine;
        static string activeLanguage;

        public static string[] Choices() => new[] { Chinese, Auto, English }
            .Concat(Languages().Select(x => WindowsPrefix + x)).ToArray();

        static string ModelLanguage(string choice)
        {
            if (choice == Chinese || choice == "zh-CN") return "zh";
            if (choice == English || choice == "en-US") return "en";
            if (choice == Auto || choice == "auto") return "auto";
            return null;
        }

        // Warm-up never opens the microphone. Keep only one CPU model per process.
        public static void WarmUp(string choice)
        {
            var lang = ModelLanguage(choice);
            if (lang == null) return;
            _ = Task.Run(() => {
                try { lock (gate) Load(lang); }
                catch { /* Report setup errors to the caller at the next explicit decode. */ }
            });
        }

        static void Load(string lang)
        {
            if (engine != null && activeLanguage == lang) return;
            var config = new OfflineRecognizerConfig();
            var model = Path.Combine(folder,"model.int8.onnx");
            var tokens = Path.Combine(folder,"tokens.txt");
            if (!File.Exists(model) || new FileInfo(model).Length != 239233841 ||
                !File.Exists(tokens) || new FileInfo(tokens).Length != 315894)
                throw new IOException("SenseVoice 模型缺失或不完整，请解压整个安装包");
            config.ModelConfig.SenseVoice.Model = model;
            config.ModelConfig.SenseVoice.Language = lang;
            config.ModelConfig.SenseVoice.UseInverseTextNormalization = 1;
            config.ModelConfig.Tokens = tokens;
            config.ModelConfig.NumThreads = Math.Min(3, Environment.ProcessorCount);
            config.ModelConfig.Provider = "cpu";
            engine?.Dispose();
            engine = null;
            engine = new OfflineRecognizer(config);
            activeLanguage = lang;
        }

        static string DecodeLocal(byte[] pcm, string choice)
        {
            if (pcm.Length < 6400) return "";
            string lang = ModelLanguage(choice);
            if (lang == null)
            {
                if (!choice.StartsWith(WindowsPrefix,StringComparison.Ordinal))
                    throw new ArgumentException("未知语音识别选项");
                return Recognize(pcm,choice.Substring(WindowsPrefix.Length));
            }

            // Ignore silent recordings and brief clicks; avoid amplifying background hiss.
            int count = pcm.Length / 2, voicedFrames = 0;
            double peak = 0;
            var audio = new float[count];
            for (int start = 0; start < count; start += 320)
            {
                double energy = 0;
                int end = Math.Min(start+320,count);
                for (int i=start; i<end; ++i)
                {
                    float sample = BitConverter.ToInt16(pcm,i*2) / 32768f;
                    audio[i] = sample;
                    energy += sample*sample;
                    peak = Math.Max(peak,Math.Abs(sample));
                }
                if (energy > (end-start)*0.00000225) voicedFrames++;
            }
            if (voicedFrames < 4) return "";
            float gain = (float)Math.Min(6, .8 / peak);
            if (gain > 1) for (int i=0;i<count;++i) audio[i] *= gain;

            lock (gate)
            {
                Load(lang);
                using (var stream = engine.CreateStream())
                {
                    stream.AcceptWaveform(16000,audio);
                    engine.Decode(stream);
                    string result = Regex.Replace(stream.Result.Text ?? "", @"<\|[^|]*\|>", "").Trim();
                    return result.Any(char.IsLetterOrDigit) ? result : "";
                }
            }
        }
    }
}

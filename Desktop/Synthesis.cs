using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Windows.Media.SpeechSynthesis;

namespace VoxRecast
{
    internal static class Synthesis
    {
        internal static VoiceInformation[] Voices() => SpeechSynthesizer.AllVoices
            .OrderByDescending(v => v.Language == "zh-CN").ThenBy(v => v.DisplayName).ToArray();

        internal static async Task<byte[]> Wave(string text, VoiceInformation voice, double rate)
        {
            using (var speaker = new SpeechSynthesizer())
            {
                speaker.Voice = voice;
                speaker.Options.SpeakingRate = rate;
                using (var stream = await speaker.SynthesizeTextToStreamAsync(text))
                using (var source = stream.AsStreamForRead())
                using (var buffer = new MemoryStream())
                {
                    await source.CopyToAsync(buffer);
                    return buffer.ToArray();
                }
            }
        }
    }
}

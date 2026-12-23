using System;
using System.Collections.Generic;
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

        // Keep the synthesized waveform bounded even for very long transcripts.
        internal static IEnumerable<string> Parts(string text)
        {
            const int limit=180;
            for(int offset=0;offset<text.Length;)
            {
                int end=offset+Math.Min(limit,text.Length-offset);
                if(end<text.Length)
                {
                    int boundary=0;
                    for(int i=end-1;i>=offset+limit/3;i--)
                    {
                        char c=text[i];
                        if("。！？.!?；;\n".IndexOf(c)>=0) {boundary=i+1;break;}
                        if(boundary==0 && (char.IsWhiteSpace(c) || c=='，' || c==',')) boundary=i+1;
                    }
                    if(boundary!=0) end=boundary;
                    if(char.IsHighSurrogate(text[end-1])) end--;
                }
                string part=text.Substring(offset,end-offset);
                if(!string.IsNullOrWhiteSpace(part)) yield return part;
                offset=end;
            }
        }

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

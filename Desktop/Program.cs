using System;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;

namespace VoxRecast
{
    static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            if (args.Length >= 2 && args[0] == "--self-test")
            {
                using (var log = new StreamWriter(args[1]) { AutoFlush = true })
                try { Check(log,Path.ChangeExtension(args[1],"png"),args.ElementAtOrDefault(2)); }
                catch (Exception e) { log.WriteLine(e); Environment.ExitCode=1; }
                return;
            }
            using (var mutex = new System.Threading.Mutex(true, @"Local\VoxRecast.Desktop", out bool first))
            {
                if (!first) { MessageBox.Show("转声筒已在运行，请切换到原窗口。"); return; }
                // Keep the old registration as well so two versions never record the same hotkey.
                using (var compatibility = new System.Threading.Mutex(false, @"Local\StickVoiceBridgeDesktop", out bool available))
                {
                    if (!available) { MessageBox.Show("请先退出旧版程序，再打开转声筒。", "转声筒"); return; }
                    Application.Run(new MainForm());
                }
            }
        }

        // Local loopback using an in-memory synthetic sample. No capture or playback.
        static string Compare(TextWriter log, byte[] pcm)
        {
            var timer=System.Diagnostics.Stopwatch.StartNew();
            string result=Dictation.Decode(pcm,Dictation.Chinese).GetAwaiter().GetResult();
            log.WriteLine($"SenseVoice ({timer.ElapsedMilliseconds} ms): "+result);
            log.WriteLine("Windows: "+Dictation.Recognize(pcm,"zh-CN"));
            return result;
        }

        static void Check(TextWriter log,string screenshot,string sample)
        {
            log.WriteLine("STT: "+string.Join(", ",Dictation.Languages()));
            foreach (var v in Synthesis.Voices()) log.WriteLine("TTS: "+v.DisplayName);
            for (int i=0;i<WaveInEvent.DeviceCount;i++) log.WriteLine("in: "+WaveInEvent.GetCapabilities(i).ProductName);
            for (int i=0;i<WaveOut.DeviceCount;i++) log.WriteLine("out: "+WaveOut.GetCapabilities(i).ProductName);
            var voice = Synthesis.Voices().First(v=>v.Language=="zh-CN");
            var bytes = Synthesis.Wave("你好，今天天气很好。请大家注意安全。", voice,1).GetAwaiter().GetResult();
            using (var file = new WaveFileReader(new MemoryStream(bytes)))
            using (var pcm = new MemoryStream())
            {
                log.WriteLine("Wave: "+file.WaveFormat);
                var provider = new SampleToWaveProvider16(new WdlResamplingSampleProvider(file.ToSampleProvider(),16000));
                var buf = new byte[4096];
                int n;
                while ((n=provider.Read(buf,0,buf.Length))>0) pcm.Write(buf,0,n);
                string result=Compare(log,pcm.ToArray());
                if (result.Length<2 || Dictation.Decode(new byte[32000],"zh-CN").Result.Length>0)
                    throw new Exception("Dictation test failed");
                var reply = Synthesis.Wave(result,voice,1.15).GetAwaiter().GetResult();
                log.WriteLine("Re-synthesized bytes: "+reply.Length);
                RecordingChecks.Run(log,pcm.ToArray());
            }
            bool checkOutput=sample=="--check-output";
            if (sample!=null && !checkOutput)
            {
                using (var file=new WaveFileReader(sample))
                {
                    if(file.WaveFormat.SampleRate!=16000 || file.WaveFormat.BitsPerSample!=16 || file.WaveFormat.Channels!=1)
                        throw new Exception("Expected 16kHz mono PCM");
                    byte[] pcm=new byte[file.Length];
                    file.Read(pcm,0,pcm.Length);
                    log.WriteLine("Reference sample: "+file.TotalTime);
                    Compare(log,pcm);
                }
                string[] lines={"他在左边拿着火箭筒，小心别被炸到。","你先别开枪，等我捡到武器再打。",
                    "我来挡一下，你从右边跳过去。","这张地图怎么又是黑洞枪啊？","帮我把背包里的长矛扔出来。","快跑，有人丢了个手雷。"};
                var voices=Synthesis.Voices().Where(v=>v.Language=="zh-CN").ToArray();
                for(int i=0;i<lines.Length;i++)
                {
                    log.WriteLine("Input: "+lines[i]);
                    var wave=Synthesis.Wave(lines[i],voices[i%voices.Length],1.2).GetAwaiter().GetResult();
                    using(var file=new WaveFileReader(new MemoryStream(wave)))
                    {
                        byte[] pcm=new byte[file.Length];
                        file.Read(pcm,0,pcm.Length);
                        Compare(log,pcm);
                    }
                }
            }
            using (var form=new MainForm(true))
            {
                form.ShowInTaskbar=false;
                form.StartPosition=FormStartPosition.Manual;
                form.Location=new System.Drawing.Point(-25000,-25000);
                form.Show();
                InteractionChecks.Run(log);
                if(checkOutput)
                {
                    // Exercise the real player with silence, without opening a recording device.
                    using(var buffer=new MemoryStream())
                    {
                        using(var writer=new WaveFileWriter(buffer,new WaveFormat(16000,16,1)))
                            writer.Write(new byte[64000],0,64000);
                        var playback=form.PlayWave(buffer.ToArray());
                        var timer=System.Diagnostics.Stopwatch.StartNew();
                        while(!playback.IsCompleted)
                        {
                            if(timer.ElapsedMilliseconds>6000) throw new TimeoutException("Playback stalled");
                            Application.DoEvents();
                            System.Threading.Thread.Sleep(5);
                        }
                        playback.GetAwaiter().GetResult();
                        log.WriteLine("PASS silent playback in application process");
                    }
                }
                using (var capture=new System.Drawing.Bitmap(form.Width,form.Height))
                {
                    form.DrawToBitmap(capture, new System.Drawing.Rectangle(0,0,form.Width,form.Height));
                    capture.Save(screenshot);
                }
            }
        }
    }
}

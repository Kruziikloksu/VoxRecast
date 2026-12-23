using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace VoxRecast
{
    internal static class InteractionChecks
    {
        // Executed only by --self-test, with simulated key states and audio sinks.
        internal static void Run(TextWriter log)
        {
            void Check(bool test) { if (!test) throw new Exception("Interaction check failed"); }
            Check(TalkKey.Read(null).Title=="左 Alt");
            Check(TalkKey.Read("鼠标侧键 2").Has(Keys.XButton2));
            Check(!TalkKey.Read("仅窗口按钮").Enabled);
            var binding=new TalkKey(Keys.LMenu,Keys.RControlKey,Keys.A,Keys.XButton1);
            var saved=TalkKey.Read(binding.Code);
            Check(saved.Title==binding.Title);
            Check(saved.Down(k=>true));
            foreach (var vk in new[]{Keys.LMenu,Keys.RControlKey,Keys.A,Keys.XButton1})
                Check(!saved.Down(key=>key!=vk));
            Check(!saved.Has(Keys.RMenu) && !saved.Has(Keys.LControlKey));
            log.WriteLine("PASS modifier sides, multi-key hold/release, mouse, default and migration");

            void Wait(Func<bool> done)
            {
                var t=System.Diagnostics.Stopwatch.StartNew();
                while(!done())
                {
                    if(t.ElapsedMilliseconds>3000)throw new TimeoutException("Queue stalled");
                    Application.DoEvents();
                    System.Threading.Thread.Sleep(1);
                }
            }

            var queue=new SpeechQueue();
            var events=new List<string>();
            var first=new TaskCompletionSource<bool>();
            var later=new TaskCompletionSource<string>();
            int errors=0;
            queue.Failed+=_=>errors++;
            Task Play(string text)
            {
                events.Add("play"+text);
                return text=="1"?first.Task:Task.CompletedTask;
            }
            void Show(string s)=>events.Add("text"+s);
            void Add(string s)=>queue.Add(()=>Task.FromResult(s),Show,Play);
            Add("1");
            Wait(()=>events.Contains("play1"));
            Add("2");Add("3");
            Wait(()=>events.Contains("text3"));
            Check(queue.ListeningQueue==3 && string.Join(",",events)=="text1,play1,text2,text3");
            first.SetResult(true);
            Wait(()=>!queue.Active);
            Check(string.Join(",",events)=="text1,play1,text2,text3,play2,play3");
            queue.Add(()=>later.Task,Show,Play);
            Add("discard");
            Application.DoEvents();
            queue.Clear();
            later.SetResult("old");
            queue.Add(()=>Task.FromException<string>(new Exception("simulated")),Show,Play);
            Add("4");
            Wait(()=>!queue.Active);
            Check(errors==1 && events.Count==8 && events[7]=="play4");
            log.WriteLine("PASS simultaneous recognition and playback, FIFO, cancellation and failure recovery");
        }
    }
}

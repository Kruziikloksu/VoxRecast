using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using NAudio.Wave;
using Windows.Media.SpeechSynthesis;

namespace VoxRecast
{
    internal sealed class MainForm : Form
    {
        static readonly Color Bg = Color.FromArgb(19,25,37), Panel = Color.FromArgb(32,42,60),
            Muted = Color.FromArgb(162,183,206), Accent = Color.FromArgb(100,226,202),
            Warning = Color.FromArgb(255,193,112);
        readonly ComboBox input, output, voices, language, speed;
        readonly Button hotkey;
        TalkKey shortcut;
        readonly Label status;
        readonly TextBox transcript;
        readonly CheckBox auto;
        readonly Button talk, speak, cancel, refresh;
        readonly ProgressBar meter;
        readonly Timer poll = new Timer { Interval = 35 };
        readonly string settings = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "VoxRecast","settings.txt");
        readonly double[] rates = {.8, .9, 1, 1.1, 1.25, 1.5, 1.75};
        readonly VoiceInformation[] installed = Synthesis.Voices();
        Recording clip;
        System.Threading.CancellationTokenSource recognition = new System.Threading.CancellationTokenSource();
        readonly System.Diagnostics.Stopwatch duration = new System.Diagnostics.Stopwatch();
        long displayedSeconds;
        WaveOutEvent player;
        int epoch;
        bool mouseHeld, lastDown, lastEscape, closing;
        readonly SpeechQueue pipeline = new SpeechQueue();
        string idleMessage = "就绪   ·   按住说话，或在上方输入文字测试输出";
        bool idleWarning;

        public MainForm(bool offlineTest=false)
        {
            AutoScaleDimensions = new SizeF(96,96);
            AutoScaleMode = AutoScaleMode.Dpi;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(746,546);
            Text = "转声筒";
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            BackColor = Bg; ForeColor = Color.White;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            Font = new Font("Microsoft YaHei UI",10f);
            var mark = new PictureBox { SizeMode=PictureBoxSizeMode.Zoom };
            using (var small = new Icon(Icon,40,40)) mark.Image = small.ToBitmap();
            mark.Disposed += (_,__) => mark.Image?.Dispose();
            mark.SetBounds(27,17,42,42);
            Controls.Add(mark);
            AddLabel("转声筒",78,16,111,42,22,Color.White,true);
            AddLabel("本地语音识别    /    微软朗读",195,25,300,28,10,Muted);
            refresh = MakeButton("刷新设备",593,22,125,34,false);
            AddLabel("录音麦克风",28,77,325,24,10,Muted);
            AddLabel("朗读输出设备",384,77,334,24,10,Muted);
            input = List(28,105,332);
            output = List(384,105,334);
            input.DropDownWidth=output.DropDownWidth=390;
            AddLabel("识别引擎和语言",28,149,178,24,10,Muted);
            AddLabel("微软声音",221,149,200,24,10,Muted);
            AddLabel("语速",438,149,86,24,10,Muted);
            AddLabel("全局按键 · 点击修改",553,149,170,24,10,Muted);
            language=List(28,176,180);
            voices=List(221,176,200);
            speed=List(438,176,98);
            hotkey=MakeButton("",553,173,165,32,false);
            hotkey.AutoEllipsis=true;
            language.Items.AddRange(Dictation.Choices());
            foreach (var v in installed) voices.Items.Add(v.DisplayName);
            foreach(double r in rates) speed.Items.Add(r.ToString("0.##")+" ×");
            auto = new CheckBox { Text="松开后自动朗读", ForeColor=Color.White, AutoSize=true, Location=new Point(28,230) };
            Controls.Add(auto);
            AddLabel("朗读时可继续录音    ·    最小化可用",270,227,449,28,9,Muted).TextAlign=ContentAlignment.MiddleRight;
            transcript = new TextBox { Multiline=true, BorderStyle=BorderStyle.None, ForeColor=Color.White,
                Font=new Font("Microsoft YaHei UI",13f),BackColor=Panel, ScrollBars=ScrollBars.Vertical,MaxLength=0 };
            var box = new Panel { BackColor=Panel, Location=new Point(28,267),Size=new Size(690,102) };
            Controls.Add(box); box.Controls.Add(transcript); transcript.SetBounds(14,12,665,78);
            status = AddLabel("",28,376,690,38,10,Accent);
            meter = new ProgressBar { Minimum=0,Maximum=100,Style=ProgressBarStyle.Continuous };
            meter.SetBounds(28,417,690,5); Controls.Add(meter);
            talk = MakeButton("按住说话",28,443,325,50,true);
            speak = MakeButton("朗读文本",366,443,193,50,false);
            cancel = MakeButton("取消 / 停止",572,443,146,50,false);
            AddLabel("也可直接输入要朗读的文字。软件不会保存录音或文本，不更改 Windows 默认设备。",28,501,700,32,9,Muted);
            string[] saved = Array.Empty<string>();
            try
            {
                saved=ReadSettings(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));
            }
            catch(IOException) {}
            Devices(saved.ElementAtOrDefault(0),saved.ElementAtOrDefault(1));
            string choice=saved.ElementAtOrDefault(2);
            if (choice=="zh-CN") choice=Dictation.Chinese;
            if (choice=="en-US") choice=Dictation.English;
            SelectValue(language,choice,0);
            SelectValue(voices,saved.ElementAtOrDefault(3),0);
            SelectValue(speed,saved.ElementAtOrDefault(4),2);
            shortcut=TalkKey.Read(saved.ElementAtOrDefault(5));
            auto.Checked = saved.ElementAtOrDefault(6)!="0";
            pipeline.Changed += UpdateControls;
            pipeline.Failed += error => Feedback(error.GetBaseException().Message,true);
            UpdateControls();
            hotkey.Click += (_,__) => EditShortcut();
            Caption();
            refresh.Click += (_,__) => Devices(input.Text,output.Text);
            talk.MouseDown += (_,e) => { if (e.Button==MouseButtons.Left && clip==null) { mouseHeld=true; BeginClip(); } };
            talk.MouseUp += (_,__) => MouseReleased();
            talk.MouseCaptureChanged += (_,__) => {if (!talk.Capture) MouseReleased();};
            speak.Click += (_,__) => {
                var text=transcript.Text.Trim();
                if(text.Length==0){Feedback("请先输入文字或按住说话",true);return;}
                pipeline.Add(()=>Task.FromResult(text),null,Play);
            };
            cancel.Click += (_,__) => Cancel();
            poll.Tick += (_,__) => TickKeys();
            if (offlineTest) return;
            Shown += (_,__) => { lastDown=Down(); poll.Start(); Dictation.WarmUp(language.Text); };
            language.SelectionChangeCommitted+=(_,__)=>Dictation.WarmUp(language.Text);
            FormClosing += (_,__) => { closing=true;poll.Stop();Cancel();Save(); };
            FormClosed += (_,__) => {poll.Dispose();recognition.Dispose();};
            foreach(var list in new[]{input,output,language,voices,speed}) list.SelectionChangeCommitted+=(_,__)=>Save();
            auto.CheckedChanged+=(_,__)=>Save();
        }

        Label AddLabel(string text,int x,int y,int width,int height,float size,Color color,bool bold=false)
        {
            var l=new Label { Text=text,ForeColor=color,Font=new Font("Microsoft YaHei UI",size,bold?FontStyle.Bold:FontStyle.Regular),
                TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true,UseMnemonic=false };
            l.SetBounds(x,y,width,height); Controls.Add(l);return l;
        }
        ComboBox List(int x,int y,int w)
        {
            var b=new ComboBox { DropDownStyle=ComboBoxStyle.DropDownList,FlatStyle=FlatStyle.Flat,BackColor=Panel,ForeColor=Color.White,DropDownWidth=Math.Max(180,w) };
            b.SetBounds(x,y,w,32);Controls.Add(b);return b;
        }
        Button MakeButton(string caption,int x,int y,int w,int h,bool primary)
        {
            var b=new Button { Text=caption,BackColor=primary?Accent:Panel,ForeColor=primary?Bg:Color.White,FlatStyle=FlatStyle.Flat,
                Font=new Font("Microsoft YaHei UI",10,FontStyle.Bold),Cursor=Cursors.Hand };
            b.FlatAppearance.BorderSize=0;b.SetBounds(x,y,w,h);Controls.Add(b);return b;
        }
        static void SelectValue(ComboBox box,string value,int fallback)
        {
            int i=string.IsNullOrEmpty(value)?-1:box.Items.IndexOf(value);
            box.SelectedIndex=i>=0?i:(fallback<box.Items.Count?fallback:-1);
        }
        // List index zero is the Windows audio mapper (-1), never a guessed physical device.
        void Devices(string from, string to)
        {
            input.Items.Clear(); output.Items.Clear();
            input.Items.Add("系统默认麦克风");
            output.Items.Add("系统默认播放设备");
            for(int i=0;i<WaveInEvent.DeviceCount;i++) input.Items.Add(WaveInEvent.GetCapabilities(i).ProductName);
            for(int i=0;i<WaveOut.DeviceCount;i++) output.Items.Add(WaveOut.GetCapabilities(i).ProductName);
            SelectValue(input,from,string.IsNullOrEmpty(from)?0:-1);
            SelectValue(output,to,string.IsNullOrEmpty(to)?0:-1);
        }
        internal static string[] ReadSettings(string root)
        {
            var current=Path.Combine(root,"VoxRecast","settings.txt");
            if(File.Exists(current)) return File.ReadAllLines(current);
            var previous=Path.Combine(root,"ZhuanShengTong","settings.txt");
            if(File.Exists(previous)) return File.ReadAllLines(previous);
            var legacy=Path.Combine(root,"VoiceBridge","settings.txt");
            if(!File.Exists(legacy)) return Array.Empty<string>();
            var saved=File.ReadAllLines(legacy);
            // Legacy routing targeted a virtual microphone. Process capture follows local playback.
            if(saved.Length>1) saved[1]="";
            return saved;
        }
        void Save()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(settings));
                File.WriteAllLines(settings,new[]{input.Text,output.Text,language.Text,voices.Text,speed.Text,shortcut.Code,auto.Checked?"1":"0"});
            }
            catch(Exception e) { if(!closing) Status(e.Message,true); }
        }
        void Status(string message,bool warn=false)
        {
            status.ForeColor=warn?Warning:Accent;
            status.Text=message;
        }
        void EditShortcut()
        {
            poll.Stop();
            try
            {
                using(var editor=new KeyDialog(shortcut))
                {
                    if(editor.ShowDialog(this)!=DialogResult.OK)return;
                    shortcut=editor.Result;
                    Caption();
                    Feedback(shortcut.Enabled?"已绑定   ·   "+shortcut.Title:"已关闭全局按键，可使用窗口按钮");
                    Save();
                }
            }
            finally
            {
                lastDown=Down();
                lastEscape=TalkKey.Held(Keys.Escape);
                poll.Start();
            }
        }

        bool Down() => shortcut.Down(TalkKey.Held);

        void TickKeys()
        {
            bool down=Down(),escape=!shortcut.Has(Keys.Escape) && TalkKey.Held(Keys.Escape);
            bool clickingWindow=shortcut.Has(Keys.LButton) && ClientRectangle.Contains(PointToClient(Cursor.Position)) &&
                WindowState!=FormWindowState.Minimized && ActiveForm==this;
            if(escape && !lastEscape && (pipeline.Active || clip!=null)) Cancel();
            else if(!mouseHeld && down && !lastDown && clip==null && !clickingWindow) BeginClip();
            else if(clip!=null)
            {
                meter.Value=clip.Level;
                if(displayedSeconds!=duration.ElapsedMilliseconds/1000) RecordingCaption();
                if(clip.Ended || (!mouseHeld && !down)) EndClip();
            }
            lastDown=down;lastEscape=escape;
        }
        void MouseReleased() { if(mouseHeld){mouseHeld=false;EndClip();} }
        void RecordingCaption()
        {
            displayedSeconds=duration.ElapsedMilliseconds/1000;
            talk.Text=$"正在听…    {displayedSeconds/60:00}:{displayedSeconds%60:00}";
        }
        void Caption()
        {
            hotkey.Text=shortcut.Title;
            talk.AutoEllipsis=true;
            talk.Text="按住说话"+(shortcut.Enabled?"    ·    "+shortcut.Title:"");
        }

        void Feedback(string text,bool warning=false)
        {
            idleMessage=text;idleWarning=warning;
            UpdateControls();
        }

        void UpdateControls()
        {
            if(closing)return;
            bool free=!pipeline.Active && clip==null;
            input.Enabled=output.Enabled=language.Enabled=voices.Enabled=speed.Enabled=
                hotkey.Enabled=refresh.Enabled=auto.Enabled=free;
            speak.Enabled=clip==null && pipeline.Decoding==0;
            if(clip==null){Caption();meter.Value=0;}
            else RecordingCaption();
            int n=pipeline.ListeningQueue;
            var stages=new System.Collections.Generic.List<string>();
            if(clip!=null) stages.Add("录音中，松开结束");
            if(pipeline.Decoding>0) stages.Add("识别中"+(pipeline.Decoding>1?" × "+pipeline.Decoding:""));
            if(n>0) stages.Add(player==null?"正在合成":"正在朗读");
            if(n>1) stages.Add("待播 "+(n-1)+" 句");
            if(stages.Count==0) Status(idleMessage,idleWarning);
            else
            {
                if(clip==null) stages.Add("可继续按住说话");
                stages.Add(shortcut.Has(Keys.Escape)?"点击停止可全部取消":"Esc 全部取消");
                Status(string.Join("   ·   ",stages));
            }
        }
        void BeginClip()
        {
            try
            {
                int index=input.SelectedIndex-1;
                int count=WaveInEvent.DeviceCount;
                if(index < -1 || count==0 || index>=count ||
                    (index>=0 && WaveInEvent.GetCapabilities(index).ProductName!=input.Text))
                    throw new InvalidOperationException("请选择可用的录音麦克风，或刷新设备");
                if(language.SelectedIndex<0) throw new InvalidOperationException("请安装 Windows 语音识别包");
                clip=new Recording(index,language.Text,recognition.Token);
                duration.Restart();
                UpdateControls();
            }
            catch(Exception e) { mouseHeld=false; Status(e.GetBaseException().Message,true); }
        }
        void EndClip()
        {
            if (clip==null) return;
            duration.Stop();
            var current=clip; clip=null; mouseHeld=false;
            // Release immediately, including when another sentence is decoding.
            var recording=current.Finish();
            var autoplay=auto.Checked;
            pipeline.Add(()=>recording, text => {
                if(text.Length==0){Feedback("没有识别到语音，请检查输入设备或重新说一次",true);return;}
                transcript.Text=text;
                if(!autoplay)Feedback("识别完成   ·   可修改文字后点击朗读");
            }, autoplay ? (Func<string,Task>)Play : null);
        }

        async Task Play(string text)
        {
            int id=epoch;
            if(voices.SelectedIndex<0) throw new InvalidOperationException("未找到微软语音");
            var voice=installed[voices.SelectedIndex];
            double rate=rates[speed.SelectedIndex];
            foreach(var part in Synthesis.Parts(text))
            {
                if(id!=epoch)return;
                byte[] bytes=await Synthesis.Wave(part,voice,rate);
                if(id!=epoch)return;
                await PlayWave(bytes);
            }
            if(id==epoch)Feedback("朗读完成   ·   可以继续说话");
        }

        internal async Task PlayWave(byte[] bytes)
        {
            int id=epoch;
            // Keep playback in this process so other apps can capture its audio.
            int outputId=output.SelectedIndex-1;
            int count=WaveOut.DeviceCount;
            if(outputId < -1 || count==0 || outputId>=count ||
                (outputId>=0 && WaveOut.GetCapabilities(outputId).ProductName!=output.Text))
                throw new InvalidOperationException("请选择可用的朗读输出设备，或刷新设备");
            using(var wave=new WaveFileReader(new MemoryStream(bytes)))
            using(var playback=new WaveOutEvent{DeviceNumber=outputId, DesiredLatency=120})
            {
                var finished=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                playback.PlaybackStopped+=(_,e)=>{if(e.Exception==null)finished.TrySetResult(true);else finished.TrySetException(e.Exception);};
                playback.Init(wave);
                player=playback;
                try
                {
                    UpdateControls();
                    playback.Play();
                    await finished.Task;
                }
                finally { if(id==epoch)player=null; }
            }
        }
        void Cancel()
        {
            ++epoch;
            duration.Stop();
            recognition.Cancel();
            recognition.Dispose();
            recognition=new System.Threading.CancellationTokenSource();
            mouseHeld=false;
            var old=clip;clip=null;
            old?.Dispose();
            var active=player;player=null;
            pipeline.Clear();
            active?.Stop();
            if(!closing)Feedback("已全部取消");
        }
    }
}

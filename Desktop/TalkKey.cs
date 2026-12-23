using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace VoxRecast
{
    internal sealed class TalkKey
    {
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vk);
        internal static bool Held(Keys key) => GetAsyncKeyState((int)key)<0;
        static readonly Dictionary<Keys,string> Names=new Dictionary<Keys,string> {
            {Keys.LControlKey,"左 Ctrl"},{Keys.RControlKey,"右 Ctrl"},
            {Keys.LMenu,"左 Alt"},{Keys.RMenu,"右 Alt"},
            {Keys.LShiftKey,"左 Shift"},{Keys.RShiftKey,"右 Shift"},
            {Keys.LWin,"左 Win"},{Keys.RWin,"右 Win"},
            {Keys.CapsLock,"Caps Lock"},{Keys.Space,"空格"},
            {Keys.LButton,"鼠标左键"},{Keys.RButton,"鼠标右键"},{Keys.MButton,"鼠标中键"},
            {Keys.XButton1,"鼠标侧键 1"},{Keys.XButton2,"鼠标侧键 2"},
            {Keys.Escape,"Esc"},{Keys.Return,"Enter"},{Keys.Back,"Backspace"},
            {Keys.Oemcomma,","},{Keys.OemPeriod,"."},{Keys.OemQuestion,"/"},
            {Keys.OemMinus,"-"},{Keys.Oemplus,"="},{Keys.Oemtilde,"~"},
            {Keys.OemOpenBrackets,"["},{Keys.OemCloseBrackets,"]"},
            {Keys.OemPipe,"\\"},{Keys.OemQuotes,"'"},{Keys.OemSemicolon,";"}
        };
        // Skip generic Ctrl/Shift/Alt aliases. Windows also reports the physical side.
        internal static bool Physical(int v) => v>0 && v<255 && v!=16 && v!=17 && v!=18 && v!=231;
        static int Order(Keys k) => k>=Keys.LShiftKey && k<=Keys.RMenu || k==Keys.LWin || k==Keys.RWin ? 0 : (int)k<=6 ? 2 : 1;
        static string Label(Keys key) => Names.TryGetValue(key,out string s) ? s :
            (key>=Keys.D0 && key<=Keys.D9 ? ((int)key-48).ToString() : key.ToString());
        readonly Keys[] chord;
        public static readonly TalkKey Default=new TalkKey(Keys.LMenu);
        internal TalkKey(params Keys[] keys)
        {
            chord=keys.Distinct().OrderBy(Order).ThenBy(k=>(int)k).ToArray();
            Title=chord.Length==0?"仅窗口按钮":string.Join(" + ",chord.Select(Label));
            Code="vk:"+string.Join(",",chord.Select(k=>(int)k));
        }
        public string Title {get;}
        public string Code {get;}
        public bool Enabled => chord.Length>0;
        public bool Has(Keys key) => Array.IndexOf(chord,key)>=0;
        public bool Down(Func<Keys,bool> held)
        {
            if(chord.Length==0)return false;
            foreach(var k in chord) if(!held(k))return false;
            return true;
        }
        public static TalkKey Read(string value)
        {
            if(string.IsNullOrEmpty(value))return Default;
            if(value=="仅窗口按钮" || value=="vk:")return new TalkKey();
            if(value.StartsWith("vk:",StringComparison.Ordinal))
            {
                var keys=new List<Keys>();
                foreach(var token in value.Substring(3).Split(','))
                {
                    if(!int.TryParse(token,out int vk) || !Physical(vk))return new TalkKey();
                    keys.Add((Keys)vk);
                }
                return new TalkKey(keys.ToArray());
            }
            foreach(var name in Names) if(name.Value==value)return new TalkKey(name.Key);
            if(Enum.TryParse(value,out Keys key) && Physical((int)key))return new TalkKey(key);
            return new TalkKey();
        }
    }

    internal sealed class KeyDialog : Form
    {
        public TalkKey Result { get; private set; }
        readonly Timer timer=new Timer{Interval=16};
        readonly Label pad;
        readonly HashSet<Keys> combo=new HashSet<Keys>();
        bool armed;
        public KeyDialog(TalkKey current)
        {
            Result=current;
            AutoScaleDimensions=new SizeF(96,96);
            AutoScaleMode=AutoScaleMode.Dpi;
            Text="全局按住说话";
            BackColor=Color.FromArgb(19,25,37);
            ForeColor=Color.White;
            Font=new Font("Microsoft YaHei UI",10);
            FormBorderStyle=FormBorderStyle.FixedDialog;
            StartPosition=FormStartPosition.CenterParent;
            MinimizeBox=false;MaximizeBox=false;ShowInTaskbar=false;
            ClientSize=new Size(546,252);
            var info=new Label {Text="按住想组合的键，再全部松开。鼠标按键请在下方色块内按。",AutoSize=false};
            info.SetBounds(22,18,504,26);Controls.Add(info);
            pad=new Label{Text=current.Title,BackColor=Color.FromArgb(32,42,60),ForeColor=Color.FromArgb(100,226,202),
                TextAlign=ContentAlignment.MiddleCenter,Font=new Font("Microsoft YaHei UI",13,FontStyle.Bold),AutoEllipsis=true};
            pad.SetBounds(24,52,498,78);Controls.Add(pad);
            var hint=new Label{Text="支持左右修饰键、字母、数字和鼠标键。系统原有快捷键仍有效。",
                ForeColor=Color.FromArgb(162,183,206)};
            hint.SetBounds(22,146,512,32);Controls.Add(hint);
            Add("默认左 Alt",24,109,()=>Choose(TalkKey.Default));
            Add("仅窗口按钮",143,119,()=>Choose(new TalkKey()));
            Add("取消",330,84,()=>DialogResult=DialogResult.Cancel);
            Add("保存",424,98,()=>DialogResult=DialogResult.OK,true);
            timer.Tick+=(_,__)=>ReadChord();
            Activated+=(_,__)=>{armed=false;timer.Start();};
            Deactivate+=(_,__)=>{timer.Stop();combo.Clear();pad.Text=Result.Title;};
            FormClosed+=(_,__)=>timer.Dispose();
        }
        void Add(string text,int x,int w,Action click,bool primary=false)
        {
            var b=new Button{Text=text,FlatStyle=FlatStyle.Flat,TabStop=false,
                ForeColor=primary?BackColor:Color.White,BackColor=primary?pad.ForeColor:pad.BackColor};
            b.FlatAppearance.BorderSize=0;b.SetBounds(x,190,w,38);
            b.Click+=(_,__)=>click();Controls.Add(b);
        }
        void Choose(TalkKey value){combo.Clear();Result=value;pad.Text=value.Title;}
        protected override bool ProcessCmdKey(ref Message msg,Keys keyData) => true;
        void ReadChord()
        {
            if(!ContainsFocus && ActiveForm!=this)return;
            bool any=false,changed=false;
            bool inside=pad.ClientRectangle.Contains(pad.PointToClient(Cursor.Position));
            // Only the focused binding window checks unassigned keys.
            for(int vk=1;vk<255;vk++)
            {
                if(!TalkKey.Physical(vk))continue;
                var key=(Keys)vk;
                if(vk<=6 && vk!=3 && !inside && !combo.Contains(key))continue;
                if(!TalkKey.Held(key))continue;
                any=true;
                if(armed && combo.Add(key))changed=true;
            }
            if(changed)pad.Text=new TalkKey(combo.ToArray()).Title;
            if(any)return;
            armed=true;
            if(combo.Count>0)Choose(new TalkKey(combo.ToArray()));
        }
    }
}

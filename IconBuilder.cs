using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.IO;
class AppIcon {
 static byte[] Frame(int n) {
  using(var b=new Bitmap(n,n))
  using(var g=Graphics.FromImage(b))
  using(var p=new GraphicsPath())
  using(var fill=new LinearGradientBrush(new Point(32,16),new Point(190,241),Color.FromArgb(134,255,219),Color.FromArgb(45,191,194)))
  using(var pen=new Pen(Color.FromArgb(18,35,52),19))
  using(var ms=new MemoryStream())
  using(var w=new BinaryWriter(ms)){
   g.SmoothingMode=SmoothingMode.AntiAlias;
   g.ScaleTransform(n/256f,n/256f);
   p.AddArc(9,18,104,104,180,90);p.AddArc(143,18,104,104,270,90);
   p.AddArc(143,100,104,104,0,90);p.AddLine(123,204,67,239);p.AddBezier(67,239,59,244,55,239,56,232);
   p.AddLine(56,232,60,204);p.AddArc(9,100,104,104,90,90);p.CloseFigure();
   g.FillPath(fill,p);pen.StartCap=pen.EndCap=LineCap.Round;
   var h=new[]{14,43,24,52,15};
   for(int i=0;i<5;i++)g.DrawLine(pen,56+36*i,111-h[i],56+36*i,111+h[i]);
   if(n>=128)b.Save(ms,ImageFormat.Png);
   else {
    w.Write(40);w.Write(n);w.Write(2*n);w.Write((short)1);w.Write((short)32);w.Write(0);w.Write(4*n*n);w.Write(new byte[16]);
    var mask=new byte[((n+31)/32)*4*n];
    for(int y=n-1;y>=0;y--)for(int x=0;x<n;x++){
     var c=b.GetPixel(x,y);w.Write(c.ToArgb());
     if(c.A==0)mask[(n-1-y)*((n+31)/32)*4+x/8]|=(byte)(128>>(x%8));
    }
    w.Write(mask);
   }
   return ms.ToArray();
  }
 }
 static void Main(){
  int[] sizes={16,20,24,32,40,48,64,128,256};
  using(var w=new BinaryWriter(File.Create(@"Desktop\VoxRecast.ico"))){
   w.Write((short)0);w.Write((short)1);w.Write((short)sizes.Length);
   int pos=6+16*sizes.Length;
   var frames=Array.ConvertAll(sizes,Frame);
   for(int i=0;i<sizes.Length;i++){
    w.Write((byte)sizes[i]);w.Write((byte)sizes[i]);w.Write((short)0);w.Write((short)1);w.Write((short)32);
    w.Write(frames[i].Length);w.Write(pos);pos+=frames[i].Length;
   }
   foreach(var frame in frames)w.Write(frame);
  }
 }
}

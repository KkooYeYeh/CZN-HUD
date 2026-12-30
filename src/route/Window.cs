using System;
using System.Text;
using System.Windows.Forms;
using System.Diagnostics;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
class Board:Control{
 public float PreviewScale=1;
 public Bitmap Frame;public Route Map;public Node Pick;
 public Rectangle Fit {
  get{
   if(Frame==null&&Map!=null&&Map.Nodes.Count>15)return new Rectangle(0,0,Math.Max(1,Width),Math.Max(1,Height));
   float aspect=Frame==null?16f/9:(float)Frame.Width/Frame.Height;
   int w=Math.Max(1,Math.Min(Width,(int)(Height*aspect))),h=Math.Max(1,(int)(w/aspect));return new Rectangle((Width-w)/2,(Height-h)/2,w,h);
  }
 }
 public Board(){DoubleBuffered=true;BackColor=Color.FromArgb(15,24,38);ResizeRedraw=true;Dock=DockStyle.Fill;}
 public void Replace(Bitmap img){if(Frame!=null)Frame.Dispose();Frame=img;Invalidate();}
 protected override void Dispose(bool b){if(b&&Frame!=null)Frame.Dispose();base.Dispose(b);}
 protected override void OnPaint(PaintEventArgs e){
  var r=Fit;if(Frame!=null)e.Graphics.DrawImage(Frame,r);
  if(Map!=null){
   var state=e.Graphics.Save();
   try{
    e.Graphics.TranslateTransform(r.X,r.Y);
    e.Graphics.ScaleTransform(PreviewScale,PreviewScale);
    Map.Draw(e.Graphics,new Rectangle(0,0,Math.Max(1,(int)Math.Round(r.Width/PreviewScale)),Math.Max(1,(int)Math.Round(r.Height/PreviewScale))),Pick,false);
   }finally{e.Graphics.Restore(state);}
  }
  if(Frame==null&&(Map==null||Map.Nodes.Count==0))
   TextRenderer.DrawText(e.Graphics,Map==null?"구역 화면을 열거나 예제를 눌러 보세요.":"지도 파일을 열거나 예제 지도를 확인하세요.",Font,ClientRectangle,Color.LightSteelBlue,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
 }
}

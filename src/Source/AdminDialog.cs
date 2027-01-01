using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

internal static class AdminDialog {
 static readonly Color Gold=Palette.O03.C("lit");
 internal static bool Confirm(IWin32Window owner,bool elevate,string caution){
  string level=Assets.T(elevate?"AdminDialog001":"AdminDialog002");
  string title=Assets.T(elevate?"AdminDialog003":"AdminDialog004");
  string message=Edition.Name+Assets.T("AdminDialog005")+level+Assets.T("AdminDialog006")+
   "\r\n\r\n"+Assets.T(elevate?"AdminDialog007":"AdminDialog008");
  if(caution.Length>0)message+="\r\n\r\n"+caution.Trim();
  return MessageBox.Show(owner,message,title,MessageBoxButtons.YesNo,
   caution.Length>0?MessageBoxIcon.Warning:MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes;
 }
 internal static void PaintLock(Graphics g,Rectangle cell,bool admin){
  int h=cell.Height;
  using(var fill=new LinearGradientBrush(cell,
    admin?Color.FromArgb(248,Palette.O03.C("on")):Color.FromArgb(238,Palette.O03.C("bg")),
    admin?Color.FromArgb(248,Palette.O03.C("lowerOn")):Color.FromArgb(238,Palette.O03.C("lowerBg")),90f))
  using(var pen=new Pen(admin?Gold:Palette.O03.C("edge"))){
   g.FillRectangle(fill,cell);
   int stroke=Math.Max(1,Math.Min(h/8,Palette.O02.I("stroke")));
   for(int i=0;i<stroke;i++)g.DrawRectangle(pen,cell.X+i,cell.Y+i,h-1-2*i,h-1-2*i);
   if(admin){
    for(int j=0;j<h/5;j++){
     int d=stroke+j;
     pen.Color=Color.FromArgb(145*(h/5-j)/(h/5),Palette.O03.C("glow"));
     g.DrawRectangle(pen,cell.X+d,cell.Y+d,h-1-2*d,h-1-2*d);
    }
   }
  }
  Glyph(g,cell,admin,admin?Palette.O03.C("active"):Palette.O03.C("text"),Math.Min(1.18f,(float)Palette.O02.K("icon")));
 }
 static void Glyph(Graphics g,Rectangle cell,bool open,Color ink,float factor){
  float h=cell.Height*factor,x=cell.Left+(cell.Width-1)*.5f,y=cell.Top+(cell.Height-1)*.5f;
  var state=g.Save();
  g.SmoothingMode=SmoothingMode.AntiAlias;
  if(open)x-=.06f*h;
  float r=.154f*h,cx=x+(open?r:0),cy=y-.18f*h;
  using(var pen=new Pen(ink,Math.Max(1.5f,h*.085f)))
  using(var brush=new SolidBrush(ink))
  using(var body=new GraphicsPath()){
   g.DrawArc(pen,cx-r,cy-r,2*r,2*r,180,180);
   g.DrawLine(pen,cx-r,cy,cx-r,y);
   g.DrawLine(pen,cx+r,cy,cx+r,open?cy+.04f*h:y);
   body.AddRectangle(new RectangleF(x-.26f*h,y-.055f*h,.52f*h,.405f*h));
   body.AddEllipse(x-.072f*h,y+.025f*h,.144f*h,.144f*h);
   body.AddRectangle(new RectangleF(x-.035f*h,y+.165f*h,.07f*h,.105f*h));
   g.FillPath(brush,body);
  }
  g.Restore(state);
 }
}

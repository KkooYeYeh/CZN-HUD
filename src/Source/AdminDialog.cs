using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

internal sealed class AdminDialog:Form {
 static readonly Color Gold=Color.FromArgb(255,216,113);
 static readonly Color Rim=Color.FromArgb(126,224,226);
 readonly float scale;
 readonly string question,description,warning;
 readonly bool currentAdmin;
 int P(int n){return (int)Math.Round(n*scale);}

 internal AdminDialog(bool elevate,string caution,Rectangle work,uint dpi){
  currentAdmin=!elevate;
  string level=elevate?"관리자 권한":"일반 권한";
  Text=elevate?"관리자 권한 실행":"관리자 권한 해제";
  question=Edition.Name+"를 "+level+"으로 재실행할까요?";
  description=elevate?"다음 실행부터도 관리자 권한을 요청합니다.":"다음 실행부터 관리자 권한을 요청하지 않습니다.";
  warning=caution.Trim();
  int height=218+(warning.Length==0?0:12+24*warning.Split('\n').Length);
  scale=Math.Min(Math.Max(1f,dpi/96f),Math.Min(work.Width/584f,work.Height/(height+24f)));
  AutoScaleMode=AutoScaleMode.None;
  FormBorderStyle=FormBorderStyle.None;
  StartPosition=FormStartPosition.Manual;
  TopMost=true;ShowInTaskbar=false;DoubleBuffered=true;
  BackColor=Color.FromArgb(14,25,35);
  var size=new Size(P(560),P(height));
  Bounds=new Rectangle(work.Left+(work.Width-size.Width)/2,work.Top+(work.Height-size.Height)/2,size.Width,size.Height);
  int w=ClientSize.Width,h=ClientSize.Height,c=P(13);
  using(var shape=new GraphicsPath()){
   shape.AddPolygon(new[]{new Point(c,0),new Point(w-c,0),new Point(w,c),new Point(w,h-c),
    new Point(w-c,h),new Point(c,h),new Point(0,h-c),new Point(0,c)});
   Region=new Region(shape);
  }
  AccessibleDescription=question+" "+description+" "+warning;
  var confirm=Choice(level+"으로 재실행",DialogResult.OK,238,200);
  var cancel=Choice("취소",DialogResult.Cancel,450,88);
  Controls.AddRange(new Control[]{confirm,cancel});
  CancelButton=cancel;ActiveControl=cancel;
 }
 Button Choice(string text,DialogResult result,int x,int width){
  bool primary=result==DialogResult.OK;
  var b=new Button{Text=text,DialogResult=result,FlatStyle=FlatStyle.Flat,
   Bounds=new Rectangle(P(x),ClientSize.Height-P(60),P(width),P(40)),
   BackColor=primary?Color.FromArgb(0,107,105):Color.FromArgb(25,33,43),ForeColor=Color.White,
   Font=new Font("맑은 고딕",P(16),FontStyle.Regular,GraphicsUnit.Pixel),Cursor=Cursors.Hand,
   TabIndex=primary?1:0,UseVisualStyleBackColor=false};
  b.FlatAppearance.BorderColor=primary?Rim:Color.FromArgb(175,190,202);
  b.FlatAppearance.BorderSize=Math.Max(1,P(1));
  b.FlatAppearance.MouseOverBackColor=primary?Color.FromArgb(0,137,130):Color.FromArgb(48,64,79);
  b.Disposed+=delegate{b.Font.Dispose();};
  return b;
 }
 void Line(Graphics g,string text,int x,int y,int px,Color ink,FontStyle style){
  using(var f=new Font("맑은 고딕",P(px),style,GraphicsUnit.Pixel))
   TextRenderer.DrawText(g,text,f,new Point(P(x),P(y)),ink,TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix);
 }
 protected override void OnPaint(PaintEventArgs e){
  base.OnPaint(e);
  var g=e.Graphics;int w=ClientSize.Width-1,h=ClientSize.Height-1,c=P(13);
  g.SmoothingMode=SmoothingMode.AntiAlias;
  using(var rim=new Pen(Rim,Math.Max(1f,scale))){
   g.DrawPolygon(rim,new[]{new Point(c,0),new Point(w-c,0),new Point(w,c),new Point(w,h-c),
    new Point(w-c,h),new Point(c,h),new Point(0,h-c),new Point(0,c)});
   rim.Color=Color.FromArgb(103,130,144);g.DrawLine(rim,P(19),P(54),w-P(19),P(54));
  }
  Glyph(g,new Rectangle(P(21),P(12),P(29),P(29)),currentAdmin,Gold,1f);
  Line(g,Text,58,13,20,Gold,FontStyle.Bold);
  Line(g,question,26,69,22,Color.White,FontStyle.Bold);
  Line(g,description,26,106,16,Color.FromArgb(194,205,216),FontStyle.Regular);
  if(warning.Length>0)Line(g,warning,26,137,15,Gold,FontStyle.Regular);
 }
 internal static void PaintLock(Graphics g,Rectangle cell,bool admin){
  int h=cell.Height;
  using(var fill=new LinearGradientBrush(cell,
    admin?Color.FromArgb(248,97,54,6):Color.FromArgb(238,39,46,56),
    admin?Color.FromArgb(248,173,100,7):Color.FromArgb(238,58,64,73),90f))
  using(var pen=new Pen(admin?Gold:Color.FromArgb(180,190,200))){
   g.FillRectangle(fill,cell);
   int stroke=Math.Max(1,Math.Min(h/8,Palette.O02.I("stroke")));
   for(int i=0;i<stroke;i++)g.DrawRectangle(pen,cell.X+i,cell.Y+i,h-1-2*i,h-1-2*i);
   if(admin){
    for(int j=0;j<h/5;j++){
     int d=stroke+j;
     pen.Color=Color.FromArgb(145*(h/5-j)/(h/5),255,190,31);
     g.DrawRectangle(pen,cell.X+d,cell.Y+d,h-1-2*d,h-1-2*d);
    }
   }
  }
  Glyph(g,cell,admin,admin?Color.White:Color.FromArgb(208,215,224),Math.Min(1.18f,(float)Palette.O02.K("icon")));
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

using System;
using System.Text;
using System.Windows.Forms;
using System.Diagnostics;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
// The controls must remain available while live capture is off.
sealed class CornerSwitches:Form {
#if FULL
 static readonly string[] Labels={"LIVE","NAVI","ACHV"};
#else
 static readonly string[] Labels={"LIVE"};
#endif
 internal const int Gear=3,Exit=4,Elevate=5;
#if FULL || ACHV
 internal static readonly bool ShowLock=NeedsElevation();
 static bool NeedsElevation(){
  using(var identity=System.Security.Principal.WindowsIdentity.GetCurrent())
   return !new System.Security.Principal.WindowsPrincipal(identity).IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
 }
#else
 internal static readonly bool ShowLock=false;
#endif
 static int IconCount{get{return ShowLock?3:2;}}
 static int LastButton{get{return ShowLock?Elevate:Exit;}}
 public Action<int> Toggle;
 Rectangle game;
 int state=-1,pressed=-1;
 public CornerSwitches(){
  FormBorderStyle=FormBorderStyle.None;StartPosition=FormStartPosition.Manual;
  ShowInTaskbar=false;TopMost=true;AutoScaleMode=AutoScaleMode.None;Cursor=Cursors.Hand;
 }
 protected override bool ShowWithoutActivation{get{return true;}}
 protected override CreateParams CreateParams{get{var p=base.CreateParams;p.ExStyle|=0x08080080;return p;}}
 protected override void WndProc(ref Message m){
  if(m.Msg==0x21){m.Result=new IntPtr(3);return;}
  base.WndProc(ref m);
 }
 static int Gap(int h){return Math.Max(2,(int)Math.Round(h/6*Skin.O01.K("spacing")));}
 internal static Rectangle BoxFor(Rectangle area){
  // Keep the bottom above the health bar at y=45 on a 1440p game.
  int h=Math.Min(area.Height/42,Math.Max(15,(int)Math.Round(area.Height*26.0/1440)));
  h=Math.Max(1,Math.Min(area.Height/42,Skin.O01.Scale(Math.Min(36,h))));
  int width=(int)Math.Round(h*2.6*Skin.O01.K("widthScale"));
  return new Rectangle(area.X+h/3,area.Y+h/4,IconCount*h+Labels.Length*width+(IconCount+Labels.Length-1)*Gap(h),h);
 }
 internal static Rectangle Cell(Size s,int index){
  int h=s.Height,gap=Gap(h),w=(s.Width-IconCount*h-(IconCount+Labels.Length-1)*gap)/Labels.Length;
  if(index<0||index>LastButton||index>=Labels.Length&&index<Gear)return Rectangle.Empty;
  if(index==Exit)return new Rectangle(0,0,h,h);
  if(index==Gear)return new Rectangle(h+gap,0,h,h);
  if(index==Elevate)return ShowLock?new Rectangle(2*(h+gap),0,h,h):Rectangle.Empty;
  return new Rectangle(IconCount*(h+gap)+index*(w+gap),0,w,h);
 }
 internal static int Hit(Size s,Point point){
  for(int i=0;i<=LastButton;i++)if((i<Labels.Length||i>=Gear)&&Cell(s,i).Contains(point))return i;
  return -1;
 }
 protected override void OnMouseDown(MouseEventArgs e){
  pressed=e.Button==MouseButtons.Left?Hit(ClientSize,e.Location):-1;
 }
 protected override void OnMouseUp(MouseEventArgs e){
  int id=pressed;pressed=-1;
  if(e.Button!=MouseButtons.Left||id<0||Hit(ClientSize,e.Location)!=id||
     game.IsEmpty||TargetWindow.Active()!=game)return;
  if(Toggle!=null)Toggle(id);
 }
 internal void ReloadSkin(){game=Rectangle.Empty;pressed=-1;}
 internal void Place(Rectangle area,bool live,bool navigation,bool achievements){
  if(area.IsEmpty){
   game=Rectangle.Empty;pressed=-1;if(Visible)Hide();return;
  }
  int mask=(live?1:0)|(navigation?2:0)|(achievements?4:0);
  if(Visible&&game==area&&state==mask)return;
  if(game!=area){pressed=-1;game=area;Bounds=BoxFor(area);}
  state=mask;
  if(!OverlayLayer.PresentLayer(this,s=>Render(s,mask))){Hide();return;}
  if(!Visible)Show();
 }
 static void DrawExit(Graphics g,Rectangle cell){
  float h=cell.Height,x=cell.Left+(h-1)/2,y=cell.Top+(h-1)/2,r=h*.235f*Skin.O02.K("icon");
  g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
  using(var cross=new Pen(Skin.O02.C("text"),Math.Max(2f,h*.105f))){
   cross.StartCap=cross.EndCap=System.Drawing.Drawing2D.LineCap.Round;
   g.DrawLine(cross,x-r,y-r,x+r,y+r);
   g.DrawLine(cross,x+r,y-r,x-r,y+r);
  }
 }
 static void DrawGear(Graphics g,Rectangle cell){
  float h=cell.Height,x=cell.Left+h/2,y=cell.Top+h/2;
  h*=Skin.O02.K("icon");var outline=new PointF[32];
  for(int i=0;i<outline.Length;i++){
   double angle=(i/4+(i%4-1.5)*.22)*Math.PI/4;
   float radius=h*((i%4==1||i%4==2)?.395f:.29f);
   outline[i]=new PointF(x+radius*(float)Math.Cos(angle),y+radius*(float)Math.Sin(angle));
  }
  using(var path=new System.Drawing.Drawing2D.GraphicsPath())
  using(var brush=new SolidBrush(Skin.O02.C("text"))){
   path.AddPolygon(outline);
   path.AddEllipse(x-h*.135f,y-h*.135f,h*.27f,h*.27f);
   g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
   g.FillPath(brush,path);
  }
 }
 static void DrawLock(Graphics g,Rectangle cell){
  float h=cell.Height*Skin.O02.K("icon"),x=cell.Left+cell.Width*.5f,y=cell.Top+cell.Height*.5f;
  g.SmoothingMode=SmoothingMode.AntiAlias;
  var ink=Skin.O02.C("text");
  using(var pen=new Pen(ink,Math.Max(1.4f,h*.08f)))
  using(var body=new GraphicsPath())
  using(var brush=new SolidBrush(ink)){
   float r=.17f*h;
   g.DrawArc(pen,x-r,y-.34f*h,2*r,2*r,180,180);
   foreach(int side in new[]{-1,1})g.DrawLine(pen,x+side*r,y-.17f*h,x+side*r,y-.04f*h);
   body.AddRectangle(new RectangleF(x-.28f*h,y-.08f*h,.56f*h,.43f*h));
   body.AddEllipse(x-.074f*h,y+.012f*h,.148f*h,.148f*h);
   body.AddRectangle(new RectangleF(x-.036f*h,y+.158f*h,.072f*h,.10f*h));
   g.FillPath(brush,body);
  }
 }
 internal static Bitmap Render(Size size,int mask){
  var image=new Bitmap(size.Width,size.Height,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
  try{
   using(var g=Graphics.FromImage(image))
   using(var font=new Font("Segoe UI",size.Height*.56f*Skin.O01.K("font"),Skin.O01.Weight,GraphicsUnit.Pixel))
   using(var format=new StringFormat(StringFormat.GenericTypographic){Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center,FormatFlags=StringFormatFlags.NoWrap})
   using(var pen=new Pen(Color.White))
   using(var brush=new SolidBrush(Skin.O02.C("text"))){
    g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
    for(int i=0;i<=LastButton;i++){
     if(i>=Labels.Length&&i<Gear)continue;
     bool on=i<Labels.Length&&(mask&(1<<i))!=0;
     Rectangle cell=Cell(size,i);
     g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.None;
     var skin=i>=Gear?Skin.O02:Skin.O01;
     brush.Color=skin.Fill(skin.C(i==Exit?"bg":i>=Gear?"gear":on?"on":"off"));
     g.FillRectangle(brush,cell);
     pen.Width=skin.I("stroke");pen.Alignment=PenAlignment.Inset;
     string border=i==Gear||i==Elevate?"rim":on?"lit":"edge";
     pen.Color=Color.FromArgb(i==Exit?220:on?240:204,skin.C(border));
     g.DrawRectangle(pen,cell.X,0,cell.Width-1,cell.Height-1);
     if(i==Exit){DrawExit(g,cell);continue;}
     if(i==Gear){DrawGear(g,cell);continue;}
     if(i==Elevate){DrawLock(g,cell);continue;}
     var center=new PointF(cell.Left+cell.Width*.5f,cell.Height*.5f);
     brush.Color=Color.FromArgb(225,4,12,25);
     g.DrawString(Labels[i],font,brush,center.X+1,center.Y+1,format);
     brush.Color=skin.C(on?"active":"normal");
     g.DrawString(Labels[i],font,brush,center,format);
    }
   }
   return image;
  }catch{image.Dispose();throw;}
 }
}


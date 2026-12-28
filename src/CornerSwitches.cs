using System;
using System.Drawing;
using System.Windows.Forms;
#if FULL || ACHV
using Layer=TaskPanel;
#else
using Layer=RouteLayer;
#endif

// No focus transfer, keyboard hook or game input. Only this panel's buttons accept clicks.
// The controls must remain available while live capture is off.
sealed class CornerSwitches:Form {
#if FULL
 static readonly string[] Labels={"LIVE","NAVI","ACHV"};
#else
 static readonly string[] Labels={"LIVE"};
#endif
 internal static readonly int Gear=Labels.Length,Exit=Gear+1;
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
 static int Gap(int h){return Math.Max(2,h/6);}
 internal static Rectangle BoxFor(Rectangle area){
  // Keep the bottom above the health bar at y=45 on a 1440p game.
  int h=Math.Min(area.Height/42,Math.Max(15,(int)Math.Round(area.Height*26.0/1440)));
  h=Math.Min(36,h);
  int width=(int)Math.Round(h*2.6);
  return new Rectangle(area.X+h/3,area.Y+h/4,2*h+Labels.Length*width+(Labels.Length+1)*Gap(h),h);
 }
 internal static Rectangle Cell(Size s,int index){
  int h=s.Height,gap=Gap(h),w=(s.Width-2*h-(Labels.Length+1)*gap)/Labels.Length;
  if(index==Exit)return new Rectangle(0,0,h,h);
  if(index==Gear)return new Rectangle(h+gap,0,h,h);
  return new Rectangle(2*(h+gap)+index*(w+gap),0,w,h);
 }
 internal static int Hit(Size s,Point point){
  for(int i=0;i<=Exit;i++)if(Cell(s,i).Contains(point))return i;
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
 internal void Place(Rectangle area,int mask){
  if(area.IsEmpty){
   game=Rectangle.Empty;pressed=-1;if(Visible)Hide();return;
  }
  if(Visible&&game==area&&state==mask)return;
  if(game!=area){pressed=-1;game=area;Bounds=BoxFor(area);}
  state=mask;
  if(!Layer.PresentLayer(this,s=>Render(s,mask))){Hide();return;}
  if(!Visible)Show();
 }
 static void DrawExit(Graphics g,Rectangle cell){
  float h=cell.Height,x=cell.Left+(h-1)/2,y=cell.Top+(h-1)/2,r=h*.235f;
  g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
  using(var cross=new Pen(Color.White,Math.Max(2f,h*.105f))){
   cross.StartCap=cross.EndCap=System.Drawing.Drawing2D.LineCap.Round;
   g.DrawLine(cross,x-r,y-r,x+r,y+r);
   g.DrawLine(cross,x+r,y-r,x-r,y+r);
  }
 }
 static void DrawGear(Graphics g,Rectangle cell){
  float h=cell.Height,x=cell.Left+h/2,y=cell.Top+h/2;
  var outline=new PointF[32];
  for(int i=0;i<outline.Length;i++){
   double angle=(i/4+(i%4-1.5)*.22)*Math.PI/4;
   float radius=h*((i%4==1||i%4==2)?.395f:.29f);
   outline[i]=new PointF(x+radius*(float)Math.Cos(angle),y+radius*(float)Math.Sin(angle));
  }
  using(var path=new System.Drawing.Drawing2D.GraphicsPath())
  using(var brush=new SolidBrush(Color.White)){
   path.AddPolygon(outline);
   path.AddEllipse(x-h*.135f,y-h*.135f,h*.27f,h*.27f);
   g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
   g.FillPath(brush,path);
  }
 }
 internal static Bitmap Render(Size size,int mask){
  var image=new Bitmap(size.Width,size.Height,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
  try{
   using(var g=Graphics.FromImage(image))
   using(var font=new Font("Segoe UI",size.Height*.56f,FontStyle.Bold,GraphicsUnit.Pixel))
   using(var format=new StringFormat(StringFormat.GenericTypographic){Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center,FormatFlags=StringFormatFlags.NoWrap})
   using(var pen=new Pen(Color.White))
   using(var brush=new SolidBrush(Color.White)){
    g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
    for(int i=0;i<=Exit;i++){
     bool on=i<Labels.Length&&(mask&(1<<i))!=0;
     Rectangle cell=Cell(size,i);
     g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.None;
     brush.Color=Color.FromArgb(77,i==Exit?Color.FromArgb(180,30,46):on?Color.FromArgb(161,52,255):Color.FromArgb(0,85,71));
     g.FillRectangle(brush,cell);
     pen.Color=i==Exit?Color.FromArgb(220,246,91,104):on?Color.FromArgb(240,211,146,255):Color.FromArgb(204,36,143,119);
     g.DrawRectangle(pen,cell.X,0,cell.Width-1,cell.Height-1);
     if(i==Exit){DrawExit(g,cell);continue;}
     if(i==Gear){DrawGear(g,cell);continue;}
     var center=new PointF(cell.Left+cell.Width*.5f,cell.Height*.5f);
     brush.Color=Color.FromArgb(225,4,12,25);
     g.DrawString(Labels[i],font,brush,center.X+1,center.Y+1,format);
     brush.Color=on?Color.FromArgb(240,218,255):Color.FromArgb(132,205,182);
     g.DrawString(Labels[i],font,brush,center,format);
    }
   }
   return image;
  }catch{image.Dispose();throw;}
 }
}


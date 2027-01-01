using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// A completed map stays quiet during subsequent live refreshes of the same view.
sealed class RecognitionState {
 internal Rectangle Game{get;private set;}
 internal int Revision{get;private set;}
 internal bool? View{get;private set;}
 internal bool Searching{get;private set;}
 internal bool Target(Rectangle game){
  if(Game==game)return false;
  Game=game;Revision++;
  Clear();
  return true;
 }
 internal void Clear(){
  View=null;Searching=false;
 }
 internal void Enter(int revision,bool mini){
  if(revision!=Revision||Game.IsEmpty||View==mini)return;
  View=mini;Searching=true;
 }
 internal void Presented(int revision,Route route,bool shown){
  if(revision!=Revision||Game.IsEmpty)return;
  Enter(revision,route.Mini);
  if(shown&&(!route.Mini||route.HasPick||route.NeedsMapRepair))Searching=false;
 }
}

// A small, non-activating layer independent of map and achievement windows.
sealed class RecognitionIndicator:Glass {
 readonly Timer clock=new Timer{Interval=20};
 Bitmap trail;
 readonly Stopwatch elapsed=new Stopwatch();
 Rectangle target,placement;
 long windowVersion;
 readonly Action<Bitmap> paint;
 static readonly bool UseStar=true;
 int paintedStep=-1;
 internal RecognitionIndicator(){
  paint=b=>{
   if(UseStar)PaintStar(b,paintedStep);
   else PaintComet(b,elapsed.ElapsedMilliseconds,trail);
  };
  clock.Tick+=delegate{DrawFrame();};
 }
 internal void Display(Rectangle game){
  if(game.IsEmpty){
   if(target.IsEmpty&&!clock.Enabled&&!Visible)return;
   clock.Stop();elapsed.Reset();target=Rectangle.Empty;
   if(Visible)Hide();
   return;
  }
  if(target==game&&clock.Enabled&&windowVersion==TargetWindow.Revision)return;
  target=game;placement=Position(target);windowVersion=TargetWindow.Revision;paintedStep=-1;
  if(!elapsed.IsRunning)elapsed.Start();
  clock.Start();DrawFrame();
 }
 internal static Rectangle Position(Rectangle game){
  float scale=Math.Min(game.Width/2560f,game.Height/1440f)*(UseStar?Palette.N12:Palette.N09).K("scale");
  int size=Math.Max(1,(int)Math.Round((UseStar?StarSize:84)*scale));
  return new Rectangle(game.X+(game.Width-size)/2,game.Y+(game.Height-size)/2,size,size);
 }
 // Build the transparent trail once at 3x. Coordinates are in the 84 px preview.
 static double Gaussian(double x){return Math.Exp(-.5*x*x);}
 static Bitmap MakeTrail(){
  const int side=84*3;
  var ink=Palette.N09.C("edge");
  double radius=1.89*(3+2*Palette.N09.I("stroke"))/7;
  var pixels=new int[side*side];
  for(int y=0;y<side;y++)for(int x=0;x<side;x++){
   double dx=(x+.5)/3-42,dy=(y+.5)/3-42;
   double d=Math.Sqrt(dx*dx+dy*dy)-30;
   if(Math.Abs(d)>=12)continue;
   double angle=-Math.Atan2(dy,dx);
   if(angle<-.4)angle+=2*Math.PI;
   if(angle>=4.62)continue;
   double t=Math.Max(0,angle/4.62),u=1-t;
   double front=Math.Max(0,-angle)*30;
   double b=Math.Sqrt(d*d+front*front),w=radius*Math.Pow(u,1.4)+.06;
   double body=Math.Max(0,Math.Min(1,(w-b)*3+.5))*Math.Pow(u,.52);
   double white=Gaussian(t/.125);
   double glow=(.15+.24*white)*Gaussian(b/(.9+2.45*u))+.08*Gaussian(b/(2+4*u))+.16*Gaussian(b/(.52+w));
   double alpha=body*(.86+.14*u)+glow*u;
   if(t>0){
    double split=1.3+1.85*Math.Sin(t*3.55),thin=.16+.11*u;
    double wave=.86*Math.Sin(Math.PI*t);
    double outer=Gaussian((d-split-wave*Math.Sin(6*t+1.88))/thin);
    double inner=Gaussian((d+split+wave*Math.Sin(6*t+.32))/thin);
    alpha+=(outer+inner)*.66*Math.Pow(Math.Sin(Math.PI*t),.68)*u;
   }
   int a=(int)Math.Round(255*Math.Min(1,alpha)*Math.Min(1,12-Math.Abs(d)));
   if(a==0)continue;
   double mix=Math.Min(1,white*1.16);
   int r=(int)Math.Round(a*(ink.R+(255-ink.R)*mix)/255);
   int g=(int)Math.Round(a*(ink.G+(255-ink.G)*mix)/255);
   int blue=(int)Math.Round(a*(ink.B+(255-ink.B)*mix)/255);
   pixels[y*side+x]=(a<<24)|(r<<16)|(g<<8)|blue;
  }
  var result=new Bitmap(side,side,PixelFormat.Format32bppPArgb);
  var data=result.LockBits(new Rectangle(0,0,side,side),ImageLockMode.WriteOnly,result.PixelFormat);
  try{Marshal.Copy(pixels,0,data.Scan0,pixels.Length);}
  finally{result.UnlockBits(data);}
  return result;
 }
 internal static void Render(Bitmap image,long ms){
  using(var sprite=MakeTrail())PaintComet(image,ms,sprite);
 }
 static void PaintComet(Bitmap image,long ms,Bitmap sprite){
  double phase=ms%900/900.0,angle=.78+2*Math.PI*phase;
  using(var g=Graphics.FromImage(image))
  using(var dust=new SolidBrush(Palette.N09.C("edge"))){
   g.Clear(Color.Transparent);
   g.SmoothingMode=SmoothingMode.AntiAlias;
   g.InterpolationMode=InterpolationMode.HighQualityBilinear;
   g.PixelOffsetMode=PixelOffsetMode.HighQuality;
   g.TranslateTransform(image.Width/2f,image.Height/2f);
   g.ScaleTransform(image.Width/84f,image.Height/84f);
   g.RotateTransform((float)(angle*180/Math.PI));
   g.DrawImage(sprite,new Rectangle(-42,-42,84,84));
   // Stagger particle ages so each fades before wrapping to the head.
   for(int i=0;i<24;i++){
    double age=(phase+i*.618034)%1,theta=-4.7*age;
    double r=30+(i%2==0?1:-1)*(1.5+5*age+Math.Sin(1.27*i+age*3)*1.6);
    float size=.66f+.13f*(i%4);
    int a=(int)(255*Math.Sin(Math.PI*age)*(.20+i%5*.055));
    dust.Color=Color.FromArgb(a,Palette.N09.C("edge"));
    g.FillEllipse(dust,(float)(r*Math.Cos(theta))-size/2,(float)(r*Math.Sin(theta))-size/2,size,size);
   }
  }
 }
 // N12 keeps the spokes stationary. Only the highlighted stroke travels.
 const int StarSize=98,Spokes=8,StepMs=110;
 static void PaintStar(Bitmap image,int step){
  var s=Palette.N12;
  int alpha=(255*s.I("opacity")+50)/100;
  using(var g=Graphics.FromImage(image))
  using(var pen=new Pen(s.C("edge"),s.I("stroke"))){
   g.Clear(Color.Transparent);
   g.SmoothingMode=SmoothingMode.AntiAlias;
   g.PixelOffsetMode=PixelOffsetMode.HighQuality;
   g.TranslateTransform(image.Width/2f,image.Height/2f);
   g.ScaleTransform((float)image.Width/StarSize,(float)image.Height/StarSize);
   pen.StartCap=pen.EndCap=LineCap.Round;
   for(int i=0;i<Spokes;i++){
    pen.Color=i==step?Color.FromArgb(255,s.C("active")):Color.FromArgb(alpha,s.C("edge"));
    g.DrawLine(pen,0,-17,0,-42);
    g.RotateTransform(360f/Spokes);
   }
  }
 }
 void DrawFrame(){
  if(target.IsEmpty||TargetWindow.Active()!=target||windowVersion!=TargetWindow.Revision){Display(Rectangle.Empty);return;}
  if(Bounds!=placement){Bounds=placement;paintedStep=-1;}
  if(UseStar){
   int step=(int)(elapsed.ElapsedMilliseconds/StepMs%Spokes);
   if(step==paintedStep&&Visible)return;
   paintedStep=step;
  }else if(trail==null)trail=MakeTrail();
  if(!TaskPanel.PresentCanvas(this,canvas,paint)){
   if(Visible)Hide();
   return;
  }
  if(!Visible)Show();
 }
 protected override void Dispose(bool disposing){
  if(disposing){clock.Dispose();if(trail!=null)trail.Dispose();}
  base.Dispose(disposing);
 }
}

partial class Guide {
 readonly RecognitionState recognition=new RecognitionState();
 readonly RecognitionIndicator indicator=new RecognitionIndicator();
 void ResetRecognition(){
  recognition.Target(Rectangle.Empty);
  indicator.Display(Rectangle.Empty);
 }
 void RefreshIndicator(){
  if(!indicator.IsDisposed)indicator.Display(live&&navOn.Checked&&recognition.Searching?recognition.Game:Rectangle.Empty);
 }
}

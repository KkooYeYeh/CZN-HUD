using System.Drawing.Imaging;
using Windows.Graphics.Capture;
using Windows.Graphics.DirectX;
using Windows.Graphics.DirectX.Direct3D11;
using Windows.Graphics.Imaging;
using System;
using System.Text;
using System.Windows.Forms;
using System.Diagnostics;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
// One idle bitmap per purpose. Only the UI thread rents and returns buffers.
// A frame in use by the recognition worker is never the idle bitmap.
sealed class BitmapSlot {
 Bitmap spare;
 internal Bitmap Take(Size size,System.Drawing.Imaging.PixelFormat format){
  var b=spare;spare=null;
  if(b!=null){
   if(b.Size==size&&b.PixelFormat==format)return b;
   b.Dispose();
  }
  return new Bitmap(size.Width,size.Height,format);
 }
 internal void Put(Bitmap image){
  if(spare!=null)spare.Dispose();
  spare=image;
 }
 internal void Clear(){Put(null);}
}
class TargetWindow {
 [StructLayout(LayoutKind.Sequential)]struct Rect {public int l,t,r,b;}
 [DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr w,out uint id);
 [DllImport("user32.dll")]static extern bool GetClientRect(IntPtr w,out Rect r);
 [DllImport("user32.dll")]static extern bool ClientToScreen(IntPtr w,ref Point p);
 [DllImport("user32.dll")]static extern bool IsIconic(IntPtr w);
 [DllImport("user32.dll")]internal static extern bool SetProcessDpiAwarenessContext(IntPtr c);
 // Only the UI thread checks foreground state. Keep one live game identity
 // and one other foreground identity, never a cached focus or rectangle.
 [DllImport("kernel32.dll")]static extern Microsoft.Win32.SafeHandles.SafeProcessHandle OpenProcess(uint access,bool inherit,uint pid);
 [DllImport("kernel32.dll")]static extern uint WaitForSingleObject(Microsoft.Win32.SafeHandles.SafeProcessHandle handle,uint timeout);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]static extern bool QueryFullProcessImageName(Microsoft.Win32.SafeHandles.SafeProcessHandle handle,uint flags,StringBuilder name,ref int length);
 sealed class Identity:IDisposable {
  internal uint Pid;
  internal string Name;
  internal Microsoft.Win32.SafeHandles.SafeProcessHandle Handle;
  internal bool Alive{get{return Handle!=null&&!Handle.IsInvalid&&WaitForSingleObject(Handle,0)==258;}}
  public void Dispose(){if(Handle!=null)Handle.Dispose();Handle=null;}
 }
 static Identity gameProcess,otherProcess;
 static IntPtr gameWindow;
 internal static long Revision{get;private set;}
 static bool IsGame(string name){return String.Equals(name,Assets.Game.process,StringComparison.OrdinalIgnoreCase);}
 static Identity Identify(uint pid){
  if(gameProcess!=null&&gameProcess.Pid==pid){
   if(gameProcess.Alive)return gameProcess;
   gameProcess.Dispose();gameProcess=null;gameWindow=IntPtr.Zero;
  }
  if(otherProcess!=null&&otherProcess.Pid==pid&&otherProcess.Alive)return otherProcess;
  const uint sync=0x100000,query=0x1000;
  var entry=new Identity{Pid=pid,Handle=OpenProcess(sync|query,false,pid)};
  if(entry.Alive){
   int len=1024;var path=new StringBuilder(len);
   if(QueryFullProcessImageName(entry.Handle,0,path,ref len)){
    string file=path.ToString();
    entry.Name=System.IO.Path.GetFileNameWithoutExtension(file.Substring(file.LastIndexOf('\\')+1));
   }
  }else{
   entry.Dispose();entry.Handle=OpenProcess(sync,false,pid);
  }
  if(String.IsNullOrEmpty(entry.Name)){
   // A protected foreground process may grant only synchronization rights.
   try{using(var p=Process.GetProcessById((int)pid))entry.Name=p.ProcessName;}
   catch(ArgumentException){}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
  }
  if(!entry.Alive||String.IsNullOrEmpty(entry.Name)){
   if(!entry.Handle.IsInvalid)entry.Name=null;
   entry.Dispose();return entry;
  }
  if(IsGame(entry.Name)){
   if(gameProcess!=null)gameProcess.Dispose();
   gameProcess=entry;gameWindow=IntPtr.Zero;
  }else{
   if(otherProcess!=null)otherProcess.Dispose();
   otherProcess=entry;
  }
  return entry;
 }
 public static bool Running(){
  if(gameProcess!=null&&gameProcess.Alive&&IsGame(gameProcess.Name))return true;
  // Only discover a background instance when there is no live handle.
  bool found=false;
  foreach(var p in Process.GetProcessesByName(Assets.Game.process))using(p){
   if(!found)found=IsGame(Identify((uint)p.Id).Name);
  }
  return found;
 }
 // A confirmed content rectangle follows the window, including on secondary monitors.
 static uint gamePid;
 static IntPtr fittedWindow;
 static Size client;
 static Rectangle local;
 internal static void ClearFit(){fittedWindow=IntPtr.Zero;local=Rectangle.Empty;}
 internal static bool SetFit(Rectangle game,Rectangle content){
  var hwnd=GetForegroundWindow();
  if(hwnd==IntPtr.Zero||Active()!=game||hwnd!=GetForegroundWindow())return false;
  fittedWindow=hwnd;client=game.Size;local=content;return true;
 }
 public static Rectangle Active(){
  IntPtr w=GetForegroundWindow();uint id;Rect r;Point pos=new Point();
  if(w==IntPtr.Zero||IsIconic(w)||GetWindowThreadProcessId(w,out id)==0)return Rectangle.Empty;
  var identity=Identify(id);
  if(!IsGame(identity.Name)||!GetClientRect(w,out r)||!ClientToScreen(w,ref pos)||r.r<Assets.Game.bounds[0]||r.b<Assets.Game.bounds[1]||r.r>Assets.Game.bounds[2]||r.b>Assets.Game.bounds[3])return Rectangle.Empty;
  uint current;
  if(w!=GetForegroundWindow()||GetWindowThreadProcessId(w,out current)==0||current!=id||
     (identity.Handle!=null&&!identity.Alive))return Rectangle.Empty;
  if(w!=gameWindow||gamePid!=id){
   ClearFit();gameWindow=w;gamePid=id;Revision++;
  }
  var area=new Rectangle(pos.X,pos.Y,r.r,r.b);
  if(fittedWindow!=IntPtr.Zero){
   if(w!=fittedWindow||area.Size!=client)ClearFit();
   else area=new Rectangle(pos.X+local.X,pos.Y+local.Y,local.Width,local.Height);
  }
  return SystemInformation.VirtualScreen.Contains(area)?area:Rectangle.Empty;
 }
 internal static IntPtr GameHandle(Rectangle rect){
  return !rect.IsEmpty&&Active()==rect?gameWindow:IntPtr.Zero;
 }
 [DllImport("user32.dll")]static extern bool GetWindowRect(IntPtr window,out Rect box);
 internal static bool SelectingCapture(Rectangle game){
  if(game.IsEmpty)return false;
  IntPtr w=GetForegroundWindow();uint id;Rect r;
  if(w==IntPtr.Zero||GetWindowThreadProcessId(w,out id)==0||!GetWindowRect(w,out r))return false;
  var area=Rectangle.FromLTRB(r.l,r.t,r.r,r.b);
  if(!area.IntersectsWith(game))return false;
  var name=Identify(id).Name;
  // Do not pin the overlays over a regular Snipping Tool editor.
  return name=="ScreenClippingHost"||((name=="ScreenSketch"||name=="SnippingTool")&&area.Contains(Screen.FromRectangle(game).Bounds));
 }
 public static Bitmap Frame(Rectangle r,BitmapSlot cache=null,int top=0){
  var hwnd=GameHandle(r);
  if(hwnd==IntPtr.Zero)return null;
  long version=Revision;
  var size=new Size(r.Width,r.Height-top);
  var b=cache==null?new Bitmap(size.Width,size.Height):cache.Take(size,System.Drawing.Imaging.PixelFormat.Format32bppArgb);
  try{
   using(var g=Graphics.FromImage(b))g.CopyFromScreen(r.X,r.Y+top,0,0,size);
   if(GameHandle(r)==hwnd&&version==Revision)return b;
  }catch{b.Dispose();throw;}
  b.Dispose();return null;
 }
}
// The panel never activates the game or sends input. Only its own answers are clickable.
partial class TaskPanel:Form {
 public int SecondsLeft;public float SaveFraction;
 public Visit Visit=new Visit();
 public List<Goal> Items=new List<Goal>();
 public HashSet<string> Selected=new HashSet<string>();
 public bool ShowText=true,ShowDone=true,Prompt=true;
 public Action<string[]> Answer;
 public Action<Rectangle> RefreshAfterAction;
 internal bool SeparateDone;
 public string Notice="",Chaos="";
 public bool ShowCounts=true,Sticky;
 public int Waiting;
 readonly Stopwatch displayed=new Stopwatch();
 public bool AllDone{get{return Items.Count>0&&Items.All(a=>a.Done);}}
 public int CompletedSeconds;
 public bool ExpiredAt(long elapsed){return !Visit.Closed&&AllDone&&(!ShowDone||CompletedSeconds>0&&elapsed>=CompletedSeconds*1000L);}
 public bool CompletedExpired{get{return ExpiredAt(displayed.ElapsedMilliseconds);}}
 public void StartNotice(){displayed.Reset();if(Visible)displayed.Start();}
 protected override void OnVisibleChanged(EventArgs e){
  base.OnVisibleChanged(e);
  if(Visible)displayed.Start();else{displayed.Stop();canvas.Clear();}
 }
 public bool CanSkip{get{return !Visit.Closed&&Items.Any(a=>!a.Done)&&(Prompt||Sticky);}}
 public bool Related=true;
 public int Remaining,Common,Groups;
 public void SetTasks(string chaos,string area,List<string[]> rules){
  Chaos=chaos;
  Items=Goal.For(area,rules,chaos,Related);
  var pending=rules.Where(a=>Goal.Area(a)&&a[1]==Chaos&&a[0]=="0").ToList();
  Remaining=pending.Count;Common=pending.Count(r=>r[2]==Assets.G("Core023"));Groups=pending.Count(r=>r[2]==Assets.G("Core024"));
 }
 public string Summary(){
  int left=Items.Count(x=>!x.Done);
  string local=left==0?Assets.T("Window762"):Assets.T("Window763")+left+Assets.T("Window764");
  return local+"  ·  "+Chaos+" "+Remaining+Assets.T("Window765")+Common+Assets.T("Window766")+Groups+Assets.T("Window767");
 }
 public Rectangle Game;
 public int Offset;
 protected int page,per=3,unit=38;
 protected Dictionary<Rectangle,string> buttons=new Dictionary<Rectangle,string>();
 protected string pressed;
 public TaskPanel(){
  FormBorderStyle=FormBorderStyle.None;StartPosition=FormStartPosition.Manual;
  ShowInTaskbar=false;TopMost=true;DoubleBuffered=true;AutoScaleMode=AutoScaleMode.None;
 }
 protected override bool ShowWithoutActivation{get{return true;}}
 protected override CreateParams CreateParams{get{var p=base.CreateParams;p.ExStyle|=0x08080080;return p;}}
 protected override void WndProc(ref Message m){
  if(m.Msg==0x21){m.Result=new IntPtr(3);return;}
  if(m.Msg==0x84){
   long xy=m.LParam.ToInt64();
   if(Hit(PointToClient(new Point(unchecked((short)xy),unchecked((short)(xy>>16)))))==null){m.Result=new IntPtr(-1);return;}
  }
  base.WndProc(ref m);
 }
 string Hit(Point p){foreach(var pair in buttons)if(pair.Key.Contains(p))return pair.Value;return null;}
 protected override void OnMouseDown(MouseEventArgs e){if(e.Button==MouseButtons.Left)pressed=Hit(e.Location);}
 protected override void OnMouseUp(MouseEventArgs e){
  var id=pressed;pressed=null;
  if(e.Button!=MouseButtons.Left||id==null||id!=Hit(e.Location)||Game!=TargetWindow.Active()||Game.IsEmpty)return;
  RunAction(id);
 }
 protected void RunAction(string id){
  Act(id);if(RefreshAfterAction!=null)RefreshAfterAction(Game);else Place(Game);
 }
 public virtual void Act(string id){
  if(id.StartsWith("menu:")){MenuAction(id.Substring(5));return;}
  if(id=="next")page++;
  else if(id=="ask"){Visit.OpenedManually=Visit.Ask=true;page=0;}
  else if(id=="skip"||id=="save"){
   if(id=="save"&&(!Asking||Selected.Count==0&&!HasPick))return;
   if(Answer!=null)Answer(id=="skip"?null:Selected.ToArray());
  }else if(id.StartsWith("+")&&Visit.Ask){
   string name=id.Substring(1);
   if(!Items.Any(a=>a.Name==name&&!a.Done))return;
   if(Reviewing){Decide(name,Selected.Contains(name)?0:2);return;}
   Visit.OverrideSuggestion(name);
   if(!Selected.Add(name))Selected.Remove(name);
  }
 }
 public void ApplySuggestions(){
  if(!Asking)return;
  var rows=Rows();
  for(int i=0;i<rows.Count;i++){
   var name=rows[i].Name;
   if(!rows[i].Done&&Visit.Suggested.Contains(name)&&!Visit.Touched.Contains(name)&&Selected.Add(name)){
    pressed=null;page=i/per;
   }
  }
 }
 public void ResetView(){page=0;pressed=null;message="";Selected.Clear();buttons.Clear();Notice="";}
 public void ClearVisit(){Waiting=0;displayed.Reset();Visit.Clear();ResetView();Items.Clear();Chaos="";Hide();}
 public bool Asking{get{return Prompt&&!ChoosingAgain&&Visit.Ask&&!Visit.Closed&&Items.Any(a=>!a.Done);}}
 public List<Goal> Rows(){
  return Items.Where(a=>a.Done?ShowDone&&!SeparateDone:Asking||ChoosingAgain||ShowText).ToList();
 }
 public bool CanAsk{get{return !Visit.Closed&&Prompt&&Items.Any(a=>!a.Done);}}
 // Completion and reward plates share the same fine circuit pattern.
 internal static void Plate(Graphics g,Rectangle r,Palette s,bool lit=false){
  var state=g.Save();
  try{
   g.SmoothingMode=SmoothingMode.AntiAlias;
   float z=r.Height/(float)s.I("height"),width=Math.Max(1,s.I("stroke")*z);
   float x=r.X+width/2,y=r.Y+width/2,right=r.Right-width/2-1,bottom=r.Bottom-width/2-1;
   using(var bg=new SolidBrush(s.Fill(s.C(lit?"on":"bg"))))
   using(var pen=new Pen(lit?s.C("active"):s.C("edge"),width)){
    g.FillRectangle(bg,r);g.DrawRectangle(pen,x,y,right-x,bottom-y);
    float d=r.Height*.054f;
    pen.Width=Math.Max(1f,width*.65f);
    for(int i=0;i<2;i++){
     float dir=i==0?1:-1,cx=(i==0?x:right)+dir*d*2.2f,cy=(i==0?y:bottom)+dir*d*1.8f;
     g.DrawEllipse(pen,cx-d,cy-d,2*d,2*d);
     g.DrawLines(pen,new[]{new PointF(cx+dir*d,cy),new PointF(cx+dir*d*6,cy),new PointF(cx+dir*d*7.8f,cy-dir*d*1.8f)});
    }
   }
  }finally{g.Restore(state);}
 }
 internal bool DonePlate{get{return ShowDone&&AllDone&&!Visit.Closed;}}
 internal int TopSpace(Rectangle game){return Visible&&!DonePlate?Bottom-game.Y+5:0;}
 public virtual Size LayoutFor(Size size){
  var rows=Rows();
  if(Visit.Name==""||Visit.Closed||rows.Count==0)return Size.Empty;
  if(DonePlate){
   float z=size.Height/1440f;var s=Palette.A07;
   return new Size((int)Math.Round(s.I("width")*z),(int)Math.Round(s.I("height")*z));
  }
  unit=Palette.A01.Scale(Math.Max(24,Math.Min(52,size.Height/31)));
  per=Math.Max(1,Math.Min(3,(int)(size.Height*.14/unit)-1));
  if(Reviewing)per=Math.Max(per,Math.Min(6,Targets.Length));
  int width=Math.Min(size.Width-12,Math.Max(760,(int)(size.Width*.64)));
  return new Size(width,unit*(1+Math.Min(per,rows.Count)+(WithMenu?1:0))+4+(SecondsLeft>0?unit*2/3:0));
 }
 // Keep a fixed five-pixel gap at the top of the game client.
 internal const int TopInset=5;
 internal virtual Rectangle BoundsFor(Rectangle game,Size size){
  if(DonePlate)return new Rectangle(game.Left+Math.Max(2,game.Width*96/2560-size.Width/2),
    game.Top+game.Height*(416+Palette.A07.I("gap"))/1440,size.Width,size.Height);
  int top=Offset>0?Offset:TopInset;
  return new Rectangle(game.X+(game.Width-size.Width)/2,game.Y+top,size.Width,size.Height);
 }
 [StructLayout(LayoutKind.Sequential,Pack=1)]
 struct Blend {public byte op,flags,alpha,format;}
 [DllImport("gdi32.dll")]static extern IntPtr CreateCompatibleDC(IntPtr dc);
 [DllImport("gdi32.dll")]static extern IntPtr SelectObject(IntPtr dc,IntPtr obj);
 [DllImport("gdi32.dll")]static extern bool DeleteObject(IntPtr obj);
 [DllImport("gdi32.dll")]static extern bool DeleteDC(IntPtr dc);
 [DllImport("user32.dll",SetLastError=true)]
 static extern bool UpdateLayeredWindow(IntPtr hwnd,IntPtr dest,ref Point location,ref Size size,
    IntPtr source,ref Point origin,int key,ref Blend blend,int flags);
 // Per-pixel alpha keeps text and interactive controls at full contrast.
 readonly BitmapSlot canvas=new BitmapSlot();
 protected override void OnHandleDestroyed(EventArgs e){canvas.Clear();base.OnHandleDestroyed(e);}
 void PaintPanel(Bitmap image){
  var size=image.Size;
  using(var g=Graphics.FromImage(image)){
    g.Clear(Color.Transparent);
    g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
    Draw(g,new Rectangle(Point.Empty,size),true);
   }
 }
 internal Bitmap RenderPanel(Size size){
  var image=new Bitmap(size.Width,size.Height,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
  try{
   PaintPanel(image);
   return image;
  }catch{image.Dispose();throw;}
 }
 internal bool PresentPanel(){
  return PresentCanvas(this,canvas,PaintPanel);
 }
 internal static bool PresentCanvas(Form form,BitmapSlot slot,Action<Bitmap> paint){
  Size size=form.ClientSize;
  if(size.Width<1||size.Height<1)return false;
  var image=slot.Take(size,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
  try{paint(image);return PresentImage(form,image);}
  finally{if(form.IsDisposed||!form.IsHandleCreated)image.Dispose();else slot.Put(image);}
 }
 internal static bool PresentLayer(Form form,Func<Size,Bitmap> render){
  Size size=form.ClientSize;
  if(size.Width<1||size.Height<1)return false;
  using(var image=render(size))return PresentImage(form,image);
 }
 static bool PresentImage(Form form,Bitmap image){
  Point location=form.Location,origin=Point.Empty;
  Size size=form.ClientSize;
  if(size!=image.Size)return false;
  {
   IntPtr dc=CreateCompatibleDC(IntPtr.Zero);
   if(dc==IntPtr.Zero)return false;
   IntPtr bitmap=IntPtr.Zero,old=IntPtr.Zero;
   try{
    bitmap=image.GetHbitmap(Color.FromArgb(0));
    old=SelectObject(dc,bitmap);
    var blend=new Blend{alpha=255,format=1};
    return UpdateLayeredWindow(form.Handle,IntPtr.Zero,ref location,ref size,dc,ref origin,0,ref blend,2);
   }finally{
    if(old!=IntPtr.Zero)SelectObject(dc,old);
    if(bitmap!=IntPtr.Zero)DeleteObject(bitmap);
    DeleteDC(dc);
   }
  }
 }
 public void Place(Rectangle game){
  var size=LayoutFor(game.Size);
  if(size.IsEmpty||game.IsEmpty||TargetWindow.Active()!=game){Hide();return;}
  Game=game;
  Bounds=BoundsFor(game,size);
  if(!PresentPanel()){Hide();return;}
  if(!Visible)Show();
 }
 protected static void LabelAt(Graphics g,string s,Font font,Rectangle r,Color color,bool center){
  using(var format=new StringFormat()){
   format.FormatFlags=StringFormatFlags.NoWrap;
   format.Trimming=StringTrimming.EllipsisCharacter;
   format.Alignment=center?StringAlignment.Center:StringAlignment.Near;
   format.LineAlignment=StringAlignment.Center;
   using(var brush=new SolidBrush(Color.FromArgb(208,Palette.A01.C("shadow")))){
    if(!center){
     var shadow=r;shadow.Offset(1,1);
     g.DrawString(s,font,brush,shadow,format);
    }
    brush.Color=color;
    g.DrawString(s,font,brush,r,format);
   }
  }
 }
 // Shared header and circuit outline for task progress and completion alerts.
 protected void FrameTask(Graphics g,Rectangle r,Color edge){
  int stroke=Palette.A01.I("stripe");
  if(stroke==0)return;
  var state=g.Save();
  try{
   g.SmoothingMode=SmoothingMode.AntiAlias;
   float d=Math.Max(1,unit/24f);
   OverlayInk.Circuit(g,r,edge,Math.Min(stroke,unit/5f),d,d*.68f);
  }finally{g.Restore(state);}
 }
 protected static void Rule(Graphics g,int x1,int y1,int x2,int y2){
  using(var p=new Pen(Palette.A01.C("divider")))g.DrawLine(p,x1,y1,x2,y2);
 }
 static void LockedLabel(Graphics g,Rectangle box,Font font,string label){
  var ink=Palette.A03.C("muted");
  int size=Math.Max(7,(int)(font.Size*.9f)),gap=Math.Max(3,size/3);
  int width=(int)Math.Ceiling(g.MeasureString(label,font).Width);
  int left=box.Left+Math.Max(2,(box.Width-width-size-gap)/2);
  var state=g.Save();
  g.SmoothingMode=SmoothingMode.AntiAlias;
  PriorityPanel.CheckMark(g,new Rectangle(left,box.Top+(box.Height-size)/2,size,size),ink,true,false);
  g.Restore(state);
  LabelAt(g,label,font,new Rectangle(left+size+gap,box.Top,Math.Max(1,box.Right-left-size-gap),box.Height),ink,false);
 }
 // Place the secondary action first from the right. Never register a disabled action.
 protected int TaskActions(Graphics g,Rectangle r,Font font,bool interactive,int pages,
    string primaryId,string primaryLabel,string secondaryLabel,Color primaryFill,Color secondaryFill,bool confirmOnly=false){
  var s=Palette.A02;
  int pad=Math.Max(6,unit/4),right=r.Right-pad;
  bool compact=Reviewing&&Asking&&primaryLabel!=null&&secondaryLabel!=null;
  int w=Math.Min(r.Width/4,Math.Max(r.Width*15/100,(int)(font.Size*8.2f+unit*.6f*s.K("pad"))));
  int gap=s.I("gap");
  if(compact){
   gap=ReviewGap*2;right=r.Right-ReviewInset-ReviewGap;
   w=ReviewWidth(r.Width)/2-gap;
  }
  Action<string,string,Color,bool,int> button=(id,label,fill,hot,width)=>{
   int inset=compact?ReviewGap:Math.Max(3,unit/9);
   var box=new Rectangle(right-width,r.Top+inset,width,unit-2*inset);
   right=box.Left-gap;
   bool disabled=id=="";
   using(var brush=new SolidBrush(disabled?Palette.A03.Fill(Palette.A03.C("locked"),"lockedTransparency"):s.Fill(fill)))OverlayInk.Fill(g,brush,box);
   if(!hot||disabled)using(var p=new Pen(disabled?Color.FromArgb(106,Palette.A03.C("muted")):s.C("edge")))
    g.DrawRectangle(p,box.Left,box.Top,box.Width-1,box.Height-1);
   if(disabled)LockedLabel(g,box,font,label);
   else{
    LabelAt(g,label,font,box,s.C(hot?"active":"text"),true);
    if(interactive)buttons[box]=id;
   }
  };
  if(secondaryLabel!=null)button("skip",secondaryLabel,confirmOnly?primaryFill:secondaryFill,confirmOnly,w);
  if(primaryLabel!=null)button(primaryId,primaryLabel,primaryFill,true,w+(compact?ReviewWidth(r.Width)%2:0));
  if(pages>1)button("next",(page+1)+"/"+pages+"  ›",secondaryFill,false,Math.Min(w,unit*3));
  return right;
 }
 public virtual void Draw(Graphics g,Rectangle r,bool interactive){
  buttons.Clear();
  if(DonePlate){RoomPanel.DrawButton(g,r,Palette.A07,true,false);return;}
  var rows=Rows();int pages=Math.Max(1,(rows.Count+per-1)/per);page%=pages;
  bool all=AllDone;
  var taskSkin=Palette.A01;var action=Palette.A02;var green=taskSkin.C("done");
  var mint=all?green:taskSkin.C("accent");var dark=taskSkin.C("bg");var gray=taskSkin.C("subdued");
  int pad=unit*2/3;
  using(var normal=new Font("맑은 고딕",unit*.46f*taskSkin.K("font"),taskSkin.I("bodyBold")==1?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))
  using(var heavy=new Font("맑은 고딕",unit*.46f*taskSkin.K("font"),taskSkin.Weight,GraphicsUnit.Pixel))
  using(var bg=new SolidBrush(dark)){
   bg.Color=taskSkin.Fill(dark);g.FillRectangle(bg,r.Left,r.Top+unit,r.Width,r.Height-unit);
   bg.Color=taskSkin.Fill(taskSkin.C(all?"finished":"header"));g.FillRectangle(bg,r.Left,r.Top,r.Width,unit);
   int right=r.Right-6;
   if(interactive){
    string primary=Asking?(HasPick?Assets.T("Window768"):Assets.T("Guide472")+Selected.Count):CanAsk&&!ChoosingAgain?Assets.T("Window769"):null;
    string secondary=Asking?Assets.T("Window770"):CanSkip?Assets.T("Window771"):null;
    string id=!Asking?"ask":HasPick||Selected.Count>0?"save":"";
    right=TaskActions(g,r,heavy,true,pages,id,primary,secondary,action.C(all?"done":"on"),action.C("bg"));
   }
   string title=Visit.Name+"   ·   "+(Asking?(r.Width<840?Assets.T("Window772"):Assets.T("Window773")):all?Assets.T("Window762"):rows.Count==0?Assets.T("Window774"):Assets.T("ReviewUI553")+(ShowDone?"   "+Items.Count(a=>a.Done)+"/"+Items.Count+Assets.T("Window775"):""));
   if(ShowCounts&&!Asking){
    title=Visit.Name+"  ·  "+Summary();
    int available=right-r.Left-pad;
    if(TextRenderer.MeasureText(title,heavy).Width>available)title=title.Split('(')[0].Trim();
    if(TextRenderer.MeasureText(title,heavy).Width>available)title=Visit.Name+"  ·  "+(all?Assets.T("Window762"):Items.Count(x=>!x.Done)+Assets.T("Window764"))+Assets.T("Window776")+Remaining+Assets.T("Window764");
    if(all&&TextRenderer.MeasureText(title,heavy).Width>available)title=Assets.T("Window777")+Visit.Name;
   }
   if(Asking&&Visit.Suggested.Overlaps(Selected))title=Visit.Name+Assets.T("Window778")+(r.Width<840?"":Assets.T("Window779"));
   if(Reviewing&&Asking)title=Visit.Name+"  ·  "+(!HasPick?Assets.T("Window780"):Visit.Review.Dice==3?Assets.T("Window781"):Visit.Review.Dice==2?Assets.T("Window782"):!AutoNotice?Assets.T("Window783"):Targets.Any(Awaiting)?Assets.T("Window784"):Assets.T("Window785")+Selected.Count+Assets.T("Window786")+Targets.Count(Excluded)+Assets.T("Window787")+(Targets.Length-Selected.Count-Targets.Count(Excluded)));
   if(WithMenu){
    string prefix=Visit.Name+" · "+Log.Caption(Visit.Scene);
    string detail=Asking?title.Substring(Visit.Name.Length).Trim():Targets.Length+Assets.T("Window788");
    if(NeedsChoiceCheck)title=Visit.Name+(Asking?Assets.T("Window789"):Assets.T("Window790"));
    else{
     if(!Asking&&Targets.Any(n=>Log.Labels(Visit.Scene,n).All(t=>t==Assets.T("Choices039"))))detail=Assets.T("Window791");
     if(Targets.Any(n=>Log.Labels(Visit.Scene,n).Contains(Assets.T("Choices047"))))detail=Assets.T("Window792");
     title=prefix+(Asking?" ":" · ")+detail;
     if(TextRenderer.MeasureText(title,heavy).Width>right-r.Left-pad)title=Visit.Name+" · "+detail.TrimStart('·',' ');
    }
   }else if(Visit.Scan.Unsure&&!Visit.CompletedOnly)title=Visit.Name+(Visit.Scan.Failures>=3||Asking?Assets.T("Window790"):Assets.T("Window793"));
   if(Asking&&Visit.Suggested.Overlaps(Selected)){
    string source=Visit.Inferred.Overlaps(Selected)?Assets.T("Window794"):Assets.T("Window795");
    string check=Reviewing&&!HasPick?Assets.T("Window796"):HasPick&&Visit.Review.Dice==3?Assets.T("Window797"):Assets.T("Window798");
    title=Visit.Name+"  ·  "+source+"  ·  "+check;
   }
   if(ChoosingAgain)title=Visit.Name+Assets.T("Window799");
   if(SeparateDone&&!WithMenu&&!Asking&&!ChoosingAgain&&!Visit.Scan.Unsure)
    title=Visit.Name+Assets.T("Window800")+Targets.Length+Assets.T("Core201");
   if(Waiting>0)title=Assets.T("Window801")+Waiting+"  ·  "+title;
   var titleBox=new Rectangle(r.Left+pad,r.Top,Math.Max(1,right-r.Left-pad),unit);
   var roll=Visit.Review;
   if(Notice==""&&Reviewing&&Asking&&HasPick&&roll.Dice!=0){
    string label=Assets.T("Choices056")+ChoiceLog.DiceLabels[roll.Dice];
    string tag=roll.DiceManual?Assets.T("Window802"):roll.DiceAutomatic?Assets.T("Window803"):"";
    var ink=Palette.A03.C(roll.Dice==1?"done":roll.Dice==2?"no":"wait");
    int badge=tag==""?0:unit*6/5;
    int span=(int)Math.Ceiling(g.MeasureString(label,heavy).Width)+unit/3;
    int leftWidth=Math.Max(1,titleBox.Width-span-badge-unit/3);
    string caption=title;
    if(!NeedsChoiceCheck&&!Visit.Suggested.Overlaps(Selected)&&!Targets.Any(n=>Log.Labels(Visit.Scene,n).Contains(Assets.T("Choices047"))))
     caption=(Waiting>0?Assets.T("Window801")+Waiting+"  ·  ":"")+Visit.Name+" · "+Log.Caption(Visit.Scene);
    int used=Math.Min(leftWidth,(int)Math.Ceiling(g.MeasureString(caption,heavy).Width)+unit/4);
    LabelAt(g,caption,heavy,new Rectangle(titleBox.Left,r.Top,used,unit),mint,false);
    int edge=titleBox.Left+used;
    Rule(g,edge,r.Top+unit/4,edge,r.Top+unit*3/4);
    LabelAt(g,label,heavy,new Rectangle(edge+unit/6,r.Top,span,unit),ink,true);
    if(badge>0){
     var box=new Rectangle(edge+unit/6+span,r.Top+unit/5,badge,unit*3/5);
     using(var pen=new Pen(Color.FromArgb(150,ink)))g.DrawRectangle(pen,box);
     using(var small=new Font(normal.FontFamily,normal.Size*.8f,FontStyle.Regular,GraphicsUnit.Pixel))LabelAt(g,tag,small,box,ink,true);
    }
   }else LabelAt(g,Notice!=""?Notice:title,heavy,titleBox,Notice==""?mint:Palette.A13.C("warn"),false);
   int y=r.Top+unit;
   foreach(var item in rows.Skip(page*per).Take(per)){
    bool chosen=Asking&&Selected.Contains(item.Name);
    var box=new Rectangle(r.Left+4,y,r.Width-8,unit);
    Rule(g,r.Left+1,y,r.Right-2,y);
    if(Asking&&!item.Done){if(!Reviewing)buttons[box]="+"+item.Name;if(chosen&&!Reviewing){bg.Color=Palette.A05.Fill(Palette.A05.C("selected"));OverlayInk.Fill(g,bg,box);}}
    string state=Asking&&!item.Done?(chosen?(Visit.Inferred.Contains(item.Name)?Assets.T("Window804"):Visit.Suggested.Contains(item.Name)?Assets.T("Window805"):Assets.T("Window806")):Assets.T("Window807")):item.Done?Assets.T("Choices092"):Assets.T("Window808");
    if(Reviewing&&Asking&&!item.Done)state=Visit.Inferred.Contains(item.Name)?Assets.G("Core024"):Visit.Suggested.Contains(item.Name)?Assets.G("Window039"):Visit.Touched.Contains(item.Name)?Assets.G("Window040"):Excluded(item.Name)?Assets.T("Window803"):Awaiting(item.Name)?Assets.T("Guide485"):Assets.T("Window809");
    int sw=Reviewing?(Asking?unit*2:unit*5/2):unit*3;
    LabelAt(g,state,heavy,new Rectangle(r.Left+pad,y,sw,unit),item.Done?green:chosen?mint:Asking?taskSkin.C("text"):taskSkin.C("pending"),false);
    string desc=item.DisplayName+(String.IsNullOrEmpty(item.Condition)?"":"  ·  "+item.Condition);
    int extra=Reviewing&&!item.Done?ReviewRow(g,box,normal,item.Name):0;
    LabelAt(g,desc,normal,new Rectangle(r.Left+pad+sw,y,Math.Max(1,r.Width-sw-pad*2-extra),unit),item.Done?gray:taskSkin.C("text"),false);
    y+=unit;
   }
   if(WithMenu){
    Rule(g,r.Left+1,r.Bottom-unit-4,r.Right-2,r.Bottom-unit-4);
    DrawMenu(g,r,normal);
   }
   FrameTask(g,r,taskSkin.C("edge"));
  }
 }
 protected override void OnPaint(PaintEventArgs e){Draw(e.Graphics,ClientRectangle,true);}
}
// CazenaPad 4.14 A cursor (PaintKit), kept local for the standalone HUD.
static class PaintKit {
    internal const int CursorWidth=50,CursorHeight=34;
    internal enum CursorStyle { Green, Red }
    internal static Bitmap HandCursor(CursorStyle style=CursorStyle.Green){
       bool red=style==CursorStyle.Red;
       var icon=new Bitmap(CursorWidth,CursorHeight,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
       Point[] edge={new Point(2,7),new Point(13,7),new Point(25,19),new Point(37,7),
                     new Point(47,7),new Point(47,12),new Point(27,32),new Point(23,32),new Point(2,12)};
       Point[][] traces={
          new[]{new Point(7,3),new Point(14,3),new Point(20,9)},
          new[]{new Point(43,3),new Point(36,3),new Point(30,9)}
       };
       using(var g=Graphics.FromImage(icon))
       using(var fill=new SolidBrush(red?Color.FromArgb(204,Palette.A12.C("off")):Color.FromArgb(204,Palette.A12.C("on"))))
       using(var shadow=new Pen(red?Color.FromArgb(238,Palette.A12.C("dark")):Color.FromArgb(226,Palette.A12.C("shadow")),3.6f))
       using(var rim=new Pen(red?Palette.A12.C("rim"):Palette.A12.C("edge"),1.35f))
       using(var led=new Pen(red?Palette.A12.C("dim"):Palette.A12.C("lit"),1.5f))
       using(var pin=new SolidBrush(red?Palette.A12.C("alert"):Palette.A12.C("pin"))){
          g.SmoothingMode=SmoothingMode.AntiAlias;
          shadow.LineJoin=rim.LineJoin=led.LineJoin=LineJoin.Round;
          g.FillPolygon(fill,edge);g.DrawPolygon(shadow,edge);g.DrawPolygon(rim,edge);
          foreach(var line in traces){
             g.DrawLines(shadow,line);g.DrawLines(rim,line);
             g.FillRectangle(pin,line[2].X-1,line[2].Y-1,3,3);
          }
          g.DrawLines(led,new[]{new Point(20,29),new Point(23,32),new Point(27,32),new Point(30,29)});
       }
       return icon;
    }
    internal static Bitmap SideCursor(bool left,CursorStyle style=CursorStyle.Green){
       var image=HandCursor(style);
       image.RotateFlip(left?RotateFlipType.Rotate90FlipNone:RotateFlipType.Rotate270FlipNone);
       return image;
    }
}

// Tab is the only binding in standby. A failed activation releases even a
// partially registered group, leaving Tab available for another attempt.
sealed class TaskBindings {
 internal const int FirstId=0x520;
 static readonly Keys[] codes={Keys.Tab,Keys.Left,Keys.Right,Keys.Up,Keys.Down,Keys.Enter};
 [DllImport("user32.dll",SetLastError=true)]static extern bool RegisterHotKey(IntPtr window,int id,uint modifiers,uint key);
 [DllImport("user32.dll")]static extern bool UnregisterHotKey(IntPtr window,int id);
 readonly Func<IntPtr,int,uint,uint,bool> register;
 readonly Func<IntPtr,int,bool> unregister;
 IntPtr window;
 int count;
 internal bool Bound{get{return count>0;}}
 internal bool Enabled{get{return count==codes.Length;}}
 internal TaskBindings():this(RegisterHotKey,UnregisterHotKey){}
 internal TaskBindings(Func<IntPtr,int,uint,uint,bool> add,Func<IntPtr,int,bool> remove){
  register=add;unregister=remove;
 }
 internal bool Bind(IntPtr handle){
  if(Bound)return window==handle;
  if(!register(handle,FirstId,0x4000,(uint)Keys.Tab))return false;
  window=handle;count=1;return true;
 }
 internal void Release(bool keepTab){
  while(count>(keepTab?1:0))unregister(window,FirstId+--count);
  if(!Bound)window=IntPtr.Zero;
 }
 internal Keys Enable(){
  if(!Bound)return Keys.Tab;
  while(count<codes.Length){
   if(!register(window,FirstId+count,0x4000,(uint)codes[count])){
    var failed=codes[count];Release(true);return failed;
   }
   count++;
  }
  return Keys.None;
 }
 internal Keys Decode(int id){
  int i=id-FirstId;
  return i>=0&&i<count?codes[i]:Keys.None;
 }
}

// The two live task windows share one registration and one cursor.
// Each panel keeps its own hit map, actions, layout and visibility.
class KeyboardTaskPanel:TaskPanel {
 KeyboardTaskPanel above,below;
 KeyboardTaskPanel Peer{get{return above??below;}}
 internal void AttachBelow(KeyboardTaskPanel other){below=other;other.above=this;}
 bool Available{get{return Visible&&IsHandleCreated&&!Disposing&&!IsDisposed&&Ready;}}
 string alertHeader;
 protected void ClearKeyFocus(){CursorId=alertHeader=null;}
 readonly TaskBindings bindings=new TaskBindings();
 internal Func<Rectangle,bool> ShowKeyNotice;
 [DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
 readonly Timer checkFocus=new Timer{Interval=50};
 IntPtr foreground;
 DateTime retryInput;
 internal Action<Keys> Unavailable;
 internal Func<bool> CanInput;
 internal string CursorId{get;private set;}
 Visit drawnVisit;
 ChoiceScene drawnScene;
 ChoiceReview drawnReview;
 string drawnName;
 int drawnSlot,drawnPicking;
 bool drawnAsking;
 readonly Bitmap pointer=PaintKit.SideCursor(false);
 public KeyboardTaskPanel(){
  SeparateDone=true;
  checkFocus.Tick+=delegate{
   if(foreground!=GetForegroundWindow()){
    if(Peer!=null&&Peer.Visible)Peer.Hide();
    ReleaseInput();Hide();
   }else if(!bindings.Bound||!Available)SyncInput();
  };
 }
 bool Ready{
  get{return !Visit.Closed&&!AllDone&&buttons.Count!=0&&(CanInput==null||CanInput());}
 }
 void DisableActions(){
  bindings.Release(true);
  if(ShowKeyNotice!=null)ShowKeyNotice(Rectangle.Empty);
  if(CursorId!=null){ClearKeyFocus();RedrawCursor();}
  if(Peer!=null&&Peer.CursorId!=null){Peer.ClearKeyFocus();Peer.RedrawCursor();}
 }
 void ToggleActions(){
  if(bindings.Enabled){DisableActions();return;}
  var failed=bindings.Enable();
  if(failed!=Keys.None){if(Unavailable!=null)Unavailable(failed);return;}
  if(ShowKeyNotice!=null&&!ShowKeyNotice(Game))DisableActions();
 }
 void ReleaseInput(){
  checkFocus.Stop();
  bool transfer=bindings.Bound,resume=bindings.Enabled;
  bindings.Release(false);
  retryInput=DateTime.MinValue;ClearKeyFocus();
  if(!transfer)return;
  var peer=Peer;
  if(peer!=null&&peer.Available){
   peer.SyncInput();
   if(resume&&peer.bindings.Bound&&peer.Game==Game){
    peer.ToggleActions();
    if(peer.bindings.Enabled)return;
   }
  }
  if(resume&&ShowKeyNotice!=null)ShowKeyNotice(Rectangle.Empty);
  if(peer!=null&&peer.CursorId!=null){peer.ClearKeyFocus();peer.RedrawCursor();}
 }
 void SyncInput(){
  if(!Available){ReleaseInput();return;}
  if(bindings.Bound)return;
  if(Peer!=null&&Peer.bindings.Bound){checkFocus.Stop();retryInput=DateTime.MinValue;return;}
  if(DateTime.UtcNow<retryInput)return;
  foreground=GetForegroundWindow();
  if(Game.IsEmpty||Game!=TargetWindow.Active()||foreground!=GetForegroundWindow())return;
  if(!bindings.Bind(Handle)){
   if(retryInput==DateTime.MinValue&&Unavailable!=null)Unavailable(Keys.Tab);
   retryInput=DateTime.UtcNow.AddSeconds(1);
  }else retryInput=DateTime.MinValue;
  checkFocus.Start();
 }
 protected override void OnVisibleChanged(EventArgs e){
  base.OnVisibleChanged(e);
  if(Visible)SyncInput();else ReleaseInput();
 }
 protected override void OnHandleDestroyed(EventArgs e){ReleaseInput();base.OnHandleDestroyed(e);}
 protected override void Dispose(bool disposing){
  if(disposing){
   ReleaseInput();
   if(above!=null)above.below=null;
   if(below!=null)below.above=null;
   above=below=null;
  }
  base.Dispose(disposing);
  if(disposing){pointer.Dispose();checkFocus.Dispose();}
 }
 protected override void WndProc(ref Message m){
  if(m.Msg==0x0312){
   var key=bindings.Decode(m.WParam.ToInt32());
   if(key!=Keys.None&&Available&&foreground==GetForegroundWindow()&&!Game.IsEmpty&&Game==TargetWindow.Active()){
    if(key==Keys.Tab)ToggleActions();
    else{
     var peer=Peer;
     bool pair=peer!=null&&peer.Available&&peer.Game==Game;
     var target=pair&&(peer.CursorId!=null||CursorId==null&&peer==above)?peer:this;
     target.RouteKey(key,pair);
    }
   }
   return;
  }
  base.WndProc(ref m);
 }
 protected override void OnMouseDown(MouseEventArgs e){
  if(e.Button==MouseButtons.Left){
   ClearKeyFocus();
   if(Peer!=null&&Peer.CursorId!=null){Peer.ClearKeyFocus();Peer.RedrawCursor();}
  }
  base.OnMouseDown(e);
 }
 bool SameView(){
  return drawnVisit==Visit&&drawnName==Visit.Name&&drawnScene==Visit.Scene&&drawnReview==Visit.Review&&
    drawnSlot==Visit.Review.Index&&drawnAsking==Asking&&drawnPicking==Visit.Picking;
 }
 static int X(Rectangle b){return b.Left+b.Width/2;}
 static int Y(Rectangle b){return b.Top+b.Height/2;}
 void RedrawCursor(){
  if(Visible&&!PresentPanel())Hide();
 }
 // Move across the seam only when there is no further row in this panel.
 internal void RouteKey(Keys key,bool pair){
  if(HandleKey(key)){RedrawCursor();return;}
  if(!pair||CursorId==null||key!=Keys.Up&&key!=Keys.Down)return;
  var destination=key==Keys.Up?above:below;
  if(destination==null||!destination.Ready||!destination.SameView())return;
  var here=buttons.FirstOrDefault(p=>p.Value==CursorId);
  if(here.Value==null)return;
  int x=Left+X(here.Key)-destination.Left;
  var nearest=destination.buttons.OrderBy(p=>key==Keys.Up?-Y(p.Key):Y(p.Key))
   .ThenBy(p=>Math.Abs(X(p.Key)-x)).First();
  ClearKeyFocus();destination.CursorId=nearest.Value;
  RedrawCursor();destination.RedrawCursor();
 }
 // A key only addresses an action still present on this rendered page.
 internal bool HandleKey(Keys key){
  if(!Ready||!SameView()){CursorId=null;return false;}
  var here=buttons.FirstOrDefault(p=>p.Value==CursorId);
  if(key==Keys.Enter){
   if(here.Value!=null&&pressed==null)RunAction(here.Value);
   return false;
  }
  if(key!=Keys.Left&&key!=Keys.Right&&key!=Keys.Up&&key!=Keys.Down)return false;
  if(here.Value==null){
   CursorId=buttons.Values.Contains("ask")?"ask":buttons.Values.Contains("save")?"save":
    buttons.OrderBy(p=>p.Value=="skip").ThenBy(p=>Y(p.Key)).ThenBy(p=>X(p.Key)).First().Value;
   return true;
  }
  bool horizontal=key==Keys.Left||key==Keys.Right;
  int dir=key==Keys.Left||key==Keys.Up?-1:1;
  int cx=X(here.Key),cy=Y(here.Key);
  var next=horizontal?
   buttons.Where(p=>Math.Abs(Y(p.Key)-cy)<unit/2&&(X(p.Key)-cx)*dir>0)
    .OrderBy(p=>Math.Abs(X(p.Key)-cx)).FirstOrDefault():
   buttons.Where(p=>(Y(p.Key)-cy)*dir>=unit/2)
    .OrderBy(p=>Math.Abs(Y(p.Key)-cy)).ThenBy(p=>Math.Abs(X(p.Key)-cx)).FirstOrDefault();
  if(next.Value==null)return false;
  // The full-width checklist has no horizontal column. Return to the header
  // action that led into it if that action is still enabled.
  if(this is CompletionPanel&&!horizontal){
   if(!here.Value.StartsWith("+"))alertHeader=here.Value;
   else if(!next.Value.StartsWith("+")&&alertHeader!=null&&buttons.ContainsValue(alertHeader)){
    CursorId=alertHeader;return true;
   }
  }
  CursorId=next.Value;return true;
 }
 protected virtual void DrawContents(Graphics g,Rectangle r,bool interactive){base.Draw(g,r,interactive);}
 public sealed override void Draw(Graphics g,Rectangle r,bool interactive){
  if(SecondsLeft>0){
   int height=unit*2/3,width=Math.Min(r.Width,unit*8);
   var bar=new Rectangle(r.Right-width,r.Bottom-height,width,height);
   r.Height-=height;
   using(var bg=new SolidBrush(Color.FromArgb(237,Palette.A11.C("bg"))))g.FillRectangle(bg,bar);
   using(var fill=new SolidBrush(Color.FromArgb(232,Palette.A11.C("fill"))))g.FillRectangle(fill,bar.Left,bar.Top,(int)(width*SaveFraction),height);
   using(var text=new Font("맑은 고딕",height*.63f,GraphicsUnit.Pixel))LabelAt(g,Assets.T("Window810")+SecondsLeft+Assets.T("Header510"),text,bar,Palette.A11.C("text"),true);
  }
  DrawContents(g,r,interactive);
  if(!interactive)return;
  if(!SameView()||!buttons.ContainsValue(CursorId))CursorId=null;
  drawnVisit=Visit;drawnName=Visit.Name;drawnScene=Visit.Scene;drawnReview=Visit.Review;
  drawnSlot=Visit.Review.Index;drawnAsking=Asking;drawnPicking=Visit.Picking;
  if(Visible)SyncInput();
  if(CursorId==null)return;
  var box=buttons.First(p=>p.Value==CursorId).Key;
  var state=g.Save();
  try{
   g.SetClip(box,CombineMode.Intersect);
   int stroke=Math.Max(1,unit/22);
   using(var dark=new Pen(Color.FromArgb(246,Palette.A13.C("shadow")),stroke*2+2))
   using(var edge=new Pen(Palette.A13.C("on"),stroke)){
    var border=new Rectangle(box.X+stroke,box.Y+stroke,box.Width-2*stroke-1,box.Height-2*stroke-1);
    g.DrawRectangle(dark,border);g.DrawRectangle(edge,border);
   }
   int height=Math.Max(8,Math.Min(box.Height*3/5,unit/2));
   g.InterpolationMode=InterpolationMode.HighQualityBicubic;
   int left=box.Left+stroke+2,cy=Y(box);
   g.DrawImage(pointer,left,cy-height/2,height*pointer.Width/pointer.Height,height);
   // Keep the leading bevel legible after reducing the cursor to a single row.
   float u=height*.4f;
   g.SmoothingMode=SmoothingMode.AntiAlias;
   using(var tip=new Pen(Palette.A13.C("on"),Math.Max(1.5f,height*.12f))){
    tip.LineJoin=LineJoin.Round;
    g.DrawLines(tip,new[]{new PointF(left+u*.34f,cy-u),new PointF(left+u*1.34f,cy),new PointF(left+u*.34f,cy+u)});
   }
  }finally{g.Restore(state);}
 }
}


// Both states use the same panel. Visibility is independent of Visit.Review and choice history.
sealed class RoomPanel:TaskPanel {
 const int ToggleId=0x417;
 [DllImport("user32.dll",SetLastError=true)]static extern bool RegisterHotKey(IntPtr hwnd,int id,uint modifiers,uint vk);
 [DllImport("user32.dll")]static extern bool UnregisterHotKey(IntPtr hwnd,int id);
 [DllImport("user32.dll")]static extern short GetAsyncKeyState(int key);
 const int Backtick=0xC0;
 readonly Timer keyTimer=new Timer{Interval=20};
 bool registered,held;
 internal Action KeyUnavailable;
 public RoomPanel(){keyTimer.Tick+=PollBacktick;}
 static bool Down(int key){return (GetAsyncKeyState(key)&0x8000)!=0;}
 internal bool KeyEdge(bool down){
  bool first=down&&!held;held=down;return first;
 }
 void PollBacktick(object sender,EventArgs e){
  if(!Visible||!IsHandleCreated||IsDisposed)return;
  // WM_HOTKEY and the fallback share one press. Do no foreground lookup on idle ticks.
  if(!KeyEdge(Down(Backtick)))return;
  if(Down(0x10)||Down(0x11)||Down(0x12)||Down(0x5B)||Down(0x5C))return;
  ToggleFromGame();
 }
 void ToggleFromGame(){
  if(!Visible||Game.IsEmpty||Game!=TargetWindow.Active())return;
  Act("toggle");if(RefreshAfterAction!=null)RefreshAfterAction(Game);
 }
 public bool Expanded{get;private set;}
 string room="",scope="";
 bool wasDone;
 string[] completed=new string[0];
 Rectangle badge,list;
 int line,head;
 Palette ButtonSkin{get{return wasDone?Palette.A07:Palette.A09;}}
 internal bool Matches(TaskPanel source){
  return Visit==source.Visit&&room==source.Visit.Name&&scope==source.Chaos&&wasDone==source.AllDone;
 }
 internal void Bind(TaskPanel source){
  bool changed=!Matches(source);
  Visit=source.Visit;Items=source.Items;Chaos=scope=source.Chaos;room=Visit.Name;
  wasDone=source.AllDone;ShowDone=source.ShowDone;CompletedSeconds=source.CompletedSeconds;
  if(changed){
   Expanded=!wasDone;page=0;pressed=null;buttons.Clear();StartNotice();
  }
 }
 internal void Forget(){room="";scope="";pressed=null;buttons.Clear();Hide();}
 void StartKey(){
  if(!Visible||!IsHandleCreated||IsDisposed||Disposing||keyTimer.Enabled)return;
  held=Down(Backtick);
  registered=RegisterHotKey(Handle,ToggleId,0x4000,Backtick);
  if(!registered&&KeyUnavailable!=null)KeyUnavailable();
  keyTimer.Start();
 }
 void ReleaseKey(){
  keyTimer.Stop();held=false;
  if(registered&&IsHandleCreated)UnregisterHotKey(Handle,ToggleId);
  registered=false;
 }
 protected override void OnHandleCreated(EventArgs e){base.OnHandleCreated(e);StartKey();}
 protected override void OnHandleDestroyed(EventArgs e){ReleaseKey();base.OnHandleDestroyed(e);}
 protected override void OnVisibleChanged(EventArgs e){
  base.OnVisibleChanged(e);
  if(Visible)StartKey();else{ReleaseKey();pressed=null;}
 }
 protected override void Dispose(bool disposing){
  if(disposing)ReleaseKey();
  base.Dispose(disposing);
  if(disposing)keyTimer.Dispose();
 }
 protected override void WndProc(ref Message m){
  if(m.Msg==0x312&&m.WParam.ToInt32()==ToggleId){
   if(registered&&Visible&&KeyEdge(true))ToggleFromGame();
   return;
  }
  base.WndProc(ref m);
 }
 public override void Act(string id){
  if(id=="toggle"){Expanded=!Expanded;page=0;}
  else if(id=="more")page++;
 }
 public override Size LayoutFor(Size size){
  if(size.IsEmpty||room==""||Visit.Closed||Items.Count==0||wasDone&&!ShowDone)return Size.Empty;
  float z=size.Height/1440f;
  var b=ButtonSkin;
  badge=new Rectangle(0,0,(int)Math.Round(b.I("width")*z),(int)Math.Round(b.I("height")*z));
  list=Rectangle.Empty;
  if(!Expanded||!ShowDone)return badge.Size;
  completed=Items.Where(a=>a.Done).Select(a=>a.Name).ToArray();
  var s=Palette.A10;
  line=Math.Max(1,(int)Math.Round(Math.Max(s.I("height"),40*s.K("font"))*z));
  head=(int)Math.Round(line*1.32f);
  int y=badge.Height+(int)Math.Round(s.I("gap")*z);
  int w=(int)Math.Round(s.I("width")*z);
  using(var f=ListFont(false))using(var t=ListFont(true)){
   w=Math.Max(w,TextRenderer.MeasureText(room+"    "+completed.Length+"/"+Items.Count,t).Width+line*2);
   foreach(string name in completed)w=Math.Max(w,TextRenderer.MeasureText(name,f).Width+line*2);
  }
  w=Math.Min(w,Math.Max(1,size.Width*38/100));
  per=Math.Max(1,(int)(size.Height*.70-(416+b.I("gap"))*z-y-head-line/4)/line);
  int lines=Math.Max(1,Math.Min(per,completed.Length));
  int pages=Math.Max(1,(completed.Length+per-1)/per);page%=pages;
  list=new Rectangle(0,y,w,head+lines*line+line/4);
  return new Size(Math.Max(list.Width,badge.Width),list.Bottom);
 }
 internal override Rectangle BoundsFor(Rectangle game,Size size){
  var b=ButtonSkin;
  int scaledHeight=GameFit.Center(game.Size).Height;
  int x=game.Left+Math.Max(2,(int)Math.Round(scaledHeight*20/1440f));
  return new Rectangle(x,game.Top+scaledHeight*(416+b.I("gap"))/1440,size.Width,size.Height);
 }
 Font ListFont(bool title){
  var s=Palette.A10;
  return new Font("맑은 고딕",Math.Max(1,line*(title?.57f:.51f)*s.K("font")),title?FontStyle.Bold:s.Weight,GraphicsUnit.Pixel);
 }
 static void CheckMark(Graphics g,float x,float y,float d,Color c){
  using(var p=new Pen(c,Math.Max(1,d*.39f)))
   g.DrawLines(p,new[]{new PointF(x-d,y),new PointF(x-d*.3f,y+d*.65f),new PointF(x+d,y-d*.76f)});
 }
 internal static void DrawButton(Graphics g,Rectangle box,Palette b,bool done,bool open){
  var ink=b.C(open?"active":"edge");
  Plate(g,box,b,open);
  float h=box.Height,u=Math.Min(h,box.Width/(done?2.5f:2.9f));
  float d=u*.17f,x=box.X+u*.48f,y=box.Y+h*.5f;
  var state=g.Save();g.SmoothingMode=SmoothingMode.AntiAlias;
  if(done)CheckMark(g,x,y,d,ink);
  else using(var p=new Pen(ink,Math.Max(1,u*.049f)))using(var dot=new SolidBrush(ink)){
   float r=.22f*u;
   g.DrawEllipse(p,x-r,y-r,2*r,2*r);g.DrawLine(p,x,y-.13f*u,x,y+.03f*u);
   g.FillEllipse(dot,x-.035f*u,y+.09f*u,.07f*u,.07f*u);
  }
  float cx=box.Right-.44f*u,dy=(open?-1:1)*.069f*u;
  using(var arrow=new Pen(ink,Math.Max(1,u*.051f))){
   arrow.StartCap=arrow.EndCap=LineCap.Round;arrow.LineJoin=LineJoin.Round;
   g.DrawLines(arrow,new[]{new PointF(cx-u*.14f,y-dy),new PointF(cx,y+dy),new PointF(cx+u*.14f,y-dy)});
  }
  g.Restore(state);
  var label=new Rectangle(box.Left+(int)(u*.73),box.Top,box.Width-(int)(u*1.38),box.Height);
  using(var f=new Font("맑은 고딕",Math.Max(1,Math.Min(h*.43f*b.K("font"),label.Width/(done?2.45f:3.45f))),b.Weight,GraphicsUnit.Pixel))
   LabelAt(g,done?Assets.T("Choices092"):Assets.T("Modern522"),f,label,open?ink:b.C("text"),true);
 }
 public override void Draw(Graphics g,Rectangle r,bool interactive){
  buttons.Clear();
  var button=badge;button.Offset(r.Location);
  DrawButton(g,button,ButtonSkin,wasDone,Expanded);
  if(interactive)buttons[button]="toggle";
  if(list.IsEmpty)return;
  var box=list;box.Offset(r.Location);
  var s=Palette.A10;
  var edge=wasDone?s.C("edge"):ButtonSkin.C("on");
  var background=wasDone?s.C("bg"):ButtonSkin.C("bg");
  var state=g.Save();g.SmoothingMode=SmoothingMode.AntiAlias;
  int x=box.X,y=box.Y,w=box.Width,pad=Math.Max(2,line/2);
  using(var fill=new SolidBrush(s.Fill(background)))
  using(var p=new Pen(edge,Math.Max(1,line*s.I("stroke")/54f))){
   float t=p.Width/2+1;
   g.FillRectangle(fill,box);
   g.DrawRectangle(p,x+t,y+t,w-2*t,box.Height-2*t);
   p.Width=Math.Max(1,p.Width*.66f);
   g.DrawLine(p,x+pad,y+head,box.Right-pad,y+head);
   for(int k=0;k<2;k++){
    float dx=k==0?1:-1,px=k==0?x+t:box.Right-t,py=k==0?y+t:box.Bottom-t,u=dx*line*.11f;
    g.DrawLines(p,new[]{new PointF(px,py+2*u),new PointF(px+2*u,py+u),new PointF(px+6*u,py+u)});
    g.DrawEllipse(p,px+6*u-Math.Abs(u)*.55f,py+u-Math.Abs(u)*.55f,Math.Abs(u)*1.1f,Math.Abs(u)*1.1f);
   }
  }
  using(var title=ListFont(true))using(var font=ListFont(false)){
   string count=completed.Length+"/"+Items.Count;
   bool more=completed.Length>per;
   if(more)count+="  ›";
   int cw=TextRenderer.MeasureText(count,title).Width+pad;
   LabelAt(g,room,title,new Rectangle(x+pad,y,w-cw-pad*2,head),edge,false);
   LabelAt(g,count,title,new Rectangle(box.Right-pad-cw,y,cw,head),edge,true);
   if(more&&interactive)buttons[new Rectangle(x,y,w,head)]="more";
   if(completed.Length==0)LabelAt(g,Assets.T("Window811"),font,new Rectangle(x+pad,y+head,w-pad*2,line),s.C("text"),false);
   int row=0;
   foreach(var name in completed.Skip(page*per).Take(per)){
    int top=y+head+line*row++;
    CheckMark(g,x+line*.72f,top+line*.52f,line*.22f,edge);
    LabelAt(g,name,font,new Rectangle(x+line,top,w-line-pad,line),s.C("text"),false);
   }
  }
  g.Restore(state);
 }
}


// No focus transfer, keyboard hook or game input. Only this panel's buttons accept clicks.
// The controls must remain available while live capture is off.
sealed class CornerSwitches:Form {
 // Reading IsAdmin at process start must not read Language.json.
 static class Captions {
  static Captions(){}
  internal static readonly string[] Values={Assets.T("LiveOn"),Assets.T("Nav"),Assets.T("Achv")};
  internal static readonly string Off=Assets.T("LiveOff");
 }
 static string[] Labels{get{return Captions.Values;}}
 static int LabelCount{get{return Labels.Length;}}
 internal const int Gear=3,Exit=4,Privilege=5,Reload=6;
 internal static readonly bool IsAdmin=CurrentAdmin();
 static bool CurrentAdmin(){
  using(var identity=System.Security.Principal.WindowsIdentity.GetCurrent())
   return new System.Security.Principal.WindowsPrincipal(identity).IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
 }
 const int LeadingIcons=3,LastButton=Reload;
 readonly Timer spinTimer=new Timer{Interval=16};
 readonly Stopwatch spinWatch=new Stopwatch();
 bool reloadHover;
 float reloadAngle;
 bool ReloadEnabled{get{return state>=0&&(state&1)!=0;}}
 public Action<int> Toggle;
 Rectangle game;
 int state=-1,pressed=-1;
 public CornerSwitches(){
  spinTimer.Tick+=delegate{
   double t=Math.Min(1,spinWatch.Elapsed.TotalMilliseconds/680);
   reloadAngle=(float)(360*(1-Math.Pow(1-t,3)));
   if(t>=1)StopSpin();
   PaintCorner();
  };
  FormBorderStyle=FormBorderStyle.None;StartPosition=FormStartPosition.Manual;
  ShowInTaskbar=false;TopMost=true;AutoScaleMode=AutoScaleMode.None;Cursor=SystemPointer.Hand;
 }
 protected override bool ShowWithoutActivation{get{return true;}}
 protected override CreateParams CreateParams{get{var p=base.CreateParams;p.ExStyle|=0x08080080;return p;}}
 protected override void WndProc(ref Message m){
  if(m.Msg==0x21){m.Result=new IntPtr(3);return;}
  base.WndProc(ref m);
 }
 static int Gap(int h){return Math.Max(2,(int)Math.Round(h/6*Palette.O01.K("spacing")));}
 static int ToggleWidth(int h,int index){
  return (int)Math.Round(h*(index==0?60:75)*Palette.O01.I("widthScale")/2600.0,MidpointRounding.AwayFromZero);
 }
 internal static Rectangle BoxFor(Rectangle area){
  // Keep the bottom above the health bar at y=45 on a 1440p game.
  int h=Math.Min(area.Height/42,Math.Max(15,(int)Math.Round(area.Height*26.0/1440)));
  h=Math.Max(1,Math.Min(area.Height/42,Palette.O01.Scale(Math.Min(36,h))));
  int width=(LeadingIcons+1)*h+(LeadingIcons+LabelCount)*Gap(h);
  for(int i=0;i<LabelCount;i++)width+=ToggleWidth(h,i);
  return new Rectangle(area.X+h/3,area.Y+h/4,width,h);
 }
 internal static Rectangle Cell(Size s,int index){
  int h=s.Height,gap=Gap(h);
  if(index==Exit)return new Rectangle(0,0,h,h);
  if(index==Gear)return new Rectangle(h+gap,0,h,h);
  if(index==Privilege)return new Rectangle(2*(h+gap),0,h,h);
  if(index==Reload)return new Rectangle(s.Width-h,0,h,h);
  if(index<0||index>=LabelCount)return Rectangle.Empty;
  int x=LeadingIcons*(h+gap);
  for(int i=0;i<index;i++)x+=ToggleWidth(h,i)+gap;
  return new Rectangle(x,0,ToggleWidth(h,index),h);
 }
 internal static int Hit(Size s,Point point){
  for(int i=0;i<=LastButton;i++)if(Cell(s,i).Contains(point))return i;
  return -1;
 }
 protected override void OnMouseDown(MouseEventArgs e){
  pressed=e.Button==MouseButtons.Left?Hit(ClientSize,e.Location):-1;
  if(pressed==Reload&&(!ReloadEnabled||spinTimer.Enabled))pressed=-1;
 }
 protected override void OnMouseUp(MouseEventArgs e){
  int id=pressed;pressed=-1;
  if(e.Button!=MouseButtons.Left||id<0||Hit(ClientSize,e.Location)!=id||
     game.IsEmpty||TargetWindow.Active()!=game)return;
  if(id==Reload&&(!ReloadEnabled||spinTimer.Enabled))return;
  if(Toggle!=null)Toggle(id);
 }
 protected override void OnMouseMove(MouseEventArgs e){
  base.OnMouseMove(e);
  bool over=Hit(ClientSize,e.Location)==Reload;
  Cursor=over&&!ReloadEnabled?Cursors.Default:SystemPointer.Hand;
  if(reloadHover==over)return;
  reloadHover=over;PaintCorner();
 }
 protected override void OnMouseLeave(EventArgs e){
  base.OnMouseLeave(e);
  if(!reloadHover)return;
  reloadHover=false;PaintCorner();
 }
 internal void SpinReload(){
  if(!Visible||!ReloadEnabled||IsDisposed)return;
  spinWatch.Restart();spinTimer.Start();
 }
 void StopSpin(){
  spinTimer.Stop();spinWatch.Reset();reloadAngle=0;
 }
 protected override void Dispose(bool disposing){
  if(disposing)spinTimer.Dispose();
  base.Dispose(disposing);
 }
 bool PaintCorner(){
  if(IsDisposed||Disposing||game.IsEmpty||state<0)return false;
  if(TaskPanel.PresentLayer(this,s=>RenderFrame(s,state,IsAdmin,reloadHover,reloadAngle)))return true;
  StopSpin();Hide();return false;
 }
 internal void Place(Rectangle area,bool live,bool navigation,bool achievements){
  if(area.IsEmpty){
   if(!game.IsEmpty){StopSpin();game=Rectangle.Empty;state=-1;pressed=-1;reloadHover=false;}
   if(Visible)Hide();return;
  }
  int mask=(live?1:0)|(navigation?2:0)|(achievements?4:0);
  if(Visible&&game==area&&state==mask)return;
  if(game!=area){pressed=-1;reloadHover=false;game=area;Bounds=BoxFor(area);}
  state=mask;
  if(!live){StopSpin();if(pressed==Reload)pressed=-1;}
  Cursor=reloadHover&&!live?Cursors.Default:SystemPointer.Hand;
  if(PaintCorner()&&!Visible)Show();
 }
 static void DrawExit(Graphics g,Rectangle cell){
  float h=cell.Height,x=cell.Left+(h-1)/2,y=cell.Top+(h-1)/2,r=h*.235f*Palette.O02.K("icon");
  g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
  using(var cross=new Pen(Palette.O02.C("text"),Math.Max(2f,h*.105f))){
   cross.StartCap=cross.EndCap=System.Drawing.Drawing2D.LineCap.Round;
   g.DrawLine(cross,x-r,y-r,x+r,y+r);
   g.DrawLine(cross,x+r,y-r,x-r,y+r);
  }
 }
 static void DrawGear(Graphics g,Rectangle cell){
  float h=cell.Height,x=cell.Left+h/2,y=cell.Top+h/2;
  h*=Palette.O02.K("icon");var outline=new PointF[32];
  for(int i=0;i<outline.Length;i++){
   double angle=(i/4+(i%4-1.5)*.22)*Math.PI/4;
   float radius=h*((i%4==1||i%4==2)?.395f:.29f);
   outline[i]=new PointF(x+radius*(float)Math.Cos(angle),y+radius*(float)Math.Sin(angle));
  }
  using(var path=new System.Drawing.Drawing2D.GraphicsPath())
  using(var brush=new SolidBrush(Palette.O02.C("text"))){
   path.AddPolygon(outline);
   path.AddEllipse(x-h*.135f,y-h*.135f,h*.27f,h*.27f);
   g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
   g.FillPath(brush,path);
  }
 }
 static void DrawToggle(Graphics g,Rectangle cell,int index,bool on,Font font,StringFormat format){
  var skin=Palette.O01;
  int h=cell.Height,stroke=skin.I("stroke");
  var edge=skin.C(on?"lit":"edge");
  var glow=skin.C("glow");
  var ink=skin.C(on?"active":"normal");
  var shadow=skin.C("shadow");
  var fill=skin.Fill(skin.C(on?"on":"off"));
  var save=g.Save();
  try{
   g.SetClip(cell,CombineMode.Intersect);
   using(var brush=new SolidBrush(fill))
   using(var pen=new Pen(edge,stroke)){
    g.FillRectangle(brush,cell);
    // Light the edge from within the existing hit area.
    int depth=Math.Max(2,h/4);
    using(var shade=new LinearGradientBrush(cell,Color.FromArgb(on?22:108,on?edge:shadow),Color.FromArgb(on?52:0,on?edge:shadow),90f))
     g.FillRectangle(shade,cell);
    pen.Width=1;
    for(int j=0;j<stroke+depth&&2*j<h-1;j++){
     float falloff=1-(j-stroke)/(float)depth;
     pen.Color=j<stroke?edge:Color.FromArgb((int)((on?95:67)*falloff*falloff),on?edge:shadow);
     g.DrawRectangle(pen,cell.Left+j,cell.Top+j,cell.Width-1-2*j,h-1-2*j);
    }
    if(on){
     var strip=new Rectangle(cell.X+cell.Width/7,cell.Bottom-stroke,cell.Width-2*(cell.Width/7),stroke);
     using(var line=new LinearGradientBrush(strip,Color.Transparent,glow,0f)){
      line.InterpolationColors=new ColorBlend{Colors=new[]{Color.FromArgb(0,glow),glow,Color.FromArgb(0,glow)},Positions=new[]{0f,.5f,1f}};
      g.FillRectangle(line,strip);
     }
    }
    string label=index==0&&!on?Captions.Off:Labels[index];
    float icon=h*(index==0?.53f:.47f),gap=h*.16f,mid=cell.Top+h*.5f;
    float padding=Math.Max(stroke,h*.08f),inset=index==0?padding:h*8f/26;
    float room=Math.Max(1,cell.Width-icon-gap-inset-padding);
    float measured=g.MeasureString(label,font,PointF.Empty,format).Width;
    float textWidth=Math.Min(measured,room);
    float left=cell.Left+(index==0?(cell.Width-icon-gap-textWidth)*.5f:inset);
    float x=left+icon*.5f,y=mid-icon*.5f;
    g.SmoothingMode=SmoothingMode.AntiAlias;
    pen.StartCap=pen.EndCap=LineCap.Round;pen.LineJoin=LineJoin.Round;
    if(index==0){
     pen.Color=on?glow:ink;pen.Width=Math.Max(1.2f,icon*.113f);
     g.DrawArc(pen,left+icon*.12f,y+icon*.12f,icon*.76f,icon*.76f,-53,286);
     g.DrawLine(pen,x,y+icon*.08f,x,mid);
    }else{
     float width=Math.Max(1.1f,icon*.106f);
     pen.Width=width;pen.Color=on?glow:ink;
     brush.Color=on?glow:Color.FromArgb(112,shadow);
     g.FillRectangle(brush,left+width/2,y+width/2,icon-width,icon-width);
     g.DrawRectangle(pen,left+width/2,y+width/2,icon-width,icon-width);
     if(on){
      pen.Color=skin.C("tick");pen.Width=Math.Max(1.3f,icon*.14f);
      g.DrawLines(pen,new[]{new PointF(left+icon*.21f,mid),new PointF(left+icon*.42f,y+icon*.71f),new PointF(left+icon*.81f,y+icon*.30f)});
     }
    }
    g.TranslateTransform(left+icon+gap+textWidth*.5f,mid);
    if(measured>room)g.ScaleTransform(room/measured,1f);
    brush.Color=Color.FromArgb(209,shadow);
    g.DrawString(label,font,brush,0,1,format);
    brush.Color=ink;
    g.DrawString(label,font,brush,0,0,format);
   }
  }finally{g.Restore(save);}
 }
 internal static Bitmap Render(Size size,int mask){
  return RenderState(size,mask,IsAdmin);
 }
 static void DrawReload(Graphics g,Rectangle cell,bool enabled,bool hover,float angle){
  var skin=Palette.O01;
  int h=cell.Height;
  Color ink=skin.C(enabled?"refreshInk":"refreshDim");
  Color edge=enabled?ink:skin.C("refreshEdge");
  bool hot=enabled&&hover;
  // Apply opacity once to the composited tile, including the white stroke and arrow.
  using(var tile=new Bitmap(h,h,PixelFormat.Format32bppPArgb))
  using(var attr=new ImageAttributes()){
   using(var canvas=Graphics.FromImage(tile))
   using(var rim=new Pen(edge,skin.I("stroke")))
   using(var line=new Pen(ink,2.35f)){
    canvas.Clear(skin.C(enabled?"refreshBg":"refreshOff"));
    rim.Alignment=PenAlignment.Inset;
    canvas.DrawRectangle(rim,0,0,h-1,h-1);
    if(hot){
     rim.Width=1;
     for(int n=skin.I("stroke");n<skin.I("stroke")+3&&2*n<h-1;n++){
      rim.Color=Color.FromArgb(145/(n-skin.I("stroke")+1),edge);
      canvas.DrawRectangle(rim,n,n,h-1-2*n,h-1-2*n);
     }
    }
    canvas.SmoothingMode=SmoothingMode.AntiAlias;
    canvas.TranslateTransform((h-1)*.5f,(h-1)*.5f);
    canvas.RotateTransform(angle);
    canvas.ScaleTransform(h/30f,h/30f);
    line.StartCap=line.EndCap=LineCap.Round;line.LineJoin=LineJoin.Round;
    canvas.DrawArc(line,-8.55f,-8.55f,17.1f,17.1f,26,320);
    canvas.DrawLines(line,new[]{new PointF(8.4f,-8.2f),new PointF(8.4f,-2),new PointF(2.2f,-2)});
   }
   var alpha=new ColorMatrix{Matrix33=enabled?1f-skin.K("transparency"):224f/255f};
   attr.SetColorMatrix(alpha);
   g.DrawImage(tile,cell,0,0,h,h,GraphicsUnit.Pixel,attr);
  }
 }
 internal static Bitmap RenderState(Size size,int mask,bool admin){
  return RenderFrame(size,mask,admin,false,0);
 }
 static Bitmap RenderFrame(Size size,int mask,bool admin,bool hover,float angle){
  var image=new Bitmap(size.Width,size.Height,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
  try{
   using(var g=Graphics.FromImage(image))
   using(var font=new Font("Segoe UI",size.Height*.56f*Palette.O01.K("font"),Palette.O01.Weight,GraphicsUnit.Pixel))
   using(var format=new StringFormat(StringFormat.GenericTypographic){Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center,FormatFlags=StringFormatFlags.NoWrap})
   using(var pen=new Pen(Color.White))
   using(var brush=new SolidBrush(Palette.O02.C("text"))){
    g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
    for(int i=0;i<=LastButton;i++){
     Rectangle cell=Cell(size,i);if(cell.IsEmpty)continue;
     g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.None;
     if(i<LabelCount){DrawToggle(g,cell,i,(mask&(1<<i))!=0,font,format);continue;}
     if(i==Privilege){AdminDialog.PaintLock(g,cell,admin);continue;}
     if(i==Reload){DrawReload(g,cell,(mask&1)!=0,hover,angle);continue;}
     var skin=Palette.O02;
     brush.Color=skin.Fill(skin.C(i==Exit?"bg":"gear"));
     g.FillRectangle(brush,cell);
     pen.Width=skin.I("stroke");pen.Alignment=PenAlignment.Inset;
     string border=i==Gear?"rim":"edge";
     pen.Color=Color.FromArgb(i==Exit?220:204,skin.C(border));
     g.DrawRectangle(pen,cell.X,0,cell.Width-1,cell.Height-1);
     if(i==Exit){DrawExit(g,cell);continue;}
     if(i==Gear){DrawGear(g,cell);continue;}

    }
   }
   return image;
  }catch{image.Dispose();throw;}
 }
}

#region CZN-Navigation
sealed class PriorityPanel:Form {
 public static readonly string[] Labels={Assets.T("Window812"),Assets.T("Window813"),Assets.T("Core204"),Assets.T("Core206"),Assets.T("Core190"),Assets.T("Window814"),Assets.T("Core208"),Assets.T("Core211"),Assets.T("Core207")};
 static readonly string[] Short={Assets.T("Window812"),Assets.T("Window813"),Assets.T("Core204"),Assets.T("Core203"),Assets.T("Core190"),Assets.T("Window814"),Assets.T("Core209"),Assets.T("Core211"),Assets.T("Choices034")};
 static readonly string[] Modes={Assets.T("Guide298"),Assets.T("Guide299"),Assets.T("Guide300")};
 internal const int Enhanced=4;
 static readonly int[] Order={1,2,7,6,8,3,Enhanced,5};
 public Func<int[],bool> Commit;
 internal Journey Trip;
 internal Func<bool> UseMeals;
 int total,projected=-1;
 readonly int[] stats=new int[3];
 internal int Gap;
 internal Rectangle BoundsOf(string id){foreach(var p in buttons)if(p.Value==id)return p.Key;return Rectangle.Empty;}
 void RefreshCounts(){
  var a=Open?Draft:saved;
  int nextTotal=Trip==null?0:Trip.TotalAnchors,expected=-1;
  int normal=0,elite=0,unknown=0;
  if(Trip!=null&&Sortie.On(a[3])&&Sortie.Mode(a[3])==Sortie.Manual){
   var k=Guide.kinds;
   var plan=Trip.Preview(Route.Priority(k[a[0]],k[a[1]],k[a[2]]),a[3],UseMeals!=null&&UseMeals());
   if(plan!=null){
    expected=plan.Projected;
    for(int i=1;i<plan.Path.Count;i++){
     int kind=plan.Path[i].Kind;
     if(kind==2)normal++;
     if(kind==4)elite++;
     if(kind==3)unknown++;
    }
   }
  }
  if(total!=nextTotal||projected!=expected||stats[0]!=normal||stats[1]!=elite||stats[2]!=unknown)needsPaint=true;
  total=nextTotal;projected=expected;stats[0]=normal;stats[1]=elite;stats[2]=unknown;
 }
 readonly Dictionary<Rectangle,string> buttons=new Dictionary<Rectangle,string>();
 public int[] Draft=new int[4];
 int[] saved=new[]{1,0,0,0};
 int slot;
 public bool Open;
 bool failed;
 Rectangle game;
 string pressed;
 public PriorityPanel(){
  FormBorderStyle=FormBorderStyle.None;StartPosition=FormStartPosition.Manual;
  ShowInTaskbar=false;TopMost=true;DoubleBuffered=true;AutoScaleMode=AutoScaleMode.None;
 }
 protected override bool ShowWithoutActivation{get{return true;}}
 protected override CreateParams CreateParams{get{var p=base.CreateParams;p.ExStyle|=0x08080080;return p;}}
 protected override void WndProc(ref Message m){
  if(m.Msg==0x21){m.Result=new IntPtr(3);return;}
  if(m.Msg==0x84){
   long xy=m.LParam.ToInt64();
   if(Hit(PointToClient(new Point(unchecked((short)xy),unchecked((short)(xy>>16)))))==null){m.Result=new IntPtr(-1);return;}
  }
  base.WndProc(ref m);
 }
 string Hit(Point p){foreach(var pair in buttons)if(pair.Key.Contains(p))return pair.Value;return null;}
 protected override void OnMouseDown(MouseEventArgs e){if(e.Button==MouseButtons.Left)pressed=Hit(e.Location);}
 protected override void OnMouseUp(MouseEventArgs e){
  string id=pressed;pressed=null;
  if(e.Button!=MouseButtons.Left||id==null||id!=Hit(e.Location)||game.IsEmpty||TargetWindow.Active()!=game)return;
  if(id=="disabled"||id=="info")return;
  Act(id);Place(game,saved);
 }
 public void Act(string id){
  needsPaint=true;failed=false;
  if(id=="open"){Draft=(int[])saved.Clone();slot=0;Open=true;}
  else if(!Open)return;
  else if(id=="cancel"){Open=false;}
  else if(id=="sortie")Draft[3]=(Draft[3]&7)^Route.SortieGoal;
  else if(id=="elite"||id=="unknown")Draft[3]^=id=="elite"?1:2;
  else if(id.StartsWith("mode")){
   if(Sortie.On(Draft[3])){
    int mode=Int32.Parse(id.Substring(4));
    int count=Sortie.Mode(Draft[3])==Sortie.Manual?Sortie.Target(Draft[3]):1;
    Draft[3]=Sortie.Pack(Draft[3],mode,mode==Sortie.Manual?count:0);
   }
  }else if(id.StartsWith("count")){
   if(Sortie.On(Draft[3])&&Sortie.Mode(Draft[3])==Sortie.Manual)
    Draft[3]=Sortie.Pack(Draft[3],Sortie.Manual,Int32.Parse(id.Substring(5)));
  }
  else if(id=="apply"){
   if(Commit==null||!Commit((int[])Draft.Clone())){failed=true;return;}
   saved=(int[])Draft.Clone();Open=false;
  }else if(id.StartsWith("s")){
   int index=Int32.Parse(id.Substring(1));
   if(index==0||Draft[index-1]>0)slot=index;
  }else if(id.StartsWith("v")){
   int value=Int32.Parse(id.Substring(1));
   if(value==0||slot>0&&Draft[slot]==value){if(slot==0)return;for(int j=slot;j<3;j++)Draft[j]=0;return;}
   int old=Array.IndexOf(Draft,value,0,3);
   if(old>=0&&old<slot)return;
   if(old>slot)Draft[old]=Draft[slot];
   Draft[slot]=value;slot=Math.Min(2,slot+1);
  }
 }
 public void Dismiss(){
  Open=false;failed=false;pressed=null;buttons.Clear();if(Visible)Hide();
 }
 public void Place(Rectangle area,int[] ranks){
  if(area.IsEmpty||TargetWindow.Active()!=area){Dismiss();return;}
  bool changed=!saved.SequenceEqual(ranks);
  if(Open&&Draft[3]==saved[3])Draft[3]=ranks[3];
  game=area;saved=(int[])ranks.Clone();RefreshCounts();
  var box=BoxFor(area);
  if(Visible&&Bounds==box&&!changed&&pressed!=null)return;
  if(Bounds!=box){Bounds=box;changed=true;buttons.Clear();}
  if(!Visible||changed||needsPaint){
   if(!TaskPanel.PresentLayer(this,RenderMenu)){Hide();needsPaint=true;return;}
   if(!Visible)Show();
   needsPaint=false;
  }
 }
 static int MenuGap(int row){return Math.Max(1,(int)Math.Round(row*21.0/127));}
 internal int Rows(){
  if(!Open)return 1;
  if(!Sortie.On(Draft[3]))return 4;
  return Sortie.Mode(Draft[3])==Sortie.Manual?7:6;
 }
 internal Rectangle BoxFor(Rectangle area){
  int row=Palette.N02.Scale(Math.Max(22,(int)Math.Round(Math.Min(area.Height,area.Width*9.0/16)*.044)));
  int width=Math.Min((int)(area.Width*.54),(int)Math.Round(row*13.85));
  int gap=MenuGap(row);
  int height=Rows()*row+(Open?gap*(Sortie.On(Draft[3])?2:1):0);
  return new Rectangle(area.Right-width-area.Width/80,area.Bottom-height-area.Height/45,width,height);
 }
 bool needsPaint;
 internal Bitmap RenderMenu(Size size){
  var image=new Bitmap(size.Width,size.Height,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
  try{
   using(var g=Graphics.FromImage(image))Draw(g,new Rectangle(Point.Empty,size));
   return image;
  }catch{image.Dispose();throw;}
 }
 internal static void Flame(Graphics g,float cx,float cy,float h){
  var state=g.Save();
  try{
   g.TranslateTransform(cx,cy);g.ScaleTransform(h/24,h/24);
   using(var path=new GraphicsPath()){
    path.AddBezier(0,-12, -1,-5, 6,-6, 5,0);
    path.AddBezier(5,0, 7,-1, 7,-3, 7,-5);
    path.AddBezier(7,-5, 15,9, 3,13, 0,11);
    path.AddBezier(0,11, -11,11, -11,2, -7,-4);
    path.AddBezier(-7,-4, -7,0, -5,1, -5,1);
    path.AddBezier(-5,1, -6,-6, -2,-10, 0,-12);
    using(var violet=new SolidBrush((Palette.N01).C("flame")))g.FillPath(violet,path);
    g.FillPolygon(Brushes.White,new[]{new PointF(0,-3),new PointF(4,5),new PointF(0,11),new PointF(-4,5)});
   }
  }finally{g.Restore(state);}
 }
 // Fill borders inside each cell. Shared integer gaps are transparent and
 // never overlap a neighbouring button's hit rectangle.
 // Keep the panel footprint and group margins. Only adjacent buttons
 // give up pixels, and the same rectangles drive rendering and hit testing.
 const int ButtonGap=2;
 static Rectangle Cell(int x,int y,int width,int height,int col,int count,int gap=ButtonGap){
  int right=x+width*(col+1)/count;
  if(col+1<count)right-=gap;
  return Rectangle.FromLTRB(x+width*col/count,y,right,y+height);
 }
 internal static void CheckMark(Graphics g,Rectangle box,Color color,bool locked,bool on){
  float s=box.Height,cx=box.Right-s*.44f,y=box.Top;
  using(var p=new Pen(color,Math.Max(1,s*.09f)))
  using(var brush=new SolidBrush(color)){
   p.LineJoin=LineJoin.Round;
   if(locked){
    g.DrawArc(p,cx-s*.25f,y+s*.06f,s*.5f,s*.64f,180,180);
    g.FillRectangle(brush,cx-s*.41f,y+s*.38f,s*.82f,s*.59f);
    brush.Color=Palette.N04.C("keyhole");
    g.FillEllipse(brush,cx-s*.095f,y+s*.51f,s*.19f,s*.2f);
    g.FillRectangle(brush,cx-s*.047f,y+s*.6f,s*.094f,s*.22f);
   }else{
    g.DrawRectangle(p,box.Left+s*.06f,y+s*.06f,s*.88f,s*.88f);
    if(on)g.DrawLines(p,new[]{new PointF(box.Left+s*.19f,y+s*.48f),new PointF(box.Left+s*.4f,y+s*.7f),new PointF(box.Left+s*.83f,y+s*.24f)});
   }
  }
 }
 internal string Summary(int flags){
  var parts=new List<string>();
  if(Sortie.On(flags))parts.Add(AnchorSummary(flags));
  if((flags&1)!=0)parts.Add(Assets.T("Window817"));
  if((flags&2)!=0)parts.Add(Assets.T("Window818"));
  return parts.Count==0?Assets.T("Window816"):String.Join(" · ",parts);
 }
 string AnchorSummary(int flags){
  if(Sortie.Mode(flags)!=Sortie.Manual)return Sortie.Destroyed(total);
  int target=Sortie.Target(flags);
  if(projected<0)return Assets.T("Window819")+target+Assets.T("Window820");
  return projected<target?Assets.T("Core199")+projected+"/"+target+" · "+(target-projected)+Assets.T("Core197"):Assets.T("Window819")+target+Assets.T("Core195")+projected+Assets.T("Core201");
 }
 public void Draw(Graphics g,Rectangle r){
  RefreshCounts();buttons.Clear();
  int flags=Open?Draft[3]:saved[3],mode=Sortie.Mode(flags),target=Sortie.Target(flags);
  bool active=Sortie.On(flags),shortage=active&&mode==Sortie.Manual&&projected>=0&&projected<target;
  int rows=Rows(),gaps=!Open?0:active?2:1;
  int row=(int)Math.Round(r.Height/(rows+gaps*21.0/127));
  Gap=MenuGap(row);
  int y=0,width=r.Width;
  var skin=Palette.N02;
  var warn=Palette.N04.C("warn");
  var accent=skin.C("lit");
  g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
  g.SmoothingMode=SmoothingMode.AntiAlias;
  float em=Math.Min(row*.50f,width/27f);
  using(var font=new Font("맑은 고딕",em*skin.K("font"),skin.Weight,GraphicsUnit.Pixel))
  using(var first=new Font("맑은 고딕",em*Palette.N01.K("font"),Palette.N01.Weight,GraphicsUnit.Pixel))
  using(var brush=new SolidBrush(Color.White))
  using(var format=new StringFormat(StringFormat.GenericTypographic){Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center,FormatFlags=StringFormatFlags.NoWrap}){
   Action<Rectangle,string,Color,Font> text=(box,label,color,f)=>{
    if(label.Length==0)return;
    float size=g.MeasureString(label,f,Int32.MaxValue,format).Width;
    float factor=Math.Min(1,(box.Width-4)/Math.Max(size,1));
    var state=g.Save();
    g.TranslateTransform(box.Left+box.Width/2f,box.Top+box.Height/2f-1);
    g.ScaleTransform(factor,1);
    brush.Color=color;g.DrawString(label,f,brush,PointF.Empty,format);g.Restore(state);
   };
   Action<Rectangle,string,string,bool> button=(box,id,label,on)=>{
    bool check=id=="sortie"||id=="elite"||id=="unknown";
    bool apply=id=="apply",cancel=id=="cancel";
    var s=check?Palette.N01:skin;
    int border=Math.Max(1,(int)Math.Round(row*(on||cancel?.044:.027)*s.K("border")));
    Color fg=id==""?skin.C("muted"):check?s.C("text"):skin.C(on?"active":"normal");
    Color edge=s.C(on?"lit":"edge");
    Color bg=s.Fill(s.C(on?"on":"off"));
    if(apply){edge=Palette.N11.C("on");bg=s.Fill(edge);fg=Palette.N11.C("active");}
    if(cancel){bg=s.Fill(Palette.N11.C("bg"));edge=Palette.N11.C("rim");}
    g.SmoothingMode=SmoothingMode.None;
    brush.Color=bg;g.FillRectangle(brush,box);
    brush.Color=edge;
    g.FillRectangle(brush,box.Left,box.Top,box.Width,border);
    g.FillRectangle(brush,box.Left,box.Bottom-border,box.Width,border);
    g.FillRectangle(brush,box.Left,box.Top,border,box.Height);
    g.FillRectangle(brush,box.Right-border,box.Top,border,box.Height);
    g.SmoothingMode=SmoothingMode.AntiAlias;
    buttons[box]=id==""?"disabled":id;
    if(check){
     int side=(int)Math.Round(first.Size),space=(int)Math.Round(side*.53);
     int left=box.Left+(box.Width-side-space-(int)Math.Ceiling(g.MeasureString(label,first,Int32.MaxValue,format).Width))/2;
     left=Math.Max(box.Left+border+2,left);
     CheckMark(g,new Rectangle(left,box.Y+(box.Height-side)/2,side,side),fg,false,on);
     var caption=Rectangle.FromLTRB(left+side+space,box.Top,box.Right-(left-box.Left),box.Bottom);
     text(caption,label,fg,first);
    }else if(label==Assets.T("Core190")){
     string word=Assets.T("Core203");
     int size=(int)Math.Round(font.Size),space=Math.Max(1,(int)Math.Round(size*.18));
     int tw=(int)Math.Ceiling(g.MeasureString(word,font,Int32.MaxValue,format).Width)+4;
     int left=box.Left+(box.Width-size-space-tw)/2;
     Flame(g,left+size*.5f,box.Top+box.Height*.5f,size*1.08f);
     text(new Rectangle(left+size+space,box.Top,tw,box.Height),word,fg,font);
    }else text(box,label,fg,font);
   };
   if(!Open){
    button(r,"open","",false);
    string ranks=String.Join("  ›  ",saved.Take(3).Where(v=>v>0).Select(v=>Short[v]));
    int split=width*(active&&(flags&3)!=0?40:51)/100;
    brush.Color=accent;g.FillRectangle(brush,0,0,Math.Max(2,row/14),row);
    g.FillRectangle(brush,split,row/4,1,row/2);
    text(new Rectangle(row/5,0,split-row*2/5,row),ranks,skin.C("normal"),font);
    text(new Rectangle(split+row/5,0,width-split-row,row),Summary(flags),shortage?warn:active?accent:skin.C("normal"),font);
    using(var p=new Pen(accent,Math.Max(1,row*.065f))){
     p.LineJoin=LineJoin.Round;
     g.DrawLines(p,new[]{new PointF(width-row*.64f,row*.59f),new PointF(width-row*.43f,row*.39f),new PointF(width-row*.22f,row*.59f)});
    }
    return;
   }
   int innerRow=row-ButtonGap;
   if(active){
    for(int i=0;i<3;i++)button(Cell(0,y,width,innerRow,i,3),"mode"+i,Modes[i],i==mode);
    y+=row;
    if(mode==Sortie.Manual){
     int prefix=width*26/100;
     var header=new Rectangle(0,y,prefix-ButtonGap,innerRow);
     button(header,"info","",false);
     Flame(g,row*.67f,y+innerRow*.5f,em*1.16f);
     text(new Rectangle(row,y,header.Width-row,innerRow),Assets.T("Window821"),skin.C("normal"),font);
     for(int i=0;i<=3;i++)button(Cell(prefix,y,width-prefix,innerRow,i,4),"count"+i,i+Assets.T("Core201"),target==i);
     y+=row;
    }
    var info=new Rectangle(0,y,width,row);
    button(info,"info","",false);
    if(mode==Sortie.Manual){
     if(projected<0)text(info,Assets.T("Window822"),skin.C("muted"),font);
     else{
      int left=width*72/100;
      var labels=new[]{Assets.T("Choices034"),Assets.T("Core203"),Assets.T("Core204")};
      for(int i=0;i<3;i++){
       var cell=Cell(0,y,left,row,i,3,0);
       int side=(int)em,px=cell.Left+row/5;
       var icon=new Rectangle(px,y+(row-side)/2,side,side);
       if(i==2)text(icon,"?",Palette.N04.C("unknown"),font);
       else{
        var color=i==0?Palette.N04.C("battle"):Palette.N04.C("elite");
        var transform=g.Save();
        g.TranslateTransform(icon.Left+side*.5f,icon.Top+side*.5f);g.ScaleTransform(side/24f,side/24f);
        using(var pen=new Pen(color,2.3f)){
         if(i==0){
          for(int j=-1;j<=1;j+=2){
           g.DrawLine(pen,-9*j,10,9*j,-9);g.DrawLine(pen,-8*j,3,-3*j,8);
           g.DrawLines(pen,new[]{new Point(-2*j,0),new Point(6*j,-9),new Point(10*j,-10),new Point(9*j,-6),new Point(0,2)});
          }
         }else{
          g.DrawPolygon(pen,new[]{new Point(-10,-5),new Point(-6,-3),new Point(-3,-9),new Point(0,-6),new Point(3,-9),new Point(6,-3),new Point(10,-5),new Point(7,6),new Point(0,10),new Point(-7,6)});
          g.DrawLine(pen,-5,0,-1,3);g.DrawLine(pen,5,0,1,3);
         }
        }
        g.Restore(transform);
       }
       text(Rectangle.FromLTRB(icon.Right+2,y,cell.Right-row*2/3,y+row),labels[i],skin.C("normal"),font);
       text(new Rectangle(cell.Right-row*2/3,y,row*2/3,row),stats[i].ToString(),accent,font);
       brush.Color=skin.C("edge");g.FillRectangle(brush,cell.Right-1,y+row/4,Math.Max(1,row/30),row/2);
      }
      string state=shortage?(target-projected)+Assets.T("Core197"):Assets.T("Core199")+projected+Assets.T("Window823");
      text(new Rectangle(left,y,width-left-4,row),state,shortage?warn:accent,font);
     }
    }else{
     int end=mode==Sortie.Basic?width:width*70/100;
     string note=mode==Sortie.Basic?Assets.T("Window824"):total>=3?Assets.T("Window825"):Assets.T("Window826");
     int offset=Math.Max(row,(int)(end-g.MeasureString(note,font).Width+row*.7f)/2);
     Flame(g,offset-row*.47f,y+row*.5f,em*1.22f);
     text(new Rectangle(offset,y,Math.Min(end-offset-2,end-2*offset+row),row),note,skin.C("normal"),font);
     if(mode==Sortie.Priority){
      brush.Color=accent;g.FillRectangle(brush,end,y+row/4,Math.Max(1,row/30),row/2);
      text(new Rectangle(end,y,width-end,row),Sortie.Destroyed(total),accent,font);
     }
    }
    y+=row+Gap;
   }
   button(Cell(0,y,width,innerRow,0,3),"sortie",Assets.T("Guide294"),active);
   button(Cell(0,y,width,innerRow,1,3),"elite",Assets.T("Window817"),(flags&1)!=0);
   button(Cell(0,y,width,innerRow,2,3),"unknown",Assets.T("Window818"),(flags&2)!=0);
   y+=row;
   for(int i=0;i<3;i++){
    bool enabled=i==0||Draft[i-1]>0;
    button(Cell(0,y,width,row,i,3),enabled?"s"+i:"",(i+1)+Assets.T("Window827")+Short[Draft[i]],slot==i);
   }
   y+=row+Gap;
   int grid=width*78/100;
   for(int i=0;i<Order.Length;i++){
    int j=Order[i];
    bool used=Draft.Take(slot).Contains(j);
    button(Cell(0,y+i/4*row,grid,i<4?innerRow:row,i%4,4),used?"":"v"+j,Short[j],Draft[slot]==j);
   }
   int x=grid+Gap;
   button(new Rectangle(x,y,width-x,innerRow),"apply",failed?Assets.T("Window828"):Assets.T("ReviewUI561"),true);
   button(new Rectangle(x,y+row,width-x,row),"cancel",Assets.T("AdminDialog010"),false);
  }
 }
}
// The warning is part of the route bitmap.
#endregion
static class RouteNotice {
 internal static Rectangle Fit(Rectangle area,Palette s,IEnumerable<Rectangle> occupied){
  float z=Math.Min(area.Width/2560f,area.Height/1440f)*s.K("scale");
  float cx=area.Left+area.Width*.5f,cy=area.Top+area.Height*.5f;
  float w=390*z,h=86*z,margin=Math.Max(4,area.Height/120f);
  foreach(var box in occupied){
   if(box.IsEmpty)continue;
   float dx=Math.Max(box.Left-cx,cx-box.Right)-margin;
   float dy=Math.Max(box.Top-cy,cy-box.Bottom)-margin;
   float factor=Math.Max(dx/(w*.5f),dy/(h*.5f));
   if(factor<=0)return Rectangle.Empty;
   if(factor<1){w*=factor;h*=factor;}
  }
  int width=(int)w,height=(int)h;
  return height<1?Rectangle.Empty:new Rectangle(area.X+(area.Width-width)/2,area.Y+(area.Height-height)/2,width,height);
 }
 internal static void DrawWarning(Graphics g,Rectangle box){DrawPlate(g,box,Assets.T("Window829"),false);}
 internal static void DrawPlate(Graphics g,Rectangle box,string label,bool keyboard){
  if(box.IsEmpty)return;
  Palette s=Palette.N10;
  var state=g.Save();
  try{
   g.TranslateTransform(box.X,box.Y);
   g.ScaleTransform(box.Width/390f,box.Height/86f);
   g.SmoothingMode=SmoothingMode.AntiAlias;
   g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
   var accent=keyboard?s.C("edge"):Palette.N03.C("off");
   var corners=new[]{new Point(2,10),new Point(10,2),new Point(380,2),new Point(388,10),
    new Point(388,76),new Point(380,84),new Point(10,84),new Point(2,76)};
   using(var brush=new SolidBrush(s.Fill(keyboard?s.C("bg"):Palette.N03.C("errorBg"))))
   using(var pen=new Pen(accent,s.I("stroke"))){
    g.FillPolygon(brush,corners);g.DrawPolygon(pen,corners);
    pen.Width=Math.Max(1f,s.I("stroke")*.58f);
    foreach(int dx in new[]{1,-1})foreach(int dy in new[]{1,-1}){
     var corner=g.Save();
     g.TranslateTransform(dx>0?0:390,dy>0?0:86);g.ScaleTransform(dx,dy);
     g.DrawLines(pen,new[]{new Point(7,18),new Point(7,12),new Point(12,7),new Point(34,7),new Point(39,12)});
     g.DrawEllipse(pen,37,10,4,4);g.Restore(corner);
    }
    pen.Width=5;pen.LineJoin=LineJoin.Round;
    if(keyboard){
     pen.Width=3;brush.Color=accent;
     g.DrawRectangle(pen,39,24,60,38);
     for(int y=30;y<=40;y+=10)for(int x=45;x<=90;x+=9)g.FillRectangle(brush,x,y,5,5);
     g.FillRectangle(brush,52,51,34,5);
    }else{
     g.DrawPolygon(pen,new[]{new Point(69,19),new Point(95,66),new Point(43,66)});
     g.DrawLine(pen,69,35,69,50);brush.Color=accent;g.FillEllipse(brush,66,54,6,6);
    }
    brush.Color=s.C("text");
    using(var font=new Font("맑은 고딕",32f*s.K("font"),s.Weight,GraphicsUnit.Pixel))
    using(var fmt=new StringFormat{LineAlignment=StringAlignment.Center,FormatFlags=StringFormatFlags.NoWrap}){
     float fit=Math.Min(1,249/g.MeasureString(label,font).Width);
     g.TranslateTransform(119,42);g.ScaleTransform(fit,fit);
     g.DrawString(label,font,brush,new RectangleF(0,-38,255/fit,76),fmt);
    }
   }
  }finally{g.Restore(state);}
 }
}
// Independent click-through surface. Never change the route bitmap or its lifetime.
sealed class TaskKeyNotice:Glass {
 internal static Rectangle Position(Rectangle game,bool centerBusy){
  var box=RouteNotice.Fit(game,Palette.N10,Enumerable.Empty<Rectangle>());
  if(centerBusy&&!box.IsEmpty)box.Offset(0,box.Height+Math.Max(4,game.Height/120));
  return box;
 }
 internal static void PaintNotice(Bitmap image){
  using(var g=Graphics.FromImage(image)){
   g.Clear(Color.Transparent);
   RouteNotice.DrawPlate(g,new Rectangle(Point.Empty,image.Size),Assets.T("Window830"),true);
  }
 }
 internal bool Display(Rectangle game,bool centerBusy,bool refresh=false){
  if(game.IsEmpty){if(Visible)Hide();return true;}
  var box=Position(game,centerBusy);
  if(box.IsEmpty||TargetWindow.Active()!=game)return false;
  if(Visible&&Bounds==box&&!refresh)return true;
  Bounds=box;
  if(!TaskPanel.PresentCanvas(this,canvas,PaintNotice))return false;
  if(!Visible)Show();
  return true;
 }
}
static class Badge {
 // Accent only the counter or the unmet part of a goal.
 static void HintText(Graphics g,Rectangle cell,string label,Font font,Color color,float scale,StringFormat fmt,Palette s,bool shortage){
  int start=-1;
  if(shortage&&label.EndsWith(Assets.G("Window041")))start=label.LastIndexOf('(');
  else if(shortage&&label.EndsWith(Assets.T("Core197")))start=label.LastIndexOf("· ",StringComparison.Ordinal)+2;
  else if(label.StartsWith(Assets.T("Core193")))start=Assets.T("Core193").Length;
  if(start<=0){RouteMark.Text(g,cell,label,font,color,scale,fmt,s);return;}
  using(var run=StringFormat.GenericTypographic){
   run.LineAlignment=StringAlignment.Center;
   run.FormatFlags|=StringFormatFlags.NoWrap|StringFormatFlags.MeasureTrailingSpaces;
   string prefix=label.Substring(0,start);
   RouteMark.Text(g,cell,prefix,font,color,scale,run,s);
   int w=(int)Math.Round(g.MeasureString(prefix,font,Int32.MaxValue,run).Width);
   cell.X+=w;cell.Width-=w;
   if(cell.Width>0)RouteMark.Text(g,cell,label.Substring(start),font,shortage?s.C("warn"):s.C("lit"),scale,run,s);
  }
 }
 // The full map and minimap share the same strip. Wrap only between complete fields.
 static void PaintHint(Graphics g,Rectangle r,Route path,Font font,float scale,List<Rectangle> tags){
  var s=Palette.N03;
  bool disconnected=path.NeedsMapRepair||(!path.Global&&!path.Hint.Contains(Assets.T("Core256")));
  bool shortage=!disconnected&&path.GoalShortfall;
  Color accent=s.C(disconnected?"off":shortage?"warn":"on");
  Color background=s.C(disconnected?"errorBg":shortage?"warnBg":"bg");
  int pad=(int)Math.Ceiling(s.I("pad")*scale),gap=(int)Math.Ceiling(s.I("gap")*scale);
  int x=r.Left+(int)(r.Width*.024),y=r.Top+(int)(r.Height*(path.Mini?.61:.146));
  int limit=Math.Max(1,r.Width-2*(x-r.Left)-2*pad);
  int row=(int)Math.Ceiling(Math.Max(s.I("height"),s.I("font")+10)*scale);
  var hint=String.IsNullOrEmpty(path.GoalText)?path.Hint:path.Hint.Replace(path.GoalText,path.GoalText.Replace(" / ","  ·  "));
  var parts=hint.Split(new[]{"  ·  "},StringSplitOptions.RemoveEmptyEntries);
  var cells=new List<Rectangle>();
  int left=0,line=0,width=0;
  using(var fmt=new StringFormat{LineAlignment=StringAlignment.Center,FormatFlags=StringFormatFlags.NoWrap,Trimming=StringTrimming.EllipsisCharacter})
  using(var edge=new Pen(disconnected||shortage?accent:s.C("divider"),Math.Max(1f,scale))){
   foreach(string part in parts){
    int w=Math.Min(limit,(int)Math.Ceiling(g.MeasureString(part,font).Width));
    if(left>0&&left+w>limit){line++;left=0;}
    cells.Add(new Rectangle(x+pad+left,y+line*row,w,row));
    width=Math.Max(width,left+w);left+=w+gap;
   }
   var box=new Rectangle(x,y,width+2*pad,(line+1)*row);
   // Reserve a gap above the actual topmost overlapping tile, including compact maps.
   if(tags!=null){
    int space=(int)Math.Ceiling(6*scale);
    int previous;
    do{
     previous=box.Y;
     foreach(var tag in tags){
      if(tag.Right>box.Left&&tag.Left<box.Right&&tag.Bottom+space>box.Top&&tag.Top-space<box.Bottom)
       box.Y=Math.Max(r.Top,tag.Top-space-box.Height);
     }
    }while(box.Y<previous&&box.Y>r.Top);
   }
   int lift=y-box.Y;
   RouteMark.Frame(g,box,accent,scale,s,background);
   for(int i=0;i<parts.Length;i++){
    var cell=cells[i];cell.Y-=lift;var label=parts[i];int cy=cell.Y+row/2;
    if(cell.X>x+pad){
     int div=cell.X-gap/2;
     g.DrawLine(edge,div,cell.Y+row/4,div,cell.Bottom-row/4);
    }
    HintText(g,cell,label,font,i==0?accent:s.C("text"),scale,fmt,s,shortage);
   }
  }
 }
 public static void Paint(Graphics g,Rectangle r,Route path,List<Rectangle> tags=null){
  if(String.IsNullOrEmpty(path.Hint))return;
  var mapArea=path.MapArea.IsEmpty?r:path.MapArea;
  float scale=Math.Max(.72f,Math.Min(1.45f,mapArea.Width/1920f));
  using(var font=new Font("맑은 고딕",Palette.N05.I("font")*scale,Palette.N05.Weight,GraphicsUnit.Pixel)){
   g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
   g.SmoothingMode=SmoothingMode.AntiAlias;
   using(var hintFont=new Font("맑은 고딕",Palette.N03.I("font")*scale,Palette.N03.Weight,GraphicsUnit.Pixel))PaintHint(g,mapArea,path,hintFont,scale,tags);
   if(!path.HasPick)return;
   var occupied=path.WarnDisconnected?new List<Rectangle>():null;
   foreach(int number in path.FirstNumbers.Concat(path.SecondNumbers)){
    if(number<1||number>path.Arrows.Count)continue;
    bool primary=number==path.Number,alt=path.SecondNumbers.Contains(number);
    Color accent=RouteMark.Accent(primary,alt);
    var p=path.Arrows[number-1];int ax=r.X+p.X*r.Width/2560,ay=r.Y+p.Y*r.Height/1440;
    // Keep the game's arrow, number and cursor unobstructed.
    var box=RouteMark.Choice(g,r,new Point(ax,ay),font,accent,scale,primary,alt);
    if(occupied!=null)occupied.Add(box);
   }
   if(occupied!=null){
    foreach(var p in path.Arrows)
     occupied.Add(new Rectangle(r.X+(p.X-24)*r.Width/2560,r.Y+(p.Y-30)*r.Height/1440,
       74*r.Width/2560,106*r.Height/1440));
    RouteNotice.DrawWarning(g,RouteNotice.Fit(r,Palette.N10,occupied));
   }
  }
 }
}
class Glass:Form{
 public Route PathMap;
 [DllImport("user32.dll",SetLastError=true)]
 static extern bool SetWindowDisplayAffinity(IntPtr window,uint affinity);
 public bool Excluded {get;private set;}
 bool allowCapture;
 internal bool AllowCapture{
  get{return allowCapture;}
  set{
   if(IsHandleCreated&&!SetWindowDisplayAffinity(Handle,value?0u:0x11u))
    throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
   allowCapture=value;Excluded=IsHandleCreated&&!value;
  }
 }
 protected override void OnHandleCreated(EventArgs e){
  base.OnHandleCreated(e);
  Excluded=!allowCapture&&SetWindowDisplayAffinity(Handle,0x11);
 }
 internal static bool SameDrawing(Route a,Route b){
  if(a==null||b==null||a.MapArea!=b.MapArea||a.Mini!=b.Mini||a.Global!=b.Global||a.VisibleOnly!=b.VisibleOnly||a.Hint!=b.Hint||
     a.Number!=b.Number||a.StepBase!=b.StepBase||a.Best.Count!=b.Best.Count||
     !a.Arrows.SequenceEqual(b.Arrows)||!a.FirstNumbers.SequenceEqual(b.FirstNumbers)||!a.SecondNumbers.SequenceEqual(b.SecondNumbers)||
     !a.Top.Select(n=>new{n.Y,n.Kind,n.Sortie,n.Shop}).SequenceEqual(b.Top.Select(n=>new{n.Y,n.Kind,n.Sortie,n.Shop}))||
     !a.Second.Select(n=>new{n.Y,n.Kind,n.Sortie,n.Shop}).SequenceEqual(b.Second.Select(n=>new{n.Y,n.Kind,n.Sortie,n.Shop})))return false;
  for(int k=0;k<a.Best.Count;k++){
   var p=a.Best[k];var q=b.Best[k];
   if(p.Kind!=q.Kind||p.Shop!=q.Shop||p.Sortie!=q.Sortie||Math.Abs(p.X-q.X)>1.1f/2560||Math.Abs(p.Y-q.Y)>1.1f/1440)return false;
  }
  return true;
 }
 public Glass(){
  FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;TopMost=true;StartPosition=FormStartPosition.Manual;
  AutoScaleMode=AutoScaleMode.None;
 }
 protected override bool ShowWithoutActivation{get{return true;}}
 protected override CreateParams CreateParams{get{var p=base.CreateParams;p.ExStyle|=0x080800A0;return p;}}
 protected override void WndProc(ref Message msg){
  if(msg.Msg==0x84){msg.Result=new IntPtr(-1);return;}base.WndProc(ref msg);
 }
 // A color key cannot represent translucent backgrounds. Blend the whole route once per change.
 protected readonly BitmapSlot canvas=new BitmapSlot();
 protected override void OnHandleDestroyed(EventArgs e){canvas.Clear();base.OnHandleDestroyed(e);}
 protected override void OnVisibleChanged(EventArgs e){if(!Visible)canvas.Clear();base.OnVisibleChanged(e);}
 internal void PaintRoute(Bitmap image){
  var size=image.Size;
  using(var g=Graphics.FromImage(image)){
    g.Clear(Color.Transparent);
    var area=new Rectangle(Point.Empty,size);
    g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
    var tags=String.IsNullOrEmpty(PathMap.Hint)?null:new List<Rectangle>();
    PathMap.Draw(g,PathMap.MapArea.IsEmpty?area:PathMap.MapArea,null,true,tags);
    Badge.Paint(g,area,PathMap,tags);
   }
 }
 internal Bitmap RenderRoute(Size size){
  var image=new Bitmap(size.Width,size.Height,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
  try{
   PaintRoute(image);
   return image;
  }catch{image.Dispose();throw;}
 }
 public void Place(Rectangle r,Route path){
  if(r.IsEmpty||r!=TargetWindow.Active()|| path==null){Hide();return;}
  if(Visible&&Bounds==r&&SameDrawing(PathMap,path))return;
  PathMap=path;
  if(Bounds!=r)Bounds=r;
  if(!TaskPanel.PresentCanvas(this,canvas,PaintRoute)){Hide();return;}
  if(!Visible)Show();
 }
}
class Board:Control{
 public float PreviewScale=1;
 public Bitmap Frame;public TaskPanel Preview;public Route Map;public Node Pick;
 public Rectangle Fit {
  get{
   if(Frame==null&&Map!=null&&Map.Nodes.Count>15)return new Rectangle(0,0,Math.Max(1,Width),Math.Max(1,Height));
   float aspect=Frame==null?16f/9:(float)Frame.Width/Frame.Height;
   int w=Math.Max(1,Math.Min(Width,(int)(Height*aspect))),h=Math.Max(1,(int)(w/aspect));return new Rectangle((Width-w)/2,(Height-h)/2,w,h);
  }
 }
 public Board(){DoubleBuffered=true;BackColor=Palette.B07.C("bg");ResizeRedraw=true;Dock=DockStyle.Fill;}
 public void Replace(Bitmap img){if(Frame!=null)Frame.Dispose();Frame=img;Preview=null;Invalidate();}
 protected override void Dispose(bool b){if(b&&Frame!=null)Frame.Dispose();base.Dispose(b);}
 protected override void OnPaint(PaintEventArgs e){
  bool empty=Frame==null&&(Map==null||Map.Nodes.Count==0);
  if(!Enabled)e.Graphics.Clear(Palette.B07.C("disabled"));
  if(empty){
   TextRenderer.DrawText(e.Graphics,Map==null?Assets.T("Window831"):Assets.T("Window832"),Font,ClientRectangle,
    Enabled?Palette.B07.C("text"):Palette.B07.C("muted"),TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
   return;
  }
  if(Enabled){DrawContent(e.Graphics);return;}
  if(Width<1||Height<1)return;
  // Desaturate the rendered preview only. Keep the original frame and route untouched.
  using(var image=new Bitmap(Width,Height))
  using(var attributes=new ImageAttributes()){
   using(var g=Graphics.FromImage(image)){g.Clear(BackColor);DrawContent(g);}
   attributes.SetColorMatrix(new ColorMatrix(new[]{
    new[]{.06f,.06f,.06f,0,0},new[]{.12f,.12f,.12f,0,0},new[]{.02f,.02f,.02f,0,0},
    new[]{0f,0,0,1,0},new[]{.78f,.78f,.78f,0,1}
   }));
   e.Graphics.DrawImage(image,ClientRectangle,0,0,Width,Height,GraphicsUnit.Pixel,attributes);
  }
 }
 void DrawContent(Graphics g){
  var r=Fit;if(Frame!=null)g.DrawImage(Frame,r);
  if(Map!=null){
   var state=g.Save();
   try{
    g.TranslateTransform(r.X,r.Y);
    g.ScaleTransform(PreviewScale,PreviewScale);
    Map.Draw(g,new Rectangle(0,0,Math.Max(1,(int)Math.Round(r.Width/PreviewScale)),Math.Max(1,(int)Math.Round(r.Height/PreviewScale))),Pick,false);
   }finally{g.Restore(state);}
  }
  else if(Frame!=null&&Preview!=null&&r.Width>=300){
   var s=Preview.LayoutFor(r.Size);if(!s.IsEmpty)Preview.Draw(g,Preview.BoundsFor(r,s),false);
  }
 }
}

// A separate, non-activating list. Only the save button invokes CommitSelected.
// One click-through plate per recognized acquisition, anchored to the current number tab.
sealed class AcquisitionPanel:TaskPanel {
 protected override CreateParams CreateParams{get{var p=base.CreateParams;p.ExStyle|=0x80020;return p;}}
 internal string Item;
 internal Point CardAnchor;
 internal int Level;
 int WidthForText;
 public override Size LayoutFor(Size size){
  if(String.IsNullOrEmpty(Item))return Size.Empty;
  var s=Palette.A08;
  float scale=Math.Max(.5f,size.Height/1440f);
  unit=(int)Math.Round(s.I("height")*scale);
  using(var f=PlateFont()){
   WidthForText=TextRenderer.MeasureText(Assets.T("Window833"),f).Width;
   int w=WidthForText+TextRenderer.MeasureText(Item+Assets.T("Window834"),f).Width+(int)Math.Round(2*s.I("pad")*scale);
   return new Size(Math.Min(w,size.Width*24/100),unit);
  }
 }
 Font PlateFont(){return new Font("맑은 고딕",unit*.43f*Palette.A08.K("font"),Palette.A08.Weight,GraphicsUnit.Pixel);}
 internal override Rectangle BoundsFor(Rectangle game,Size size){
  int x=game.Left+CardAnchor.X-size.Width/2;
  int y=game.Top+CardAnchor.Y-Palette.A08.I("gap")*game.Height/1440-size.Height-Level*(size.Height+4);
  return new Rectangle(Math.Max(game.Left,Math.Min(x,game.Right-size.Width)),Math.Max(game.Top,y),size.Width,size.Height);
 }
 public void Display(Rectangle game,Point anchor,string item,int level){
  if(Visible&&Game==game&&anchor==CardAnchor&&item==Item&&level==Level)return;
  CardAnchor=anchor;Item=item;Level=level;Place(game);
 }
 public override void Draw(Graphics g,Rectangle r,bool interactive){
  var s=Palette.A08;Plate(g,r,s);
  int pad=(int)Math.Round(s.I("pad")*unit/(double)s.I("height"));
  using(var f=PlateFont()){
   int label=Math.Min(r.Width/2,WidthForText);
   LabelAt(g,Assets.T("Window835"),f,new Rectangle(r.Left+pad,r.Top,label,r.Height),s.C("edge"),true);
   LabelAt(g,Item+Assets.T("Window834"),f,new Rectangle(r.Left+pad+label,r.Top,r.Width-label-2*pad,r.Height),s.C("text"),true);
  }
 }
}
sealed class RewardPanel:TaskPanel {
 // A layered transparent window passes clicks to the game even across processes.

 protected override CreateParams CreateParams{get{var p=base.CreateParams;p.ExStyle|=0x80020;return p;}}
 public List<RewardHint> Hints=new List<RewardHint>();
 // Leave the story text unobscured when the top notices are already tall.
 internal static int PositionFor(Rectangle game,List<RewardHint> list,int below,int height){
  int top=below>0?below:TopInset;
  return list.Any(h=>h.Group!="")&&top+height<=game.Height*3/16?top:game.Height*70/100-height;
 }
 public override Size LayoutFor(Size size){
  if(Hints.Count==0)return Size.Empty;
  unit=Palette.A06.Scale(Math.Max(25,Math.Min(54,size.Height/31)));
  return new Size(Math.Min(size.Width-12,Math.Max(710,size.Width*64/100)),unit*Math.Min(RewardHint.MaxLines,Hints.Count));
 }
 public void Display(Rectangle game,List<RewardHint> list,int below){
  if(list.Count==0){if(Visible)Hide();return;}
  int height=unit*Math.Min(RewardHint.MaxLines,list.Count);
  if(Visible&&game==Game&&Offset==PositionFor(game,list,below,height)&&list.Select(h=>h.Caption).SequenceEqual(Hints.Select(h=>h.Caption)))return;
  Hints=list;
  Offset=PositionFor(game,list,below,LayoutFor(game.Size).Height);
  Place(game);
 }
 public override void Draw(Graphics g,Rectangle r,bool interactive){
  buttons.Clear();
  using(var f=new Font("맑은 고딕",unit*.47f*Palette.A06.K("font"),Palette.A06.Weight,GraphicsUnit.Pixel))
  using(var brush=new SolidBrush(BackColor)){
   g.Clear(Palette.A06.Fill(Palette.A06.C("bg"),Offset<Game.Height/2?"transparency":"lower"));
   int y=r.Y;
   foreach(var h in Hints.Take(RewardHint.MaxLines)){
    brush.Color=Palette.A06.C("text");
    g.FillRectangle(brush,r.Left,y,Palette.A06.I("stripe"),unit);
    LabelAt(g,h.Caption,f,new Rectangle(r.Left+unit/3,y,r.Width-unit/2,unit),brush.Color,false);
    y+=unit;
   }
  }
 }
}
sealed class CompletionPanel:KeyboardTaskPanel {
 public sealed class Entry{
  public string Name,Key,Id,Detail,Bundle;
  public bool Chosen,Unknown,Warning;
 }
 public bool NeedsRefresh;
 public readonly List<Entry> Pending=new List<Entry>();
 public Action CommitSelected;
 public bool ContainsTitle(string key){return Pending.Any(e=>e.Key==key);}
 public void Add(string name,string[] match,string warning,string link=""){
  string key=Recognizer.TitleKey(name);
  if(ContainsTitle(key))return;
  bool unknown=match==null&&warning=="";
  var item=new Entry{Name=name,Key=key,Warning=warning!="",Unknown=unknown,Chosen=!unknown&&warning=="",
   Id=match==null?"":Goal.Id(match),Detail=warning!=""?warning:unknown?Assets.T("Window836"):
    String.Join(" / ",new[]{match[6],match[1],match[2]}.Where(v=>v!="")),Bundle=String.IsNullOrEmpty(link)?"":Assets.T("Window837")+link+"]"};
  ClearKeyFocus();buttons.Clear();Pending.Add(item);NeedsRefresh=true;pressed=null;page=(Pending.Count-1)/per;Invalidate();
 }
 public void ResetPending(){
  ClearKeyFocus();Pending.Clear();ResetView();Hide();
 }
 public void RemoveSaved(){
  ClearKeyFocus();Pending.RemoveAll(e=>e.Chosen&&!e.Warning);ResetView();
  if(Pending.Count==0)Hide();
 }
 public override void Act(string id){
  if(id=="next"){page++;return;}
  if(id=="skip"){ResetPending();return;}
  if(id=="save"){
   if(Pending.Any(e=>e.Chosen&&!e.Warning)&&CommitSelected!=null)CommitSelected();
   return;
  }
  if(!id.StartsWith("+"))return;
  var row=Pending.FirstOrDefault(e=>e.Key==id.Substring(1));
  if(row==null)return;
  if(row.Warning)Pending.Remove(row);else row.Chosen=!row.Chosen;
  Notice="";if(Pending.Count==0)ResetPending();
 }
 public override Size LayoutFor(Size size){
  if(Pending.Count==0)return Size.Empty;
  unit=Palette.A05.Scale(Math.Max(24,Math.Min(52,size.Height/31)));per=size.Height<620?2:3;
  return new Size(Math.Min(size.Width-12,Math.Max(760,(int)(size.Width*.64))),unit*(1+Math.Min(per,Pending.Count))+4);
 }
 protected override void DrawContents(Graphics g,Rectangle r,bool interactive){
  buttons.Clear();if(Pending.Count==0)return;
  int pages=(Pending.Count+per-1)/per;page%=pages;
  int n=Pending.Count(e=>e.Chosen&&!e.Warning),pad=unit*2/3;
  var s=Palette.A05;var mint=s.C("accent");var gold=s.C("warn");
  bool missing=Pending.Any(e=>e.Unknown),warn=missing||Pending.Any(e=>e.Warning);
  bool onlyWarnings=Pending.All(e=>e.Warning);
  bool recordCheck=Notice==""&&!missing&&warn;
  var header=recordCheck?Palette.A14:s;
  using(var font=new Font("맑은 고딕",unit*.46f*s.K("font"),s.Weight,GraphicsUnit.Pixel))
  using(var bg=new SolidBrush(s.Fill(header.C("header")))){
   g.FillRectangle(bg,r.X,r.Y,r.Width,unit);
   int right=TaskActions(g,r,font,interactive,pages,n>0?"save":"",onlyWarnings?null:Assets.T("Guide472")+n,
    onlyWarnings?Assets.T("Window809"):Assets.T("Window838"),onlyWarnings?gold:Palette.A02.C("on"),s.C("button"),onlyWarnings);
   string title=Notice!=""?Notice:missing?Assets.T("Window839"):recordCheck?Assets.T("Window840"):Assets.T("Window841")+Pending.Count+Assets.T("Guide323");
   LabelAt(g,title,font,new Rectangle(r.X+pad,r.Y,Math.Max(1,right-r.X-pad),unit),warn||Notice!=""?gold:mint,false);
   int y=r.Y+unit;
   var rows=Pending.Skip(page*per).Take(per).ToList();
   bool grouped=rows.Any(e=>!e.Warning&&!e.Unknown&&!String.IsNullOrEmpty(e.Bundle));
   foreach(var e in rows){
    var box=new Rectangle(r.X+3,y,r.Width-6,unit);
    if(interactive)buttons[box]="+"+e.Key;
    bg.Color=s.Fill(s.C(e.Warning?"alert":e.Chosen?"selected":"bg"));
    g.FillRectangle(bg,r.X,y,r.Width,y+unit==r.Bottom-4?unit+4:unit);
    Rule(g,r.Left+2,y,r.Right-3,y);
    int side=(int)Math.Round(font.Size*1.12f),left=box.Left+pad;
    var icon=new Rectangle(left,y+(unit-side)/2,side,side);
    var state=g.Save();g.SmoothingMode=SmoothingMode.AntiAlias;
    if(e.Warning){
     using(var pen=new Pen(gold,Math.Max(1f,unit/22f))){
      pen.LineJoin=LineJoin.Round;
      int cx=icon.Left+side/2;
      g.DrawPolygon(pen,new[]{new Point(cx,icon.Top),new Point(icon.Right,icon.Bottom),new Point(icon.Left,icon.Bottom)});
      g.DrawLine(pen,cx,icon.Top+side*.37f,cx,icon.Top+side*.65f);
      g.DrawLine(pen,cx,icon.Top+side*.76f,cx,icon.Top+side*.86f);
     }
    }else PriorityPanel.CheckMark(g,icon,e.Chosen?mint:s.C("text"),false,e.Chosen);
    g.Restore(state);
    int start=box.Left+unit*4;
    LabelAt(g,e.Warning?Assets.T("Window809"):e.Unknown?Assets.T("Window842"):Assets.T("Choices092"),font,new Rectangle(icon.Right,y,start-icon.Right,unit),e.Warning?gold:mint,true);
    int available=box.Right-start;
    int middle=start+available*(grouped?31:40)/100;
    int last=start+available*66/100;
    Action<int,int,string,Color> field=(x,end,value,color)=>{
     Rule(g,x,y+unit/5,x,y+unit*4/5);
     LabelAt(g,value??"",font,new Rectangle(x+unit/3,y,Math.Max(1,end-x-unit*2/3),unit),color,false);
    };
    field(start,middle,e.Name,s.C("text"));
    bool showGroup=grouped&&!e.Unknown&&!e.Warning;
    if(showGroup)field(middle,last,e.Bundle,Palette.A01.C("subdued"));
    field(showGroup?last:middle,box.Right,e.Detail,e.Warning?gold:s.C("text"));
    y+=unit;
   }
   FrameTask(g,r,warn?gold:Palette.A01.C("edge"));
  }
 }
}

// Only used in the personal edition when screen overlays may be recorded.
// A capture item for one HWND never includes our separate top-level overlay windows.
sealed class GameWindowReader:IDisposable{
 [ComImport,Guid("3628E81B-3CAC-4C60-B7F4-23CE0E0C3356"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface IItemFactory{IntPtr CreateForWindow(IntPtr hwnd,ref Guid iid);}
 [DllImport("d3d11.dll",ExactSpelling=true)]
 static extern int D3D11CreateDevice(IntPtr adapter,int driver,IntPtr software,int flags,IntPtr levels,int count,int sdk,out IntPtr device,IntPtr level,IntPtr context);
 [DllImport("d3d11.dll",ExactSpelling=true)]
 static extern int CreateDirect3D11DeviceFromDXGIDevice(IntPtr dxgi,out IntPtr obj);
 [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr hwnd,int key,out RECT rect,int size);
 [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hwnd,out RECT rect);
 [StructLayout(LayoutKind.Sequential)]struct RECT{public int l,t,r,b;}
 static IDirect3DDevice Device(){
  IntPtr d=IntPtr.Zero,dx=IntPtr.Zero,win=IntPtr.Zero;
  try{
   int hr=D3D11CreateDevice(IntPtr.Zero,1,IntPtr.Zero,32,IntPtr.Zero,0,7,out d,IntPtr.Zero,IntPtr.Zero);
   if(hr<0)Marshal.ThrowExceptionForHR(D3D11CreateDevice(IntPtr.Zero,5,IntPtr.Zero,32,IntPtr.Zero,0,7,out d,IntPtr.Zero,IntPtr.Zero));
   Guid iid=new Guid("54ec77fa-1377-44e6-8c32-88fd5f44c84c");
   Marshal.ThrowExceptionForHR(Marshal.QueryInterface(d,ref iid,out dx));
   Marshal.ThrowExceptionForHR(CreateDirect3D11DeviceFromDXGIDevice(dx,out win));
   return (IDirect3DDevice)Marshal.GetObjectForIUnknown(win);
  }finally{if(win!=IntPtr.Zero)Marshal.Release(win);if(dx!=IntPtr.Zero)Marshal.Release(dx);if(d!=IntPtr.Zero)Marshal.Release(d);}
 }
 IDirect3DDevice device;
 GraphicsCaptureItem item;
 Direct3D11CaptureFramePool pool;
 GraphicsCaptureSession session;
 Windows.Storage.Streams.Buffer pixels;
 [ComImport,Guid("905a0fef-bc53-11df-8c49-001e4fc686da"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface IBufferBytes{IntPtr Buffer();}
 [DllImport("kernel32.dll",EntryPoint="RtlMoveMemory")]static extern void Copy(IntPtr dest,IntPtr src,int count);
 readonly IntPtr handle;
 readonly Size clientSize;
 int width,height;
 const DirectXPixelFormat Format=DirectXPixelFormat.B8G8R8A8UIntNormalized;
 public GameWindowReader(IntPtr hwnd,Size client){
  if(hwnd==IntPtr.Zero||!GraphicsCaptureSession.IsSupported())throw new NotSupportedException(Assets.T("Window843"));
  handle=hwnd;clientSize=client;
  try{
   var factory=(IItemFactory)System.Runtime.InteropServices.WindowsRuntime.WindowsRuntimeMarshal.GetActivationFactory(typeof(GraphicsCaptureItem));
   var iid=new Guid("79C3F95B-31F7-4EC2-A464-632EF5D30760");
   var ptr=factory.CreateForWindow(hwnd,ref iid);
   try{item=(GraphicsCaptureItem)Marshal.GetObjectForIUnknown(ptr);}finally{if(ptr!=IntPtr.Zero)Marshal.Release(ptr);}
   device=Device();
   var size=item.Size;width=size.Width;height=size.Height;
   pool=Direct3D11CaptureFramePool.CreateFreeThreaded(device,Format,2,size);
   session=pool.CreateCaptureSession(item);
   try{session.IsCursorCaptureEnabled=false;}catch(Exception){}
   session.StartCapture();
  }catch{Dispose();throw;}
 }
 internal bool Matches(IntPtr hwnd,Size size){return hwnd==handle&&size==clientSize;}
 bool Fit(RECT bounds,Rectangle client,out Point offset){
  offset=new Point(client.X-bounds.l,client.Y-bounds.t);
  return bounds.r-bounds.l==width&&bounds.b-bounds.t==height&&offset.X>=0&&offset.Y>=0&&offset.X+client.Width<=width&&offset.Y+client.Height<=height;
 }
 // Read only the requested BGRA rectangle. One full and one strip texture
 // belong to this capture device; the mapped pointer never escapes Read().
 sealed class Readback:IDisposable {
  [ComImport,Guid("A9B3D012-3DF2-4EE3-B8D1-8695F457D3C1"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
  interface ISurfaceAccess{[PreserveSig]int GetInterface(ref Guid iid,out IntPtr result);}
  [StructLayout(LayoutKind.Sequential)]struct Desc {
   public uint Width,Height,Mips,ArraySize,Format,Samples,Quality,Usage,Bind,Cpu,Misc;
  }
  [StructLayout(LayoutKind.Sequential)]struct Box {public uint Left,Top,Front,Right,Bottom,Back;}
  [StructLayout(LayoutKind.Sequential)]struct Mapped {public IntPtr Data;public uint Pitch,Depth;}
  // d3d11.h IUnknown vtables, Windows x64. Resolve once per reader.
  delegate void GetObject(IntPtr self,out IntPtr result);
  delegate void Describe(IntPtr self,out Desc desc);
  delegate int Create(IntPtr self,ref Desc desc,IntPtr init,out IntPtr result);
  delegate void Region(IntPtr self,IntPtr dest,uint sub,uint x,uint y,uint z,IntPtr src,uint srcSub,ref Box box);
  delegate int Map(IntPtr self,IntPtr texture,uint sub,uint mode,uint flags,out Mapped mapped);
  delegate void Unmap(IntPtr self,IntPtr texture,uint sub);
  delegate void Flush(IntPtr self);
  static T Method<T>(IntPtr obj,int index) where T:class{
   return (T)(object)Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(Marshal.ReadIntPtr(obj),index*IntPtr.Size),typeof(T));
  }
  static void Release(ref IntPtr ptr){if(ptr!=IntPtr.Zero){Marshal.Release(ptr);ptr=IntPtr.Zero;}}
  IntPtr device,context,full,strip;
  Size fullSize,stripSize;
  Create create;Describe describe;Region copyRegion;Map map;Unmap unmap;Flush flush;
  void Init(IntPtr texture){
   Method<GetObject>(texture,3)(texture,out device); // ID3D11DeviceChild::GetDevice
   Method<GetObject>(device,40)(device,out context); // GetImmediateContext
   describe=Method<Describe>(texture,10);
   create=Method<Create>(device,5);
   copyRegion=Method<Region>(context,46);
   map=Method<Map>(context,14);unmap=Method<Unmap>(context,15);
   flush=Method<Flush>(context,111);
  }
  IntPtr Texture(Size size,ref IntPtr texture,ref Size prior){
   if(texture!=IntPtr.Zero&&prior==size)return texture;
   Release(ref texture);
   var desc=new Desc{Width=(uint)size.Width,Height=(uint)size.Height,Mips=1,ArraySize=1,
    Format=(uint)Format,Samples=1,Usage=3,Cpu=0x20000}; // STAGING, CPU_READ
   Marshal.ThrowExceptionForHR(create(device,ref desc,IntPtr.Zero,out texture));
   prior=size;return texture;
  }
  internal Bitmap Read(IDirect3DSurface surface,Rectangle area,BitmapSlot cache,bool probe){
   var iid=new Guid("6f15aaf2-d208-4e89-9ab4-489535d34f9c");
   IntPtr source=IntPtr.Zero;
   try{
    Marshal.ThrowExceptionForHR(((ISurfaceAccess)(object)surface).GetInterface(ref iid,out source));
    if(context==IntPtr.Zero)Init(source);
    Desc info;describe(source,out info);
    if(info.Format!=(uint)Format||info.Samples!=1||area.Left<0||area.Top<0||area.Width<=0||
       area.Height<=0||area.Right>info.Width||area.Bottom>info.Height)throw new NotSupportedException();
    IntPtr dest=probe?Texture(area.Size,ref strip,ref stripSize):Texture(area.Size,ref full,ref fullSize);
    var box=new Box{Left=(uint)area.Left,Top=(uint)area.Top,Right=(uint)area.Right,Bottom=(uint)area.Bottom,Back=1};
    copyRegion(context,dest,0,0,0,0,source,0,ref box);
    Mapped data;
    long started=Stopwatch.GetTimestamp();bool submitted=false;
    while(true){
     int hr=map(context,dest,0,1,0x100000,out data); // READ, DO_NOT_WAIT
     if(hr!=unchecked((int)0x887A000A)){Marshal.ThrowExceptionForHR(hr);break;}
     if(!submitted){flush(context);submitted=true;continue;}
     if(Stopwatch.GetTimestamp()-started>Stopwatch.Frequency*650/1000)throw new TimeoutException(Assets.T("Window845"));
     System.Threading.Thread.Sleep(1);
    }
    try{
     if(data.Data==IntPtr.Zero||data.Pitch<area.Width*4)throw new InvalidOperationException();
     return CopyRows(data.Data,checked((int)data.Pitch),area.Size,cache);
    }finally{unmap(context,dest,0);}
   }finally{Release(ref source);}
  }
  public void Dispose(){Release(ref full);Release(ref strip);Release(ref context);Release(ref device);}
 }
 Readback readback=new Readback();
 static Bitmap CopyRows(IntPtr src,int stride,Size output,BitmapSlot cache){
  var image=cache==null?new Bitmap(output.Width,output.Height,PixelFormat.Format32bppRgb):cache.Take(output,PixelFormat.Format32bppRgb);
  try{
   var data=image.LockBits(new Rectangle(Point.Empty,output),ImageLockMode.WriteOnly,PixelFormat.Format32bppRgb);
   try{
    int row=checked(output.Width*4);
    if(stride==data.Stride&&row==stride)Copy(data.Scan0,src,checked(row*output.Height));
    else for(int y=0;y<output.Height;y++)Copy(IntPtr.Add(data.Scan0,data.Stride*y),IntPtr.Add(src,stride*y),row);
   }finally{image.UnlockBits(data);}
   return image;
  }catch{image.Dispose();throw;}
 }
 internal Bitmap Read(Rectangle client,BitmapSlot cache=null,int top=0){
  var frame=pool.TryGetNextFrame();
  if(frame==null)return null;
  try{
   var newer=pool.TryGetNextFrame();
   if(newer!=null){frame.Dispose();frame=newer;}
   var size=frame.ContentSize;
   if(size.Width!=width||size.Height!=height){
    if(size.Width<=0||size.Height<=0)return null;
    frame.Dispose();frame=null;
    pool.Recreate(device,Format,2,size);width=size.Width;height=size.Height;return null;
   }
   var offset=Point.Empty;
   if(width!=client.Width||height!=client.Height){
    RECT bounds;
    if((DwmGetWindowAttribute(handle,9,out bounds,16)!=0||!Fit(bounds,client,out offset))&&(!GetWindowRect(handle,out bounds)||!Fit(bounds,client,out offset)))
     throw new InvalidOperationException(Assets.T("Window844"));
   }
   using(var surface=frame.Surface){
    var area=new Rectangle(offset.X,offset.Y+top,client.Width,client.Height-top);
    if(readback!=null){
     try{return readback.Read(surface,area,cache,top!=0);}
     catch(TimeoutException){throw;}
     catch(Exception ex){
      // An unsupported surface must stay on the isolated WGC path.
      if(!(ex is COMException||ex is InvalidCastException||ex is NotSupportedException||
           ex is ArgumentException||ex is InvalidOperationException||ex is MarshalDirectiveException))throw;
      readback.Dispose();readback=null;
     }
    }
    var op=SoftwareBitmap.CreateCopyFromSurfaceAsync(surface,BitmapAlphaMode.Ignore);
    var watch=System.Diagnostics.Stopwatch.StartNew();
    while(op.Status==Windows.Foundation.AsyncStatus.Started){
     if(watch.ElapsedMilliseconds>650){op.Cancel();throw new TimeoutException(Assets.T("Window845"));}
     System.Threading.Thread.Sleep(1);
    }
    using(var sw=op.GetResults()){
     int n=checked(sw.PixelWidth*sw.PixelHeight*4);
     if(sw.PixelWidth<width||sw.PixelHeight<height||sw.BitmapPixelFormat!=BitmapPixelFormat.Bgra8)
      throw new InvalidOperationException(Assets.T("Window846"));
     if(pixels==null||pixels.Capacity!=n)pixels=new Windows.Storage.Streams.Buffer((uint)n);
     sw.CopyToBuffer(pixels);
     IntPtr src=((IBufferBytes)(object)pixels).Buffer();
     int stride=sw.PixelWidth*4,first=area.Top*stride+area.Left*4;
     return CopyRows(IntPtr.Add(src,first),stride,area.Size,cache);
    }
   }
  }finally{if(frame!=null)frame.Dispose();}
 }
 public void Dispose(){
  if(session!=null){session.Dispose();session=null;}
  if(pool!=null){pool.Dispose();pool=null;}
  if(readback!=null){readback.Dispose();readback=null;}
  if(device!=null){device.Dispose();device=null;}
  item=null;pixels=null;
 }
}

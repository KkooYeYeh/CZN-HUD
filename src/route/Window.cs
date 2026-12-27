using System;
using System.Text;
using System.Windows.Forms;
using System.Diagnostics;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
class TargetWindow {
 [StructLayout(LayoutKind.Sequential)]struct Rect {public int l,t,r,b;}
 [DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr w,out uint id);
 [DllImport("user32.dll")]static extern bool GetClientRect(IntPtr w,out Rect r);
 [DllImport("user32.dll")]static extern bool ClientToScreen(IntPtr w,ref Point p);
 [DllImport("user32.dll")]static extern bool IsIconic(IntPtr w);
 [DllImport("user32.dll")]internal static extern bool SetProcessDpiAwarenessContext(IntPtr c);
 public static bool Running(){
  bool has=false;
  foreach(var p in Process.GetProcessesByName("ssr-stove-shield"))using(p){has=true;}
  return has;
 }
 public static Rectangle Active(){
  IntPtr w=GetForegroundWindow();uint id;Rect r;Point pos=new Point();
  if(w==IntPtr.Zero||IsIconic(w)||GetWindowThreadProcessId(w,out id)==0)return Rectangle.Empty;
  bool ok=false;foreach(var p in Process.GetProcessesByName("ssr-stove-shield"))using(p){if(p.Id==id)ok=true;}
  if(!ok||!GetClientRect(w,out r)||!ClientToScreen(w,ref pos)||r.r<480||r.b<270||r.r>8000||r.b>5000)return Rectangle.Empty;
  var area=new Rectangle(pos.X,pos.Y,r.r,r.b);
  return SystemInformation.VirtualScreen.Contains(area)?area:Rectangle.Empty;
 }
 public static Bitmap Frame(Rectangle r){
  if(Active()!=r||r.IsEmpty)return null;
  var b=new Bitmap(r.Width,r.Height);
  try{
   using(var g=Graphics.FromImage(b))g.CopyFromScreen(r.Location,Point.Empty,r.Size);
   if(Active()==r)return b;
  }catch{b.Dispose();throw;}
  b.Dispose();return null;
 }
}
// The panel never activates the game or sends input. Only its own answers are clickable.
sealed class PriorityPanel:Form {
 public static readonly string[] Labels={"점수 기준","전투","미확인","엘리트 전투","기타","휴식","시즌 전용","상점","일반 전투"};
 public Func<int[],bool> Commit;
 readonly Dictionary<Rectangle,string> buttons=new Dictionary<Rectangle,string>();
 public int[] Draft=new int[4];
 int[] saved=new int[4];
 int slot;
 public bool Open;
 bool failed;
 Rectangle game;
 string pressed;
 public PriorityPanel(){
  FormBorderStyle=FormBorderStyle.None;StartPosition=FormStartPosition.Manual;
  ShowInTaskbar=false;TopMost=true;DoubleBuffered=true;AutoScaleMode=AutoScaleMode.None;
  BackColor=Color.FromArgb(13,28,45);
 }
 protected override bool ShowWithoutActivation{get{return true;}}
 protected override CreateParams CreateParams{get{var p=base.CreateParams;p.ExStyle|=0x08000080;return p;}}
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
  Act(id);Place(game,saved);
 }
 public void Act(string id){
  needsPaint=true;failed=false;
  if(id=="open"){Draft=(int[])saved.Clone();slot=0;Open=true;}
  else if(!Open)return;
  else if(id=="cancel"){Open=false;}
  else if(id=="elite")Draft[3]^=1;
  else if(id=="unknown")Draft[3]^=2;
  else if(id=="apply"){
   if(Commit==null||!Commit((int[])Draft.Clone())){failed=true;return;}
   saved=(int[])Draft.Clone();Open=false;
  }else if(id.StartsWith("s")){
   int index=Int32.Parse(id.Substring(1));
   if(index==0||Draft[index-1]>0)slot=index;
  }else if(id.StartsWith("v")){
   int value=Int32.Parse(id.Substring(1));
   if(value==0){for(int j=slot;j<3;j++)Draft[j]=0;return;}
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
  game=area;saved=(int[])ranks.Clone();
  int row=Math.Max(25,Math.Min(62,area.Height/23));
  int width=Math.Min((int)(area.Width*.81),row*(Open?30:saved[3]!=0?20:14));
  int height=row*(Open?3:1);
  var box=new Rectangle(area.Right-width-area.Width/50,area.Bottom-height-area.Height/80,width,height);
  if(Visible&&Bounds==box&&!changed&&pressed!=null)return;
  if(Bounds!=box){Bounds=box;changed=true;buttons.Clear();}
  if(!Visible){Show();changed=true;}
  if(changed||needsPaint){Invalidate();Update();needsPaint=false;}
 }
 bool needsPaint;
 protected override void OnPaint(PaintEventArgs e){Draw(e.Graphics,ClientRectangle);}
 public void Draw(Graphics g,Rectangle r){
  buttons.Clear();int row=r.Height/(Open?3:1);
  var accent=Color.FromArgb(86,241,198);
  using(var font=new Font("맑은 고딕",Math.Max(10,Math.Min(row*.42f,r.Width/(Open?68f:saved[3]!=0?48f:34f))),FontStyle.Bold,GraphicsUnit.Pixel))
  using(var bg=new SolidBrush(BackColor)){
   g.FillRectangle(bg,r);
   Action<Rectangle,string,string,bool> button=(box,id,label,on)=>{
    box.Inflate(-2,-2);
    bg.Color=on?accent:Color.FromArgb(32,59,80);g.FillRectangle(bg,box);
    var color=id==""?Color.FromArgb(142,159,172):on?BackColor:Color.White;
    TextRenderer.DrawText(g,label,font,box,color,TextFormatFlags.VerticalCenter|TextFormatFlags.HorizontalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
    if(id!="")buttons[box]=id;
   };
   if(!Open){
    string label=saved[0]==0?Labels[0]:String.Join(" › ",saved.Take(3).Where(v=>v>0).Select(v=>Labels[v]));
    if((saved[3]&1)!=0)label+="  ·  엘리트 3+";
    if((saved[3]&2)!=0)label+="  ·  미확인 3+";
    button(r,"open","우선순위   "+label+"  ▴",false);return;
   }
   int half=r.Width/2;
   bool elite=(Draft[3]&1)!=0,unknown=(Draft[3]&2)!=0;
   button(new Rectangle(0,0,half,row),"elite",(elite?"[켜짐]  ":"[꺼짐]  ")+"엘리트 전투 3회 이상",elite);
   button(new Rectangle(half,0,r.Width-half,row),"unknown",(unknown?"[켜짐]  ":"[꺼짐]  ")+"미확인 구역 3회 이상",unknown);
   int w=r.Width/5;
   for(int j=0;j<3;j++){
    bool enabled=j==0||Draft[j-1]>0;
    string label=Draft[j]==0&&j>0?"없음":Labels[Draft[j]];
    button(new Rectangle(j*w,row,w,row),enabled?"s"+j:"",(j+1)+"순위  "+label,slot==j);
   }
   button(new Rectangle(3*w,row,w,row),"cancel","취소",false);
   button(new Rectangle(4*w,row,r.Width-4*w,row),"apply",failed?"저장 실패 · 재시도":"적용·저장",true);
   int col=0;
   foreach(int j in new[]{0,1,8,3,2,7,5,6,4}){
    int left=r.Width*col/Labels.Length;col++;
    bool used=j>0&&Draft.Take(slot).Contains(j);
    button(new Rectangle(left,2*row,r.Width*col/Labels.Length-left,row),used?"":"v"+j,j==0&&slot>0?"없음":Labels[j],Draft[slot]==j);
   }
  }
 }
}
static class Badge {
 public static void Paint(Graphics g,Rectangle r,Route path){
  if(String.IsNullOrEmpty(path.Hint))return;
  float scale=Math.Max(.72f,Math.Min(1.45f,r.Width/1920f));
  using(var font=new Font("맑은 고딕",17*scale,FontStyle.Bold,GraphicsUnit.Pixel))
  using(var dark=new SolidBrush(Color.FromArgb(10,26,42)))
  using(var accent=new SolidBrush(path.Global?Color.FromArgb(74,246,199):Color.FromArgb(255,207,100)))
  using(var edge=new Pen(accent,3*scale)){
   int height=(int)(40*scale),w=(int)g.MeasureString(path.Hint,font).Width+34;
   int x=r.X+(int)(r.Width*.024),y=r.Y+(int)(r.Height*(path.Mini?.61:.146));
   g.FillRectangle(dark,x,y,w,height);g.FillRectangle(accent,x,y,5,height);
   g.DrawString(path.Hint,font,accent,x+15,y+7*scale);
   if(!path.HasPick)return;
   foreach(int number in path.FirstNumbers.Concat(path.SecondNumbers)){
   if(number<1||number>path.Arrows.Count)continue;
   bool primary=number==path.Number,alt=path.SecondNumbers.Contains(number);
   accent.Color=primary?Route.PickRed:alt?Color.FromArgb(255,195,87):Color.FromArgb(74,246,199);
   edge.Color=primary?Route.PickEdge:accent.Color;
   edge.Width=(primary?4:3)*scale;
   var p=path.Arrows[number-1];int ax=r.X+p.X*r.Width/2560,ay=r.Y+p.Y*r.Height/1440;
   float k=r.Width/2560f;
   g.DrawRectangle(edge,ax-48*k,ay-40*k,104*k,127*k);
   string txt=number+(primary?"번 추천":alt?"번 차선":"번 동점");int bw=(int)g.MeasureString(txt,font).Width+24;
   int left=ax-(int)(55*k)-bw;
   g.FillRectangle(accent,left,ay-height/2,bw,height);g.DrawString(txt,font,primary?Brushes.White:dark,left+12,ay-height/2+7*scale);
   }
  }
 }
}
class Glass:Form{
 public Route PathMap;
 [DllImport("user32.dll",SetLastError=true)]
 static extern bool SetWindowDisplayAffinity(IntPtr window,uint affinity);
 public bool Excluded {get;private set;}
 protected override void OnHandleCreated(EventArgs e){
  base.OnHandleCreated(e);
  // Exclude only this top-level guide layer so the game pixels underneath remain readable.
  Excluded=SetWindowDisplayAffinity(Handle,0x11);
 }
 internal static bool SameDrawing(Route a,Route b){
  if(a==null||b==null||a.Mini!=b.Mini||a.Global!=b.Global||a.Hint!=b.Hint||
     a.Number!=b.Number||a.StepBase!=b.StepBase||a.Best.Count!=b.Best.Count||
     !a.Arrows.SequenceEqual(b.Arrows)||!a.FirstNumbers.SequenceEqual(b.FirstNumbers)||!a.SecondNumbers.SequenceEqual(b.SecondNumbers)||
     !a.Top.Select(n=>n.Y).SequenceEqual(b.Top.Select(n=>n.Y))||!a.Second.Select(n=>n.Y).SequenceEqual(b.Second.Select(n=>n.Y)))return false;
  for(int k=0;k<a.Best.Count;k++){
   var p=a.Best[k];var q=b.Best[k];
   if(p.Kind!=q.Kind||p.Shop!=q.Shop||Math.Abs(p.X-q.X)>1.1f/2560||Math.Abs(p.Y-q.Y)>1.1f/1440)return false;
  }
  return true;
 }
 public Glass(){
  FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;TopMost=true;StartPosition=FormStartPosition.Manual;
  BackColor=Color.Fuchsia;TransparencyKey=BackColor;DoubleBuffered=true;AutoScaleMode=AutoScaleMode.None;
 }
 protected override bool ShowWithoutActivation{get{return true;}}
 protected override CreateParams CreateParams{get{var p=base.CreateParams;p.ExStyle|=0x080800A0;return p;}}
 protected override void WndProc(ref Message msg){
  if(msg.Msg==0x84){msg.Result=new IntPtr(-1);return;}base.WndProc(ref msg);
 }
 protected override void OnPaint(PaintEventArgs e){
  if(PathMap!=null){PathMap.Draw(e.Graphics,ClientRectangle,null,true);Badge.Paint(e.Graphics,ClientRectangle,PathMap);}

 }
 public void Place(Rectangle r,Route path){
  if(r.IsEmpty||r!=TargetWindow.Active()|| path==null){Hide();return;}
  if(Visible&&Bounds==r&&SameDrawing(PathMap,path))return;
  PathMap=path;
  if(Bounds!=r)Bounds=r;
  if(!Visible)Show();
  Invalidate();Update();
 }
}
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

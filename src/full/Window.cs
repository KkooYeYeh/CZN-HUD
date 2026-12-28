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
partial class TaskPanel:Form {
 public Visit Visit=new Visit();
 public List<Goal> Items=new List<Goal>();
 public HashSet<string> Selected=new HashSet<string>();
 public bool ShowText=true,ShowDone=true,Prompt=true;
 public Action<string[]> Answer;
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
  if(Visible)displayed.Start();else displayed.Stop();
 }
 public bool CanSkip{get{return !Visit.Closed&&Items.Any(a=>!a.Done)&&(Prompt||Sticky);}}
 public bool Related=true;
 public int Remaining,Common,Groups;
 public void SetTasks(string chaos,string area,List<string[]> rules){
  Chaos=chaos;
  Items=Goal.For(area,rules,chaos,Related);
  var pending=rules.Where(a=>Goal.Area(a)&&a[1]==Chaos&&a[0]=="0").ToList();
  Remaining=pending.Count;Common=pending.Count(r=>r[2]=="공통");Groups=pending.Count(r=>r[2]=="묶음");
 }
 public string Summary(){
  int left=Items.Count(x=>!x.Done);
  string local=left==0?"등록 과제 모두 완료":"이 구역 "+left+"개 남음";
  return local+"  ·  "+Chaos+" "+Remaining+"개 남음 (공통 "+Common+", 묶음 "+Groups+" 포함)";
 }
 public Rectangle Game;
 public int Offset;
 protected int page,per=3,unit=38;
 protected Dictionary<Rectangle,string> buttons=new Dictionary<Rectangle,string>();
 protected string pressed;
 public TaskPanel(){
  FormBorderStyle=FormBorderStyle.None;StartPosition=FormStartPosition.Manual;
  ShowInTaskbar=false;TopMost=true;DoubleBuffered=true;AutoScaleMode=AutoScaleMode.None;
  BackColor=Color.FromArgb(13,28,45);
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
  Act(id);Place(Game);
 }
 public virtual void Act(string id){
  if(id.StartsWith("menu:")){MenuAction(id.Substring(5));return;}
  if(id=="next")page++;
  else if(id=="ask"){Visit.OpenedManually=Visit.Ask=true;page=0;}
  else if(id=="skip"||id=="save"){
   if(id=="save"&&Selected.Count==0&&!HasPick)return;
   if(Answer!=null)Answer(id=="skip"?null:Selected.ToArray());
  }else if(id.StartsWith("+")&&Visit.Ask){
   string name=id.Substring(1);
   if(!Items.Any(a=>a.Name==name&&!a.Done))return;
   if(Reviewing){Decide(name,Selected.Contains(name)?0:2);return;}
   Visit.Touched.Add(name);Visit.Suggested.Remove(name);
   if(!Selected.Add(name)){Selected.Remove(name);Visit.Paths.Remove(name);}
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
 public bool Asking{get{return Prompt&&Visit.Ask&&!Visit.Closed&&Items.Any(a=>!a.Done);}}
 public List<Goal> Rows(){
  return Items.Where(a=>a.Done?ShowDone:Asking||ShowText).ToList();
 }
 public bool CanAsk{get{return !Visit.Closed&&Prompt&&Items.Any(a=>!a.Done);}}
 public virtual Size LayoutFor(Size size){
  var rows=Rows();
  if(Visit.Name==""||Visit.Closed||rows.Count==0)return Size.Empty;
  unit=Math.Max(24,Math.Min(52,size.Height/31));
  per=Math.Max(1,Math.Min(3,(int)(size.Height*.14/unit)-1));
  if(Reviewing)per=Math.Max(per,Math.Min(6,Targets.Length));
  int width=Math.Min(size.Width-12,Math.Max(760,(int)(size.Width*.64)));
  return new Size(width,unit*(1+Math.Min(per,rows.Count)+(WithMenu?1:0))+4);
 }
 // Keep a fixed five-pixel gap at the top of the game client.
 internal const int TopInset=5;
 internal Rectangle BoundsFor(Rectangle game,Size size){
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
 protected static Color PanelFill(Color color){return Color.FromArgb(179,color);}
 internal Bitmap RenderPanel(Size size){
  var image=new Bitmap(size.Width,size.Height,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
  try{
   using(var g=Graphics.FromImage(image)){
    g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
    Draw(g,new Rectangle(Point.Empty,size),true);
   }
   return image;
  }catch{image.Dispose();throw;}
 }
 internal bool PresentPanel(){
  return PresentLayer(this,RenderPanel);
 }
 internal static bool PresentLayer(Form form,Func<Size,Bitmap> render){
  Point location=form.Location,origin=Point.Empty;
  Size size=form.ClientSize;
  if(size.Width<1||size.Height<1)return false;
  using(var image=render(size)){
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
   using(var brush=new SolidBrush(Color.FromArgb(208,0,0,0))){
    if(!center){
     var shadow=r;shadow.Offset(1,1);
     g.DrawString(s,font,brush,shadow,format);
    }
    brush.Color=color;
    g.DrawString(s,font,brush,r,format);
   }
  }
 }
 public virtual void Draw(Graphics g,Rectangle r,bool interactive){
  buttons.Clear();var rows=Rows();int pages=Math.Max(1,(rows.Count+per-1)/per);page%=pages;
  bool all=AllDone;
  var green=Color.FromArgb(116,248,145);
  var mint=all?green:Color.FromArgb(93,240,200);var dark=Color.FromArgb(13,28,45);var gray=Color.FromArgb(218,233,246);
  int pad=unit/3;
  using(var normal=new Font("맑은 고딕",unit*.46f,GraphicsUnit.Pixel))
  using(var heavy=new Font("맑은 고딕",unit*.46f,FontStyle.Bold,GraphicsUnit.Pixel))
  using(var bg=new SolidBrush(dark)){
   bg.Color=PanelFill(dark);g.FillRectangle(bg,r.Left,r.Top+unit,r.Width,r.Height-unit);
   bg.Color=PanelFill(all?Color.FromArgb(15,65,43):Color.FromArgb(25,49,69));g.FillRectangle(bg,r.Left,r.Top,r.Width,unit);
   bg.Color=mint;g.FillRectangle(bg,r.Left,r.Top,4,r.Height);
   int right=r.Right-6;
   Action<string,string,bool> button=(id,label,hot)=>{
    int w=TextRenderer.MeasureText(label,heavy).Width+pad*2;
    var box=new Rectangle(right-w,r.Top+3,w,unit-6);right-=w+6;
    bg.Color=hot?mint:Color.FromArgb(50,78,102);g.FillRectangle(bg,box);
    LabelAt(g,label,heavy,box,hot?dark:Color.White,true);if(id!="")buttons[box]=id;
   };
   if(interactive&&Asking){
    if(HasPick)button("save","결과 저장",true);
    else button(Selected.Count==0?"":"save","완료 저장 "+Selected.Count,Selected.Count>0);
    button("skip",r.Width<720?"건너뛰기":"아니요 · 건너뛰기",false);
   }else if(interactive){
    if(CanSkip)button("skip","건너뛰기",false);
    if(CanAsk)button("ask","완료 확인",true);
   }
   if(interactive&&pages>1)button("next",(page+1)+"/"+pages+"  ›",false);
   string title=Visit.Name+"   ·   "+(Asking?(r.Width<840?"완료했나요?":"완료했나요?  달성한 과제를 선택하세요"):all?"등록 과제 모두 완료":rows.Count==0?"완료 여부 확인 가능":"도전과제"+(ShowDone?"   "+Items.Count(a=>a.Done)+"/"+Items.Count+" 완료":""));
   if(ShowCounts&&!Asking){
    title=Visit.Name+"  ·  "+Summary();
    int available=right-r.Left-pad;
    if(TextRenderer.MeasureText(title,heavy).Width>available)title=title.Split('(')[0].Trim();
    if(TextRenderer.MeasureText(title,heavy).Width>available)title=Visit.Name+"  ·  "+(all?"등록 과제 모두 완료":Items.Count(x=>!x.Done)+"개 남음")+"  ·  카오스 "+Remaining+"개 남음";
    if(all&&TextRenderer.MeasureText(title,heavy).Width>available)title="등록 과제 모두 완료  ·  "+Visit.Name;
   }
   if(Asking&&Visit.Suggested.Overlaps(Selected))title=Visit.Name+"  ·  자동 체크됨"+(r.Width<840?"":"  ·  확인 후 저장하세요");
   if(Reviewing&&Asking)title=Visit.Name+"  ·  "+(!HasPick?"번호 확인 필요":Visit.Review.Dice==3?"주사위 판정 대기":Visit.Review.Dice==2?"주사위 실패 · 재시도":!AutoNotice?"자동 체크 꺼짐 · 직접 확인":Targets.Any(Awaiting)?"결과 확인 중":"완료 "+Selected.Count+"  ·  해당 없음 "+Targets.Count(Excluded)+"  ·  보류 "+(Targets.Length-Selected.Count-Targets.Count(Excluded)));
   if(WithMenu){
    string prefix=Visit.Name+" · "+Log.Caption(Visit.Scene);
    string detail=Asking?title.Substring(Visit.Name.Length).Trim():Targets.Length+"개 진행 중";
    if(Visit.Scan.Unsure)title=Visit.Name+" · 인식 확인 필요 · 자동 제외 보류";
    else{
     if(!Asking&&Targets.Any(n=>Log.Labels(Visit.Scene,n).All(t=>t=="해당 없음")))detail="다른 이벤트 확인 필요";
     if(Targets.Any(n=>Log.Labels(Visit.Scene,n).Contains("충돌 확인")))detail="결과 충돌 · 기록 확인 필요";
     title=prefix+(Asking?" ":" · ")+detail;
     if(TextRenderer.MeasureText(title,heavy).Width>right-r.Left-pad)title=Visit.Name+" · "+detail.TrimStart('·',' ');
    }
   }else if(Visit.Scan.Unsure&&!Visit.CompletedOnly)title=Visit.Name+(Visit.Scan.Failures>=3||Asking?" · 인식 확인 필요 · 자동 제외 보류":" · 선택지 인식 확인 중");
   if(Waiting>0)title="대기 "+Waiting+"  ·  "+title;
   LabelAt(g,Notice!=""?Notice:title,heavy,new Rectangle(r.Left+pad,r.Top,Math.Max(1,right-r.Left-pad),unit),Notice==""?mint:Color.Gold,false);
   int y=r.Top+unit;
   foreach(var item in rows.Skip(page*per).Take(per)){
    bool chosen=Asking&&Selected.Contains(item.Name);
    var box=new Rectangle(r.Left+5,y,r.Width-6,unit);
    if(Asking&&!item.Done){if(!Reviewing)buttons[box]="+"+item.Name;if(chosen){bg.Color=Color.FromArgb(95,17,100,92);g.FillRectangle(bg,box);}}
    string state=Asking&&!item.Done?(chosen?(Visit.Suggested.Contains(item.Name)?"☑  자동":"☑  선택됨"):"☐  선택"):item.Done?"완료":"진행 중";
    if(Reviewing&&Asking&&!item.Done)state=Visit.Suggested.Contains(item.Name)?"자동":Visit.Touched.Contains(item.Name)?"직접":Excluded(item.Name)?"자동":Awaiting(item.Name)?"확인 중":"확인";
    int sw=Reviewing?unit*2:unit*3;
    LabelAt(g,state,heavy,new Rectangle(r.Left+pad,y,sw,unit),item.Done?green:chosen?mint:Asking?Color.White:Color.FromArgb(255,211,117),false);
    string desc=item.DisplayName+(String.IsNullOrEmpty(item.Condition)?"":"    "+item.Condition);
    int extra=Reviewing&&!item.Done?ReviewRow(g,box,normal,item.Name):0;
    LabelAt(g,desc,normal,new Rectangle(r.Left+pad+sw,y,Math.Max(1,r.Width-sw-pad*2-extra),unit),item.Done?gray:Color.White,false);
    y+=unit;
   }
   if(WithMenu)DrawMenu(g,r,normal);
  }
 }
 protected override void OnPaint(PaintEventArgs e){Draw(e.Graphics,ClientRectangle,true);}
}
// No focus transfer, keyboard hook or game input. Only this panel's buttons accept clicks.
#if !ACHV
sealed class PriorityPanel:Form {
 public static readonly string[] Labels={"없음","전투","미확인","엘리트 전투","기타","휴식","시즌 전용","상점","일반 전투"};
 public Func<int[],bool> Commit;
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
  BackColor=Color.FromArgb(13,28,45);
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
  Act(id);Place(game,saved);
 }
 public void Act(string id){
  needsPaint=true;failed=false;
  if(id=="open"){Draft=(int[])saved.Clone();slot=0;Open=true;}
  else if(!Open)return;
  else if(id=="cancel"){Open=false;}
  else if(id=="sortie")Draft[3]^=Route.SortieGoal;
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
   if(value==0){if(slot==0)return;for(int j=slot;j<3;j++)Draft[j]=0;return;}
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
  var box=BoxFor(area);
  if(Visible&&Bounds==box&&!changed&&pressed!=null)return;
  if(Bounds!=box){Bounds=box;changed=true;buttons.Clear();}
  if(!Visible||changed||needsPaint){
   if(!TaskPanel.PresentLayer(this,RenderMenu)){Hide();needsPaint=true;return;}
   if(!Visible)Show();
   needsPaint=false;
  }
 }
 internal Rectangle BoxFor(Rectangle area){
  int row=Math.Max(19,(int)Math.Round(Math.Min(62,area.Height/23.0)*.70));
  int units=Open?30:saved[3]!=0?25:14;
  int width=Math.Min((int)(area.Width*.567),row*units);
  int height=row*(Open?3:1);
  return new Rectangle(area.Right-width-area.Width/50,area.Bottom-height-area.Height/80,width,height);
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
    using(var violet=new SolidBrush(Color.FromArgb(216,146,255)))g.FillPath(violet,path);
    g.FillPolygon(Brushes.White,new[]{new PointF(0,-3),new PointF(4,5),new PointF(0,11),new PointF(-4,5)});
   }
  }finally{g.Restore(state);}
 }
 public void Draw(Graphics g,Rectangle r){
  buttons.Clear();int row=r.Height/(Open?3:1);
  g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
  g.SmoothingMode=SmoothingMode.AntiAlias;
  float em=Math.Max(9,Math.Min(row*.46f,r.Width/(Open?66f:saved[3]!=0?53f:34f)));
  using(var font=new Font("맑은 고딕",em,FontStyle.Bold,GraphicsUnit.Pixel))
  using(var bg=new SolidBrush(BackColor))
  using(var pen=new Pen(Color.White))
  using(var format=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center,FormatFlags=StringFormatFlags.NoWrap,Trimming=StringTrimming.EllipsisCharacter}){
   Action<Rectangle,string,string,bool> button=(box,id,label,on)=>{
    bool goal=Open&&box.Y==r.Y,sortie=id=="sortie";
    // 30% opacity for panel backgrounds, separate strokes and solid text.
    bg.Color=Color.FromArgb(77,goal?(on?Color.FromArgb(161,52,255):Color.FromArgb(105,71,163)):
     on?Color.FromArgb(40,218,184):Color.FromArgb(37,72,106));
    g.FillRectangle(bg,box);
    pen.Color=goal?(on?Color.FromArgb(255,211,146,255):Color.FromArgb(154,161,129,214)):
     on?Color.FromArgb(234,79,243,199):Color.FromArgb(110,100,153,196);
    pen.Width=on&&row>=30?2:1;
    g.DrawRectangle(pen,box.Left+1,box.Top+1,box.Width-2,box.Height-2);
    if(id!="")buttons[box]=id;
    var text=new RectangleF(box.X+1,box.Y,box.Width-2,box.Height);
    if(sortie){
     float h=em*1.26f;
     float x=box.Left+(box.Width-g.MeasureString(label,font).Width-h)/2;
     Flame(g,x+h/2,box.Top+box.Height/2,h);
     text.X+=h*.6f;
    }
    var color=id==""?Color.FromArgb(163,183,203):on&&!goal?Color.FromArgb(125,255,220):Color.White;
    using(var brush=new SolidBrush(Color.FromArgb(228,2,8,25))){
     text.Offset(1,1);g.DrawString(label,font,brush,text,format);
     text.Offset(-1,-1);brush.Color=color;g.DrawString(label,font,brush,text,format);
    }
   };
   if(!Open){
    string label=String.Join(" › ",saved.Take(3).Where(v=>v>0).Select(v=>Labels[v]));
    if((saved[3]&Route.SortieGoal)!=0)label+="  ·  출격";
    if((saved[3]&1)!=0)label+="  ·  엘리트 3+";
    if((saved[3]&2)!=0)label+="  ·  미확인 3+";
    button(r,"open","우선순위   "+label+"  ▴",false);return;
   }
   int a=r.Width*28/100,b=(r.Width+a)/2;
   bool active=(Draft[3]&Route.SortieGoal)!=0,elite=(Draft[3]&1)!=0,unknown=(Draft[3]&2)!=0;
   button(new Rectangle(0,0,a,row),"sortie",(active?"[켜짐]  ":"[꺼짐]  ")+"출격 모드",active);
   button(new Rectangle(a,0,b-a,row),"elite",(elite?"[켜짐]  ":"[꺼짐]  ")+"엘리트 전투 3회 이상",elite);
   button(new Rectangle(b,0,r.Width-b,row),"unknown",(unknown?"[켜짐]  ":"[꺼짐]  ")+"미확인 구역 3회 이상",unknown);
   int w=r.Width/5;
   for(int j=0;j<3;j++){
    bool enabled=j==0||Draft[j-1]>0;
    string label=Labels[Draft[j]];
    button(new Rectangle(j*w,row,w,row),enabled?"s"+j:"",(j+1)+"순위  "+label,slot==j);
   }
   button(new Rectangle(3*w,row,w,row),"cancel","취소",false);
   button(new Rectangle(4*w,row,r.Width-4*w,row),"apply",failed?"저장 실패 · 재시도":"적용·저장",true);
   int col=0,count=Labels.Length-(slot==0?1:0);
   foreach(int j in new[]{0,1,8,3,2,7,5,6,4}){
    if(slot==0&&j==0)continue;
    int left=r.Width*col/count;col++;
    bool used=j>0&&Draft.Take(slot).Contains(j);
    button(new Rectangle(left,2*row,r.Width*col/count-left,row),used?"":"v"+j,Labels[j],Draft[slot]==j);
   }
  }
 }
}
static class Badge {
 // The full map and minimap share the same strip. Wrap only between complete fields.
 static void PaintHint(Graphics g,Rectangle r,Route path,Font font,float scale){
  Color mint=Color.FromArgb(125,255,220),amber=Color.FromArgb(255,213,126);
  Color accent=path.Global?mint:amber;
  int pad=(int)Math.Ceiling(13*scale),gap=(int)Math.Ceiling(22*scale);
  int x=r.Left+(int)(r.Width*.024),y=r.Top+(int)(r.Height*(path.Mini?.61:.146));
  int limit=Math.Max(1,r.Width-2*(x-r.Left)-2*pad);
  int row=(int)Math.Ceiling(36*scale),icon=(int)Math.Ceiling(24*scale);
  var hint=String.IsNullOrEmpty(path.GoalText)?path.Hint:path.Hint.Replace(path.GoalText,path.GoalText.Replace(" / ","  ·  "));
  var parts=hint.Split(new[]{"  ·  "},StringSplitOptions.RemoveEmptyEntries);
  var cells=new List<Rectangle>();
  int left=0,line=0,width=0;
  using(var fmt=new StringFormat{LineAlignment=StringAlignment.Center,FormatFlags=StringFormatFlags.NoWrap,Trimming=StringTrimming.EllipsisCharacter})
  using(var edge=new Pen(Color.FromArgb(145,accent),Math.Max(1f,scale))){
   foreach(string part in parts){
    int w=Math.Min(limit,(int)Math.Ceiling(g.MeasureString(part,font).Width)+(part.StartsWith("카오스 앵커")?icon:0));
    if(left>0&&left+w>limit){line++;left=0;}
    cells.Add(new Rectangle(x+pad+left,y+line*row,w,row));
    width=Math.Max(width,left+w);left+=w+gap;
   }
   var box=new Rectangle(x,y,width+2*pad,(line+1)*row);
   RouteMark.Frame(g,box,accent,scale);
   for(int i=0;i<parts.Length;i++){
    var cell=cells[i];var label=parts[i];int cy=cell.Y+row/2;
    if(cell.X>x+pad){
     int div=cell.X-gap/2;
     edge.Color=Color.FromArgb(145,188,217,239);
     g.DrawLine(edge,div,cell.Y+row/4,div,cell.Bottom-row/4);
    }
    Color color=i==0?accent:Color.White;
    if(label.StartsWith("카오스 앵커")){
     if(label.StartsWith("카오스 앵커 파괴 완료")){
      color=mint;
      using(var tick=new Pen(mint,Math.Max(2f,scale*2.6f))){
       tick.LineJoin=LineJoin.Round;
       g.DrawLines(tick,new[]{new PointF(cell.X,cy),new PointF(cell.X+5*scale,cy+5*scale),new PointF(cell.X+15*scale,cy-6*scale)});
      }
     }else{
      PriorityPanel.Flame(g,cell.X+icon*.38f,cy,21*scale);
      color=label.StartsWith("카오스 앵커 파괴")?Color.FromArgb(233,209,255):amber;
     }
     cell.X+=icon;cell.Width-=icon;
    }
    RouteMark.Text(g,cell,label,font,color,scale,fmt);
   }
  }
 }
 public static void Paint(Graphics g,Rectangle r,Route path){
  if(String.IsNullOrEmpty(path.Hint))return;
  float scale=Math.Max(.72f,Math.Min(1.45f,r.Width/1920f));
  using(var font=new Font("맑은 고딕",17*scale,FontStyle.Bold,GraphicsUnit.Pixel)){
   g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
   g.SmoothingMode=SmoothingMode.AntiAlias;
   PaintHint(g,r,path,font,scale);
   if(!path.HasPick)return;
   foreach(int number in path.FirstNumbers.Concat(path.SecondNumbers)){
    if(number<1||number>path.Arrows.Count)continue;
    bool primary=number==path.Number,alt=path.SecondNumbers.Contains(number);
    Color accent=RouteMark.Accent(primary,alt);
    var p=path.Arrows[number-1];int ax=r.X+p.X*r.Width/2560,ay=r.Y+p.Y*r.Height/1440;
    float k=r.Width/2560f;
    var target=new RectangleF(ax-48*k,ay-40*k,104*k,127*k);
    RouteMark.Target(g,target,accent,scale,primary);
    RouteMark.Tag(g,r,new Point((int)(target.Left-9*scale),ay),number+"번",primary?"추천":alt?"차선":"동점",font,accent,scale,false);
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
  AutoScaleMode=AutoScaleMode.None;
 }
 protected override bool ShowWithoutActivation{get{return true;}}
 protected override CreateParams CreateParams{get{var p=base.CreateParams;p.ExStyle|=0x080800A0;return p;}}
 protected override void WndProc(ref Message msg){
  if(msg.Msg==0x84){msg.Result=new IntPtr(-1);return;}base.WndProc(ref msg);
 }
 // A color key cannot represent translucent backgrounds. Blend the whole route once per change.
 internal Bitmap RenderRoute(Size size){
  var image=new Bitmap(size.Width,size.Height,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
  try{
   using(var g=Graphics.FromImage(image)){
    var area=new Rectangle(Point.Empty,size);
    g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
    PathMap.Draw(g,area,null,true);
    Badge.Paint(g,area,PathMap);
   }
   return image;
  }catch{image.Dispose();throw;}
 }
 public void Place(Rectangle r,Route path){
  if(r.IsEmpty||r!=TargetWindow.Active()|| path==null){Hide();return;}
  if(Visible&&Bounds==r&&SameDrawing(PathMap,path))return;
  PathMap=path;
  if(Bounds!=r)Bounds=r;
  if(!TaskPanel.PresentLayer(this,RenderRoute)){Hide();return;}
  if(!Visible)Show();
 }
}
#endif
class Board:Control{
 public float PreviewScale=1;
#if !ACHV
 public Bitmap Frame;public TaskPanel Preview;public Route Map;public Node Pick;
#else
 public Bitmap Frame;public TaskPanel Preview;
#endif
 public Rectangle Fit {
  get{
#if !ACHV
   if(Frame==null&&Map!=null&&Map.Nodes.Count>15)return new Rectangle(0,0,Math.Max(1,Width),Math.Max(1,Height));
#endif
   float aspect=Frame==null?16f/9:(float)Frame.Width/Frame.Height;
   int w=Math.Max(1,Math.Min(Width,(int)(Height*aspect))),h=Math.Max(1,(int)(w/aspect));return new Rectangle((Width-w)/2,(Height-h)/2,w,h);
  }
 }
 public Board(){DoubleBuffered=true;BackColor=Color.FromArgb(15,24,38);ResizeRedraw=true;Dock=DockStyle.Fill;}
 public void Replace(Bitmap img){if(Frame!=null)Frame.Dispose();Frame=img;Preview=null;Invalidate();}
 protected override void Dispose(bool b){if(b&&Frame!=null)Frame.Dispose();base.Dispose(b);}
 protected override void OnPaint(PaintEventArgs e){
  var r=Fit;if(Frame!=null)e.Graphics.DrawImage(Frame,r);
#if !ACHV
  if(Map!=null){
   var state=e.Graphics.Save();
   try{
    e.Graphics.TranslateTransform(r.X,r.Y);
    e.Graphics.ScaleTransform(PreviewScale,PreviewScale);
    Map.Draw(e.Graphics,new Rectangle(0,0,Math.Max(1,(int)Math.Round(r.Width/PreviewScale)),Math.Max(1,(int)Math.Round(r.Height/PreviewScale))),Pick,false);
   }finally{e.Graphics.Restore(state);}
  }
#endif
  if(Frame!=null&&Preview!=null&&r.Width>=300){
   var s=Preview.LayoutFor(r.Size);if(!s.IsEmpty)Preview.Draw(e.Graphics,new Rectangle(r.Left+(r.Width-s.Width)/2,r.Top+TaskPanel.TopInset,s.Width,s.Height),false);
  }
#if !ACHV
  if(Frame==null&&(Map==null||Map.Nodes.Count==0))
   TextRenderer.DrawText(e.Graphics,Map==null?"구역 화면을 열거나 예제를 눌러 보세요.":"지도 파일을 열거나 예제 지도를 확인하세요.",Font,ClientRectangle,Color.LightSteelBlue,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
#else
  if(Frame==null)TextRenderer.DrawText(e.Graphics,"구역 화면을 열거나 예제를 눌러 보세요.",Font,ClientRectangle,Color.LightSteelBlue,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
#endif
 }
}

// A separate, non-activating list. Only the save button invokes CommitSelected.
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
  unit=Math.Max(25,Math.Min(54,size.Height/31));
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
  using(var f=new Font("맑은 고딕",unit*.47f,FontStyle.Bold,GraphicsUnit.Pixel))
  using(var brush=new SolidBrush(BackColor)){
   g.Clear(Offset<Game.Height/2?PanelFill(BackColor):Color.FromArgb(250,BackColor));
   int y=r.Y;
   foreach(var h in Hints.Take(RewardHint.MaxLines)){
    brush.Color=Color.FromArgb(255,207,99);
    g.FillRectangle(brush,r.Left,y,5,unit);
    LabelAt(g,h.Caption,f,new Rectangle(r.Left+unit/3,y,r.Width-unit/2,unit),brush.Color,false);
    y+=unit;
   }
  }
 }
}
sealed class CompletionPanel:TaskPanel {
 public sealed class Entry{
  public string Name,Key,Id,Detail;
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
   Id=match==null?"":Goal.Id(match),Detail=warning!=""?warning:unknown?"미등록 · 새로 잠금 해제된 과제를 확인하고 목록을 업데이트해 주세요.":
    (link==""?"":"[묶음 · "+link+"]   ")+String.Join(" / ",new[]{match[6],match[1],match[2]}.Where(v=>v!=""))};
  Pending.Add(item);NeedsRefresh=true;pressed=null;page=(Pending.Count-1)/per;Invalidate();
 }
 public void ResetPending(){
  Pending.Clear();ResetView();Hide();
 }
 public void RemoveSaved(){
  Pending.RemoveAll(e=>e.Chosen&&!e.Warning);ResetView();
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
  unit=Math.Max(24,Math.Min(52,size.Height/31));per=size.Height<620?2:3;
  return new Size(Math.Min(size.Width-12,Math.Max(760,(int)(size.Width*.64))),unit*(1+Math.Min(per,Pending.Count))+4);
 }
 public override void Draw(Graphics g,Rectangle r,bool interactive){
  buttons.Clear();if(Pending.Count==0)return;
  int pages=(Pending.Count+per-1)/per;page%=pages;
  int n=Pending.Count(e=>e.Chosen&&!e.Warning),pad=unit/3,right=r.Right-6;
  var mint=Color.FromArgb(112,242,211);var gold=Color.FromArgb(255,201,95);var dark=Color.FromArgb(12,26,42);
  using(var font=new Font("맑은 고딕",unit*.445f,FontStyle.Bold,GraphicsUnit.Pixel))
  using(var bg=new SolidBrush(dark)){
   bg.Color=PanelFill(Color.FromArgb(31,56,82));g.FillRectangle(bg,r.X,r.Y,r.Width,unit);
   Action<string,string,bool> button=(id,label,hot)=>{
    int w=TextRenderer.MeasureText(label,font).Width+pad*2;
    var box=new Rectangle(right-w,r.Y+3,w,unit-6);right-=w+6;
    bg.Color=hot?mint:Color.FromArgb(51,80,112);g.FillRectangle(bg,box);
    LabelAt(g,label,font,box,hot?dark:Color.White,true);if(interactive&&id!="")buttons[box]=id;
   };
   if(Pending.Any(e=>!e.Warning))button(n>0?"save":"","완료 저장 "+n,n>0);
   button("skip",Pending.All(e=>e.Warning)?"확인":"전체 건너뛰기",false);
   if(pages>1)button("next",(page+1)+"/"+pages+"  ›",false);
   bool missing=Pending.Any(e=>e.Unknown),warn=missing||Pending.Any(e=>e.Warning);
   string title=Notice!=""?Notice:missing?"미등록 과제  ·  잠금 해제 확인 후 목록 업데이트":warn?"완료 알림  ·  기록 확인 필요":"완료 알림  ·  "+Pending.Count+"건";
   LabelAt(g,title,font,new Rectangle(r.X+pad,r.Y,Math.Max(1,right-r.X-pad),unit),warn||Notice!=""?gold:mint,false);
   int y=r.Y+unit;
   foreach(var e in Pending.Skip(page*per).Take(per)){
    var box=new Rectangle(r.X+3,y,r.Width-6,unit);
    if(interactive)buttons[box]="+"+e.Key;
    bg.Color=PanelFill(e.Warning?Color.FromArgb(82,52,27):e.Chosen?Color.FromArgb(16,73,69):dark);g.FillRectangle(bg,box);
    string state=e.Warning?"⚠ 확인":(e.Chosen?"☑ ":"☐ ")+(e.Unknown?"등록":"완료");
    LabelAt(g,state,font,new Rectangle(r.X+pad,y,unit*3,unit),e.Warning?gold:mint,false);
    string label=e.Unknown?e.Name+"    "+e.Detail:e.Warning?e.Detail+"  ·  "+e.Name:e.Name+"    "+e.Detail;
    LabelAt(g,label,font,new Rectangle(r.X+pad+unit*3,y,Math.Max(1,r.Width-2*pad-unit*3),unit),Color.White,false);
    y+=unit;
   }
  }
 }
}

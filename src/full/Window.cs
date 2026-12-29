using System;
using System.Text;
using System.Windows.Forms;
using System.Diagnostics;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
// The panel never activates the game or sends input. Only its own answers are clickable.
partial class TaskPanel:Form {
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
 internal static void Plate(Graphics g,Rectangle r,Skin s,bool lit=false){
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
   float z=size.Height/1440f;var s=Skin.A07;
   return new Size((int)Math.Round(s.I("width")*z),(int)Math.Round(s.I("height")*z));
  }
  unit=Skin.A01.Scale(Math.Max(24,Math.Min(52,size.Height/31)));
  per=Math.Max(1,Math.Min(3,(int)(size.Height*.14/unit)-1));
  if(Reviewing)per=Math.Max(per,Math.Min(6,Targets.Length));
  int width=Math.Min(size.Width-12,Math.Max(760,(int)(size.Width*.64)));
  return new Size(width,unit*(1+Math.Min(per,rows.Count)+(WithMenu?1:0))+4);
 }
 // Keep a fixed five-pixel gap at the top of the game client.
 internal const int TopInset=5;
 internal virtual Rectangle BoundsFor(Rectangle game,Size size){
  if(DonePlate)return new Rectangle(game.Left+Math.Max(2,game.Width*96/2560-size.Width/2),
    game.Top+game.Height*(416+Skin.A07.I("gap"))/1440,size.Width,size.Height);
  int top=Offset>0?Offset:TopInset;
  return new Rectangle(game.X+(game.Width-size.Width)/2,game.Y+top,size.Width,size.Height);
 }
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
  return OverlayLayer.PresentCanvas(this,canvas,PaintPanel);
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
 // Shared header and circuit outline for task progress and completion alerts.
 protected void FrameTask(Graphics g,Rectangle r,Color edge){
  int stroke=Skin.A01.I("stripe");
  if(stroke==0)return;
  var state=g.Save();
  try{
   g.SmoothingMode=SmoothingMode.AntiAlias;
   float d=Math.Max(1,unit/24f);
   OverlayInk.Circuit(g,r,edge,Math.Min(stroke,unit/5f),d,d*.68f);
  }finally{g.Restore(state);}
 }
 protected static void Rule(Graphics g,int x1,int y1,int x2,int y2){
  using(var p=new Pen(Skin.A01.C("divider")))g.DrawLine(p,x1,y1,x2,y2);
 }
 static void LockedLabel(Graphics g,Rectangle box,Font font,string label){
  var ink=Skin.A03.C("muted");
  int size=Math.Max(7,(int)(font.Size*.9f)),gap=Math.Max(3,size/3);
  int width=(int)Math.Ceiling(g.MeasureString(label,font).Width);
  int left=box.Left+Math.Max(2,(box.Width-width-size-gap)/2);
  var state=g.Save();
  g.SmoothingMode=SmoothingMode.AntiAlias;
  OverlayLayer.CheckMark(g,new Rectangle(left,box.Top+(box.Height-size)/2,size,size),ink,true,false);
  g.Restore(state);
  LabelAt(g,label,font,new Rectangle(left+size+gap,box.Top,Math.Max(1,box.Right-left-size-gap),box.Height),ink,false);
 }
 // Place the secondary action first from the right. Never register a disabled action.
 protected int TaskActions(Graphics g,Rectangle r,Font font,bool interactive,int pages,
    string primaryId,string primaryLabel,string secondaryLabel,Color primaryFill,Color secondaryFill,bool confirmOnly=false){
  var s=Skin.A02;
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
   using(var brush=new SolidBrush(disabled?Skin.A03.Fill(Skin.A03.C("locked"),"lockedTransparency"):s.Fill(fill)))OverlayInk.Fill(g,brush,box);
   if(!hot||disabled)using(var p=new Pen(disabled?Color.FromArgb(106,Skin.A03.C("muted")):s.C("edge")))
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
  if(DonePlate){RoomPanel.DrawButton(g,r,Skin.A07,true,false);return;}
  var rows=Rows();int pages=Math.Max(1,(rows.Count+per-1)/per);page%=pages;
  bool all=AllDone;
  var taskSkin=Skin.A01;var action=Skin.A02;var green=taskSkin.C("done");
  var mint=all?green:taskSkin.C("accent");var dark=taskSkin.C("bg");var gray=taskSkin.C("subdued");
  int pad=unit*2/3;
  using(var normal=new Font("맑은 고딕",unit*.46f*taskSkin.K("font"),taskSkin.I("bodyBold")==1?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))
  using(var heavy=new Font("맑은 고딕",unit*.46f*taskSkin.K("font"),taskSkin.Weight,GraphicsUnit.Pixel))
  using(var bg=new SolidBrush(dark)){
   bg.Color=taskSkin.Fill(dark);g.FillRectangle(bg,r.Left,r.Top+unit,r.Width,r.Height-unit);
   bg.Color=taskSkin.Fill(taskSkin.C(all?"finished":"header"));g.FillRectangle(bg,r.Left,r.Top,r.Width,unit);
   int right=r.Right-6;
   if(interactive){
    string primary=Asking?(HasPick?"결과 저장":"완료 저장 "+Selected.Count):CanAsk&&!ChoosingAgain?"완료 확인":null;
    string secondary=Asking?"저장 안 함":CanSkip?"건너뛰기":null;
    string id=!Asking?"ask":HasPick||Selected.Count>0?"save":"";
    right=TaskActions(g,r,heavy,true,pages,id,primary,secondary,action.C(all?"done":"on"),action.C("bg"));
   }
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
    if(NeedsChoiceCheck)title=Visit.Name+(Asking?" · 아래에서 선택한 번호를 확인하세요":" · 인식 확인 필요 · 자동 제외 보류");
    else{
     if(!Asking&&Targets.Any(n=>Log.Labels(Visit.Scene,n).All(t=>t=="해당 없음")))detail="다른 이벤트 확인 필요";
     if(Targets.Any(n=>Log.Labels(Visit.Scene,n).Contains("충돌 확인")))detail="결과 충돌 · 기록 확인 필요";
     title=prefix+(Asking?" ":" · ")+detail;
     if(TextRenderer.MeasureText(title,heavy).Width>right-r.Left-pad)title=Visit.Name+" · "+detail.TrimStart('·',' ');
    }
   }else if(Visit.Scan.Unsure&&!Visit.CompletedOnly)title=Visit.Name+(Visit.Scan.Failures>=3||Asking?" · 인식 확인 필요 · 자동 제외 보류":" · 선택지 인식 확인 중");
   if(Asking&&Visit.Suggested.Overlaps(Selected)){
    string source=Visit.Inferred.Overlaps(Selected)?"묶음 완료로 추정":"완료 알림 확인";
    string check=Reviewing&&!HasPick?"선택 번호와 결과를 확인하세요":HasPick&&Visit.Review.Dice==3?"주사위 결과를 확인하세요":"결과를 확인하세요";
    title=Visit.Name+"  ·  "+source+"  ·  "+check;
   }
   if(ChoosingAgain)title=Visit.Name+"  ·  선택지를 다시 고르세요";
   if(SeparateDone&&!WithMenu&&!Asking&&!ChoosingAgain&&!Visit.Scan.Unsure)
    title=Visit.Name+"  ·  미완료 "+Targets.Length+"개";
   if(Waiting>0)title="대기 "+Waiting+"  ·  "+title;
   var titleBox=new Rectangle(r.Left+pad,r.Top,Math.Max(1,right-r.Left-pad),unit);
   var roll=Visit.Review;
   if(Notice==""&&Reviewing&&Asking&&HasPick&&roll.Dice!=0){
    string label="주사위 "+ChoiceLog.DiceLabels[roll.Dice];
    string tag=roll.DiceManual?"수동":roll.DiceAutomatic?"자동":"";
    var ink=Skin.A03.C(roll.Dice==1?"done":roll.Dice==2?"no":"wait");
    int badge=tag==""?0:unit*6/5;
    int span=(int)Math.Ceiling(g.MeasureString(label,heavy).Width)+unit/3;
    int leftWidth=Math.Max(1,titleBox.Width-span-badge-unit/3);
    string caption=title;
    if(!NeedsChoiceCheck&&!Visit.Suggested.Overlaps(Selected)&&!Targets.Any(n=>Log.Labels(Visit.Scene,n).Contains("충돌 확인")))
     caption=(Waiting>0?"대기 "+Waiting+"  ·  ":"")+Visit.Name+" · "+Log.Caption(Visit.Scene);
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
   }else LabelAt(g,Notice!=""?Notice:title,heavy,titleBox,Notice==""?mint:Color.Gold,false);
   int y=r.Top+unit;
   foreach(var item in rows.Skip(page*per).Take(per)){
    bool chosen=Asking&&Selected.Contains(item.Name);
    var box=new Rectangle(r.Left+4,y,r.Width-8,unit);
    Rule(g,r.Left+1,y,r.Right-2,y);
    if(Asking&&!item.Done){if(!Reviewing)buttons[box]="+"+item.Name;if(chosen&&!Reviewing){bg.Color=Skin.A05.Fill(Skin.A05.C("selected"));OverlayInk.Fill(g,bg,box);}}
    string state=Asking&&!item.Done?(chosen?(Visit.Inferred.Contains(item.Name)?"☑  묶음":Visit.Suggested.Contains(item.Name)?"☑  자동":"☑  선택됨"):"☐  선택"):item.Done?"완료":"진행 중";
    if(Reviewing&&Asking&&!item.Done)state=Visit.Inferred.Contains(item.Name)?"묶음":Visit.Suggested.Contains(item.Name)?"자동":Visit.Touched.Contains(item.Name)?"직접":Excluded(item.Name)?"자동":Awaiting(item.Name)?"확인 중":"확인";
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
       using(var fill=new SolidBrush(red?Color.FromArgb(204,128,27,35):Color.FromArgb(204,0,77,49)))
       using(var shadow=new Pen(red?Color.FromArgb(238,30,5,9):Color.FromArgb(226,1,22,18),3.6f))
       using(var rim=new Pen(red?Color.FromArgb(239,86,88):Color.FromArgb(20,231,143),1.35f))
       using(var led=new Pen(red?Color.FromArgb(255,150,144):Color.FromArgb(144,255,201),1.5f))
       using(var pin=new SolidBrush(red?Color.FromArgb(255,176,166):Color.FromArgb(168,255,212))){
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
   using(var dark=new Pen(Color.FromArgb(246,1,22,18),stroke*2+2))
   using(var edge=new Pen(Color.FromArgb(20,231,143),stroke)){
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
   using(var tip=new Pen(Color.FromArgb(20,231,143),Math.Max(1.5f,height*.12f))){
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
 Skin ButtonSkin{get{return wasDone?Skin.A07:Skin.A09;}}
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
  var s=Skin.A10;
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
  var s=Skin.A10;
  return new Font("맑은 고딕",Math.Max(1,line*(title?.57f:.51f)*s.K("font")),title?FontStyle.Bold:s.Weight,GraphicsUnit.Pixel);
 }
 static void CheckMark(Graphics g,float x,float y,float d,Color c){
  using(var p=new Pen(c,Math.Max(1,d*.39f)))
   g.DrawLines(p,new[]{new PointF(x-d,y),new PointF(x-d*.3f,y+d*.65f),new PointF(x+d,y-d*.76f)});
 }
 internal static void DrawButton(Graphics g,Rectangle box,Skin b,bool done,bool open){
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
   LabelAt(g,done?"완료":"미완료",f,label,open?ink:b.C("text"),true);
 }
 public override void Draw(Graphics g,Rectangle r,bool interactive){
  buttons.Clear();
  var button=badge;button.Offset(r.Location);
  DrawButton(g,button,ButtonSkin,wasDone,Expanded);
  if(interactive)buttons[button]="toggle";
  if(list.IsEmpty)return;
  var box=list;box.Offset(r.Location);
  var s=Skin.A10;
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
   if(completed.Length==0)LabelAt(g,"완료한 과제 없음",font,new Rectangle(x+pad,y+head,w-pad*2,line),s.C("text"),false);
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
sealed class AcquisitionPanel:TaskPanel {
 protected override CreateParams CreateParams{get{var p=base.CreateParams;p.ExStyle|=0x80020;return p;}}
 internal string Item;
 internal Point CardAnchor;
 internal int Level;
 int WidthForText;
 public override Size LayoutFor(Size size){
  if(String.IsNullOrEmpty(Item))return Size.Empty;
  var s=Skin.A08;
  float scale=Math.Max(.5f,size.Height/1440f);
  unit=(int)Math.Round(s.I("height")*scale);
  using(var f=PlateFont()){
   WidthForText=TextRenderer.MeasureText("미완료  ·  ",f).Width;
   int w=WidthForText+TextRenderer.MeasureText(Item+" 획득",f).Width+(int)Math.Round(2*s.I("pad")*scale);
   return new Size(Math.Min(w,size.Width*24/100),unit);
  }
 }
 Font PlateFont(){return new Font("맑은 고딕",unit*.43f*Skin.A08.K("font"),Skin.A08.Weight,GraphicsUnit.Pixel);}
 internal override Rectangle BoundsFor(Rectangle game,Size size){
  int x=game.Left+CardAnchor.X-size.Width/2;
  int y=game.Top+CardAnchor.Y-Skin.A08.I("gap")*game.Height/1440-size.Height-Level*(size.Height+4);
  return new Rectangle(Math.Max(game.Left,Math.Min(x,game.Right-size.Width)),Math.Max(game.Top,y),size.Width,size.Height);
 }
 public void Display(Rectangle game,Point anchor,string item,int level){
  if(Visible&&Game==game&&anchor==CardAnchor&&item==Item&&level==Level)return;
  CardAnchor=anchor;Item=item;Level=level;Place(game);
 }
 public override void Draw(Graphics g,Rectangle r,bool interactive){
  var s=Skin.A08;Plate(g,r,s);
  int pad=(int)Math.Round(s.I("pad")*unit/(double)s.I("height"));
  using(var f=PlateFont()){
   int label=Math.Min(r.Width/2,WidthForText);
   LabelAt(g,"미완료  ·",f,new Rectangle(r.Left+pad,r.Top,label,r.Height),s.C("edge"),true);
   LabelAt(g,Item+" 획득",f,new Rectangle(r.Left+pad+label,r.Top,r.Width-label-2*pad,r.Height),s.C("text"),true);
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
  unit=Skin.A06.Scale(Math.Max(25,Math.Min(54,size.Height/31)));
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
  using(var f=new Font("맑은 고딕",unit*.47f*Skin.A06.K("font"),Skin.A06.Weight,GraphicsUnit.Pixel))
  using(var brush=new SolidBrush(BackColor)){
   g.Clear(Skin.A06.Fill(Skin.A06.C("bg"),Offset<Game.Height/2?"transparency":"lower"));
   int y=r.Y;
   foreach(var h in Hints.Take(RewardHint.MaxLines)){
    brush.Color=Skin.A06.C("text");
    g.FillRectangle(brush,r.Left,y,Skin.A06.I("stripe"),unit);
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
   Id=match==null?"":Goal.Id(match),Detail=warning!=""?warning:unknown?"미등록 · 새로 잠금 해제된 과제를 확인하고 목록을 업데이트해 주세요.":
    String.Join(" / ",new[]{match[6],match[1],match[2]}.Where(v=>v!="")),Bundle=String.IsNullOrEmpty(link)?"":"[묶음 · "+link+"]"};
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
  unit=Skin.A05.Scale(Math.Max(24,Math.Min(52,size.Height/31)));per=size.Height<620?2:3;
  return new Size(Math.Min(size.Width-12,Math.Max(760,(int)(size.Width*.64))),unit*(1+Math.Min(per,Pending.Count))+4);
 }
 protected override void DrawContents(Graphics g,Rectangle r,bool interactive){
  buttons.Clear();if(Pending.Count==0)return;
  int pages=(Pending.Count+per-1)/per;page%=pages;
  int n=Pending.Count(e=>e.Chosen&&!e.Warning),pad=unit*2/3;
  var s=Skin.A05;var mint=s.C("accent");var gold=s.C("warn");
  bool missing=Pending.Any(e=>e.Unknown),warn=missing||Pending.Any(e=>e.Warning);
  bool onlyWarnings=Pending.All(e=>e.Warning);
  using(var font=new Font("맑은 고딕",unit*.46f*s.K("font"),s.Weight,GraphicsUnit.Pixel))
  using(var bg=new SolidBrush(s.Fill(s.C("header")))){
   g.FillRectangle(bg,r.X,r.Y,r.Width,unit);
   int right=TaskActions(g,r,font,interactive,pages,n>0?"save":"",onlyWarnings?null:"완료 저장 "+n,
    onlyWarnings?"확인":"전체 건너뛰기",onlyWarnings?gold:Skin.A02.C("on"),s.C("button"),onlyWarnings);
   string title=Notice!=""?Notice:missing?"미등록 과제  ·  잠금 해제 확인 후 목록 업데이트":warn?"완료 알림  ·  기록 확인 필요":"완료 알림  ·  "+Pending.Count+"건";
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
    }else OverlayLayer.CheckMark(g,icon,e.Chosen?mint:s.C("text"),false,e.Chosen);
    g.Restore(state);
    int start=box.Left+unit*4;
    LabelAt(g,e.Warning?"확인":e.Unknown?"등록":"완료",font,new Rectangle(icon.Right,y,start-icon.Right,unit),e.Warning?gold:mint,true);
    int available=box.Right-start;
    int middle=start+available*(grouped?31:40)/100;
    int last=start+available*66/100;
    Action<int,int,string,Color> field=(x,end,value,color)=>{
     Rule(g,x,y+unit/5,x,y+unit*4/5);
     LabelAt(g,value??"",font,new Rectangle(x+unit/3,y,Math.Max(1,end-x-unit*2/3),unit),color,false);
    };
    field(start,middle,e.Name,s.C("text"));
    bool showGroup=grouped&&!e.Unknown&&!e.Warning;
    if(showGroup)field(middle,last,e.Bundle,Skin.A01.C("subdued"));
    field(showGroup?last:middle,box.Right,e.Detail,e.Warning?gold:s.C("text"));
    y+=unit;
   }
   FrameTask(g,r,warn?gold:Skin.A01.C("edge"));
  }
 }
}


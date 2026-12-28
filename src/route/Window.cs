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
static class RouteLayer {
 [StructLayout(LayoutKind.Sequential,Pack=1)]
 struct Blend {public byte op,flags,alpha,format;}
 [DllImport("gdi32.dll")]static extern IntPtr CreateCompatibleDC(IntPtr dc);
 [DllImport("gdi32.dll")]static extern IntPtr SelectObject(IntPtr dc,IntPtr obj);
 [DllImport("gdi32.dll")]static extern bool DeleteObject(IntPtr obj);
 [DllImport("gdi32.dll")]static extern bool DeleteDC(IntPtr dc);
 [DllImport("user32.dll",SetLastError=true)]
 static extern bool UpdateLayeredWindow(IntPtr hwnd,IntPtr dest,ref Point location,ref Size size,
    IntPtr source,ref Point origin,int key,ref Blend blend,int flags);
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
}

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
   if(!RouteLayer.PresentLayer(this,RenderMenu)){Hide();needsPaint=true;return;}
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
  if(!RouteLayer.PresentLayer(this,RenderRoute)){Hide();return;}
  if(!Visible)Show();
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

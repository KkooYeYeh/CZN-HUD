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
 public static bool Running(){
  bool has=false;
  foreach(var p in Process.GetProcessesByName("ssr-stove-shield"))using(p){has=true;}
  return has;
 }
 // A confirmed content rectangle follows the window, including on secondary monitors.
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
  bool ok=false;foreach(var p in Process.GetProcessesByName("ssr-stove-shield"))using(p){if(p.Id==id)ok=true;}
  if(!ok||!GetClientRect(w,out r)||!ClientToScreen(w,ref pos)||r.r<480||r.b<270||r.r>8000||r.b>5000)return Rectangle.Empty;
  var area=new Rectangle(pos.X,pos.Y,r.r,r.b);
  if(fittedWindow!=IntPtr.Zero){
   if(w!=fittedWindow||area.Size!=client)ClearFit();
   else area=new Rectangle(pos.X+local.X,pos.Y+local.Y,local.Width,local.Height);
  }
  return SystemInformation.VirtualScreen.Contains(area)?area:Rectangle.Empty;
 }
 public static Bitmap Frame(Rectangle r,BitmapSlot cache=null){
  if(Active()!=r||r.IsEmpty)return null;
  var b=cache==null?new Bitmap(r.Width,r.Height):cache.Take(r.Size,System.Drawing.Imaging.PixelFormat.Format32bppArgb);
  try{
   using(var g=Graphics.FromImage(b))g.CopyFromScreen(r.Location,Point.Empty,r.Size);
   if(Active()==r)return b;
  }catch{b.Dispose();throw;}
  b.Dispose();return null;
 }
}
static class OverlayLayer {
 [StructLayout(LayoutKind.Sequential,Pack=1)]
 struct Blend {public byte op,flags,alpha,format;}
 [DllImport("gdi32.dll")]static extern IntPtr CreateCompatibleDC(IntPtr dc);
 [DllImport("gdi32.dll")]static extern IntPtr SelectObject(IntPtr dc,IntPtr obj);
 [DllImport("gdi32.dll")]static extern bool DeleteObject(IntPtr obj);
 [DllImport("gdi32.dll")]static extern bool DeleteDC(IntPtr dc);
 [DllImport("user32.dll",SetLastError=true)]
 static extern bool UpdateLayeredWindow(IntPtr hwnd,IntPtr dest,ref Point location,ref Size size,
    IntPtr source,ref Point origin,int key,ref Blend blend,int flags);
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
 internal static void CheckMark(Graphics g,Rectangle box,Color color,bool locked,bool on){
  float s=box.Height,cx=box.Right-s*.44f,y=box.Top;
  using(var p=new Pen(color,Math.Max(1,s*.09f)))
  using(var brush=new SolidBrush(color)){
   p.LineJoin=LineJoin.Round;
   if(locked){
    g.DrawArc(p,cx-s*.25f,y+s*.06f,s*.5f,s*.64f,180,180);
    g.FillRectangle(brush,cx-s*.41f,y+s*.38f,s*.82f,s*.59f);
    brush.Color=Color.FromArgb(20,35,44);
    g.FillEllipse(brush,cx-s*.095f,y+s*.51f,s*.19f,s*.2f);
    g.FillRectangle(brush,cx-s*.047f,y+s*.6f,s*.094f,s*.22f);
   }else{
    g.DrawRectangle(p,box.Left+s*.06f,y+s*.06f,s*.88f,s*.88f);
    if(on)g.DrawLines(p,new[]{new PointF(box.Left+s*.19f,y+s*.48f),new PointF(box.Left+s*.4f,y+s*.7f),new PointF(box.Left+s*.83f,y+s*.24f)});
   }
  }
 }
}
#if !ACHV
sealed class PriorityPanel:Form {
 public static readonly string[] Labels={"없음","전투","미확인","엘리트 전투","기타","휴식","시즌 전용","상점","일반 전투"};
 static readonly string[] Short={"없음","전투","미확인","엘리트","기타","휴식","시즌","상점","일반"};
 static readonly string[] Modes={"기본","앵커 우선","수동 설정"};
 static readonly int[] Order={1,2,7,6,8,3,5,4};
 public Func<int[],bool> Commit;
 internal Journey Trip;
 internal Func<bool> UseMeals;
 int total,projected=-1;
 readonly int[] stats=new int[3];
 internal int Gap;
 internal Rectangle BoundsOf(string id){foreach(var p in buttons)if(p.Value==id)return p.Key;return Rectangle.Empty;}
 bool SortieLocked{get{return Trip!=null&&Trip.ChaosMode;}}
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
  if(id=="disabled"||id=="info")return;
  Act(id);Place(game,saved);
 }
 public void Act(string id){
  needsPaint=true;failed=false;
  if(id=="open"){Draft=(int[])saved.Clone();slot=0;Open=true;}
  else if(!Open)return;
  else if(id=="cancel"){Open=false;}
  else if(id=="sortie"){if(!SortieLocked)Draft[3]=(Draft[3]&7)^Route.SortieGoal;}
  else if(id=="elite"||id=="unknown"){
   if(!Sortie.On(Draft[3]))Draft[3]^=id=="elite"?1:2;
  }else if(id.StartsWith("mode")){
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
  game=area;saved=(int[])ranks.Clone();RefreshCounts();
  var box=BoxFor(area);
  if(Visible&&Bounds==box&&!changed&&pressed!=null)return;
  if(Bounds!=box){Bounds=box;changed=true;buttons.Clear();}
  if(!Visible||changed||needsPaint){
   if(!OverlayLayer.PresentLayer(this,RenderMenu)){Hide();needsPaint=true;return;}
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
  int row=Skin.N02.Scale(Math.Max(22,(int)Math.Round(Math.Min(area.Height,area.Width*9.0/16)*.044)));
  int width=Math.Min((int)(area.Width*.54),(int)Math.Round(row*13.85));
  int gap=MenuGap(row);
  int height=Rows()*row+(Open?gap*(Sortie.On(Draft[3])?2:1):0);
  return new Rectangle(area.Right-width-area.Width/80,area.Bottom-height-area.Height/45,width,height);
 }
 internal void ReloadSkin(){pressed=null;needsPaint=true;if(Visible)Place(game,saved);}
 bool needsPaint;
 internal Bitmap RenderMenu(Size size){
  var image=new Bitmap(size.Width,size.Height,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
  try{
   using(var g=Graphics.FromImage(image))Draw(g,new Rectangle(Point.Empty,size));
   return image;
  }catch{image.Dispose();throw;}
 }
 internal static void Flame(Graphics g,float cx,float cy,float h,bool anchor=false){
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
    using(var violet=new SolidBrush((anchor?Skin.N04:Skin.N01).C("flame")))g.FillPath(violet,path);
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
 internal string Summary(int flags){
  if(!Sortie.On(flags)){
   if((flags&3)==0)return SortieLocked?"카오스 모드":"출격 꺼짐";
   return String.Join(" · ",new[]{(flags&1)!=0?"엘리트 3+":"",(flags&2)!=0?"미확인 3+":""}.Where(s=>s!=""));
  }
  if(Sortie.Mode(flags)==Sortie.Priority)return total>=3?"앵커 3/3 · 기본 순위":"앵커 우선  "+total+"/3";
  if(Sortie.Mode(flags)==Sortie.Basic)return "출격 기본 · 앵커 1+";
  int target=Sortie.Target(flags);
  if(projected<0)return "수동 "+target+"개 · 연결 대기";
  return projected<target?"앵커 "+projected+"/"+target+" · "+(target-projected)+"개 부족":"수동 "+target+"개 · 예상 "+projected+"개";
 }
 public void Draw(Graphics g,Rectangle r){
  RefreshCounts();buttons.Clear();
  int flags=Open?Draft[3]:saved[3],mode=Sortie.Mode(flags),target=Sortie.Target(flags);
  bool active=Sortie.On(flags),shortage=active&&mode==Sortie.Manual&&projected>=0&&projected<target;
  int rows=Rows(),gaps=!Open?0:active?2:1;
  int row=(int)Math.Round(r.Height/(rows+gaps*21.0/127));
  Gap=MenuGap(row);
  int y=0,width=r.Width;
  var skin=Skin.N02;
  var warn=Color.FromArgb(255,195,91);
  var accent=skin.C("lit");
  g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
  g.SmoothingMode=SmoothingMode.AntiAlias;
  float em=Math.Min(row*.50f,width/27f);
  using(var font=new Font("맑은 고딕",em*skin.K("font"),skin.Weight,GraphicsUnit.Pixel))
  using(var first=new Font("맑은 고딕",em*Skin.N01.K("font"),Skin.N01.Weight,GraphicsUnit.Pixel))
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
    bool locked=check&&(id=="sortie"?SortieLocked:active);
    bool apply=id=="apply",cancel=id=="cancel";
    var s=check?Skin.N01:skin;
    int border=Math.Max(1,(int)Math.Round(row*(on||cancel?.044:.027)*s.K("border")));
    Color fg=locked||id==""?skin.C("muted"):check?s.C("text"):skin.C(on?"active":"normal");
    Color edge=locked?Color.FromArgb(53,82,98):s.C(on?"lit":"edge");
    Color bg=locked?s.Fill(Color.FromArgb(15,32,42),"lockedTransparency"):s.Fill(s.C(on?"on":"off"));
    if(apply){edge=Color.FromArgb(48,239,210);bg=s.Fill(edge);fg=Color.FromArgb(0,22,31);}
    if(cancel){bg=s.Fill(Color.FromArgb(43,16,22));edge=Color.FromArgb(255,55,64);}
    g.SmoothingMode=SmoothingMode.None;
    brush.Color=bg;g.FillRectangle(brush,box);
    brush.Color=edge;
    g.FillRectangle(brush,box.Left,box.Top,box.Width,border);
    g.FillRectangle(brush,box.Left,box.Bottom-border,box.Width,border);
    g.FillRectangle(brush,box.Left,box.Top,border,box.Height);
    g.FillRectangle(brush,box.Right-border,box.Top,border,box.Height);
    g.SmoothingMode=SmoothingMode.AntiAlias;
    buttons[box]=locked||id==""?"disabled":id;
    if(check){
     int side=(int)Math.Round(first.Size),space=(int)Math.Round(side*.53);
     int left=box.Left+(box.Width-side-space-(int)Math.Ceiling(g.MeasureString(label,first,Int32.MaxValue,format).Width))/2;
     left=Math.Max(box.Left+border+2,left);
     OverlayLayer.CheckMark(g,new Rectangle(left,box.Y+(box.Height-side)/2,side,side),fg,locked,on);
     var caption=Rectangle.FromLTRB(left+side+space,box.Top,box.Right-(left-box.Left),box.Bottom);
     text(caption,label,fg,first);
    }else text(box,label,fg,font);
   };
   if(!Open){
    button(r,"open","",false);
    string ranks=String.Join("  ›  ",saved.Take(3).Where(v=>v>0).Select(v=>Short[v]));
    int split=width*51/100;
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
     text(new Rectangle(row,y,header.Width-row,innerRow),"이번 층",skin.C("normal"),font);
     for(int i=0;i<=3;i++)button(Cell(prefix,y,width-prefix,innerRow,i,4),"count"+i,i+"개",target==i);
     y+=row;
    }
    var info=new Rectangle(0,y,width,row);
    button(info,"info","",false);
    if(mode==Sortie.Manual){
     if(projected<0)text(info,"전체 지도 연결 후 예상 횟수 표시",skin.C("muted"),font);
     else{
      int left=width*72/100;
      var labels=new[]{"일반","엘리트","미확인"};
      for(int i=0;i<3;i++){
       var cell=Cell(0,y,left,row,i,3,0);
       int side=(int)em,px=cell.Left+row/5;
       var icon=new Rectangle(px,y+(row-side)/2,side,side);
       if(i==2)text(icon,"?",Color.FromArgb(40,218,255),font);
       else{
        var color=i==0?Color.FromArgb(255,94,106):Color.FromArgb(196,122,255);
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
      string state=shortage?(target-projected)+"개 부족":"앵커 "+projected+"개 예상";
      text(new Rectangle(left,y,width-left-4,row),state,shortage?warn:accent,font);
     }
    }else{
     int end=mode==Sortie.Basic?width:width*70/100;
     string note=mode==Sortie.Basic?"이번 층 카오스 앵커 최소 1개 경유":total>=3?"앵커 목표 달성 · 기본 순위 적용":"동점 시 앵커가 많은 경로 우선";
     int offset=Math.Max(row,(int)(end-g.MeasureString(note,font).Width+row*.7f)/2);
     Flame(g,offset-row*.47f,y+row*.5f,em*1.22f);
     text(new Rectangle(offset,y,Math.Min(end-offset-2,end-2*offset+row),row),note,skin.C("normal"),font);
     if(mode==Sortie.Priority){
      brush.Color=accent;g.FillRectangle(brush,end,y+row/4,Math.Max(1,row/30),row/2);
      text(new Rectangle(end,y,width-end,row),"누적 "+total+(total>=3?"개":"/3개"),accent,font);
     }
    }
    y+=row+Gap;
   }
   button(Cell(0,y,width,innerRow,0,3),"sortie","출격 모드",active);
   button(Cell(0,y,width,innerRow,1,3),"elite","엘리트 3+",!active&&(flags&1)!=0);
   button(Cell(0,y,width,innerRow,2,3),"unknown","미확인 3+",!active&&(flags&2)!=0);
   y+=row;
   for(int i=0;i<3;i++){
    bool enabled=i==0||Draft[i-1]>0;
    button(Cell(0,y,width,row,i,3),enabled?"s"+i:"",(i+1)+"순위 "+Short[Draft[i]],slot==i);
   }
   y+=row+Gap;
   int grid=width*78/100;
   for(int i=0;i<Order.Length;i++){
    int j=Order[i];
    bool used=Draft.Take(slot).Contains(j);
    button(Cell(0,y+i/4*row,grid,i<4?innerRow:row,i%4,4),used?"":"v"+j,Short[j],Draft[slot]==j);
   }
   int x=grid+Gap;
   button(new Rectangle(x,y,width-x,innerRow),"apply",failed?"저장 재시도":"적용",true);
   button(new Rectangle(x,y+row,width-x,row),"cancel","취소",false);
  }
 }
}
// The busy indicator uses a small surface. The warning is part of the route bitmap.
#endif
static class RouteNotice {
 internal static Rectangle Fit(Rectangle area,Skin s,IEnumerable<Rectangle> occupied){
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
 internal static void DrawWarning(Graphics g,Rectangle box){DrawPlate(g,box,"지도 연결 안 됨",false);}
 internal static void DrawPlate(Graphics g,Rectangle box,string label,bool keyboard){
  if(box.IsEmpty)return;
  Skin s=Skin.N10;
  var state=g.Save();
  try{
   g.TranslateTransform(box.X,box.Y);
   g.ScaleTransform(box.Width/390f,box.Height/86f);
   g.SmoothingMode=SmoothingMode.AntiAlias;
   g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
   var accent=s.C("edge");
   var corners=new[]{new Point(2,10),new Point(10,2),new Point(380,2),new Point(388,10),
    new Point(388,76),new Point(380,84),new Point(10,84),new Point(2,76)};
   using(var brush=new SolidBrush(s.Fill(s.C("bg"))))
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
#if FULL || ACHV
// Independent click-through surface. Never change the route bitmap or its lifetime.
sealed class TaskKeyNotice:Glass {
 internal static Rectangle Position(Rectangle game,bool centerBusy){
  var box=RouteNotice.Fit(game,Skin.N10,Enumerable.Empty<Rectangle>());
  if(centerBusy&&!box.IsEmpty)box.Offset(0,box.Height+Math.Max(4,game.Height/120));
  return box;
 }
 internal static void PaintNotice(Bitmap image){
  using(var g=Graphics.FromImage(image)){
   g.Clear(Color.Transparent);
   RouteNotice.DrawPlate(g,new Rectangle(Point.Empty,image.Size),"도전과제 단축키 ON",true);
  }
 }
 internal bool Display(Rectangle game,bool centerBusy,bool refresh=false){
  if(game.IsEmpty){if(Visible)Hide();return true;}
  var box=Position(game,centerBusy);
  if(box.IsEmpty||TargetWindow.Active()!=game)return false;
  if(Visible&&Bounds==box&&!refresh)return true;
  Bounds=box;
  if(!OverlayLayer.PresentCanvas(this,canvas,PaintNotice))return false;
  if(!Visible)Show();
  return true;
 }
}
#endif
#if !ACHV
// The forward button is observed on the UI capture tick, independently of
// the slower map/OCR worker. No map evidence starts a transition.
sealed class RouteWait:Glass {
 readonly Timer animation=new Timer{Interval=20};
 readonly Stopwatch elapsed=new Stopwatch();
 Rectangle game;
 int settled;
 public int Revision{get;private set;}
 public bool Armed{get;private set;}
 public bool Waiting{get{return elapsed.IsRunning;}}
 public bool Active{get{return Armed||Waiting;}}
 public RouteWait(){
  animation.Tick+=delegate{PaintStep();};
 }
 public void Reset(){
  if(Active)Revision++;
  animation.Stop();elapsed.Reset();settled=0;
  Armed=false;game=Rectangle.Empty;
  if(Visible)Hide();
 }
 protected override void Dispose(bool disposing){
  if(disposing){animation.Stop();animation.Dispose();}
  base.Dispose(disposing);
 }
 internal void Advance(Rectangle rect,bool enabled){
  if(Active&&(!enabled||rect.IsEmpty||rect!=game))Reset();
 }
 internal bool Observe(Rectangle rect,bool forward,bool surface){
  if(rect.IsEmpty)return false;
  if(forward){
   if(!Armed||rect!=game){
    Reset();game=rect;Armed=true;Revision++;
   }
   return false;
  }
  if(!Armed||rect!=game||surface)return false;
  Armed=false;Revision++;elapsed.Restart();
  PaintStep();
  if(Waiting)animation.Start();
  return true;
 }
 // A blank/fading frame is not evidence that the next screen is a different one.
 internal void OnScene(bool mini,bool other,bool sceneVisible){
  if(!Waiting)return;
  if(mini){settled=0;return;}
  if(other){Reset();return;}
  if(!sceneVisible){settled=0;return;}
  if(elapsed.ElapsedMilliseconds>=450&&++settled>=3)Reset();
 }
 internal void OnPresented(Route route,bool shown){
  if(!Waiting||!shown)return;
  if(route.HasPick||route.NeedsMapRepair)Reset();
 }
 internal static Rectangle RingBounds(Rectangle area){
  float z=Math.Min(area.Width/2560f,area.Height/1440f)*Skin.N09.K("scale");
  int d=Math.Max(1,(int)Math.Round(56*z));
  return new Rectangle(area.X+(area.Width-d)/2,area.Y+(area.Height-d)/2,d,d);
 }
 internal static void PaintRing(Bitmap image,long ms){
  using(var g=Graphics.FromImage(image)){
   g.Clear(Color.Transparent);
   g.SmoothingMode=SmoothingMode.AntiAlias;
   g.PixelOffsetMode=PixelOffsetMode.HighQuality;
   g.ScaleTransform(image.Width/56f,image.Height/56f);
   var s=Skin.N09;
   float stroke=3+s.I("stroke")*2;
   float angle=-90+(ms%800)*.45f;
   using(var pen=new Pen(s.C("edge"),stroke)){
    for(int i=0;i<10;i++){
     pen.Color=Color.FromArgb((int)Math.Round(255*(1-i*.092)),s.C("edge"));
     g.DrawArc(pen,stroke/2,stroke/2,56-stroke,56-stroke,angle-i*36,24.48f);
    }
   }
  }
 }
 void PaintStep(){
  if(!Waiting)return;
  if(TargetWindow.Active()!=game){Reset();return;}
  var r=RingBounds(game);
  if(Bounds!=r)Bounds=r;
  if(!OverlayLayer.PresentCanvas(this,canvas,image=>PaintRing(image,elapsed.ElapsedMilliseconds))){Reset();return;}
  if(!Visible)Show();
 }
}


static class Badge {
 // Keep the progress fraction in its own color without losing trailing guidance.
 static void HintText(Graphics g,Rectangle cell,string label,Font font,Color color,float scale,StringFormat fmt,Skin s){
  int slash=label.StartsWith("앵커 ")?label.IndexOf("/3개",StringComparison.Ordinal):-1;
  int start=slash;
  while(start>0&&Char.IsDigit(label[start-1]))start--;
  if(start==slash){RouteMark.Text(g,cell,label,font,color,scale,fmt,s);return;}
  using(var run=StringFormat.GenericTypographic){
   run.LineAlignment=StringAlignment.Center;
   run.FormatFlags|=StringFormatFlags.NoWrap|StringFormatFlags.MeasureTrailingSpaces;
   var spans=new[]{label.Substring(0,start),label.Substring(start,slash+3-start),label.Substring(slash+3)};
   int right=cell.Right;
   for(int i=0;i<spans.Length;i++){
    if(spans[i].Length==0||cell.X>=right)continue;
    cell.Width=right-cell.X;
    RouteMark.Text(g,cell,spans[i],font,i==1?s.C("lit"):color,scale,fmt,s);
    cell.X+=(int)Math.Round(g.MeasureString(spans[i],font,Int32.MaxValue,run).Width);
   }
  }
 }
 // The full map and minimap share the same strip. Wrap only between complete fields.
 static void PaintHint(Graphics g,Rectangle r,Route path,Font font,float scale,List<Rectangle> tags){
  var s=Skin.N03;var anchor=Skin.N04;Color mint=s.C("on"),amber=s.C("off");
  Color accent=path.Global?mint:amber;
  int pad=(int)Math.Ceiling(s.I("pad")*scale),gap=(int)Math.Ceiling(s.I("gap")*scale);
  int x=r.Left+(int)(r.Width*.024),y=r.Top+(int)(r.Height*(path.Mini?.61:.146));
  int limit=Math.Max(1,r.Width-2*(x-r.Left)-2*pad);
  int row=(int)Math.Ceiling(Math.Max(s.I("height"),s.I("font")+10)*scale),icon=(int)Math.Ceiling(24*scale*anchor.K("icon"));
  var hint=String.IsNullOrEmpty(path.GoalText)?path.Hint:path.Hint.Replace(path.GoalText,path.GoalText.Replace(" / ","  ·  "));
  var parts=hint.Split(new[]{"  ·  "},StringSplitOptions.RemoveEmptyEntries);
  var cells=new List<Rectangle>();
  int left=0,line=0,width=0;
  using(var fmt=new StringFormat{LineAlignment=StringAlignment.Center,FormatFlags=StringFormatFlags.NoWrap,Trimming=StringTrimming.EllipsisCharacter})
  using(var edge=new Pen(s.C("divider"),Math.Max(1f,scale))){
   foreach(string part in parts){
    int w=Math.Min(limit,(int)Math.Ceiling(g.MeasureString(part,font).Width)+(part.StartsWith("카오스 앵커")?icon:0));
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
   RouteMark.Frame(g,box,accent,scale,s);
   for(int i=0;i<parts.Length;i++){
    var cell=cells[i];cell.Y-=lift;var label=parts[i];int cy=cell.Y+row/2;
    if(cell.X>x+pad){
     int div=cell.X-gap/2;
     g.DrawLine(edge,div,cell.Y+row/4,div,cell.Bottom-row/4);
    }
    Color color=label.EndsWith("개 부족")?anchor.C("warn"):i==0?accent:s.C("text");
    if(label.StartsWith("카오스 앵커")){
     if(label.StartsWith("카오스 앵커 파괴 완료")){
      color=anchor.C("done");
      using(var tick=new Pen(color,Math.Max(2f,scale*2.6f))){
       tick.LineJoin=LineJoin.Round;
       g.DrawLines(tick,new[]{new PointF(cell.X,cy),new PointF(cell.X+5*scale,cy+5*scale),new PointF(cell.X+15*scale,cy-6*scale)});
      }
     }else{
      PriorityPanel.Flame(g,cell.X+icon*.38f,cy,21*scale*anchor.K("icon"),true);
      color=label.StartsWith("카오스 앵커 파괴")?anchor.C("text"):anchor.C("warn");
     }
     cell.X+=icon;cell.Width-=icon;
    }
    HintText(g,cell,label,font,color,scale,fmt,s);
   }
  }
 }
 public static void Paint(Graphics g,Rectangle r,Route path,List<Rectangle> tags=null){
  if(String.IsNullOrEmpty(path.Hint))return;
  var mapArea=path.MapArea.IsEmpty?r:path.MapArea;
  float scale=Math.Max(.72f,Math.Min(1.45f,mapArea.Width/1920f));
  using(var font=new Font("맑은 고딕",Skin.N05.I("font")*scale,Skin.N05.Weight,GraphicsUnit.Pixel)){
   g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
   g.SmoothingMode=SmoothingMode.AntiAlias;
   using(var hintFont=new Font("맑은 고딕",Skin.N03.I("font")*scale,Skin.N03.Weight,GraphicsUnit.Pixel))PaintHint(g,mapArea,path,hintFont,scale,tags);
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
    RouteNotice.DrawWarning(g,RouteNotice.Fit(r,Skin.N10,occupied));
   }
  }
 }
}
#endif
class Glass:Form{
#if !ACHV
 public Route PathMap;
#endif
 [DllImport("user32.dll",SetLastError=true)]
 static extern bool SetWindowDisplayAffinity(IntPtr window,uint affinity);
 public bool Excluded {get;private set;}
 protected override void OnHandleCreated(EventArgs e){
  base.OnHandleCreated(e);
  Excluded=SetWindowDisplayAffinity(Handle,0x11);
 }
#if !ACHV
 internal static bool SameDrawing(Route a,Route b){
  if(a==null||b==null||a.MapArea!=b.MapArea||a.Mini!=b.Mini||a.Global!=b.Global||a.VisibleOnly!=b.VisibleOnly||a.Hint!=b.Hint||
     a.Number!=b.Number||a.StepBase!=b.StepBase||a.Best.Count!=b.Best.Count||
     !a.Arrows.SequenceEqual(b.Arrows)||!a.FirstNumbers.SequenceEqual(b.FirstNumbers)||!a.SecondNumbers.SequenceEqual(b.SecondNumbers)||
     !a.Top.Select(n=>n.Y).SequenceEqual(b.Top.Select(n=>n.Y))||!a.Second.Select(n=>n.Y).SequenceEqual(b.Second.Select(n=>n.Y)))return false;
  for(int k=0;k<a.Best.Count;k++){
   var p=a.Best[k];var q=b.Best[k];
   if(p.Kind!=q.Kind||p.Shop!=q.Shop||Math.Abs(p.X-q.X)>1.1f/2560||Math.Abs(p.Y-q.Y)>1.1f/1440)return false;
  }
  return true;
 }
#endif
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
#if !ACHV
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
 internal void ReloadSkin(){if(Visible){if(Bounds!=TargetWindow.Active()||!OverlayLayer.PresentCanvas(this,canvas,PaintRoute))Hide();}}
 public void Place(Rectangle r,Route path){
  if(r.IsEmpty||r!=TargetWindow.Active()|| path==null){Hide();return;}
  if(Visible&&Bounds==r&&SameDrawing(PathMap,path))return;
  PathMap=path;
  if(Bounds!=r)Bounds=r;
  if(!OverlayLayer.PresentCanvas(this,canvas,PaintRoute)){Hide();return;}
  if(!Visible)Show();
 }
#endif
}

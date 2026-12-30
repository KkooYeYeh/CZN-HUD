using System;
using System.IO;
using System.Diagnostics;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using System.Threading.Tasks;
using System.Text;
using System.Reflection;
using System.Globalization;
partial class Guide:Form{
 static readonly string Home=Path.Combine(Path.GetDirectoryName(typeof(Guide).Assembly.Location),Storage.Home);
 static readonly Color Navy=Color.FromArgb(20,36,57),Teal=Color.FromArgb(0,111,105),Light=Color.FromArgb(237,243,247);
 internal static void Write(string file,string value){
  string tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
  try{File.WriteAllText(tmp,value,new UTF8Encoding(true));if(File.Exists(file))File.Replace(tmp,file,null);else File.Move(tmp,file);}
  finally{if(File.Exists(tmp))File.Delete(tmp);}
 }
 static Label L(string s,int w=180){return new Label{Width=w,Height=35,TextAlign=ContentAlignment.MiddleLeft,Text=s,Margin=new Padding(3,2,2,2),AutoEllipsis=true};}
 static Button B(string s,Action click,bool main=false){
  var b=new Button{AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,Text=s,Height=34,Padding=new Padding(8,3,8,3),Margin=new Padding(3,2,3,2),BackColor=main?Teal:Color.White,ForeColor=main?Color.White:Navy,FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand};
  b.FlatAppearance.BorderColor=main?Teal:Color.FromArgb(198,211,222);
  b.Click+=delegate{try{click();}catch(Exception ex){Error(ex);}};return b;
 }
 static void Error(Exception e){MessageBox.Show(e.GetBaseException().Message,"CZN Navi",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
 static bool Ask(string s){return MessageBox.Show(s,"CZN Navi",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes;}
 static FlowLayoutPanel Bar(params Control[] a){
  var f=new FlowLayoutPanel{Dock=DockStyle.Fill,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,Padding=new Padding(4,3,4,3),WrapContents=true,Margin=new Padding(0)};
  f.Controls.AddRange(a);return f;
 }
 static TableLayoutPanel Rows(int flexible,params Control[] controls){
  var t=new TableLayoutPanel{Dock=DockStyle.Fill,RowCount=controls.Length,ColumnCount=1,Margin=new Padding(0)};
  t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
  for(int i=0;i<controls.Length;i++){
   t.RowStyles.Add(i==flexible?new RowStyle(SizeType.Percent,100):new RowStyle(SizeType.AutoSize));
   t.Controls.Add(controls[i],0,i);
  }return t;
 }
 static ComboBox Combo(string[] choices,int width,int selected){
  var c=new ComboBox{Width=width,DropDownStyle=ComboBoxStyle.DropDownList,Margin=new Padding(4,7,5,2)};
  c.Items.AddRange(choices);c.SelectedIndex=selected;return c;
 }
 static TextBox Info(){return new TextBox{ReadOnly=true,Multiline=true,ScrollBars=ScrollBars.Vertical,Dock=DockStyle.Fill,BackColor=Color.White,ForeColor=Navy,BorderStyle=BorderStyle.FixedSingle};}
 static Bitmap OpenImage(){
  using(var d=new OpenFileDialog{Filter="게임 화면|*.png;*.jpg;*.jpeg;*.bmp",RestoreDirectory=true}){
   if(d.ShowDialog()!=DialogResult.OK)return null;
   using(var im=Image.FromFile(d.FileName)){
    if((long)im.Width*im.Height>40000000)throw new Exception("이미지가 너무 큽니다.");
    return new Bitmap(im);
   }
  }
 }
 readonly Board map=new Board();
 readonly TileProfile tiles=new TileProfile();
 string Prefs{get{return Path.Combine(Home,"Options.txt");}}
 // Native glyphs can retain the primary monitor's DPI. Measure and paint
 // from the same pixel font as the label, keeping native CheckBox input.
 sealed class OptionBox:CheckBox{
  internal bool Locked;
  const TextFormatFlags Flags=TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix|TextFormatFlags.VerticalCenter;
  int Side{get{return Math.Max(12,(int)Math.Round(Font.Size));}}
  int Gap{get{return Math.Max(3,Side/4);}}
  public OptionBox(){
   BackColor=Light;UseVisualStyleBackColor=false;
   SetStyle(ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw|
    ControlStyles.AllPaintingInWmPaint|ControlStyles.Opaque,true);
   Cursor=Cursors.Hand;
  }
  public override Size GetPreferredSize(Size proposedSize){
   var text=TextRenderer.MeasureText(Text,Font,Size.Empty,Flags);
   return new Size(Side+Gap+text.Width+Padding.Horizontal+4,Math.Max(Font.Height,text.Height)+Padding.Vertical+2);
  }
  protected override void OnPaint(PaintEventArgs e){
   int size=Side,x=Padding.Left+2,y=Padding.Top+(Height-Padding.Vertical-size)/2;
   var g=e.Graphics;
   // CheckBox may reuse a buffer with no background pass. Repaint the
   // entire invalidated region before drawing the glyph, label and focus.
   using(var bg=new SolidBrush(BackColor))g.FillRectangle(bg,e.ClipRectangle);
   if(Locked){
    g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
    OverlayLayer.CheckMark(g,new Rectangle(x,y,size,size),SystemColors.GrayText,true,false);
   }else PaintBox(g,x,y,size,Checked,Enabled,false);
   int left=x+size+Gap;
   TextRenderer.DrawText(g,Text,Font,new Rectangle(left,Padding.Top,Width-left-Padding.Right,Height-Padding.Vertical),Enabled?ForeColor:SystemColors.GrayText,Flags);
   if(Focused&&ShowFocusCues)ControlPaint.DrawFocusRectangle(g,ClientRectangle);
  }
 }
 static void PaintBox(Graphics g,int x,int y,int size,bool marked,bool enabled,bool selected){
   var state=g.Save();
   g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
   Color ink=!enabled?SystemColors.GrayText:marked?Teal:Color.FromArgb(100,119,136);
   float stroke=Math.Max(1f,size/14f),inset=stroke/2f;
   float d=size-stroke,corner=d*.38f;
   using(var path=new System.Drawing.Drawing2D.GraphicsPath()){
    path.AddArc(x+inset,y+inset,corner,corner,180,90);
    path.AddArc(x+inset+d-corner,y+inset,corner,corner,270,90);
    path.AddArc(x+inset+d-corner,y+inset+d-corner,corner,corner,0,90);
    path.AddArc(x+inset,y+inset+d-corner,corner,corner,90,90);path.CloseFigure();
    using(var fill=new SolidBrush(marked?ink:enabled?Color.White:Light))g.FillPath(fill,path);
    using(var border=new Pen(selected?Color.White:ink,stroke))g.DrawPath(border,path);
   }
   if(marked)using(var tick=new Pen(Color.White,size*.13f)){
    tick.StartCap=tick.EndCap=System.Drawing.Drawing2D.LineCap.Round;
    tick.LineJoin=System.Drawing.Drawing2D.LineJoin.Round;
    g.DrawLines(tick,new[]{new PointF(x+size*.22f,y+size*.51f),new PointF(x+size*.42f,y+size*.71f),new PointF(x+size*.79f,y+size*.29f)});
   }
   g.Restore(state);
 }
 static CheckBox Option(string label){return new OptionBox{Text=label,AutoSize=true,Margin=new Padding(10,7,12,6),Checked=true};}
 readonly Label status=L("로컬 모드  ·  파일로만 분석",500),summary=L("",780);
 readonly ComboBox kind=Combo(Route.Names,150,0);
 readonly ComboBox primary=Combo(PriorityPanel.Labels.Skip(1).ToArray(),152,0);
 readonly ComboBox secondary=Combo(PriorityPanel.Labels,152,0);
 readonly ComboBox third=Combo(PriorityPanel.Labels,152,0);
 readonly Glass overlay=new Glass();readonly Timer timer=new Timer{Interval=250};
 readonly Button liveButton;
 readonly CheckBox skipLiveWarning=new OptionBox{
  Name="skipLiveWarning",Text="LIVE 버튼 경고 해제",AutoSize=true,
  BackColor=Navy,ForeColor=Color.White,Margin=new Padding(3,2,3,1)
 };
 readonly CheckBox startInTray=new OptionBox{
  Name="startInTray",Text="트레이로 실행",AutoSize=true,
  BackColor=Navy,ForeColor=Color.White,Margin=new Padding(3,2,3,1)
 };
 static readonly string TrayPreference=Path.Combine(Home,"NavigationTray.txt");
 bool exiting,confirmingExit;
 readonly CornerSwitches corner=new CornerSwitches();
 bool busy,live,wasRunning,setting;int request,epoch;DateTime next,expiry,missingSince,deadline;
 Node from;
 readonly Journey trip=new Journey();
 DateTime lastMap, lastLine;
 readonly ComboBox fontSize=Combo(new[]{"글자 크기  14","글자 크기  16","글자 크기  18","글자 크기  20"},126,1);
 readonly Label title=L("CZN Navi",228);
 // Windows reports physical pixels in per-monitor mode. Keep the main
 // window's layout in 96-DPI units; game overlays already use game pixels.
 [System.Runtime.InteropServices.DllImport("user32.dll")]
 static extern uint GetDpiForWindow(IntPtr window);
 float uiScale=1;
 bool fitting,loaded;
 readonly List<Action> metrics=new List<Action>();
 int Px(int n){return (int)Math.Round(n*uiScale);}
 Padding Scaled(Padding p){return new Padding(Px(p.Left),Px(p.Top),Px(p.Right),Px(p.Bottom));}
 void RememberMetrics(Control root){
  foreach(Control item in root.Controls){
   Control ctl=item;
   var pad=ctl.Padding;var margin=ctl.Margin;int width=ctl.Width,height=ctl.Height;
   metrics.Add(delegate{
    ctl.Margin=Scaled(margin);
    if(!(ctl is TabControl))ctl.Padding=Scaled(pad);
    if(ctl is Label&&!ctl.AutoSize){
     if(ctl.Parent is TableLayoutPanel)ctl.Dock=DockStyle.Fill;
     else if(ctl.Dock==DockStyle.None)ctl.Width=Px(width);
     ctl.Height=Px(height);
    }
   });
   if(ctl is Panel||ctl is TabControl||ctl is TabPage)RememberMetrics(ctl);
  }
 }
 void FitMonitor(int dpi,Rectangle work,Rectangle suggested){
  if(fitting||work.Width<1||work.Height<1)return;
  fitting=true;
  SuspendLayout();
  try{
   int frameW=Width-ClientSize.Width,frameH=Height-ClientSize.Height;
   float factor=Math.Max(1f,Math.Min(5f,dpi/96f));
   // Fit smaller desktops while keeping room for the map and status bar.
   uiScale=Math.Max(.85f,Math.Min(factor,Math.Min((work.Width-frameW)/1020f,(work.Height-frameH)/665f)));
   int maxW=Math.Max(1,work.Width-Px(16)),maxH=Math.Max(1,work.Height-Px(16));
   MinimumSize=new Size(Math.Min(maxW,Px(935)+frameW),Math.Min(maxH,Px(620)+frameH));
   if(WindowState==FormWindowState.Normal){
    bool initial=suggested.IsEmpty;
    int w=initial?Px(1180)+frameW:suggested.Width;
    int h=initial?Px(770)+frameH:suggested.Height;
    w=Math.Max(MinimumSize.Width,Math.Min(w,initial?(int)(work.Width*.96):maxW));
    h=Math.Max(MinimumSize.Height,Math.Min(h,initial?(int)(work.Height*.94):maxH));
    int x=initial?work.Left+(work.Width-w)/2:suggested.Left;
    int y=initial?work.Top+(work.Height-h)/2:suggested.Top;
    Bounds=new Rectangle(Math.Max(work.Left,Math.Min(x,work.Right-w)),Math.Max(work.Top,Math.Min(y,work.Bottom-h)),w,h);
   }
   foreach(var resize in metrics)resize();
   SizeText();
  }finally{ResumeLayout(true);fitting=false;}
 }
 protected override void OnLoad(EventArgs e){
  base.OnLoad(e);
  FitMonitor((int)GetDpiForWindow(Handle),Screen.FromHandle(Handle).WorkingArea,Rectangle.Empty);
  loaded=true;
 }
 protected override void WndProc(ref Message message){
  if(message.Msg==0x02E0&&loaded&&!fitting&&message.LParam!=IntPtr.Zero){
   var coords=new int[4];System.Runtime.InteropServices.Marshal.Copy(message.LParam,coords,0,4);
   var box=Rectangle.FromLTRB(coords[0],coords[1],coords[2],coords[3]);
   int dpi=message.WParam.ToInt32()&65535;
   MinimumSize=Size.Empty;
   base.WndProc(ref message);
   FitMonitor(dpi,Screen.FromRectangle(box).WorkingArea,box);
   return;
  }
  base.WndProc(ref message);
 }
 Font uiFont,heading,bold;
 void SizeText(){
  int size=14+2*Math.Max(0,fontSize.SelectedIndex);
  var old=uiFont;var oldH=heading;var oldB=bold;
  // WinForms may retain an existing font when the replacement compares equal.
  if(uiFont==null||uiFont.Size!=Px(size)){
   uiFont=new Font("맑은 고딕",Px(size),FontStyle.Regular,GraphicsUnit.Pixel);
   bold=new Font("맑은 고딕",Px(size),FontStyle.Bold,GraphicsUnit.Pixel);
  }
  if(heading==null||heading.Size!=Px(size+4))heading=new Font("맑은 고딕",Px(size+4),FontStyle.Bold,GraphicsUnit.Pixel);
  SuspendLayout();
  Font=uiFont;title.Font=heading;summary.Font=bold;
  map.PreviewScale=uiScale;
  title.Width=Math.Max(Px(210),TextRenderer.MeasureText(title.Text,heading).Width+Px(10));
  title.Height=Px(Math.Max(40,size+22));
  status.Height=summary.Height=Px(Math.Max(35,size+17));
  foreach(var c in new[]{kind,fontSize,primary,secondary,third,sortieMode,sortieCount}){
   c.Width=c.Items.Cast<string>().Max(s=>TextRenderer.MeasureText(s,uiFont).Width)+Px(45);
   c.DropDownWidth=c.Width;
  }

  foreach(var sw in new[]{navOn})sw.Size=new Size(TextRenderer.MeasureText("전체 꺼짐",uiFont).Width+Px(82),Px(38));
  ResumeLayout(true);PerformLayout();Invalidate(true);
  if(old!=null&&old!=uiFont){old.Dispose();oldB.Dispose();}
  if(oldH!=null&&oldH!=heading)oldH.Dispose();
 }

 // Keep the right-hand control on the first line even when toolbar buttons wrap.
 sealed class ToolbarRow:TableLayoutPanel {
  public override Size GetPreferredSize(Size constraint){
   if(Controls.Count!=2)return base.GetPreferredSize(constraint);
   var left=Controls[0];var right=Controls[1];
   int width=constraint.Width;
   if(width<2||width>50000)width=Parent==null?Width:Parent.ClientSize.Width;
   int budget=Math.Max(1,width-Padding.Horizontal-right.Width-right.Margin.Horizontal);
   int h=left.GetPreferredSize(new Size(budget,0)).Height;
   return new Size(width,Padding.Vertical+Math.Max(h,right.Height+right.Margin.Vertical));
  }
 }
 static TableLayoutPanel Toolbar(FlowLayoutPanel left,Control right){
  var row=new ToolbarRow{ColumnCount=2,RowCount=1,Margin=Padding.Empty,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,Dock=DockStyle.Fill};
  row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
  row.RowStyles.Add(new RowStyle(SizeType.AutoSize));right.Anchor=AnchorStyles.Right|AnchorStyles.Top;
  row.Controls.Add(left,0,0);row.Controls.Add(right,1,0);return row;
 }
 sealed class MasterSwitch:CheckBox{
  public MasterSwitch(string label){
   BackColor=Light;UseVisualStyleBackColor=false;
   AccessibleName=label+" 전체";Checked=true;AutoSize=false;Cursor=Cursors.Hand;Margin=new Padding(8,4,8,2);
   SetStyle(ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
  }
  protected override void OnCheckedChanged(EventArgs e){
   Text=Checked?"전체 켜짐":"전체 꺼짐";base.OnCheckedChanged(e);Invalidate();
  }
  protected override void OnPaint(PaintEventArgs e){
   var g=e.Graphics;
   g.Clear(BackColor);
   g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
   int h=Height*2/3,x=Width-h*2-4,y=(Height-h)/2,gap=Math.Max(2,h/9);
   Color ink=Checked?Teal:Color.FromArgb(84,99,115);
   TextRenderer.DrawText(g,Text,Font,new Rectangle(0,0,x-gap*3,Height),ink,TextFormatFlags.Right|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine);
   using(var brush=new SolidBrush(ink)){
    g.FillEllipse(brush,x,y,h,h);g.FillEllipse(brush,x+h,y,h,h);g.FillRectangle(brush,x+h/2,y,h,h);
   }
   g.FillEllipse(Brushes.White,x+gap+(Checked?h:0),y+gap,h-2*gap,h-2*gap);
   if(Focused&&ShowFocusCues)ControlPaint.DrawFocusRectangle(g,ClientRectangle);
  }
 }
 readonly MasterSwitch navOn=new MasterSwitch("네비게이션");
 readonly Dictionary<MasterSwitch,Control[]> featureControls=new Dictionary<MasterSwitch,Control[]>();
 Button resetMap;
 Control FeaturePage(MasterSwitch toggle,Control body){
  var scroll=new Panel{Dock=DockStyle.Fill,AutoScroll=true,Margin=Padding.Empty};
  scroll.Controls.Add(body);
  bool resizing=false;
  Action resize=()=>{
   if(resizing||!scroll.Visible||scroll.ClientSize.Width<100)return;
   resizing=true;
   try{
    int w=scroll.ClientSize.Width;
    int min=body.Controls.Cast<Control>().Sum(c=>c.Margin.Vertical+(c is Board||c.MinimumSize.Height>0?Px(155):c.GetPreferredSize(new Size(w-c.Margin.Horizontal,0)).Height));
    if(scroll.AutoScrollMinSize.Height!=min)scroll.AutoScrollMinSize=new Size(0,min);
   }finally{resizing=false;}
  };
  scroll.Resize+=delegate{resize();};body.Layout+=delegate{resize();};
  scroll.VisibleChanged+=delegate{resize();};
  var first=(TableLayoutPanel)body.Controls[0];
  featureControls[toggle]=body.Controls.Cast<Control>().Skip(1).Concat(new[]{first.Controls[0]}).ToArray();
  return scroll;
 }
 void SyncFeatures(){
  foreach(var group in featureControls)foreach(var c in group.Value)c.Enabled=group.Key.Checked;
  resetMap.Enabled=navOn.Checked;EnableGoals();
  liveButton.Enabled=navOn.Checked;
 }
 void SetFeature(object sender,EventArgs e){
  SyncFeatures();epoch++;next=DateTime.MinValue;
  var sw=(MasterSwitch)sender;
  if(sw==navOn){
   overlay.Hide();priorityPanel.Dismiss();expiry=lastMap=lastLine=DateTime.MinValue;
   routeWait.Reset();trip.Clear();from=null;
  }
  if(!navOn.Checked&&live)StopLive();
  status.Text=navOn.Checked?"네비게이션 켜짐":"네비게이션 꺼짐";
  try{SavePrefs();}catch(Exception ex){status.Text="설정 저장 실패  ·  "+ex.Message;}
 }
 void ResetTrip(){
  epoch++;routeWait.Reset();trip.Clear();priorityPanel.Dismiss();overlay.Hide();expiry=DateTime.MinValue;next=DateTime.MinValue;
  status.Text=live?"이전 지도 삭제  ·  M으로 새 지도를 열어 주세요.":"실시간 지도 기록을 비웠습니다.";
 }
 static void PrepareStorage(){
  try{
   Directory.CreateDirectory(Home);
   string test=Path.Combine(Home,Guid.NewGuid().ToString("N")+".tmp");
   using(var f=new FileStream(test,FileMode.CreateNew,FileAccess.Write,FileShare.None,4096,FileOptions.DeleteOnClose)){
    f.WriteByte(0);
   }
  }catch(Exception e){
   if(!(e is UnauthorizedAccessException||e is IOException))throw;
   throw new IOException("실행 파일 옆에 기록을 저장할 수 없습니다.\r\n압축을 풀고 쓰기 권한이 있는 곳으로 프로그램 폴더 전체를 옮겨 주세요.\r\n\r\n"+Home);
  }
 }
 public Guide(){
  Icon=System.Drawing.Icon.ExtractAssociatedIcon(typeof(Guide).Assembly.Location);
  Storage.Upgrade(Home);
  PrepareStorage();
  MigrateNavigation();
  Text=Edition.Caption;
  Font=new Font("맑은 고딕",16,GraphicsUnit.Pixel);ForeColor=Navy;BackColor=Light;
  AutoScaleMode=AutoScaleMode.None;
  StartPosition=FormStartPosition.CenterScreen;MinimumSize=new Size(935,640);ClientSize=new Size(1180,770);
  title.ForeColor=Color.White;title.Height=40;
  liveButton=B("실시간 켜기",()=>ToggleLive(false),true);
  liveButton.Anchor=AnchorStyles.Left|AnchorStyles.Right;
  var liveColumn=new FlowLayoutPanel{FlowDirection=FlowDirection.TopDown,WrapContents=false,
   AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,Margin=Padding.Empty};
  liveColumn.Controls.AddRange(new Control[]{liveButton,skipLiveWarning});
  corner.Toggle=ToggleCorner;
  resetMap=B("지도 다시 읽기",ResetTrip);
  var launchColumn=new FlowLayoutPanel{FlowDirection=FlowDirection.TopDown,WrapContents=false,
   AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,Margin=Padding.Empty};
  launchColumn.Controls.AddRange(new Control[]{resetMap,startInTray});
  var header=Toolbar(Bar(title,liveColumn,launchColumn,B("도움말",()=>MessageBox.Show("1. 우선순위를 정하고 실시간 켜기를 누르세요.\r\n2. 게임에서 M을 눌러 지도를 열고 보스까지 천천히 넘기세요.\r\n3. 지도 연결 완료가 뜨면 M으로 닫고 초록색 경로를 따라가세요.\r\n\r\n전체 지도 오른쪽 아래에서 순위와 출격 모드를 바꾸고 적용하세요.\r\n안내가 어긋나면 M으로 현재 위치를 다시 보여 주세요.\r\n\r\n편성 전에 실시간 인식을 켜세요. ‘전투원 편성’과 카오스 ‘팀 편성’을 인식하면 이전 지도와 앵커 수가 초기화됩니다.\r\n카오스에서는 ‘출격 모드’가 잠깁니다. 일반 출격의 ‘전투원 편성’을 인식하면 기존 설정이 복원됩니다.\r\n\r\n톱니바퀴로 창을 열고 LIVE로 인식을 켜거나 끕니다.\r\n트레이 우클릭 → 종료는 즉시 종료됩니다.",Text))),fontSize);
  header.BackColor=Navy;header.Padding=new Padding(10,9,10,9);
  status.Dock=DockStyle.Fill;status.Margin=new Padding(13,2,6,4);status.ForeColor=Teal;
  Controls.Add(Rows(1,header,FeaturePage(navOn,MapPanel()),status));
  RememberMetrics(this);ReadPrefs();LoadNavigation();SyncFeatures();SizeText();fontSize.SelectedIndexChanged+=delegate{SizeText();};
  navOn.CheckedChanged+=SetFeature;priorityPanel.Commit=CommitRanks;priorityPanel.Trip=trip;priorityPanel.UseMeals=()=>tiles.SeasonMeals;
  try{startInTray.Checked=File.Exists(TrayPreference)&&File.ReadAllText(TrayPreference).Trim()=="1";}
  catch(Exception ex){status.Text="트레이 설정 읽기 실패  ·  "+ex.Message;}
  startInTray.Click+=delegate{
   try{Write(TrayPreference,startInTray.Checked?"1":"0");}
   catch(Exception ex){startInTray.Checked=!startInTray.Checked;status.Text="트레이 설정 저장 실패  ·  "+ex.Message;return;}
   if(startInTray.Checked)ShowTrayNotice();
  };
  skipLiveWarning.CheckedChanged+=delegate{
   try{SavePrefs();}catch(Exception ex){status.Text="설정 저장 실패  ·  "+ex.Message;}
  };
  FormClosing+=delegate(object sender,FormClosingEventArgs e){
   if(!exiting&&e.CloseReason==CloseReason.UserClosing){
    if(startInTray.Checked){e.Cancel=true;Hide();return;}
   }
   timer.Stop();epoch++;corner.Dispose();overlay.Dispose();priorityPanel.Dispose();routeWait.Dispose();try{SavePrefs();}catch(Exception ex){Error(ex);}};
  timer.Tick+=delegate{try{TickLive();}catch(Exception ex){StopLive();status.Text=ex.Message;}};timer.Start();
 }
 void ReadPrefs(){
  try{
   if(!File.Exists(Prefs))return;string[] a=File.ReadAllLines(Prefs);
   if(a.Length>0&&!String.IsNullOrWhiteSpace(a[0]))legacyWeights=a[0];
   int size;if(a.Length>3&&Int32.TryParse(a[3],out size)&&size>=0&&size<4)fontSize.SelectedIndex=size;
   LoadRanks(a.Length>1?a[1]:"0,0,0,1,0");
   if(a.Length>4)navOn.Checked=a[4]!="0";
   skipLiveWarning.Checked=a.Length>5&&a[5]=="1";
   if(a.Length>2){route.Read(a[2]);Calculate();}
  }catch{status.Text="저장된 옵션을 읽지 못했습니다. 값을 확인하세요.";}
 }
 void SavePrefs(){
  SaveNavigation();
  Write(Prefs,legacyWeights+"\r\n"+RankPrefs()+"\r\n"+route.Save()+"\r\n"+fontSize.SelectedIndex+"\r\n"+(navOn.Checked?"1":"0")+"\r\n"+(skipLiveWarning.Checked?"1":"0"));}
 void ToggleLive(bool fromOverlay){
  if(live)StopLive();else EnableLive(fromOverlay);
 }
 void ShowTrayNotice(){
  MessageBox.Show(this,"창을 닫아도 프로그램은 종료되지 않고 트레이로 이동합니다.\r\n다음 실행부터는 트레이로 시작합니다.\r\n\r\n트레이 아이콘이나 게임 화면의 톱니바퀴를 누르면 창이 다시 열립니다.\r\n트레이 아이콘을 우클릭해 ‘종료’를 선택하면 즉시 종료됩니다.",
   "트레이로 실행",MessageBoxButtons.OK,MessageBoxIcon.Information);
 }
 void ExitProgram(){
  exiting=true;
  try{Close();}finally{exiting=false;}
 }
 void ConfirmExit(){
  if(confirmingExit||exiting)return;
  confirmingExit=true;
  try{
   string prompt="CZN Navi을 종료할까요?";
   if(Ask(prompt)&&!IsDisposed)ExitProgram();
  }finally{confirmingExit=false;}
 }
 void RestoreMainWindow(){
  if(IsDisposed||Disposing||!Enabled)return;
  if(WindowState==FormWindowState.Minimized)WindowState=FormWindowState.Normal;
  if(!Visible)Show();
  BringToFront();Activate();
 }
 ContextMenu CreateTrayMenu(){
  var menu=new ContextMenu();
  menu.MenuItems.Add("종료",delegate{
   if(!exiting&&!IsDisposed&&!Disposing)ExitProgram();
  });
  return menu;
 }
 void RunApp(){
  using(var menu=CreateTrayMenu())
  using(var tray=new NotifyIcon{ContextMenu=menu,Text="CZN Navi",Icon=Icon}){
   tray.MouseClick+=delegate(object sender,MouseEventArgs e){
    if(e.Button==MouseButtons.Left)RestoreMainWindow();
   };
   startInTray.CheckedChanged+=delegate{tray.Visible=startInTray.Checked;};
   tray.Visible=startInTray.Checked;
   if(!startInTray.Checked){Application.Run(this);return;}
   // A close request can come from the overlay before the main form is first shown.
   if(!IsHandleCreated)CreateHandle();
   FormClosed+=delegate{Application.ExitThread();};
   Application.Run();
  }
 }
 void ToggleCorner(int index){
  if(IsDisposed||Disposing||!Enabled)return;
  try{
   if(index==0)ToggleLive(true);
   else if(index==CornerSwitches.Gear)RestoreMainWindow();
   else if(index==CornerSwitches.Exit)ConfirmExit();
  }catch(Exception ex){Error(ex);}
  if(!IsDisposed)corner.Place(TargetWindow.Active(),live,navOn.Checked,false);
 }
 void EnableLive(bool fromOverlay=false){
  if(!navOn.Checked)return;
  string enabled="네비게이션";
  if(!(fromOverlay&&skipLiveWarning.Checked)&&!Ask(enabled+" 기능을 켭니다.\r\n게임이 앞에 있을 때만 화면을 읽습니다. 화면은 저장하거나 전송하지 않습니다."+
   "\r\n\r\n운영사의 오버레이 허용 여부는 확인되지 않았습니다. 실시간 인식을 켤까요?"))return;
  priorityPanel.Dismiss();  routeWait.Reset();trip.Clear();overlay.Hide();epoch++;live=true;expiry=DateTime.MinValue;next=DateTime.MinValue;wasRunning=false;
  deadline=DateTime.UtcNow.AddMinutes(45);liveButton.Text="실시간 끄기";
  status.Text="게임 대기  ·  카제나가 앞에 있을 때만 읽습니다.";WindowState=FormWindowState.Minimized;
 }
 void StopLive(){priorityPanel.Dismiss();routeWait.Reset();trip.Clear();epoch++;live=false;expiry=DateTime.MinValue;liveButton.Text="실시간 켜기";overlay.Hide();status.Text="화면 인식 중지  ·  파일 모드";}
 [STAThread]static int Main(string[] args){
  TargetWindow.SetProcessDpiAwarenessContext(new IntPtr(-4));
  Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
  try{
   string reason=AppSession.Run(delegate{using(var form=new Guide()){form.RunApp();}});
   if(reason!=null)MessageBox.Show(reason,Edition.Name);
  }catch(Exception e){Error(e);return 1;}return 0;
 }
}

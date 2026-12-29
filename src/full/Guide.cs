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
 static string Resource(string name){
  using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
  using(var reader=new StreamReader(stream,Encoding.UTF8))return reader.ReadToEnd();
 }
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
 static void Error(Exception e){MessageBox.Show(e.GetBaseException().Message,Edition.Name,MessageBoxButtons.OK,MessageBoxIcon.Warning);}
 static bool Ask(string s){return MessageBox.Show(s,Edition.Name,MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes;}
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
#if !ACHV
 readonly Board view=new Board(),map=new Board();
#else
 readonly Board view=new Board();
#endif
 readonly TextBox info=Info(),words=Info();readonly TabControl tabs=new TabControl{Dock=DockStyle.Fill,Padding=new Point(21,9)};
 readonly DataGridView grid=new DataGridView{Dock=DockStyle.Fill,AllowUserToAddRows=true,AllowUserToDeleteRows=true,AutoSizeRowsMode=DataGridViewAutoSizeRowsMode.AllCells,RowHeadersWidth=32,BackgroundColor=Light,BorderStyle=BorderStyle.None,GridColor=Color.Gainsboro};
 // Native glyphs can retain the primary monitor's DPI. Measure and paint
 // from the same pixel font as the label, keeping native CheckBox input.
 sealed class OptionBox:CheckBox{
  internal bool Locked=false;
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
 sealed class StatusCell:DataGridViewCheckBoxCell{
  static Rectangle Glyph(Size area,Font font){
   int side=Math.Min(Math.Min(area.Width,area.Height)-2,Math.Max(12,(int)Math.Round(font.Size)));
   return side<=0?Rectangle.Empty:new Rectangle((area.Width-side)/2,(area.Height-side)/2,side,side);
  }
  protected override Rectangle GetContentBounds(Graphics graphics,DataGridViewCellStyle style,int rowIndex){
   if(DataGridView==null||rowIndex<0||ColumnIndex<0)return Rectangle.Empty;
   return Glyph(GetSize(rowIndex),style.Font);
  }
  protected override void Paint(Graphics graphics,Rectangle clip,Rectangle bounds,int rowIndex,DataGridViewElementStates state,
   object value,object formatted,string error,DataGridViewCellStyle style,DataGridViewAdvancedBorderStyle border,DataGridViewPaintParts parts){
   base.Paint(graphics,clip,bounds,rowIndex,state,value,formatted,error,style,border,parts&~DataGridViewPaintParts.ContentForeground);
   if((parts&DataGridViewPaintParts.ContentForeground)==0)return;
   var box=Glyph(bounds.Size,style.Font);
   if(box.IsEmpty)return;
   box.Offset(bounds.Location);
   PaintBox(graphics,box.X,box.Y,box.Width,formatted is bool&&(bool)formatted,DataGridView.Enabled,(state&DataGridViewElementStates.Selected)!=0);
  }
 }
 static CheckBox Option(string label){return new OptionBox{Text=label,AutoSize=true,Margin=new Padding(10,7,12,6),Checked=true};}
 static readonly int[] NoticeSeconds={0,4,10,20,30};
 readonly ComboBox doneTime=Combo(new[]{"시간 제한 없음","4초","10초","20초","30초"},176,0);
 int DoneSeconds{get{return NoticeSeconds[Math.Max(0,doneTime.SelectedIndex)];}}
 readonly CheckBox allTasks=Option("전체 도전과제 감지"),warnDone=Option("이미 완료된 과제 경고");
 readonly CheckBox autoCheck=Option("완료 알림 자동 체크");
 readonly CheckBox hold=Option("응답 전까지 표시 유지");
 readonly CheckBox counts=Option("남은 과제 수");
 readonly ComboBox chaos=Combo(new[]{"자동 인식"},190,0);
 bool reloading;
 void ReloadChaos(){
  string prior=chaos.Text;reloading=true;
  try{
   chaos.Items.Clear();chaos.Items.Add("자동 인식");
   chaos.Items.AddRange(rules.Where(Goal.Area).Select(r=>r[1]).Distinct().OrderBy(x=>x).ToArray());
   chaos.SelectedIndex=Math.Max(0,chaos.Items.IndexOf(prior));
  }finally{reloading=false;}
 }
 List<string[]> RecognitionRules(){
  string selected=chaos.SelectedIndex>0?chaos.Text:"";
  return rules.Where(a=>Goal.Local(a)&&(selected==""||a[1]==selected)).ToList();
 }
 string Detect(List<Line> input,Size size,out string scope){
  string selected=chaos.SelectedIndex>0?chaos.Text:"";
  var valid=selected==""?rules:rules.Where(a=>a[1]==selected).ToList();
  string region=Recognizer.Region(input,size,valid);
  scope=region==""?"":Goal.Resolve(input,rules,region,selected);
  return scope==""?"":region;
 }
 readonly CheckBox topText=Option("상단 과제 안내"),askDone=Option("선택 후 완료 확인"),showDone=Option("완료 과제·구역 표시");
 readonly TaskKeyNotice keyNotice=new TaskKeyNotice();
#if FULL
 bool CenterBusy{get{return routeWait.Waiting||overlay.Visible&&overlay.PathMap!=null&&overlay.PathMap.WarnDisconnected;}}
#else
 bool CenterBusy{get{return false;}}
#endif
 readonly KeyboardTaskPanel panel=new KeyboardTaskPanel();
 readonly TaskPanel preview=new TaskPanel();
 readonly RoomPanel roomPanel=new RoomPanel();
 readonly Label status=L("로컬 모드  ·  파일로만 분석",500),summary=L("",780);
#if !ACHV
 readonly ComboBox kind=Combo(Route.Names,150,0);
 readonly ComboBox primary=Combo(PriorityPanel.Labels.Skip(1).ToArray(),152,0);
 readonly ComboBox secondary=Combo(PriorityPanel.Labels,152,0);
 readonly ComboBox third=Combo(PriorityPanel.Labels,152,0);
#else
 string legacyWeights=String.Join(",",Route.Presets[0]);
#endif
#if !ACHV
 readonly Glass overlay=new Glass();readonly Timer timer=new Timer{Interval=250};
#else
 readonly Timer timer=new Timer{Interval=250};
#endif
 readonly Button liveButton;
 readonly CheckBox skipLiveWarning=new OptionBox{
  Name="skipLiveWarning",Text="LIVE 버튼 경고 해제",AutoSize=true,
  BackColor=Navy,ForeColor=Color.White,Margin=new Padding(3,2,3,1)
 };
 readonly CheckBox startInTray=new OptionBox{
  Name="startInTray",Text="트레이로 실행",AutoSize=true,
  BackColor=Navy,ForeColor=Color.White,Margin=new Padding(3,2,3,1)
 };
 static readonly string TrayPreference=Path.Combine(Home,"AchievementsTray.txt");
 bool exiting,confirmingExit,startOcrChecked;
 readonly CornerSwitches corner=new CornerSwitches();
 List<Line> lines=new List<Line>(); List<string[]> rules;
#if !ACHV
 bool busy,live,wasRunning,dirty,setting;int request,epoch;DateTime next,expiry,missingSince,deadline;
#else
 bool busy,live,wasRunning,dirty;int request,epoch;DateTime next,expiry,missingSince,deadline;
#endif
#if !ACHV
 Node from;
#endif
#if !ACHV
 readonly Journey trip=new Journey();
#endif
#if !ACHV
 DateTime lastMap, lastLine;
#endif
 readonly ComboBox fontSize=Combo(new[]{"글자 크기  14","글자 크기  16","글자 크기  18","글자 크기  20"},126,1);
 readonly Label title=L(Edition.Name,228);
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
    if(ctl is Panel&&!(ctl is TableLayoutPanel)&&!(ctl is FlowLayoutPanel)&&ctl.Controls.Contains(words))
     ctl.Height=Px(146);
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
  if(!startOcrChecked)FirstOcrCheck();loaded=true;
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
  foreach(var label in helpTitles)label.Font=bold;
#if !ACHV
  map.PreviewScale=uiScale;
#endif
  title.Width=Math.Max(Px(210),TextRenderer.MeasureText(title.Text,heading).Width+Px(10));
  title.Height=Px(Math.Max(40,size+22));
  status.Height=summary.Height=Px(Math.Max(35,size+17));
  grid.DefaultCellStyle.Font=uiFont;grid.ColumnHeadersDefaultCellStyle.Font=bold;
  grid.DefaultCellStyle.Padding=Scaled(new Padding(3,5,3,5));grid.RowHeadersWidth=Px(32);
  grid.ColumnHeadersHeight=Px(Math.Max(38,size*2+4));
  int[] widths={Math.Max(70,size*3+18),145,163,200,310,175,152,360};
  for(int i=0;i<widths.Length;i++)grid.Columns[i].Width=Px(widths[i]);
  seasonPick.Width=Px(230);seasonName.Width=Px(240);
  seasonPick.DropDownWidth=Math.Max(seasonPick.Width,seasonPick.Items.Cast<string>().Select(s=>TextRenderer.MeasureText(s,uiFont).Width+Px(45)).DefaultIfEmpty(0).Max());
  chaos.Width=Px(190);
  chaos.DropDownWidth=Math.Max(chaos.Width,chaos.Items.Cast<string>().Max(s=>TextRenderer.MeasureText(s,uiFont).Width)+Px(45));
#if !ACHV
  foreach(var c in new[]{kind,fontSize,primary,secondary,third,sortieMode,sortieCount,doneTime,badgePick,mealPick,diamondPick}){
#else
  foreach(var c in new[]{fontSize,doneTime}){
#endif
   c.Width=c.Items.Cast<string>().Max(s=>TextRenderer.MeasureText(s,uiFont).Width)+Px(45);
   c.DropDownWidth=c.Width;
  }

  foreach(var sw in new[]{navOn,tasksOn})sw.Size=new Size(TextRenderer.MeasureText("전체 꺼짐",uiFont).Width+Px(82),Px(38));
  tasksOn.Size=adminOn.Size=new Size(Math.Max(tasksOn.Width,TextRenderer.MeasureText(adminOn.Text,uiFont).Width+Px(82)),tasksOn.Height);
  taskQuery.Width=Px(148);
  matchCount.Width=Px(64);
  totals.Width=TextRenderer.MeasureText(totals.Text,uiFont).Width+Px(16);
  tabs.Padding=new Point(Px(size>=18?11:16),Px(7));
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
   if(AutoCheck)Text=Checked?"전체 켜짐":"전체 꺼짐";
   base.OnCheckedChanged(e);Invalidate();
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
 readonly MasterSwitch navOn=new MasterSwitch("네비게이션"),tasksOn=new MasterSwitch("도전과제");
 // The switch reflects this process's actual privilege. A cancelled prompt
 // must never change the display or become a saved startup preference.
 readonly MasterSwitch adminOn=new MasterSwitch("관리자 권한"){
  Name="adminOn",AccessibleName="관리자 권한",AutoCheck=false,Text="관리자 권한",
  Checked=!CornerSwitches.ShowLock,
  AccessibleDescription=CornerSwitches.ShowLock?"관리자 권한으로 재실행":"일반 권한으로 재실행"
 };
 readonly Dictionary<MasterSwitch,Control[]> featureControls=new Dictionary<MasterSwitch,Control[]>();
#if !ACHV
 Button resetMap;
#endif
 void FeaturePage(string label,MasterSwitch toggle,Control body){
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
    featureControls[toggle]=body.Controls.Cast<Control>().Skip(1)
   .Select(c=>c==adminOn.Parent?c.Controls[0]:c).Concat(new[]{first.Controls[0]}).ToArray();
  Page(label,scroll);
 }
 void SyncFeatures(){
  foreach(var group in featureControls)foreach(var c in group.Value)c.Enabled=group.Key.Checked;
#if !ACHV
  resetMap.Enabled=navOn.Checked;EnableGoals();
#endif
  SyncOcrControls();
 }
 void SetFeature(object sender,EventArgs e){
  if(changing||loadingOptions)return;
  SyncFeatures();epoch++;next=DateTime.MinValue;
  var sw=(MasterSwitch)sender;
#if !ACHV
  if(sw==navOn){
   overlay.Hide();priorityPanel.Dismiss();expiry=lastMap=lastLine=DateTime.MinValue;
   routeWait.Reset();trip.Clear();from=null;
  }else{
#else
  {
#endif
   if(pendingSave!=null)FinishAnswer(false);
   request++;ClearRewards();panel.Hide();alerts.Hide();ClearToasts();roomPanel.Forget();RoomEvidence("","");nextRoomScan=DateTime.MinValue;
   var v=hold.Checked?inbox.Current:panel.Visit;
   if(v!=null)v.Review.Invalidate();
  }
  if(!Tracking&&!navOn.Checked&&live)StopLive();
  status.Text=liveButton.Enabled?sw.AccessibleName+" "+(sw.Checked?"켜짐":"꺼짐")+(live?"  ·  실시간 인식 중":"  ·  파일 모드"):tasksOn.Checked?"도전과제 자동 인식에 한국어 OCR이 필요합니다.":"사용할 기능의 스위치를 켜세요.";
  try{SavePrefs();}catch(Exception ex){status.Text="설정 저장 실패  ·  "+ex.Message;}
 }
 readonly TextBox taskQuery=new TextBox{AccessibleName="도전과제 검색",Name="taskQuery",Width=215,Margin=new Padding(3,6,3,1)};
 readonly CheckBox unfinishedOnly=new OptionBox{Name="unfinishedOnly",Text="미완료 과제만 보기",AutoSize=true,Margin=new Padding(9,8,4,2)};
 readonly Label matchCount=L("",88);
 bool refreshFilterPending;
 void RefreshAfterEdit(){
  // The grid must finish committing the active cell before we can hide its row.
  if(refreshFilterPending||!grid.IsHandleCreated||(!unfinishedOnly.Checked&&taskQuery.Text.Trim().Length==0))return;
  refreshFilterPending=true;
  grid.BeginInvoke((Action)delegate{
   refreshFilterPending=false;
   if(!IsDisposed&&!grid.IsDisposed&&(unfinishedOnly.Checked||taskQuery.Text.Trim().Length!=0))FilterTasks(true);
  });
 }
 void FilterTasks(bool preservePosition=false){
  string term=taskQuery.Text.Trim();
  bool filtered=term.Length!=0||unfinishedOnly.Checked;
  int count=0,first=-1;
  grid.SuspendLayout();
  try{
   if(!preservePosition)grid.CurrentCell=null;
   grid.AllowUserToAddRows=!filtered;
   foreach(DataGridViewRow row in grid.Rows){
    if(row.IsNewRow)continue;
    bool show=(!unfinishedOnly.Checked||!Object.Equals(row.Cells[0].Value,true))&&
      (term.Length==0||Convert.ToString(row.Cells[3].Value).IndexOf(term,StringComparison.OrdinalIgnoreCase)>=0);
    if(!show&&grid.CurrentRow==row)grid.CurrentCell=null;
    if(row.Visible!=show)row.Visible=show;
    if(show){if(first<0)first=row.Index;count++;}
   }
   if(!preservePosition&&first>=0&&grid.IsHandleCreated&&grid.Visible)grid.FirstDisplayedScrollingRowIndex=first;
   matchCount.Text=filtered?count+"건":"";
   matchCount.ForeColor=count==0?Color.Firebrick:Teal;
  }finally{grid.ResumeLayout();}
 }
 bool loadingOptions;

 void ResetTrip(){
#if !ACHV
  epoch++;routeWait.Reset();trip.Clear();priorityPanel.Dismiss();overlay.Hide();expiry=DateTime.MinValue;next=DateTime.MinValue;
#else
  epoch++;next=DateTime.MinValue;
#endif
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
  InitBooks();LoadChoiceLog();Font=new Font("맑은 고딕",16,GraphicsUnit.Pixel);ForeColor=Navy;BackColor=Light;
  AutoScaleMode=AutoScaleMode.None;
  StartPosition=FormStartPosition.CenterScreen;MinimumSize=new Size(935,640);ClientSize=new Size(1180,770);
  title.ForeColor=Color.White;title.Height=40;
  liveButton=B("실시간 켜기",()=>ToggleLive(false),true);
  liveButton.Anchor=AnchorStyles.Left|AnchorStyles.Right;
  var liveColumn=new FlowLayoutPanel{FlowDirection=FlowDirection.TopDown,WrapContents=false,
   AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,Margin=Padding.Empty};
  liveColumn.Controls.AddRange(new Control[]{liveButton,skipLiveWarning});
  corner.Toggle=ToggleCorner;
#if !ACHV
  resetMap=B("지도 다시 읽기",ResetTrip);
  var launchColumn=new FlowLayoutPanel{FlowDirection=FlowDirection.TopDown,WrapContents=false,
   AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,Margin=Padding.Empty};
  launchColumn.Controls.AddRange(new Control[]{resetMap,startInTray});
  var header=Toolbar(Bar(title,liveColumn,launchColumn,B("도움말",()=>tabs.SelectedIndex=4)),fontSize);
#else
  var launchColumn=new FlowLayoutPanel{FlowDirection=FlowDirection.TopDown,WrapContents=false,
   AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,Margin=Padding.Empty};
  launchColumn.Controls.AddRange(new Control[]{B("도움말",()=>tabs.SelectedIndex=tabs.TabCount-1),startInTray});
  var header=Toolbar(Bar(title,liveColumn,launchColumn),fontSize);
#endif
  header.BackColor=Navy;header.Padding=new Padding(10,9,10,9);
  status.Dock=DockStyle.Fill;status.Margin=new Padding(13,2,6,4);status.ForeColor=Teal;
  var col=new TableLayoutPanel{Dock=DockStyle.Fill,RowCount=1,ColumnCount=2,MinimumSize=new Size(0,155)};
  col.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,70));col.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,30));col.RowStyles.Add(new RowStyle(SizeType.Percent,100));
  col.Controls.Add(view,0,0);col.Controls.Add(Rows(1,L("  구역별 도전과제"),info,L("  인식된 문구",200),new Panel{Dock=DockStyle.Fill,Height=146,Controls={words}}),1,0);
  info.Text="실시간 켜기 → 게임에서 선택 → 결과 확인 후 저장\r\n\r\n게임 화면을 저장해 두셨다면 ‘화면 파일 열기’로 과제를 미리 볼 수 있습니다.";
  BuildOcrControls();
  openScreen=B("화면 파일 열기",()=>{var im=OpenImage();if(im!=null)Analyze(im);},true);
  readExample=B("예제 인식",()=>Analyze(Example()));
  var eventbar=Bar(openScreen,readExample,B("다시 대조",RefreshHits),B("과제 편집",()=>tabs.SelectedIndex=tabs.TabCount-3),Bar(L("카오스",75),chaos));
#if !ACHV
  FeaturePage("네비게이션",navOn,MapPanel());
#endif
  var taskOptions=Bar(topText,askDone,counts,hold,collectChoices);
  Control taskOptionsRow=taskOptions;
  adminOn.Click+=delegate{RestartHud(CornerSwitches.ShowLock,true);};
  taskOptionsRow=Toolbar(taskOptions,adminOn);
  FeaturePage("도전과제",tasksOn,Rows(4,Toolbar(eventbar,tasksOn),taskOptionsRow,Bar(showDone,L("  완료 구역 표시 시간",220),doneTime,L("구역 이동 시 닫힘",188)),Bar(autoCheck,allTasks,warnDone,rewards,related,ocrCheck),col));
  Page("도전과제 관리",RulePanel());
  var help=HelpPage();
  Page("시즌 관리",SeasonPage());
  Page("사용 방법",help);
  Controls.Add(Rows(2,header,ocrBanner,tabs,status));RememberMetrics(this);LoadPrefs();SizeText();fontSize.SelectedIndexChanged+=delegate{SizeText();};
  navOn.CheckedChanged+=SetFeature;tasksOn.CheckedChanged+=SetFeature;
  doneTime.SelectedIndexChanged+=delegate{ChangeSettings();};
  panel.AttachBelow(alerts);
  panel.ShowKeyNotice=alerts.ShowKeyNotice=rect=>keyNotice.Display(rect,CenterBusy);
  panel.RefreshAfterAction=roomPanel.RefreshAfterAction=ShowTasks;
  panel.CanInput=delegate{return live&&Tracking&&pendingSave==null&&(!roomPanel.Visible||roomPanel.Expanded);};
  alerts.CanInput=delegate{return live&&Tracking&&autoCheck.Checked&&alerts.Pending.Count>0;};
  panel.Unavailable=alerts.Unavailable=key=>status.Text="상단 단축키 등록 실패 ("+key+") · 마우스를 사용해 주세요.";
  roomPanel.KeyUnavailable=delegate{status.Text="백틱 단축키 등록 실패 · 보조 입력으로 전환했습니다.";};
  alerts.CommitSelected=SaveAlerts;Configure(panel);panel.Answer=Answer;
#if !ACHV
  priorityPanel.Commit=CommitRanks;priorityPanel.Trip=trip;priorityPanel.UseMeals=()=>tiles.SeasonMeals;
#endif
  chaos.SelectedIndexChanged+=delegate{if(!reloading)ChangeSettings();};
  foreach(var opt in new[]{topText,askDone,showDone,counts,hold,autoCheck,allTasks,warnDone,rewards,related,collectChoices})opt.CheckedChanged+=delegate{ChangeSettings();};
  status.Text=startupNote!=""?startupNote:SyncState();
  try{startInTray.Checked=File.Exists(TrayPreference)&&File.ReadAllText(TrayPreference).Trim()=="1";}
  catch(Exception ex){status.Text="트레이 설정 읽기 실패  ·  "+ex.Message;}
  startInTray.Click+=delegate{
   try{Write(TrayPreference,startInTray.Checked?"1":"0");}
   catch(Exception ex){startInTray.Checked=!startInTray.Checked;status.Text="트레이 설정 저장 실패  ·  "+ex.Message;return;}
   if(startInTray.Checked)ShowTrayNotice();
  };
  skipLiveWarning.CheckedChanged+=delegate{
   if(changing||loadingOptions)return;
   try{SavePrefs();}catch(Exception ex){status.Text="설정 저장 실패  ·  "+ex.Message;}
  };
  FormClosing+=delegate(object sender,FormClosingEventArgs e){
   if(!exiting&&e.CloseReason==CloseReason.UserClosing){
    if(startInTray.Checked){e.Cancel=true;Hide();return;}
    if(dirty&&!Ask("저장하지 않은 과제 변경을 버리고 닫을까요?")){e.Cancel=true;return;}
   }
#if !ACHV
   timer.Stop();epoch++;corner.Dispose();overlay.Close();priorityPanel.Dispose();routeWait.Dispose();panel.Dispose();roomPanel.Dispose();foreach(var item in acquisitions)item.Dispose();alerts.Dispose();keyNotice.Dispose();rewardPanel.Dispose();preview.Dispose();try{SavePrefs();}catch(Exception ex){Error(ex);}
#else
   timer.Stop();epoch++;corner.Dispose();panel.Dispose();roomPanel.Dispose();foreach(var item in acquisitions)item.Dispose();alerts.Dispose();keyNotice.Dispose();rewardPanel.Dispose();preview.Dispose();try{SavePrefs();}catch(Exception ex){Error(ex);}
#endif
  };
  timer.Tick+=delegate{try{TickLive();}catch(Exception ex){StopLive();status.Text=ex.Message;}};timer.Start();
 }
 void Page(string title,Control body){var p=new TabPage(title){Padding=new Padding(8),BackColor=Light};p.Controls.Add(body);tabs.TabPages.Add(p);}
 void CancelRuleChanges(Func<string,bool> confirm){
  bool inNew=grid.CurrentRow!=null&&grid.CurrentRow.IsNewRow;
  if(!dirty&&!grid.IsCurrentCellDirty&&!inNew&&!grid.IsCurrentCellInEditMode){
   status.Text="취소할 변경이 없습니다.";return;
  }
  if((dirty||grid.IsCurrentCellDirty)&&!confirm("저장하지 않은 추가·수정·삭제를 모두 취소할까요?\r\n검색으로 숨겨진 행도 마지막 저장 상태로 돌아갑니다."))return;
  grid.CancelEdit();grid.CurrentCell=null;
  PopulateGrid();
  status.Text="저장 전 변경을 취소했습니다.";
 }
 void DeleteRules(Func<string,bool> confirm){
  var rows=grid.SelectedRows.Cast<DataGridViewRow>().Where(r=>r.Visible&&!r.IsNewRow).OrderByDescending(r=>r.Index).ToList();
  if(rows.Count==0){
   var row=grid.CurrentRow;
   if(row==null||!row.Visible){status.Text="삭제할 과제를 먼저 선택하세요.";return;}
   if(row.IsNewRow){grid.CancelEdit();grid.CurrentCell=null;status.Text="새 과제 입력을 취소했습니다.";return;}
   rows.Add(row);
  }
  if(!grid.EndEdit())return;
  string names=String.Join("\r\n",rows.Take(5).Select(row=>{
   string title=Convert.ToString(row.Cells[3].Value).Trim();
   return (row.Index+1)+"행  "+(title==""?"이름 없는 과제":title);
  }));
  if(rows.Count>5)names+="\r\n외 "+(rows.Count-5)+"개";
  if(!confirm("선택한 과제 "+rows.Count+"개를 삭제할까요?\r\n\r\n"+names+"\r\n\r\n‘변경 저장’을 누르기 전까지 ‘변경 취소’로 복원할 수 있습니다."))return;
  if(rows.Any(r=>r.DataGridView!=grid||r.IsNewRow||!r.Visible))throw new InvalidOperationException("목록이 바뀌었습니다. 삭제할 행을 다시 선택하세요.");
  grid.CurrentCell=null;
  foreach(var row in rows)grid.Rows.Remove(row);
  dirty=true;FilterTasks(true);
  status.Text=rows.Count+"개 삭제 예정  ·  ‘변경 저장’을 누르면 목록에 반영됩니다.";
 }
 void OpenRecordFolder(){
  Process.Start(new ProcessStartInfo(season.Dir){UseShellExecute=true});
 }
 Control RulePanel(){
  var headers=TaskBook.Header;
  grid.EnableHeadersVisualStyles=false;grid.ColumnHeadersDefaultCellStyle.BackColor=Navy;grid.ColumnHeadersDefaultCellStyle.ForeColor=Color.White;
  grid.ColumnHeadersHeight=39;grid.DefaultCellStyle.WrapMode=DataGridViewTriState.True;grid.DefaultCellStyle.Padding=new Padding(3,5,3,5);grid.AlternatingRowsDefaultCellStyle.BackColor=Light;
  int[] widths={70,145,163,200,310,175,152,360};
  for(int i=0;i<widths.Length;i++){
   DataGridViewColumn c=i==0?(DataGridViewColumn)new DataGridViewCheckBoxColumn{CellTemplate=new StatusCell()}:new DataGridViewTextBoxColumn();
   if(i==6){
    var combo=new DataGridViewComboBoxColumn{FlatStyle=FlatStyle.Flat};
    combo.Items.AddRange(TaskBook.Categories.Cast<object>().ToArray());c=combo;
   }
   c.HeaderText=headers[i];c.Width=widths[i];c.SortMode=DataGridViewColumnSortMode.NotSortable;grid.Columns.Add(c);
  }
  grid.DataError+=(sender,e)=>{
   status.Text="도전과제 "+(e.RowIndex+1)+"행 "+(e.ColumnIndex<0?"":grid.Columns[e.ColumnIndex].HeaderText)+" 값을 확인하세요.";
   e.ThrowException=false;e.Cancel=true;
  };
  grid.Columns[6].DisplayIndex=1;
  grid.DefaultValuesNeeded+=(sender,e)=>{e.Row.Cells[6].Value="미확인 구역";};
  taskQuery.TextChanged+=delegate{FilterTasks();};
  unfinishedOnly.CheckedChanged+=delegate{FilterTasks();};
  taskQuery.KeyDown+=delegate(object sender,KeyEventArgs e){if(e.KeyCode==Keys.Escape){taskQuery.Clear();e.SuppressKeyPress=true;}};
  ReloadChaos();PopulateGrid();
  grid.CellValueChanged+=(sender,e)=>{
   dirty=true;
   if(e.RowIndex>=0&&(e.ColumnIndex==0&&unfinishedOnly.Checked||e.ColumnIndex==3&&taskQuery.TextLength!=0))RefreshAfterEdit();
  };
  grid.UserDeletedRow+=delegate{dirty=true;RefreshAfterEdit();};
  grid.CurrentCellDirtyStateChanged+=delegate{if(grid.CurrentCell is DataGridViewCheckBoxCell&&grid.IsCurrentCellDirty)grid.CommitEdit(DataGridViewDataErrorContexts.Commit);};
  var edits=Bar(B("변경 저장",SaveRules,true),B("변경 취소",()=>CancelRuleChanges(Ask)),B("기록 폴더 열기",OpenRecordFolder),B("과제 추가",()=>{taskQuery.Clear();unfinishedOnly.Checked=false;grid.Focus();grid.CurrentCell=grid.Rows[grid.NewRowIndex].Cells[6];grid.BeginEdit(true);}),B("과제 삭제",()=>DeleteRules(Ask)),Bar(L("이름 검색",98),taskQuery,unfinishedOnly),matchCount);
  foreach(var button in edits.Controls.OfType<Button>())button.Padding=new Padding(4,3,4,3);
  return Rows(2,Bar(B("업적 검색·수정",SearchTasks,true),B("묶음 보기",ShowBundles),B("선택지 기록",ShowChoices),B("최근 선택지 기록 수정",ShowRecent,true),totals),edits,grid,Bar(L("Esc로 검색어 지우기   ·   변경 저장은 전체 목록에 적용됩니다.",610)));
 }
 void ShowBundles(){
  var sets=Bundle.Read(rules).OrderBy(b=>b.Parent[0]).ToList();
  if(sets.Count==0){MessageBox.Show(this,"저장된 묶음이 없습니다. 상위 과제의 ‘하위 과제’ 열에 이름을 |로 구분해 적어 주세요.","묶음 보기");return;}
  using(var form=new Form{Text=active+"  ·  묶음 보기",Font=uiFont,StartPosition=FormStartPosition.CenterParent,ShowInTaskbar=false,MinimizeBox=false}){
   var screen=Screen.FromControl(this).WorkingArea;
   form.Size=new Size(Math.Min(Px(880),screen.Width-20),Math.Min(Px(650),screen.Height-30));
   var pick=new ComboBox{Dock=DockStyle.Top,DropDownStyle=ComboBoxStyle.DropDownList,MaxDropDownItems=15};
   var body=new TextBox{Dock=DockStyle.Fill,Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical,BackColor=Color.White,ForeColor=Navy,BorderStyle=BorderStyle.None};
   var note=new Label{Dock=DockStyle.Bottom,Height=Px(52),TextAlign=ContentAlignment.MiddleLeft,Text="저장된 하위 과제로 계산한 진행도입니다. 묶음 완료는 따로 저장하세요."};
   form.Padding=new Padding(Px(14));form.Controls.Add(body);form.Controls.Add(note);form.Controls.Add(pick);
   pick.Items.AddRange(sets.Cast<object>().ToArray());
   pick.SelectedIndexChanged+=delegate{body.Text="\r\n"+sets[pick.SelectedIndex].Detail();body.Select(0,0);body.ScrollToCaret();};
   string name=grid.CurrentRow==null?"":Convert.ToString(grid.CurrentRow.Cells[3].Value);
   pick.SelectedIndex=Math.Max(0,sets.FindIndex(b=>b.Parent[3]==name||b.Slots.Contains(name)));
   form.ShowDialog(this);
  }
 }
 void SaveRules(){
  grid.EndEdit();var keys=new List<string>();var fresh=new List<string[]>();var seen=new HashSet<string>();
  foreach(DataGridViewRow row in grid.Rows){
   if(row.IsNewRow)continue;
   string[] a=row.Cells.Cast<DataGridViewCell>().Select(c=>Convert.ToString(c.Value).Replace('\t',' ').Replace('\r',' ').Replace('\n',' ').Trim()).ToArray();
   a[0]=a[0]=="True"?"1":"0";
   TaskBook.Validate(a,seen,(row.Index+1)+"행  ");
   fresh.Add(a);keys.Add(row.Tag as string??Guid.NewGuid().ToString("N"));
  }
  if(fresh.Count==0&&season.Data.Count>0&&!Ask("이 목록의 과제를 모두 지울까요?"))return;
  if(fresh.Count>5000)throw new Exception("5천 행까지 등록하세요.");
  if(fresh.Any(a=>a.Any(v=>v.Length>4096)))throw new Exception("한 셀에는 4096자까지 입력하세요.");
  season.CommitGrid(fresh,keys);choiceLog.ResolveReferences();
  ReloadLists();status.Text="규칙 "+fresh.Count+"개 저장 완료  ·  "+SyncState();
 }
 void Configure(TaskPanel p){
  p.Log=p==panel&&collectChoices.Checked?choiceLog:null;
  p.AutoNotice=autoCheck.Checked;p.Related=related.Checked;
  allTasks.Enabled=warnDone.Enabled=autoCheck.Checked;
  doneTime.Enabled=showDone.Checked;p.CompletedSeconds=DoneSeconds;
  p.Sticky=hold.Checked;p.ShowCounts=counts.Checked;p.ShowText=topText.Checked;p.ShowDone=showDone.Checked;p.Prompt=askDone.Checked;
 }
 void ChangeSettings(){
  if(changing||loadingOptions)return;
  epoch++;
  RoomEvidence("","");ClearRewards();
  if(!collectChoices.Checked){panel.Visit.ClearMenu();foreach(var v in inbox.Open)v.ClearMenu();}
  if(!hold.Checked||!panel.Sticky){inbox.Clear();panel.ClearVisit();roomPanel.Forget();}
  Configure(panel);
  if(!autoCheck.Checked){alerts.Hide();ClearToasts();}
  if(!autoCheck.Checked||!panel.Prompt){
   panel.Selected.ExceptWith(panel.Visit.Suggested);
   panel.Visit.ClearSuggestions();
   foreach(var v in inbox.Open)v.ClearSuggestions();
  }
  if(hold.Checked)BindHead(true);next=DateTime.MinValue;
  if(view.Frame!=null)RefreshHits();
  try{SavePrefs();status.Text="도전과제 설정 저장 완료";}catch(Exception ex){status.Text="설정 저장 실패  ·  "+ex.Message;}
 }
 void RefreshHits(){
  string scope;var name=Detect(lines,view.Frame==null?Size.Empty:view.Frame.Size,out scope);
  preview.ClearVisit();Configure(preview);preview.Prompt=false;
  preview.Visit.Name=name;preview.SetTasks(scope,name,rules);
  view.Preview=preview;view.Invalidate();
  words.Text=String.Join("\r\n",lines.Select(x=>x.Text));
  var rows=preview.Rows();
  info.Text=name==""?"등록된 구역을 구분하지 못했습니다. 카오스를 직접 지정하거나 구역명이 보이는 화면을 열어 보세요.":
   rows.Count==0?name+"\r\n현재 표시 설정에 해당하는 과제가 없습니다.":
   scope+"  /  "+name+(counts.Checked?"\r\n"+preview.Summary():"") +(!counts.Checked&&showDone.Checked&&rows.All(x=>x.Done)&&preview.Items.All(x=>x.Done)?"  ·  등록 과제 모두 완료":"")+"\r\n\r\n"+
    String.Join("\r\n\r\n",rows.Select(x=>(x.Done?"[완료] ":"")+x.DisplayName+"\r\n"+x.Condition));
  status.Text=name==""?"파일 분석  ·  인식된 구역 없음":"파일 분석  ·  "+name+"  ·  표시 과제 "+rows.Count+"개";
 }
 readonly VisitInbox inbox=new VisitInbox();
 void BindHead(bool refresh=false){
  var head=inbox.Head;
  if(head==null){
   if(panel.Visit.Name!=""){panel.Visit=new Visit();panel.ClearVisit();}
   panel.Waiting=0;return;
  }
  bool changed=head!=panel.Visit;
  if(changed){panel.ResetView();panel.Visit=head;}
  if(changed||refresh){
   panel.SetTasks(head.Scope,head.Name,rules);
   panel.Selected.RemoveWhere(name=>!panel.Items.Any(a=>!a.Done&&a.Name==name));
   panel.ApplySuggestions();panel.StartNotice();
  }
  panel.Waiting=inbox.Waiting;
 }
 void SuspendTasks(){
  roomPanel.Forget();
  RoomEvidence("","");
  if(pendingSave!=null&&pendingSave.Visit==panel.Visit)panel.Notice="";
  pendingSave=null;
  ClearRewards();
  alerts.Hide();ClearToasts();nextRoomScan=DateTime.MinValue;
#if !ACHV
  priorityPanel.Dismiss();
#endif
  var roomVisit=hold.Checked?inbox.Current:panel.Visit;
  if(roomVisit!=null)roomVisit.Review.Invalidate();
  if(hold.Checked)panel.Hide();
  else panel.ClearVisit();
 }
 void EndTask(){
  roomPanel.Forget();pendingSave=null;
  if(hold.Checked){inbox.Dismiss();BindHead();}
  else{panel.Visit.Closed=true;panel.Visit.Ask=false;panel.ResetView();panel.Hide();}
 }
 // Screen identity is separate from pending reviews, which may outlive the screen.
 string visibleRoom="",visibleScope="";
 void RoomEvidence(string region,string scope){
  visibleRoom=region;visibleScope=scope;
 }
 void UpdateRoom(bool stillHere,bool left,List<Line> text,Size size){
  if(left){RoomEvidence("","");return;}
  if(stillHere&&visibleRoom!="")return;
  string scope;
  string region=Detect(text,size,out scope);
  RoomEvidence(region,scope);
 }
 bool CanShowRoom(){
  return !panel.DonePlate||visibleRoom!=""&&panel.Visit.Name==visibleRoom&&panel.Chaos==visibleScope;
 }
 void ShowTasks(Rectangle rect){
  if(!live||!Tracking||rect.IsEmpty||TargetWindow.Active()!=rect){
   panel.Hide();roomPanel.Hide();return;
  }
  if(panel.CompletedExpired||roomPanel.Matches(panel)&&roomPanel.CompletedExpired)EndTask();
  if(panel.Visit.Name==""||panel.Visit.Closed||panel.Items.Count==0){
   roomPanel.Forget();panel.Hide();
  }else if(!CanShowRoom()||!panel.AllDone&&!panel.ShowText&&!panel.Asking&&!panel.ChoosingAgain){
   roomPanel.Hide();panel.Hide();
  }else{
   roomPanel.Bind(panel);
   roomPanel.Place(rect);
   if(!panel.AllDone&&(roomPanel.Expanded||!roomPanel.Visible))panel.Place(rect);
   else panel.Hide();
  }
  PlaceAlerts(rect);
  if(rewardPanel.Visible&&rewardPanel.Game==rect){
   int offset=alerts.Visible?alerts.Bottom-rect.Y+5:panel.TopSpace(rect);
   rewardPanel.Display(rect,rewardPanel.Hints,offset);
  }
 }
 // UI thread only. Never retain the selection snapshot from before the frame was processed.
 sealed class SaveRequest {
  public Visit Visit;public ChoiceReview Draft;public int Slot,Epoch,Dice;
  public string[] Miss, Touched;
  public string Confirm;
  public string[] Approved;
 }
 SaveRequest pendingSave;
 string UnconfirmedGoal(){
  if(!WatchToast)return null;
  PruneToasts(DateTime.UtcNow);
  foreach(var pair in toastSamples){
   if(pair.Value.Confirmed)continue;
   var matches=rules.Where(r=>Recognizer.TitleKey(r[3])==pair.Key).Take(2).ToArray();
   if(matches.Length!=1)continue;
   var task=RemainingMember(matches[0])??matches[0];
   if(VisitFor(task)==panel.Visit&&panel.Targets.Contains(task[3])&&!panel.Visit.Touched.Contains(task[3])&&!panel.Selected.Contains(task[3]))return task[3];
  }
  return null;
 }
 void FinishAnswer(bool valid){
  var request=pendingSave;pendingSave=null;
  if(request==null||IsDisposed||request.Visit!=panel.Visit||!panel.Asking||panel.Visit.Closed)return;
  panel.Notice="";
  if(!valid||request.Epoch!=epoch||request.Draft!=panel.Visit.Review||request.Slot!=panel.Visit.Review.Index||
     request.Dice!=request.Draft.Dice||!request.Draft.Miss.SetEquals(request.Miss)||!request.Visit.Touched.SetEquals(request.Touched)||
     (request.Slot>=0&&!panel.HasPick)){
   panel.Notice="인식 상태 변경 · 결과를 다시 확인하고 저장하세요";return;
  }
  panel.ApplySuggestions();
  if(request.Confirm!=null&&!panel.Visit.Touched.Contains(request.Confirm)&&!panel.Selected.Contains(request.Confirm)){
   panel.Notice="완료 알림 확인 필요 · 직접 확인 후 다시 저장하세요";return;
  }
  if(!panel.Selected.SetEquals(request.Approved)){
   panel.Notice="완료 항목 변경 · 결과를 확인하고 다시 저장하세요";return;
  }
  // Do not save an automatic negative over an unconfirmed completion.
  var candidate=UnconfirmedGoal();
  if(candidate!=null){
   request.Confirm=candidate;pendingSave=request;
   panel.Notice="완료 알림 확인 중";next=DateTime.MinValue;return;
  }
  CommitAnswer(panel.Selected.ToArray());
 }
 void Answer(string[] chosen){
  if(!Tracking)return;
  if(chosen==null){if(panel.CanSkip){status.Text="결과 저장 건너뜀";EndTask();}return;}
  if(!panel.Asking||chosen.Length==0&&!panel.HasPick)return;
  if(pendingSave!=null)return;
  panel.Notice="";
  var candidate=UnconfirmedGoal();
  // A save can fall between polls, just after the fast strip has seen Continue.
  bool checkNow=live&&WatchToast&&panel.HasPick&&panel.Targets.Any(n=>!panel.Visit.Touched.Contains(n)&&!panel.Selected.Contains(n));
  if(busy||candidate!=null||checkNow){
   var draft=panel.Visit.Review;
   pendingSave=new SaveRequest{Visit=panel.Visit,Draft=draft,Slot=draft.Index,Epoch=epoch,Confirm=candidate,Approved=chosen,
    Dice=draft.Dice,Miss=draft.Miss.ToArray(),Touched=panel.Visit.Touched.ToArray()};
   panel.Notice="인식 결과 반영 중";next=DateTime.MinValue;
   if(checkNow&&!busy){
    Rectangle game=panel.Game;
    if(game.IsEmpty||TargetWindow.Active()!=game)FinishAnswer(false);
    else LiveFrame(game);
   }
   return;
  }
  CommitAnswer(chosen);
 }
 void CommitAnswer(string[] chosen){
  if(!panel.Asking||chosen.Length==0&&!panel.HasPick)return;
  var draft=panel.Visit.Review;
  var results=panel.HasPick?panel.Targets.ToDictionary(n=>n,n=>chosen.Contains(n)?2:panel.Excluded(n)?1:0):null;
  if(dirty||grid.IsCurrentCellDirty||grid.IsCurrentCellInEditMode){
   panel.Notice="관리 탭 변경을 먼저 확인하세요.";return;
  }
  if(chosen.Any(s=>!panel.Items.Any(a=>a.Name==s&&!a.Done)))return;
  try{
   Action commit=null;
   if(chosen.Length>0){
    var fresh=PrepareAnswers(chosen);
    if(results!=null)season.CheckDisk();
    commit=()=>season.Commit(fresh);
   }
   if(results!=null)choiceLog.Review(panel.Visit.Scene,draft.Index,draft.Dice,results,commit);
   else if(commit!=null)commit();
  }catch(Exception ex){
   panel.Notice=choiceLog.Error!=""?choiceLog.Error:"저장 실패 · 파일을 확인한 뒤 다시 저장하세요";
   status.Text=ex.Message;return;
  }
  if(chosen.Length>0){
   rules=season.Data;PopulateGrid();UpdateSummary();
   if(view.Frame!=null)RefreshHits();
  }
  status.Text=chosen.Length==0?"선택지 결과 저장":"완료 저장  ·  "+String.Join(", ",chosen)+"  ·  "+SyncState();
  EndTask();
 }
 void Observe(string region,bool cards,bool mini,string scope=""){
  if(hold.Checked){
   bool wasAsking=panel.Asking;
   inbox.Observe(scope,region,cards,mini,panel.Prompt,panel.ShowText,panel.ShowDone,rules);
   BindHead();
   if(!wasAsking&&panel.Asking){panel.ResetView();panel.ApplySuggestions();}
   return;
  }
  var visit=panel.Visit;
  if(region!=""&&scope!=panel.Chaos)panel.ClearVisit();
  string old=visit.Name;
  string key=region!=""?region:old;
  if(region!="")panel.SetTasks(scope,key,rules);
  bool leaving=visit.AtMap&&!mini;
  bool priorAsk=visit.Ask;
  visit.Observe(region,cards,mini,panel.Prompt,panel.Items.Any(a=>!a.Done));
  visit.CompletedOnly=visit.Name!=""&&panel.AllDone;
  if(old!=visit.Name||leaving)panel.StartNotice();
  if(old!=visit.Name||leaving||priorAsk!=visit.Ask)panel.ResetView();
  if(visit.Name==""){panel.Items.Clear();panel.Chaos="";}
 }

 async void Analyze(Bitmap frame){
  frame=GameFit.FileContent(frame);
  if(!GameFit.Standard(frame.Size)){
   using(var v=new GameViews(frame,frame.Height)){
    v.PrepareHeader();var content=(Bitmap)v.Main.Clone();frame.Dispose();frame=content;
   }
  }
  StopLive();int id=++request;view.Replace(frame);lines.Clear();words.Clear();info.Text="한국어 문자를 읽고 있습니다.";status.Text="로컬 파일 분석 중";
  var copy=new Bitmap(frame);var activeRules=RecognitionRules();
  try{var recognized=await Task.Run(()=>{using(copy)return Recognizer.Header(copy,activeRules);});if(IsDisposed||request!=id)return;lines=recognized;RefreshHits();}
  catch(Exception ex){
   if(IsDisposed||id!=request)return;
   info.Text="인식 실패  "+ex.GetBaseException().Message;
   if(ex is OcrReadException)OcrFailed();
  }
 }
 static Bitmap Example(){
  var b=new Bitmap(1600,900);
  using(var g=Graphics.FromImage(b))using(var h=new Font("맑은 고딕",43,FontStyle.Bold,GraphicsUnit.Pixel))using(var t=new Font("맑은 고딕",31,GraphicsUnit.Pixel))using(var bg=new SolidBrush(Color.FromArgb(36,59,83))){
   g.Clear(Navy);g.DrawString("미확인 구역    /    인식 시험",t,Brushes.LightSteelBlue,82,75);
   g.DrawString("아낌없이 주는",h,Brushes.White,82,178);
   
   int y=340;foreach(var s in new[]{"밀렵꾼을 묻어 준다","소지품을 챙긴다","새싹을 챙긴다"}){g.FillRectangle(bg,712,y,806,112);g.DrawString(s,t,Brushes.White,752,y+29);y+=160;}
  }return b;
 }
 void LoadPrefs(){
  loadingOptions=true;
  try{
   legacyWeights=String.Join(",",Route.Presets[0]);
#if !ACHV
   LoadRanks("1,0,0,1,0");
#endif
#if !ACHV
   skipLiveWarning.Checked=false;navOn.Checked=tasksOn.Checked=true;ReadPrefs();LoadNavigation();
#else
   skipLiveWarning.Checked=false;navOn.Checked=false;tasksOn.Checked=true;ReadPrefs();
#endif
  }
  finally{loadingOptions=false;SyncFeatures();}
 }
 void ReadPrefs(){
  doneTime.SelectedIndex=0;collectChoices.Checked=true;autoCheck.Checked=allTasks.Checked=warnDone.Checked=rewards.Checked=related.Checked=true;
  try{
   if(!File.Exists(Prefs))return;string[] a=File.ReadAllLines(Prefs);
   if(a.Length>0&&!String.IsNullOrWhiteSpace(a[0]))legacyWeights=a[0];
   int size;if(a.Length>3&&Int32.TryParse(a[3],out size)&&size>=0&&size<4)fontSize.SelectedIndex=size;
   if(a.Length>4){var opts=a[4].Split(',');if(opts.Length>=3){collectChoices.Checked=opts.Length<11||opts[10]!="0";related.Checked=opts.Length<10||opts[9]!="0";rewards.Checked=opts.Length<9||opts[8]!="0";allTasks.Checked=opts.Length<7||opts[6]!="0";warnDone.Checked=opts.Length<8||opts[7]!="0";autoCheck.Checked=opts.Length<6||opts[5]!="0";hold.Checked=opts.Length<5||opts[4]!="0";counts.Checked=opts.Length<4||opts[3]!="0";topText.Checked=opts[0]!="0";askDone.Checked=opts[1]!="0";showDone.Checked=opts[2]!="0";}}
   if(a.Length>5&&chaos.Items.Contains(a[5]))chaos.SelectedItem=a[5];
#if !ACHV
   LoadRanks(a.Length>6?a[6]:"0,0,0,1,0");
#endif
#if !ACHV
   if(a.Length>8){var flags=a[8].Split(',');if(flags.Length==2){navOn.Checked=flags[0]!="0";tasksOn.Checked=flags[1]!="0";}}
#else
   if(a.Length>8){var flags=a[8].Split(',');if(flags.Length==2)tasksOn.Checked=flags[1]!="0";}
#endif
   int seconds;if(a.Length>7&&Int32.TryParse(a[7],out seconds))doneTime.SelectedIndex=Math.Max(0,Array.IndexOf(NoticeSeconds,seconds));
   skipLiveWarning.Checked=a.Length>9&&a[9]=="1";
#if !ACHV
   if(a.Length>2){route.Read(a[2]);Calculate();}
#endif
  }catch{status.Text="저장된 옵션을 읽지 못했습니다. 값을 확인하세요.";}
 }
#if !ACHV
 void SavePrefs(){
  SaveNavigation();
  Write(Prefs,legacyWeights+"\r\n"+(showDone.Checked?"0":"1")+"\r\n"+route.Save()+"\r\n"+fontSize.SelectedIndex+"\r\n"+String.Join(",",new[]{topText,askDone,showDone,counts,hold,autoCheck,allTasks,warnDone,rewards,related,collectChoices}.Select(o=>o.Checked?"1":"0"))+"\r\n"+chaos.Text+"\r\n"+RankPrefs()+"\r\n"+DoneSeconds+"\r\n"+(navOn.Checked?"1":"0")+","+(tasksOn.Checked?"1":"0")+"\r\n"+(skipLiveWarning.Checked?"1":"0"));}
#else
 // Share achievement and display preferences with HUD without changing its route state.
 void SavePrefs(){
  var lines=File.Exists(Prefs)?File.ReadAllLines(Prefs).ToList():new List<string>();
  while(lines.Count<10)lines.Add("");
  if(lines[0]=="")lines[0]=legacyWeights;
  lines[1]=showDone.Checked?"0":"1";
  lines[3]=fontSize.SelectedIndex.ToString();
  lines[4]=String.Join(",",new[]{topText,askDone,showDone,counts,hold,autoCheck,allTasks,warnDone,rewards,related,collectChoices}.Select(o=>o.Checked?"1":"0"));
  lines[5]=chaos.Text;
  if(lines[6]=="")lines[6]="1,0,0,1,0";
  lines[7]=DoneSeconds.ToString();
  lines[8]=(lines[8].StartsWith("0,")?"0":"1")+","+(tasksOn.Checked?"1":"0");
  lines[9]=skipLiveWarning.Checked?"1":"0";
  Write(Prefs,String.Join("\r\n",lines));
 }
#endif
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
   string prompt=dirty?"저장하지 않은 과제 변경을 버리고 "+Edition.Name+"을 종료할까요?":""+Edition.Name+"을 종료할까요?";
   if(Ask(prompt)&&!IsDisposed)ExitProgram();
  }finally{confirmingExit=false;}
 }
 const string AdminRestart="--admin-restart",NormalRestart="--normal-restart";
 static System.Threading.EventWaitHandle resumeChild;
 static string RestartKey(Guid key){return @"Local\CZNDistributionSwitch-"+key.ToString("N");}
 static System.Threading.EventWaitHandle OpenSignal(string name){
  return System.Threading.EventWaitHandle.OpenExisting(name,System.Security.AccessControl.EventWaitHandleRights.Synchronize);
 }
 // Each process creates its own signal. The other side only needs read access
 // across the integrity boundary. Don't load preferences until the old HUD exits.
 static bool AcceptRestart(string[] args,bool elevated,out string mode,out bool tasks){
  mode="";tasks=false;
  Guid key;
  if(args.Length!=4||args[0]!=(elevated?AdminRestart:NormalRestart)||
     (args[1]!="idle"&&args[1]!="live")||
     (args[2]!="tasks"&&args[2]!="overlay")||!Guid.TryParseExact(args[3],"N",out key))return false;
  string name=RestartKey(key);
  try{
   using(var go=OpenSignal(name))
   using(var ready=new System.Threading.EventWaitHandle(true,System.Threading.EventResetMode.ManualReset,name+"-ready")){
    if(!go.WaitOne(20000))return false;
   }
   mode=args[1];tasks=args[2]=="tasks";return true;
  }catch(System.Threading.WaitHandleCannotBeOpenedException){return false;}
 }
 static bool ChildReady(string name){
  for(int i=0;i<160;i++){
   try{using(var ready=OpenSignal(name+"-ready"))return ready.WaitOne(0);}
   catch(System.Threading.WaitHandleCannotBeOpenedException){System.Threading.Thread.Sleep(50);}
  }
  return false;
 }
 static void ReleaseChild(){
  if(resumeChild==null)return;
  using(var signal=resumeChild){resumeChild=null;signal.Set();}
 }
 static object DesktopShell(){
  // Ask the desktop's Explorer to launch as the interactive desktop user.
  // Creating a Shell.Application and invoking ShellExecute directly can inherit elevation.
  dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application",true));
  object location=0,root=null;int window=0;
  const int Desktop=8,NeedDispatch=1;
  dynamic desktop=shell.Windows().FindWindowSW(ref location,ref root,Desktop,ref window,NeedDispatch);
  if(desktop==null)throw new InvalidOperationException("바탕 화면의 탐색기를 찾을 수 없습니다.");
  return desktop.Document.Application;
 }
 static void LaunchHud(bool elevate,string arguments){
  if(elevate){
   var info=new ProcessStartInfo(Application.ExecutablePath,arguments){
    UseShellExecute=true,Verb="runas",WorkingDirectory=AppDomain.CurrentDomain.BaseDirectory
   };
   using(var child=Process.Start(info)){
    if(child==null)throw new InvalidOperationException("관리자 권한으로 실행할 수 없습니다.");
   }
  }else{
   dynamic desktop=DesktopShell();
   desktop.ShellExecute(Application.ExecutablePath,arguments,AppDomain.CurrentDomain.BaseDirectory,"open",1);
  }
 }
 void RestartHud(bool elevate,bool tasks){
  if(elevate!=CornerSwitches.ShowLock||confirmingExit||exiting||changing||loadingOptions||IsDisposed||Disposing||!Enabled)return;
  confirmingExit=true;
  try{
   if(pendingSave!=null){MessageBox.Show("결과 저장이 끝나면 다시 시도해 주세요.",Edition.Name);return;}
   bool unsaved=dirty||grid.IsCurrentCellDirty||alerts.Pending.Count>0||panel.CanAsk||inbox.Open.Any(v=>v.Ask);
   string warning=unsaved?"저장하지 않은 변경 사항과 대기 중인 결과가 사라질 수 있습니다.\r\n":"";
#if !ACHV
   if(trip.Complete)warning+="재실행 후 전체 지도를 다시 연결해야 합니다.\r\n";
#endif
   string level=elevate?"관리자 권한":"일반 권한";
   if(!Ask(warning+Edition.Name+" 프로그램을 "+level+"으로 재실행할까요?")||IsDisposed||Disposing||pendingSave!=null)return;
   string mode=live?"live":"idle";
   var key=Guid.NewGuid();string name=RestartKey(key);
   var signal=new System.Threading.EventWaitHandle(false,System.Threading.EventResetMode.ManualReset,name);
   try{
    LaunchHud(elevate,(elevate?AdminRestart:NormalRestart)+" "+mode+(tasks?" tasks ":" overlay ")+key.ToString("N"));
    if(!ChildReady(name))throw new InvalidOperationException(level+"으로 실행된 새 프로그램를 확인하지 못했습니다. 현재 프로그램를 유지합니다.");
    resumeChild=signal;
    ExitProgram();
   }finally{
    if(!IsDisposed){resumeChild=null;signal.Dispose();}
   }
  }catch(System.ComponentModel.Win32Exception ex){
   if(ex.NativeErrorCode!=1223)Error(ex);
  }catch(Exception ex){Error(ex);}
  finally{confirmingExit=false;}
 }
 void RestoreMainWindow(){
  if(IsDisposed||Disposing||!Enabled)return;
  if(WindowState==FormWindowState.Minimized)WindowState=FormWindowState.Normal;
  if(!Visible)Show();
  BringToFront();Activate();
 }
 ContextMenu CreateTrayMenu(){
  var menu=new ContextMenu();
  var admin=new MenuItem("관리자 권한으로 실행"){Enabled=CornerSwitches.ShowLock};
  admin.Click+=delegate{if(admin.Enabled)RestartHud(true,false);};
  menu.MenuItems.Add(admin);
  menu.MenuItems.Add("-");
  menu.MenuItems.Add("종료",delegate{
   if(!exiting&&!IsDisposed&&!Disposing)ExitProgram();
  });
  return menu;
 }
 void RunApp(bool showTasks=false){
#if !ACHV
  if(showTasks)tabs.SelectedIndex=1;
#else
  if(showTasks)tabs.SelectedIndex=0;
#endif
  using(var menu=CreateTrayMenu())
  using(var tray=new NotifyIcon{ContextMenu=menu,Text=Edition.Name,Icon=Icon}){
   tray.MouseClick+=delegate(object sender,MouseEventArgs e){
    if(e.Button==MouseButtons.Left)RestoreMainWindow();
   };
   startInTray.CheckedChanged+=delegate{tray.Visible=startInTray.Checked;};
   tray.Visible=startInTray.Checked;
   if(showTasks||!startInTray.Checked){Application.Run(this);return;}
   // A close request can come from the overlay before the main form is first shown.
   if(!IsHandleCreated)CreateHandle();
   FirstOcrCheck();startOcrChecked=true;
   FormClosed+=delegate{Application.ExitThread();};
   Application.Run();
  }
 }
 void ToggleCorner(int index){
  if(IsDisposed||Disposing||!Enabled||changing||loadingOptions)return;
  try{
   if(index==0)ToggleLive(true);
#if !ACHV
   else if(index==1)navOn.Checked=!navOn.Checked;
   else if(index==2)tasksOn.Checked=!tasksOn.Checked;
#endif
   else if(index==CornerSwitches.Gear)RestoreMainWindow();
   else if(index==CornerSwitches.Exit)ConfirmExit();
   else if(index==CornerSwitches.Elevate&&CornerSwitches.ShowLock)RestartHud(true,false);
  }catch(Exception ex){Error(ex);}
  if(!IsDisposed)corner.Place(TargetWindow.Active(),live,navOn.Checked,tasksOn.Checked);
 }
 void EnableLive(bool fromOverlay=false){
  if(!navOn.Checked&&!Tracking)return;
#if !ACHV
  string enabled=navOn.Checked?(Tracking?"네비게이션 · 도전과제":"네비게이션"):"도전과제";
#else
  string enabled="도전과제";
#endif
  if(!(fromOverlay&&skipLiveWarning.Checked)&&!Ask(enabled+" 기능을 켭니다.\r\n게임이 앞에 있을 때만 화면을 읽습니다. 화면은 저장하거나 전송하지 않습니다."+
   (Tracking&&collectChoices.Checked?"\r\n선택지 문구는 이 기기에 저장됩니다. 결과는 확인 후 저장하세요.":"")+
   "\r\n\r\n운영사의 오버레이 허용 여부는 확인되지 않았습니다. 실시간 인식을 켤까요?"))return;
  StartLiveSession();
 }
 void StartLiveSession(){
#if !ACHV
  SuspendTasks();  routeWait.Reset();trip.Clear();overlay.Hide();epoch++;live=true;expiry=DateTime.MinValue;next=DateTime.MinValue;wasRunning=false;
#else
  SuspendTasks();epoch++;live=true;expiry=DateTime.MinValue;next=DateTime.MinValue;wasRunning=false;
#endif
  deadline=DateTime.UtcNow.AddMinutes(45);liveButton.Text="실시간 끄기";
  status.Text="게임 대기  ·  카제나가 앞에 있을 때만 읽습니다.";WindowState=FormWindowState.Minimized;
 }
#if !ACHV
 void StopLive(){SuspendTasks();routeWait.Reset();trip.Clear();epoch++;live=false;expiry=DateTime.MinValue;liveButton.Text="실시간 켜기";overlay.Hide();status.Text="화면 인식 중지  ·  파일 모드";}
#else
 void StopLive(){SuspendTasks();epoch++;live=false;expiry=DateTime.MinValue;liveButton.Text="실시간 켜기";status.Text="화면 인식 중지  ·  파일 모드";}
#endif
 readonly CheckBox related=Option("공통·묶음 안내");
 readonly CheckBox rewards=Option("획득 과제 안내");
 readonly RewardPanel rewardPanel=new RewardPanel();
 DateTime nextChoiceRead;
 string[] choiceKeys;
 int choiceStamp;
 readonly List<AcquisitionPanel> acquisitions=new List<AcquisitionPanel>();
 bool HasAcquisition{get{return acquisitions.Any(p=>p.Visible);}}
 void HideAcquisitions(){foreach(var p in acquisitions)if(p.Visible)p.Hide();}
 void DisplayAcquisitions(Rectangle rect,List<RewardHint> hints,Point[] tops){
  int shown=0;
  if(tops!=null&&choiceKeys!=null&&tops.Length==choiceKeys.Length){
   foreach(var group in hints.Where(h=>!String.IsNullOrEmpty(h.Item)).GroupBy(h=>h.Choice)){
    if(group.Key<1||group.Key>tops.Length)continue;
    int level=0;
    foreach(string item in group.Select(h=>h.Item).Distinct()){
     if(shown==acquisitions.Count)acquisitions.Add(new AcquisitionPanel());
     acquisitions[shown++].Display(rect,tops[group.Key-1],item,level++);
    }
   }
  }
  for(int i=shown;i<acquisitions.Count;i++)if(acquisitions[i].Visible)acquisitions[i].Hide();
 }
 void ClearRewards(){
  HideAcquisitions();
  choiceKeys=null;choiceTitles=null;nextChoiceRead=DateTime.MinValue;
  if(rewardPanel.Visible)rewardPanel.Hide();
 }
 readonly CompletionPanel alerts=new CompletionPanel();
 // Each title gets its own confirmation window. Another title or a blank
 // transition frame cannot consume its first sample.
 sealed class ToastSample {public DateTime Last;public bool Confirmed;}
 readonly Dictionary<string,ToastSample> toastSamples=new Dictionary<string,ToastSample>();
 int toastEpoch=-1;
 DateTime nextRoomScan;
 void ClearToasts(){toastSamples.Clear();toastEpoch=epoch;}
 void PruneToasts(DateTime now){
  if(toastEpoch!=epoch)ClearToasts();
  foreach(var key in toastSamples.Where(p=>(now-p.Value.Last).TotalMilliseconds>1100).Select(p=>p.Key).ToArray())
   toastSamples.Remove(key);
 }
 bool ConfirmToast(string title,DateTime time){
  PruneToasts(time);
  if(title=="")return false;
  ToastSample item;
  if(!toastSamples.TryGetValue(title,out item)){
   toastSamples[title]=new ToastSample{Last=time};return false;
  }
  if(time<=item.Last)return false;
  item.Last=time;
  if(item.Confirmed)return false;
  item.Confirmed=true;return true;
 }
 // Only a fully resolved group with a single remaining member is evidence.
 // Never infer from an aggregate counter or a locked or ambiguous slot.
 string[] RemainingMember(string[] parent){
  if(parent[0]!="0"||parent[2]!="묶음"||!Bundle.Has(parent))return null;
  var group=Bundle.Read(rules).FirstOrDefault(b=>b.Parent==parent);
  if(group==null||group.Slots.Length<2||group.Members.Any(r=>r==null||r==parent)||
     group.Members.Distinct().Count()!=group.Slots.Length||group.Done!=group.Slots.Length-1)return null;
  var child=group.Members.Single(r=>r[0]!="1");
  if(child[0]!="0"||!Goal.Local(child)||Bundle.Has(child))return null;
  string key=Recognizer.TitleKey(child[3]);
  return rules.Count(r=>Recognizer.TitleKey(r[3])==key)==1?child:null;
 }
 Visit VisitFor(string[] task){
  if(!Goal.Local(task)||!panel.Prompt)return null;
  if(!hold.Checked)return panel.CanAsk&&panel.Chaos==task[1]&&panel.Visit.Name==task[2]?panel.Visit:null;
  return inbox.Open.LastOrDefault(v=>v.Scope==task[1]&&v.Name==task[2]);
 }
 bool SuggestCompletion(string[] task,Visit visit,bool inferred){
  string name=task[3];
  if(visit.Touched.Contains(name))return false;
  if(visit.Suggested.Add(name)){
   if(inferred)visit.Inferred.Add(name);
  }else if(inferred||!visit.Inferred.Remove(name))return false;
  // Open the result immediately, but do not declare the visit finished:
  // other goals still await their own notices or a real transition.
  visit.Ask=true;
  visit.Review.Paused=true;
  if(visit==panel.Visit)panel.ApplySuggestions();
  return true;
 }
 bool ApplyToast(string raw,string title){
  if(alerts.ContainsTitle(title))return false;
  var matches=rules.Where(r=>Recognizer.TitleKey(r[3])==title).ToList();
  if(matches.Count!=1){
   if(!allTasks.Checked||Recognizer.Key(title)==""||raw.Length>160)return false;
   alerts.Add(raw,null,matches.Count==0?"":"동명 과제 "+matches.Count+"건 · 관리 탭에서 확인");
   return true;
  }
  var task=matches[0];
  Visit visit=VisitFor(task);
  if(task[0]=="1"){
   if(!warnDone.Checked||!allTasks.Checked&&visit==null)return false;
   alerts.Add(task[3],task,"이미 완료로 기록됨 · 게임 기록 확인");
   return true;
  }
  if(visit!=null)return SuggestCompletion(task,visit,false);
  bool changed=false;
  var member=RemainingMember(task);
  if(member!=null){
   Visit target=VisitFor(member);
   if(target!=null)changed=SuggestCompletion(member,target,true);
   else if(allTasks.Checked&&!alerts.ContainsTitle(Recognizer.TitleKey(member[3]))){
    alerts.Add(member[3],member,"",task[3]+"에서 추정");
    changed=true;
   }
  }
  if(!allTasks.Checked)return changed;
  alerts.Add(task[3],task,"",related.Checked?Bundle.Hint(task,Bundle.Read(rules)):"");
  return true;
 }
 bool CheckToast(string raw,DateTime captured){
  if(!WatchToast){ClearToasts();return false;}
  string title=Recognizer.TitleKey(raw);
  return ConfirmToast(title,captured)&&ApplyToast(raw,title);
 }

 bool WatchToast {
  get{return Tracking&&autoCheck.Checked&&(allTasks.Checked||panel.Prompt&&(hold.Checked?inbox.Open.Any():panel.CanAsk));}
 }
 void PlaceAlerts(Rectangle rect){
  if(!Tracking||!live||rect.IsEmpty||!autoCheck.Checked||alerts.Pending.Count==0){if(alerts.Visible)alerts.Hide();return;}
  int offset=panel.TopSpace(rect);
  bool moved=offset!=alerts.Offset||alerts.Game!=rect;
  alerts.Offset=offset;
  if(moved||!alerts.Visible||alerts.NeedsRefresh||alerts.Size!=alerts.LayoutFor(rect.Size)){alerts.Place(rect);alerts.NeedsRefresh=false;}
 }
 void SaveAlerts(){
  if(!Tracking)return;
  if(dirty||grid.IsCurrentCellDirty||grid.IsCurrentCellInEditMode){alerts.Notice="관리 탭의 편집을 먼저 저장하세요";return;}
  var selected=alerts.Pending.Where(e=>e.Chosen&&!e.Warning).ToArray();
  if(selected.Length==0)return;
  var copy=season.Data.Select(r=>r.ToArray()).ToList();
  foreach(var e in selected){
   var rows=copy.Where(r=>Recognizer.TitleKey(r[3])==e.Key).ToList();
   if(e.Unknown&&rows.Count==0){
    copy.Add(new[]{"1","","",e.Name,"조건 확인 필요","","기타",""});
   }else if(!e.Unknown&&rows.Count==1&&Goal.Id(rows[0])==e.Id&&rows[0][0]=="0"){
    rows[0][0]="1";
   }else{alerts.Notice="목록이 바뀌어 저장 보류 · 관리 탭 확인";return;}
  }
  if(copy.Count>5000){alerts.Notice="최대 5천 행까지 등록할 수 있습니다";return;}
  try{
   var seen=new HashSet<string>();foreach(var a in copy)TaskBook.Validate(a,seen,"목록 오류  ");
   season.Commit(copy);
  }catch(Exception ex){alerts.Notice="저장 실패 · 목록을 확인하세요";status.Text=ex.Message;return;}
  alerts.RemoveSaved();
  rules=season.Data;PopulateGrid();UpdateSummary();
  if(hold.Checked){inbox.Refresh(rules);BindHead(true);}
  else if(panel.Visit.Name!=""){
   panel.SetTasks(panel.Chaos,panel.Visit.Name,rules);
   panel.Selected.RemoveWhere(name=>!panel.Items.Any(t=>!t.Done&&t.Name==name));
  }
  if(live)ShowTasks(TargetWindow.Active());
  if(view.Frame!=null)RefreshHits();
  status.Text="완료 저장 "+selected.Length+"개  ·  "+SyncState();
 }
 [STAThread]static int Main(string[] args){
  TargetWindow.SetProcessDpiAwarenessContext(new IntPtr(-4));
  Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
  string resume="";bool showTasks=false;
  try{
  if(args.Length>0&&(args[0]==AdminRestart||args[0]==NormalRestart)&&
     !AcceptRestart(args,!CornerSwitches.ShowLock,out resume,out showTasks))return 1;
   string reason=AppSession.Run(delegate{using(var form=new Guide()){if(resume=="live"&&form.liveButton.Enabled)form.StartLiveSession();if(showTasks)form.WindowState=FormWindowState.Normal;form.RunApp(showTasks);}});
   if(reason!=null)MessageBox.Show(reason,Edition.Name);
  }catch(Exception e){Error(e);return 1;}finally{ReleaseChild();}return 0;
 }
}

partial class Guide {
 static string SearchText(string s){return Recognizer.TitleKey(s).ToLowerInvariant();}
 IEnumerable<string[]> Matches(string q){
  string term=SearchText(q);
  return season.Data.Where(r=>new[]{3,4,2,1,6}.Any(i=>SearchText(r[i]).Contains(term)))
   .OrderByDescending(r=>SearchText(r[3]).Contains(term));
 }
 static void MoveName(HashSet<string> set,string prior,string name){if(set.Remove(prior))set.Add(name);}
 void RenameTask(string[] row,string name){
  name=name.Trim();
  if(name.Length==0||name.IndexOfAny(new[]{'|','\r','\n','\t'})>=0||Bundle.Locked(name))throw new InvalidDataException("올바른 업적 이름을 입력하세요.");
  if(dirty||grid.IsCurrentCellDirty)throw new InvalidDataException("관리 탭의 편집 내용을 먼저 저장하거나 취소하세요.");
  int index=season.Data.IndexOf(row);
  if(index<0)throw new InvalidDataException("목록이 변경되었습니다. 다시 검색하세요.");
  if(name==row[3])return;
  if(season.Data.Any(a=>a!=row&&SearchText(a[3])==SearchText(name)))throw new InvalidDataException("같은 이름의 업적이 있습니다. 중복 여부를 확인하세요.");
  var fresh=season.Data.Select(a=>a.ToArray()).ToList();
  fresh[index][3]=name;
  foreach(var bundle in Bundle.Read(season.Data)){
   bool changed=false;
   for(int i=0;i<bundle.Slots.Length;i++)if(bundle.Members[i]==row){bundle.Slots[i]=name;changed=true;}
   if(changed)fresh[season.Data.IndexOf(bundle.Parent)][7]=String.Join(" | ",bundle.Slots);
  }
  var seen=new HashSet<string>();
  foreach(var a in fresh)TaskBook.Validate(a,seen,"이름 수정  ");
  season.CheckDisk();
  var undo=choiceLog.RenameGoal(row,name);
  try{season.Commit(fresh);}catch{undo();throw;}
  foreach(var v in inbox.Open.Concat(new[]{panel.Visit}).Distinct()){
   if(v.Name!=row[2]||(v==panel.Visit?panel.Chaos:v.Scope)!=row[1])continue;
   MoveName(v.Touched,row[3],name);MoveName(v.Suggested,row[3],name);MoveName(v.Review.Miss,row[3],name);
   if(v==panel.Visit)MoveName(panel.Selected,row[3],name);
   if(v.GoalName==row[3])v.GoalName=name;
  }
  foreach(var e in alerts.Pending.Where(e=>e.Id==Goal.Id(row)||e.Unknown&&e.Key==Recognizer.TitleKey(name))){
   e.Name=name;e.Id=Goal.Id(fresh[index]);e.Key=Recognizer.TitleKey(name);e.Unknown=false;
   e.Warning=row[0]=="1";e.Chosen=!e.Warning;e.Detail=e.Warning?"이미 완료로 기록됨 · 게임 기록 확인":row[6];
  }
  alerts.NeedsRefresh=true;ReloadLists();status.Text="이름 수정  ·  "+name+"  ·  "+SyncState();
 }
 void SearchTasks(){
  if(!grid.EndEdit()||dirty||grid.IsCurrentCellDirty)throw new InvalidOperationException("편집 중인 목록은 ‘변경 저장’을 먼저 눌러 주세요.");
  using(var form=new Form{Text=active+"  ·  업적 검색·수정",StartPosition=FormStartPosition.CenterParent,
   ShowInTaskbar=false,MinimizeBox=false,Font=uiFont,Padding=new Padding(Px(14)),BackColor=Light}){
   var area=Screen.FromControl(this).WorkingArea;
   form.Size=new Size(Math.Min(Px(900),area.Width-20),Math.Min(Px(580),area.Height-20));
   var query=new TextBox{Width=Px(395)};
   var count=L("",Px(120));
   var list=new ListBox{Dock=DockStyle.Fill,HorizontalScrollbar=true,IntegralHeight=false};
   var name=new TextBox{Width=Px(395)};
   var info=L("",Px(820));info.Height=Px(58);
   var note=L("이름을 저장하면 완료 상태를 유지하고 묶음 연결도 함께 갱신합니다.",Px(820));
   var found=new List<string[]>();
   Action select=()=>{
    int i=list.SelectedIndex;
    var a=i<0?null:found[i];name.Enabled=a!=null;name.Text=a==null?"":a[3];
    info.Text=a==null?"검색어를 줄여 보세요.":a[3]+"  ·  "+a[4];
   };
   Action reload=()=>{
    found=Matches(query.Text).ToList();
    list.BeginUpdate();list.Items.Clear();
    foreach(var a in found)list.Items.Add((a[0]=="1"?"[완료]   ":"[진행]   ")+a[3]+"     ·     "+String.Join(" / ",new[]{a[6],a[1],a[2]}.Where(s=>s!="")));
    list.EndUpdate();count.Text=found.Count+"개";
    if(found.Count>0)list.SelectedIndex=0;select();
   };
   query.TextChanged+=delegate{reload();};list.SelectedIndexChanged+=delegate{select();};
   var save=B("이름 저장",()=>{
    int i=list.SelectedIndex;if(i<0)return;
    string updated=name.Text.Trim();var row=found[i];
    if(updated==row[3]){note.Text="변경된 이름이 없습니다.";return;}
    RenameTask(row,updated);query.Text=updated;reload();note.Text=status.Text;
   },true);
   list.DoubleClick+=delegate{name.Focus();name.SelectAll();};
   name.KeyDown+=(sender,e)=>{if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;save.PerformClick();}};
   form.Controls.Add(Rows(1,Bar(L("업적·조건·구역",Px(160)),query,count),list,info,
    Bar(L("새 이름",Px(105)),name,save,B("닫기",form.Close)),note));
   reload();form.Shown+=delegate{query.Focus();};form.ShowDialog(this);
  }
 }
}

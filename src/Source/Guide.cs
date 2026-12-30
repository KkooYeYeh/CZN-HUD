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
 static readonly string Home=AppDomain.CurrentDomain.BaseDirectory;
 static string Resource(string name){
  using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
  using(var reader=new StreamReader(stream,Encoding.UTF8))return reader.ReadToEnd();
 }
 static readonly Color Navy=Color.FromArgb(5,25,44),Teal=Color.FromArgb(0,111,105),Light=Color.White;
 internal static void Write(string file,string value){
  string tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
  try{File.WriteAllText(tmp,value,new UTF8Encoding(true));if(File.Exists(file))File.Replace(tmp,file,null);else File.Move(tmp,file);}
  finally{if(File.Exists(tmp))File.Delete(tmp);}
 }
 static Label L(string s,int w=180){return new Label{Width=w,Height=35,TextAlign=ContentAlignment.MiddleLeft,Text=s,Margin=new Padding(3,2,2,2),AutoEllipsis=true};}
 static Button B(string s,Action click,bool main=false){
  var b=new StyledButton{Primary=main,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,Text=s,Height=34,Padding=new Padding(8,3,8,3),Margin=new Padding(3,2,3,2),BackColor=main?Teal:Color.White,ForeColor=main?Color.White:Navy,FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand};
  b.Style(SystemFonts.DefaultFont,1);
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
  var c=new CleanCombo{Width=width,DropDownStyle=ComboBoxStyle.DropDownList,Margin=new Padding(4,7,5,2)};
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
 readonly Board view=new Board(),map=new Board();
 readonly TextBox info=Info(),words=Info();readonly TabControl tabs=new CleanTabs{Dock=DockStyle.Fill,Padding=new Point(21,9)};
 readonly DataGridView grid=new DataGridView{Dock=DockStyle.Fill,AllowUserToAddRows=true,AllowUserToDeleteRows=true,AutoSizeRowsMode=DataGridViewAutoSizeRowsMode.None,RowHeadersWidth=32,BackgroundColor=Light,BorderStyle=BorderStyle.None,GridColor=Color.Gainsboro};
 // Native glyphs can retain the primary monitor's DPI. Measure and paint
 // from the same pixel font as the label, keeping native CheckBox input.
 sealed class OptionBox:CheckBox{
  const TextFormatFlags Flags=TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix|TextFormatFlags.VerticalCenter;
  int Side{get{return Math.Max(14,(int)Math.Round(Font.Size*1.16));}}
  int Gap{get{return Math.Max(4,Side/3);}}
  internal bool Locked;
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
    PriorityPanel.CheckMark(g,new Rectangle(x,y,size,size),SystemColors.GrayText,true,false);
   }else PaintBox(g,x,y,size,Checked,Enabled,false);
   int left=x+size+Gap;
   TextRenderer.DrawText(g,Text,Font,new Rectangle(left,Padding.Top,Width-left-Padding.Right,Height-Padding.Vertical),Enabled?ForeColor:SystemColors.GrayText,Flags);
   if(Focused&&ShowFocusCues)ControlPaint.DrawFocusRectangle(g,ClientRectangle);
  }
 }
 static void PaintBox(Graphics g,int x,int y,int size,bool marked,bool enabled,bool selected){
   var state=g.Save();
   g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
   Color ink=!enabled?SystemColors.GrayText:marked?Palette.B04.C("on"):Palette.B04.C("edge");
   float stroke=Math.Max(1f,size/14f),inset=stroke/2f;
   float d=size-stroke,corner=d*.38f;
   using(var path=new System.Drawing.Drawing2D.GraphicsPath()){
    path.AddArc(x+inset,y+inset,corner,corner,180,90);
    path.AddArc(x+inset+d-corner,y+inset,corner,corner,270,90);
    path.AddArc(x+inset+d-corner,y+inset+d-corner,corner,corner,0,90);
    path.AddArc(x+inset,y+inset+d-corner,corner,corner,90,90);path.CloseFigure();
    using(var fill=new SolidBrush(marked&&enabled?Mint:enabled?Palette.B04.C("bg"):Light))g.FillPath(fill,path);
    using(var border=new Pen(selected?Color.White:ink,stroke))g.DrawPath(border,path);
   }
   if(marked)using(var tick=new Pen(enabled?DarkMint:SystemColors.GrayText,size*.145f)){
    tick.StartCap=tick.EndCap=System.Drawing.Drawing2D.LineCap.Round;
    tick.LineJoin=System.Drawing.Drawing2D.LineJoin.Round;
    g.DrawLines(tick,new[]{new PointF(x+size*.22f,y+size*.51f),new PointF(x+size*.42f,y+size*.71f),new PointF(x+size*.79f,y+size*.29f)});
   }
   g.Restore(state);
 }
 sealed class StatusCell:DataGridViewCheckBoxCell{
  protected override Size GetPreferredSize(Graphics graphics,DataGridViewCellStyle style,int rowIndex,Size constraint){
   var size=base.GetPreferredSize(graphics,style,rowIndex,constraint);
   if(constraint.Height==0)size.Height=(int)Math.Ceiling(style.Font.Size)+style.Padding.Vertical+2;
   return size;
  }
  static Rectangle Glyph(Size area,Font font){
   int side=Math.Min(Math.Min(area.Width,area.Height)-2,(int)Math.Round(font.Size*1.16));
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
 int DoneSeconds{get{return (int)doneTime.Value;}}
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
 readonly KeyboardTaskPanel panel=new KeyboardTaskPanel();
 readonly TaskPanel preview=new TaskPanel();
 readonly RoomPanel roomPanel=new RoomPanel();
 readonly Label status=L("로컬 모드  ·  파일로만 분석",500),summary=L("",780);
 readonly ComboBox kind=Combo(Route.Names,150,0);
 readonly ComboBox primary=Combo(PriorityPanel.Labels.Skip(1).ToArray(),152,0);
 readonly ComboBox secondary=Combo(PriorityPanel.Labels,152,0);
 readonly ComboBox third=Combo(PriorityPanel.Labels,152,0);
 internal static readonly int[] kinds={0,10,3,4,Route.EnhancedRank,8,9,6,2};
 // Rank IDs remain one-based on disk and in the overlay. Only ranks 2 and 3 allow zero.
 int PrimaryId{get{return primary.SelectedIndex+1;}}
 readonly CheckBox sortieGoal=Option("출격 모드"),eliteGoal=Option("엘리트 전투 3회 이상"),unknownGoal=Option("미확인 구역 3회 이상");
 readonly CheckBox showSecond=Option("차선 표시");
 readonly ComboBox sortieMode=Combo(new[]{"기본","앵커 우선","수동 설정"},134,0);
 readonly ComboBox sortieCount=Combo(new[]{"0개","1개","2개","3개"},76,1);
 // The controls keep the preferred sortie settings while Chaos temporarily locks them.
 int manualPreset=1;
 void SetRemaining(int remaining){
  bool prev=setting;setting=true;
  try{sortieCount.SelectedIndex=remaining;}finally{setting=prev;}
 }
 int PreferredGoals(){
  int flags=(sortieGoal.Checked?Route.SortieGoal:0)|(eliteGoal.Checked?1:0)|(unknownGoal.Checked?2:0);
  return sortieGoal.Checked?Sortie.Pack(flags,sortieMode.SelectedIndex,sortieMode.SelectedIndex==Sortie.Manual?sortieCount.SelectedIndex:0):flags;
 }
 void EnableGoals(){
  bool on=sortieGoal.Checked&&!trip.ChaosMode;
  ((OptionBox)sortieGoal).Locked=trip.ChaosMode;
  sortieGoal.Enabled=navOn.Checked&&!trip.ChaosMode;
  ((OptionBox)eliteGoal).Locked=((OptionBox)unknownGoal).Locked=on;
  eliteGoal.Enabled=unknownGoal.Enabled=navOn.Checked&&!on;
  sortieMode.Enabled=navOn.Checked&&on;
  sortieCount.Enabled=sortieMode.Enabled&&sortieMode.SelectedIndex==Sortie.Manual;
  third.Enabled=navOn.Checked&&secondary.SelectedIndex>0;
 }
 void Priorities(){
  if(setting)return;
  setting=true;
  try{
   if(secondary.SelectedIndex==PrimaryId)secondary.SelectedIndex=0;
   if(secondary.SelectedIndex==0||third.SelectedIndex==PrimaryId||third.SelectedIndex==secondary.SelectedIndex)third.SelectedIndex=0;
   EnableGoals();
   route.SeasonMeals=tiles!=null&&tiles.SeasonMeals;
   route.Goals=trip.ActiveGoals(PreferredGoals());
   route.ShowSecond=showSecond.Checked;
   route.Weight=Route.Priority(kinds[PrimaryId],kinds[secondary.SelectedIndex],kinds[third.SelectedIndex]);
  }finally{setting=false;}
  Calculate();
 }
 // Retain the old first settings line for compatibility without exposing a score editor.
 string legacyWeights=String.Join(",",Route.Presets[0]);
 static int LegacyRank(string weights){
  int[] presetIds={1,2,5,1,8,3};
  for(int i=0;i<presetIds.Length;i++)if(weights==String.Join(",",Route.Presets[i]))return presetIds[i];
  return 1;
 }
 string RankPrefs(){return PrimaryId+","+secondary.SelectedIndex+","+third.SelectedIndex+","+(showSecond.Checked?"1":"0")+","+PreferredGoals();}
 // Saved rank 4 was "기타". Keep it distinct from the new priority even
 // though the compact controls reuse its slot. Promote surviving choices.
 static string StoredRanks(string value,bool writing){
  var fields=value.Split(',');
  if(fields.Length<4)return value;
  string slot=PriorityPanel.Enhanced.ToString();
  var ranks=new List<string>();
  foreach(string id in fields.Take(3)){
   if(!writing&&id==slot)continue;
   ranks.Add(writing&&id==slot?"9":!writing&&id=="9"?slot:id);
  }
  while(ranks.Count<3)ranks.Add("0");
  if(ranks[0]=="0"&&fields[0]==slot)ranks[0]="1";
  return String.Join(",",ranks.Concat(fields.Skip(3)));
 }
 void LoadRanks(string value){
  string[] parts=value.Split(',');int a,b,c,goals=0;
  if(parts.Length==5&&(!Int32.TryParse(parts[4],out goals)||goals<0||goals>127||Sortie.Mode(goals)>Sortie.Manual))return;
  if((parts.Length!=4&&parts.Length!=5)||!Int32.TryParse(parts[2],out c)||c<0||c>=kinds.Length||!Int32.TryParse(parts[0],out a)||!Int32.TryParse(parts[1],out b)||a<0||b<0||a>=kinds.Length||b>=kinds.Length)return;
  setting=true;
  try{primary.SelectedIndex=(a==0?LegacyRank(legacyWeights):a)-1;secondary.SelectedIndex=b;third.SelectedIndex=c;showSecond.Checked=parts[3]!="0";sortieGoal.Checked=Sortie.On(goals);
   sortieMode.SelectedIndex=Sortie.Mode(goals);
   sortieCount.SelectedIndex=Sortie.Mode(goals)==Sortie.Manual?Sortie.Target(goals):1;
   eliteGoal.Checked=(goals&1)!=0;unknownGoal.Checked=(goals&2)!=0;}finally{setting=false;}
  Priorities();
 }
 readonly Route route=new Route();
 readonly Stack<string> history=new Stack<string>();
 readonly PriorityPanel priorityPanel=new PriorityPanel();
 int[] CurrentRanks(){return new[]{PrimaryId,secondary.SelectedIndex,third.SelectedIndex,route.Goals};}
 bool CommitRanks(int[] ranks){
  if(!navOn.Checked)return false;
  string prior=RankPrefs();int oldPreset=manualPreset;
  try{
   int goals=trip.ChaosMode?(PreferredGoals()&~3)|(ranks[3]&3):ranks[3];
   if(!trip.ChaosMode&&Sortie.On(goals)&&Sortie.Mode(goals)==Sortie.Manual&&goals!=PreferredGoals())
    manualPreset=Sortie.Target(goals);
   LoadRanks(String.Join(",",ranks.Take(3))+","+(showSecond.Checked?"1":"0")+","+goals);
   SavePrefs();
  }catch(Exception ex){manualPreset=oldPreset;LoadRanks(prior);status.Text="순위 저장 실패  ·  "+ex.Message;return false;}
  epoch++;next=DateTime.MinValue;
  status.Text="순위 저장 완료  ·  경로 다시 계산 중";
  return true;
 }
 readonly RouteWait routeWait=new RouteWait();
 readonly TaskKeyNotice keyNotice=new TaskKeyNotice();
 bool CenterBusy{get{return routeWait.Waiting||overlay.Visible&&overlay.PathMap!=null&&overlay.PathMap.WarnDisconnected;}}
 readonly Glass overlay=new Glass();readonly Timer timer=new Timer{Interval=250};
 readonly Button liveButton;
 readonly CheckBox skipLiveWarning=new HeaderSwitch{
  Name="skipLiveWarning",Text="LIVE 버튼 경고 해제",AutoSize=true,
  BackColor=Navy,ForeColor=Color.White,Margin=new Padding(3,2,3,1)
 };
 readonly CheckBox startInTray=new HeaderSwitch{
  Name="startInTray",Text="트레이로 실행",AutoSize=true,
  BackColor=Navy,ForeColor=Color.White,Margin=new Padding(3,2,3,1)
 };
 const string TrayPreference="StartInTray";
 bool exiting,confirmingExit;
 readonly CornerSwitches corner=new CornerSwitches();
 List<Line> lines=new List<Line>(); List<string[]> rules;
 bool busy,live,wasRunning,dirty,setting;int request,epoch;DateTime next,expiry,missingSince,deadline;
 Node from;
 readonly Journey trip=new Journey();
 DateTime lastMap, lastLine;
 readonly NumericUpDown fontSize=new NumericUpDown{Minimum=14,Maximum=20,Value=16,AccessibleName="글자 크기",TextAlign=HorizontalAlignment.Center};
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
    if(ctl is Label&&!ctl.AutoSize&&!(ctl.Parent is AdaptivePanel)&&!(ctl.Parent is HeaderPanel)){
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
 // None marks a pending measurement. Do not measure until the grid is visible.
 // Retain the measured heights across tab switches when nothing changed.
 bool updatingTaskRows;
 void MeasureTaskRowsIfVisible(){
  if(!updatingTaskRows&&!grid.IsDisposed&&grid.Visible&&grid.FindForm()==this&&
     grid.AutoSizeRowsMode==DataGridViewAutoSizeRowsMode.None)
   grid.AutoSizeRowsMode=DataGridViewAutoSizeRowsMode.AllCells;
 }
 void BatchTaskRows(Action update){
  if(!Edition.Tasks||updatingTaskRows){update();return;}
  updatingTaskRows=true;
  try{
   grid.AutoSizeRowsMode=DataGridViewAutoSizeRowsMode.None;
   update();
  }finally{
   updatingTaskRows=false;
   MeasureTaskRowsIfVisible();
  }
 }
 void SizeText(){BatchTaskRows(ApplyTextSize);}
 void ApplyTextSize(){
  int size=(int)fontSize.Value;
  var old=uiFont;var oldH=heading;var oldB=bold;
  // WinForms may retain an existing font when the replacement compares equal.
  if(uiFont==null||uiFont.Size!=Px(size)){
   uiFont=new Font("맑은 고딕",Px(size),FontStyle.Regular,GraphicsUnit.Pixel);
   bold=new Font("맑은 고딕",Px(size),FontStyle.Bold,GraphicsUnit.Pixel);
  }
  int headingPx=Px(size+Palette.B05.I("offset")+5);
  if(heading==null||heading.Size!=headingPx||heading.Style!=Palette.B05.Weight)heading=new Font("맑은 고딕",headingPx,Palette.B05.Weight,GraphicsUnit.Pixel);
  SuspendLayout();
  Font=uiFont;title.Font=heading;summary.Font=bold;StyleMain();
  map.PreviewScale=uiScale;

  status.BackColor=Color.FromArgb(237,247,252);status.Padding=new Padding(Px(12),0,0,0);status.Margin=Padding.Empty;
  status.Height=summary.Height=Px(Math.Max(35,size+17));
  grid.DefaultCellStyle.Font=uiFont;grid.ColumnHeadersDefaultCellStyle.Font=Palette.B06.I("bold")==1?bold:uiFont;
  grid.DefaultCellStyle.Padding=Scaled(new Padding(Palette.B06.I("pad"),Palette.B06.I("py"),Palette.B06.I("pad"),Palette.B06.I("py")));grid.RowHeadersWidth=Px(32);
  grid.ColumnHeadersHeight=Px(Math.Max(38,size*2+4));
  int[] widths={Math.Max(70,size*3+18),145,163,200,310,175,152,360};
  for(int i=0;i<grid.Columns.Count;i++)grid.Columns[i].Width=Px(widths[i]);
  seasonName.Width=Px(240);chaosNames.Width=Px(390);
  chaos.Width=Px(190);
  chaos.DropDownWidth=Math.Max(chaos.Width,chaos.Items.Cast<string>().Max(s=>TextRenderer.MeasureText(s,uiFont).Width)+Px(45));
  foreach(var c in new[]{kind,primary,secondary,third,badgePick,mealPick,diamondPick}){
   int measured=c.Items.Cast<string>().Max(s=>TextRenderer.MeasureText(s,uiFont).Width)+Px(45);
   c.DropDownWidth=measured;
   if(!(c.Parent is AdaptivePanel))c.Width=measured;
   else c.Parent.PerformLayout();
  }

  navOn.Span=tasksOn.Span=TrackWidth(this);
  navOn.Size=tasksOn.Size=new Size(TextRenderer.MeasureText("OFF",uiFont).Width+navOn.Span+Px(14),Px(38));


  sortieMode.Width=Math.Max(Px(124),TextRenderer.MeasureText("수동 설정",uiFont).Width+Px(33));sortieCount.Width=Px(76);

  ScaleHeader();
  tabs.SizeMode=TabSizeMode.Fixed;
  tabs.ItemSize=new Size(tabs.TabPages.Cast<TabPage>().Max(t=>TextRenderer.MeasureText(t.Text,uiFont).Width)+Px(24),Math.Max(Px(38),uiFont.Height+Px(14)));
  tabs.PerformLayout();
  ResumeLayout(true);PerformLayout();Invalidate(true);
  if(old!=null&&old!=uiFont){old.Dispose();oldB.Dispose();}
  if(oldH!=null&&oldH!=heading)oldH.Dispose();
 }

 sealed class MasterSwitch:HeaderSwitch{
  public MasterSwitch(string label){
   RightSide=true;BackColor=Color.White;ForeColor=Teal;
   AccessibleName=label+" 전체";Checked=true;AutoSize=false;Margin=Padding.Empty;
  }
  protected override void OnCheckedChanged(EventArgs e){
   Text=Checked?"ON":"OFF";base.OnCheckedChanged(e);Invalidate();
  }
 }
 readonly MasterSwitch navOn=new MasterSwitch("네비게이션"),tasksOn=new MasterSwitch("도전과제");
 // The switch reflects this process's actual privilege. A cancelled prompt
 // must never change the display or become a saved startup preference.
 readonly HeaderSwitch adminOn=new HeaderSwitch{
  Name="adminOn",AccessibleName="관리자 권한",AutoCheck=false,Text="관리자 권한",
  Checked=CornerSwitches.IsAdmin,
  AccessibleDescription=!CornerSwitches.IsAdmin?"관리자 권한으로 재실행하고 다음 실행에도 유지":"일반 권한으로 재실행하고 관리자 권한 자동 요청 해제"
 };
 readonly Dictionary<MasterSwitch,Control[]> featureControls=new Dictionary<MasterSwitch,Control[]>();
 Button resetMap;
 void FeaturePage(string label,MasterSwitch toggle,Control body){
  var scroll=new Panel{Dock=DockStyle.Fill,AutoScroll=true,Margin=Padding.Empty};
  scroll.Controls.Add(body);
  bool resizing=false;
  Action resize=()=>{
   if(resizing||!scroll.Visible||scroll.ClientSize.Width<100)return;
   resizing=true;
   try{
    int w=scroll.ClientSize.Width;
    int min=body.Controls.Cast<Control>().Sum(c=>c.Margin.Vertical+(c is Board?Px(155):c.MinimumSize.Height>0?Px(275):c.GetPreferredSize(new Size(w-c.Margin.Horizontal,0)).Height));
    if(scroll.AutoScrollMinSize.Height!=min)scroll.AutoScrollMinSize=new Size(0,min);
   }finally{resizing=false;}
  };
  scroll.Resize+=delegate{resize();};body.Layout+=delegate{resize();};
  scroll.VisibleChanged+=delegate{resize();};
  FeatureBody(label,toggle,scroll,body);
 }
 void SyncFeatures(){
  foreach(var group in featureControls)foreach(var c in group.Value)c.Enabled=group.Key.Checked;
  EnableGoals();
  resetMap.Enabled=navOn.Checked;
  liveButton.Enabled=navOn.Checked||tasksOn.Checked;
 }
 void SetFeature(object sender,EventArgs e){
  if(changing||loadingOptions)return;
  SyncFeatures();epoch++;next=DateTime.MinValue;
  var sw=(MasterSwitch)sender;
  RoomEvidence("","");
  if(sw==navOn){
   overlay.Hide();priorityPanel.Dismiss();expiry=lastMap=lastLine=DateTime.MinValue;
   routeWait.Reset();trip.Clear();from=null;
  }else{
   if(pendingSave!=null)FinishAnswer(false);
   request++;ClearRewards();roomPanel.Forget();panel.Hide();alerts.Hide();ClearToasts();nextRoomScan=DateTime.MinValue;
   var v=hold.Checked?inbox.Current:panel.Visit;
   if(v!=null)v.Review.Invalidate();
  }
  if(!tasksOn.Checked&&!navOn.Checked&&live)StopLive();
  status.Text=liveButton.Enabled?sw.AccessibleName+" "+(sw.Checked?"켜짐":"꺼짐")+(live?"  ·  실시간 인식 중":"  ·  파일 모드"):"두 기능이 모두 꺼져 있습니다. 사용할 탭의 스위치를 켜세요.";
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
      (term.Length==0||row.Cells.Cast<DataGridViewCell>().Any(c=>Matches(c,term)));
    if(!show&&grid.CurrentRow==row)grid.CurrentCell=null;
    if(row.Visible!=show)row.Visible=show;
    if(show){if(first<0)first=row.Index;count++;}
   }
   if(!preservePosition&&first>=0&&grid.IsHandleCreated&&grid.Visible)grid.FirstDisplayedScrollingRowIndex=first;
   matchCount.Text=filtered?count+"건":"";
   matchCount.ForeColor=count==0?Color.Firebrick:Teal;
  }finally{grid.ResumeLayout();grid.Invalidate();}
 }
 bool loadingOptions;

 void ResetTrip(){
  epoch++;routeWait.Reset();trip.Clear();priorityPanel.Dismiss();overlay.Hide();expiry=DateTime.MinValue;next=DateTime.MinValue;
  status.Text=live?"이전 지도 삭제  ·  M으로 새 지도를 열어 주세요.":"실시간 지도 기록을 비웠습니다.";
 }
 public Guide():this(true){}
 Guide(bool autoImport){
  Icon=System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath);
  InitBooks();Updater.NoteInstall(LegacyInstall.Ran);if(Edition.Tasks)LoadChoiceLog();Font=new Font("맑은 고딕",16,GraphicsUnit.Pixel);ForeColor=Navy;BackColor=Light;
  AutoScaleMode=AutoScaleMode.None;
  StartPosition=FormStartPosition.CenterScreen;MinimumSize=new Size(935,640);ClientSize=new Size(1180,770);
  title.ForeColor=Color.White;title.Height=40;
  liveButton=B("실시간 켜기",()=>ToggleLive(false),true);
  corner.Toggle=ToggleCorner;
  resetMap=B("새로고침",ResetTrip);
  var header=Header();
  status.Dock=DockStyle.Fill;status.Margin=new Padding(13,2,6,4);status.ForeColor=Teal;
  var col=new TableLayoutPanel{Dock=DockStyle.Fill,RowCount=1,ColumnCount=2,MinimumSize=new Size(0,155)};
  col.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,68));col.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,32));col.RowStyles.Add(new RowStyle(SizeType.Percent,100));
  view.Margin=new Padding(0,0,7,0);map.Margin=Padding.Empty;
  var details=Rows(1,SideHeading("구역별 도전과제"),info,SideHeading("인식된 문구"),words);
  details.RowStyles[3]=new RowStyle(SizeType.Percent,100);
  col.Controls.Add(view,0,0);col.Controls.Add(details,1,0);
  info.Text="실시간 켜기 → 게임에서 선택 → 결과 확인 후 저장\r\n\r\n게임 화면을 저장해 두셨다면 ‘화면 파일 열기’로 과제를 미리 볼 수 있습니다.";
  var eventbar=Band("events",quickSeason,B("화면 파일 열기",()=>{var im=OpenImage();if(im!=null)Analyze(im);},true),B("예제 인식",()=>Analyze(Example())),B("다시 대조",RefreshHits),B("과제 편집",()=>tabs.SelectedIndex=Edition.Full?2:1));
  if(Edition.Maps)FeaturePage("네비게이션",navOn,MapPanel());
  adminOn.Click+=delegate{RestartHud(true);};
  if(Edition.Tasks){
   var options=Groups(new[]{"과제 안내","감지 및 알림","완료 표시"},
    new Control[]{topText,askDone,counts,hold,collectChoices},
    new Control[]{autoCheck,allTasks,warnDone,rewards,related},
    new Control[]{Bar(showDone,AutoLabel("완료 구역 표시 시간"),doneTime,AutoLabel("초  ·  0초는 시간 제한 없음  ·  구역 이동 시 닫힘"))});
   FeaturePage("도전과제",tasksOn,Rows(2,options,eventbar,col));
  }
  if(Edition.Tasks){
   var management=RulePanel(autoImport);
   var wrap=new Panel{Dock=DockStyle.Fill,AutoScroll=true};
   wrap.Controls.Add(management);Page("도전과제 관리",wrap);
   Action fitList=()=>{
    var h=management.Controls.Cast<Control>().Where(c=>c!=grid).Sum(c=>c.GetPreferredSize(new Size(Math.Max(1,wrap.ClientSize.Width),0)).Height);
    var minimum=new Size(0,h+Px(165));
    if(wrap.AutoScrollMinSize!=minimum)wrap.AutoScrollMinSize=minimum;
   };
   wrap.Resize+=delegate{fitList();};wrap.VisibleChanged+=delegate{fitList();};wrap.FontChanged+=delegate{fitList();};
  }
  if(Edition.Tasks)ShowSeason();else Text=Edition.Name;
  Controls.Add(Rows(1,header,TabHost(),status));RememberMetrics(this);LoadPrefs();SizeText();fontSize.ValueChanged+=delegate{SizeText();};
  navOn.CheckedChanged+=SetFeature;tasksOn.CheckedChanged+=SetFeature;
  try{startInTray.Checked=AppSettings.Flag(TrayPreference);}
  catch(Exception ex){status.Text="트레이 설정 읽기 실패  ·  "+ex.Message;}
  startInTray.Click+=delegate{
   try{AppSettings.Set(TrayPreference,startInTray.Checked);}
   catch(Exception ex){startInTray.Checked=!startInTray.Checked;status.Text="트레이 설정 저장 실패  ·  "+ex.Message;return;}
   if(startInTray.Checked)ShowTrayNotice();
  };
  skipLiveWarning.CheckedChanged+=delegate{
   if(changing||loadingOptions)return;
   try{SavePrefs();}catch(Exception ex){status.Text="설정 저장 실패  ·  "+ex.Message;}
  };
  doneTime.ValueChanged+=delegate{ChangeSettings();};
  panel.AttachBelow(alerts);
  panel.ShowKeyNotice=alerts.ShowKeyNotice=rect=>keyNotice.Display(rect,CenterBusy);
  panel.RefreshAfterAction=roomPanel.RefreshAfterAction=ShowTasks;
  panel.CanInput=delegate{return live&&tasksOn.Checked&&pendingSave==null&&(!roomPanel.Visible||roomPanel.Expanded);};
  alerts.CanInput=delegate{return live&&tasksOn.Checked&&autoCheck.Checked&&alerts.Pending.Count>0;};
  panel.Unavailable=alerts.Unavailable=key=>status.Text="상단 단축키 등록 실패 ("+key+") · 마우스를 사용해 주세요.";
  roomPanel.KeyUnavailable=delegate{status.Text="백틱 단축키 등록 실패 · 보조 입력으로 전환했습니다.";};
  alerts.CommitSelected=SaveAlerts;Configure(panel);panel.Answer=Answer;priorityPanel.Commit=CommitRanks;
  priorityPanel.Trip=trip;priorityPanel.UseMeals=()=>tiles.SeasonMeals;
  chaos.SelectedIndexChanged+=delegate{if(!reloading)ChangeSettings();};
  foreach(var opt in TaskOptions())opt.CheckedChanged+=delegate{ChangeSettings();};
  status.Text=!Edition.Tasks?"지도 파일을 열거나 예제 지도를 확인하세요.":choiceLog.Error!=""?choiceLog.Error:SyncState();
  FormClosing+=delegate(object sender,FormClosingEventArgs e){
   if(!exiting&&e.CloseReason==CloseReason.UserClosing){
    if(startInTray.Checked){e.Cancel=true;Hide();return;}
    if(dirty&&!Ask("저장하지 않은 과제 변경을 버리고 닫을까요?")){e.Cancel=true;return;}
   }
   ResetReader();
   timer.Stop();epoch++;corner.Dispose();routeWait.Dispose();overlay.Close();priorityPanel.Dispose();roomPanel.Dispose();panel.Dispose();alerts.Dispose();keyNotice.Dispose();rewardPanel.Dispose();foreach(var p in acquisitions)p.Dispose();preview.Dispose();try{SavePrefs();}catch(Exception ex){Error(ex);}
  };
  InitCapture();
  if(LegacyInstall.Notice!="")status.Text=LegacyInstall.Notice;
  timer.Tick+=delegate{try{TickLive();}catch(Exception ex){StopLive();status.Text=ex.Message;}};timer.Start();
 }
 void Page(string title,Control body){var p=new TabPage(title){Padding=new Padding(12,12,12,8),BackColor=Light};p.Controls.Add(body);tabs.TabPages.Add(p);}
 internal static List<string[]> LoadRules(string RuleFile){
  var header=File.ReadLines(RuleFile).FirstOrDefault();
  if(header!=TaskBook.TsvHeader&&header!=TaskBook.TsvHeader.Substring(0,TaskBook.TsvHeader.LastIndexOf('\t'))&&header!="완료\t카오스\t미확인 구역\t도전과제\t조건\t인식 단서")throw new InvalidDataException("목록 머리글을 확인하세요.");
  var rows=File.ReadAllLines(RuleFile,Encoding.UTF8).Skip(1).Where(s=>s.Trim()!="").Select(s=>TaskBook.Normalize(s.Split('\t'))).ToList();
  var seen=new HashSet<string>();
  if(rows.Any(a=>a.Length!=TaskBook.Header.Length||a[0]!="0"&&a[0]!="1"))throw new InvalidDataException("1.8 버전용 Rules.tsv를 확인하세요.");
  foreach(var a in rows)TaskBook.Validate(a,seen,"목록 오류  ");
  return rows;
 }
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
  status.Text=rows.Count+"개 삭제 예정  ·  ‘변경 저장’을 누르면 시즌 파일에 반영됩니다.";
 }
 Control RulePanel(bool autoImport){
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
   if(!autoImport){e.ThrowException=true;return;}
   status.Text="도전과제 "+(e.RowIndex+1)+"행 "+(e.ColumnIndex<0?"":grid.Columns[e.ColumnIndex].HeaderText)+" 값을 확인하세요.";
   e.ThrowException=false;e.Cancel=true;
  };
  grid.Columns[6].DisplayIndex=1;
  grid.DefaultValuesNeeded+=(sender,e)=>{e.Row.Cells[6].Value="미확인 구역";};
  taskQuery.TextChanged+=delegate{FilterTasks();};
  unfinishedOnly.CheckedChanged+=delegate{FilterTasks();};
  taskQuery.KeyDown+=delegate(object sender,KeyEventArgs e){if(e.KeyCode==Keys.Escape){taskQuery.Clear();e.SuppressKeyPress=true;}};
  grid.VisibleChanged+=delegate{MeasureTaskRowsIfVisible();};
  ReloadChaos();PopulateGrid();
  grid.CellValueChanged+=(sender,e)=>{
   dirty=true;
   if(e.RowIndex>=0&&(e.ColumnIndex==0&&unfinishedOnly.Checked||taskQuery.TextLength!=0))RefreshAfterEdit();
  };
  grid.UserDeletedRow+=delegate{dirty=true;RefreshAfterEdit();};
  grid.CurrentCellDirtyStateChanged+=delegate{if(grid.CurrentCell is DataGridViewCheckBoxCell&&grid.IsCurrentCellDirty)grid.CommitEdit(DataGridViewDataErrorContexts.Commit);};
  seasonButton=B("⚙ 시즌",ManageSeasons,true);
  var edits=Band("edits",B("변경 저장",SaveRules,true),B("변경 취소",()=>CancelRuleChanges(Ask)),B("과제 추가",()=>{taskQuery.Clear();unfinishedOnly.Checked=false;grid.Focus();grid.CurrentCell=grid.Rows[grid.NewRowIndex].Cells[6];grid.BeginEdit(true);}),B("과제 삭제",()=>DeleteRules(Ask)),B("병합 검토",ReviewTasks,true),new SearchBox(taskQuery),unfinishedOnly,matchCount);
  
  return Rows(2,Band("manage",B("업적 검색·수정",SearchTasks,true),B("묶음 보기",ShowBundles),B("선택지 기록",ShowChoices),B("최근 선택지 기록 수정",ShowRecent,true),B("기록 폴더 열기",OpenRecordFolder),seasonButton,totals),edits,grid,Bar(L("ⓘ  모든 CZN 앱을 종료한 뒤 Data 폴더의 시즌별 .czn 파일을 복사하세요.",865)));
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
 void OpenRecordFolder(){
  Process.Start(new ProcessStartInfo(Library){UseShellExecute=true});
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
  season.CommitGrid(fresh,keys);choiceLog.SyncReferences();
  ReloadLists();RefreshSeasonList();status.Text="규칙 "+fresh.Count+"개 저장 완료  ·  "+SyncState();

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
  priorityPanel.Dismiss();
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
  if(!live||!tasksOn.Checked||rect.IsEmpty||TargetWindow.Active()!=rect){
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
  public int FrameRetries;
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
  if(!tasksOn.Checked)return;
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
  catch(Exception ex){if(!IsDisposed)info.Text="인식 실패  "+ex.GetBaseException().Message;}
 }
 static Bitmap Example(){
  var b=new Bitmap(1600,900);
  using(var g=Graphics.FromImage(b))using(var h=new Font("맑은 고딕",43,FontStyle.Bold,GraphicsUnit.Pixel))using(var t=new Font("맑은 고딕",31,GraphicsUnit.Pixel))using(var bg=new SolidBrush(Color.FromArgb(36,59,83))){
   g.Clear(Navy);g.DrawString("미확인 구역    /    인식 시험",t,Brushes.LightSteelBlue,82,75);
   g.DrawString("아낌없이 주는",h,Brushes.White,82,178);
   
   int y=340;foreach(var s in new[]{"밀렵꾼을 묻어 준다","소지품을 챙긴다","새싹을 챙긴다"}){g.FillRectangle(bg,712,y,806,112);g.DrawString(s,t,Brushes.White,752,y+29);y+=160;}
  }return b;
 }
 Control MapPanel(){
  map.Map=route;map.Cursor=Cursors.Cross;map.MinimumSize=new Size(0,155);
  third.Enabled=false;
  third.SelectedIndexChanged+=delegate{Priorities();};
  primary.SelectedIndexChanged+=delegate{Priorities();};
  secondary.SelectedIndexChanged+=delegate{Priorities();};
  sortieGoal.Checked=eliteGoal.Checked=unknownGoal.Checked=false;
  sortieGoal.CheckedChanged+=delegate{
   if(!setting&&!sortieGoal.Checked)sortieMode.SelectedIndex=Sortie.Basic;
   Priorities();
  };
  sortieMode.SelectedIndexChanged+=delegate{Priorities();};
  sortieCount.SelectedIndexChanged+=delegate{if(!setting)manualPreset=sortieCount.SelectedIndex;Priorities();};
  eliteGoal.CheckedChanged+=delegate{Priorities();};
  unknownGoal.CheckedChanged+=delegate{Priorities();};
  showSecond.CheckedChanged+=delegate{Priorities();};
  map.MouseDown+=delegate(object s,MouseEventArgs e){
   if(!map.Fit.Contains(e.Location))return;
   var near=Near(e.Location);from=null;
   if(e.Button==MouseButtons.Right){if(near!=null){Remember();route.Remove(near);map.Pick=null;Calculate();}return;}
   if(near!=null){
    if(map.Pick==near && (ModifierKeys&Keys.Shift)==0){map.Pick=null;map.Invalidate();return;}
    if((ModifierKeys&(Keys.Shift|Keys.Control))!=0){
     Remember();int assign=(ModifierKeys&Keys.Shift)!=0?0:kind.SelectedIndex;
     if(assign<2)foreach(var n in route.Nodes)if(n.Kind==assign)n.Kind=7;
     near.Cutlery=near.Ingredient=false;near.Kind=assign;map.Pick=null;Calculate();return;
    }
    if(map.Pick!=null&&map.Pick!=near){Toggle(map.Pick,near);return;}
    from=near;map.Pick=near;map.Invalidate();return;
   }
   if(route.Nodes.Count>=250){status.Text="지도당 최대 250개입니다.";return;}
   int type=kind.SelectedIndex;var fit=map.Fit;Remember();
   if(type<2)foreach(var n in route.Nodes)if(n.Kind==type)n.Kind=7;
   var node=new Node((float)(e.X-fit.X)/fit.Width,(float)(e.Y-fit.Y)/fit.Height,type);
   route.Nodes.Add(node);map.Pick=null;if(type==0)kind.SelectedIndex=2;Calculate();
  };
  map.MouseUp+=delegate(object s,MouseEventArgs e){var n=Near(e.Location);if(from!=null&&n!=null&&n!=from)Toggle(from,n);from=null;};
  summary.Dock=DockStyle.Fill;summary.ForeColor=Teal;
  Priorities();
  var options=Groups(new[]{"우선순위","경로 조건"},
   new Control[]{Bar(AutoLabel("1순위"),primary),Bar(AutoLabel("2순위"),secondary),Bar(AutoLabel("3순위"),third)},
   new Control[]{Bar(sortieGoal,sortieMode,sortieCount),eliteGoal,unknownGoal});
  return Rows(2,options,Band("map",B("지도 열기",()=>{var im=OpenImage();if(im==null)return;LoadMap(im);}),
    B("지도 연결",MergeMaps),B("예제 지도",DemoMap),kind,B("한 단계 취소",()=>{if(history.Count>0){route.Read(history.Pop());map.Pick=null;Calculate();}}),
    B("초기화",()=>{Remember();route.Nodes.Clear();route.Mini=route.Auto=false;map.Pick=null;Calculate();}),showSecond,B("게임에 20초 표시",ShowRoute,true)),map,
    new Label{Text="클릭 추가  ·  두 점 연결/해제  ·  우클릭 삭제  ·  Shift 현재 위치  ·  Ctrl 유형 변경",AutoSize=true,TextAlign=ContentAlignment.MiddleCenter,Margin=Padding.Empty,Dock=DockStyle.Fill,BackColor=Color.FromArgb(26,48,68),ForeColor=Color.White,Padding=new Padding(8,9,8,9)},summary);
 }

 void SetMap(Bitmap frame,Route result){
  StopLive();request++;map.Replace(frame);history.Clear();map.Pick=from=null;
  route.Auto=result!=null;route.Mini=result!=null&&result.Mini;
  route.Nodes=result==null?new List<Node>():result.Nodes;Calculate();
  status.Text=result==null?"자동 인식이 어려운 지도입니다. 현재 위치와 목적지부터 직접 표시하세요.":
   (frame==null?"연결 지도":result.Mini?"미니맵":"확대 지도")+"  ·  지점 "+route.Nodes.Count+"개  ·  연결 "+route.Nodes.Sum(n=>n.Next.Count)+"개  ·  잘못 읽은 지점과 선은 수정하세요.";
 }
 Size fileSize;Rectangle fileContent;
 void LoadMap(Bitmap frame){
  Route result;
  var original=frame.Size;
  Rectangle selection;
  try{
   selection=GameFit.Content(frame);
   if(selection.Size!=original){
    var fitted=GameFit.Crop(frame,selection);frame.Dispose();frame=fitted;
   }
   if(GameFit.Standard(frame.Size))result=MapReader.Scan(frame,tiles);
   else using(var v=new GameViews(frame,frame.Height)){
    result=v.Scan(tiles,true);
    if(result!=null){
     selection=result.MapArea;
     var image=GameFit.Crop(frame,selection);result.MapArea=Rectangle.Empty;
     frame.Dispose();frame=image;
    }
   }
  }catch{frame.Dispose();throw;}
  SetMap(frame,result);fileSize=original;fileContent=selection;
 }
 void MergeMaps(){
  using(var dialog=new OpenFileDialog{Title="같은 판의 확대 지도 2~10장 선택 · 열이 겹쳐야 합니다",Filter="확대 지도|*.png;*.jpg;*.jpeg;*.bmp",RestoreDirectory=true,Multiselect=true}){
   if(dialog.ShowDialog()!=DialogResult.OK)return;
   if(dialog.FileNames.Length<2||dialog.FileNames.Length>10)throw new Exception("확대 지도 2~10장을 선택하세요.");
   var parts=new List<Route>();
   foreach(string file in dialog.FileNames)using(var b=new Bitmap(file)){
    if((long)b.Width*b.Height>40000000)throw new Exception("이미지가 너무 큽니다.");
    using(var loaded=GameFit.FileContent((Bitmap)b.Clone())){
     if(GameFit.Standard(loaded.Size))parts.Add(MapReader.Scan(loaded,tiles));
     else using(var v=new GameViews(loaded,loaded.Height))parts.Add(v.Scan(tiles,true));
    }
   }
   SetMap(null,MapReader.Join(parts));
  }
 }
 void Toggle(Node a,Node b){
  Remember();if(!a.Next.Remove(b))a.Next.Add(b);map.Pick=null;from=null;Calculate();
 }
 void Remember(){history.Push(route.Save());}
 Node Near(Point p){var r=map.Fit;return route.Nodes.Find(n=>Math.Abs(n.At(r).X-p.X)<Px(16)&&Math.Abs(n.At(r).Y-p.Y)<Px(16));}
 void Calculate(){
  var s=route.Solve(trip.FloorAnchors,trip.TotalAnchors);
  if(route.Best.Count>0)s=route.ScoreText()+"  ·  "+(route.Best.Count-1)+"회 이동";
  summary.Text="  "+s;map.Invalidate();
 }

 static string demo="850,5000,0,1.2;3000,2700,2,3;3000,7300,3,4;5150,2700,2,5;5150,7300,3,5;7130,5000,5,6;9200,5000,1,";
 void DemoMap(){StopLive();request++;map.Replace(null);history.Clear();route.Read(demo);map.Pick=null;Calculate();status.Text="예제 지도  ·  우선순위를 바꿔 추천 경로를 비교하세요.";}
 // Field order is the on-disk Options.txt format, including legacy prefixes.
 CheckBox[] TaskOptions(){return new[]{topText,askDone,showDone,counts,hold,autoCheck,allTasks,warnDone,rewards,related,collectChoices};}
 void LoadPrefs(){
  loadingOptions=true;
  try{
   legacyWeights=String.Join(",",Route.Presets[0]);
   LoadRanks("1,0,0,1,0");
   skipLiveWarning.Checked=false;navOn.Checked=Edition.Maps;tasksOn.Checked=Edition.Tasks;ReadPrefs();
  }
  finally{loadingOptions=false;SyncFeatures();}
 }
 void ReadPrefs(){
  ReadDelay(new string[0]);doneTime.Value=0;fontSize.Value=16;
  var options=TaskOptions();
  foreach(var option in options)option.Checked=true;
  try{
   var a=PreferenceLines();
   // Season selection restores that season's saved counters and mode independently.
   int floor=0,total=0;
   if(a.Length>10){
    var counts=a[10].Split(',');int f,t;
    if(counts.Length==2&&Int32.TryParse(counts[0],out f)&&Int32.TryParse(counts[1],out t)&&t>=0&&t<1000000){
     floor=f;total=t;
    }
   }
   trip.RestoreAnchors(floor,total,a.Length>11&&a[11]=="chaos");
   if(a.Length==0)return;
   ReadDelay(a);
   if(a.Length>0&&!String.IsNullOrWhiteSpace(a[0]))legacyWeights=a[0];
   int size;if(a.Length>3&&Int32.TryParse(a[3],out size)) {if(size>=0&&size<4)fontSize.Value=14+2*size;else if(size>=14&&size<=20)fontSize.Value=size;}
   if(a.Length>4){
    var opts=a[4].Split(',');
    if(opts.Length>=3)for(int i=0;i<Math.Min(opts.Length,options.Length);i++)options[i].Checked=opts[i]!="0";
   }
   chaos.SelectedIndex=0;
   LoadRanks(a.Length>6?StoredRanks(a[6],false):"0,0,0,1,0");
   int preset;
   manualPreset=a.Length>11&&a[11].StartsWith("manual=")&&Int32.TryParse(a[11].Substring(7),out preset)&&preset>=0&&preset<=3
    ?preset:sortieCount.SelectedIndex;
   skipLiveWarning.Checked=a.Length>9&&a[9]=="1";
   if(Edition.Full&&a.Length>8){var flags=a[8].Split(',');if(flags.Length==2){navOn.Checked=flags[0]!="0";tasksOn.Checked=flags[1]!="0";}}
   int seconds;if(a.Length>7&&Int32.TryParse(a[7],out seconds))doneTime.Value=Math.Max(0,Math.Min((int)doneTime.Maximum,seconds));
   if(a.Length>2){route.Read(a[2]);Calculate();}
  }catch{status.Text="저장된 옵션을 읽지 못했습니다. 값을 확인하세요.";}
 }
 void SavePrefs(){WriteOptions(legacyWeights+"\r\n"+(showDone.Checked?"0":"1")+"\r\n"+route.Save()+"\r\n"+(fontSize.Value%2==0?(fontSize.Value-14)/2:fontSize.Value)+"\r\n"+String.Join(",",TaskOptions().Select(o=>o.Checked?"1":"0"))+"\r\n"+chaos.Text+"\r\n"+StoredRanks(RankPrefs(),true)+"\r\n"+DoneSeconds+"\r\n"+(navOn.Checked?"1":"0")+","+(tasksOn.Checked?"1":"0")+"\r\n"+(skipLiveWarning.Checked?"1":"0")+"\r\n"+trip.FloorAnchors+","+trip.TotalAnchors+(trip.ChaosMode?"\r\nchaos":Sortie.Mode(PreferredGoals())==Sortie.Manual?"\r\nmanual="+manualPreset:""));}
 void ShowRoute(){
  if(!navOn.Checked)return;
  if(route.Best.Count<2||map.Frame==null)throw new Exception("실제 지도 파일을 열고 연결된 경로를 먼저 만드세요.");
  if(!Ask("게임이 앞에 있을 때 20초 동안 파일에서 계산한 경로를 투명 창으로 표시합니다. 현재 지도와 파일의 화면 비율 및 위치가 같아야 합니다. 운영사 허용 여부를 확인하셨나요?"))return;
  StopLive();expiry=DateTime.UtcNow.AddSeconds(20);status.Text="지도 표시 대기  ·  20초 후 해제됩니다.";WindowState=FormWindowState.Minimized;
 }
 void ToggleLive(bool fromOverlay){
  if(live)StopLive();else EnableLive(fromOverlay);
 }
 void ShowTrayNotice(){
  MessageBox.Show(this,"창을 닫아도 프로그램은 종료되지 않고 트레이로 이동합니다.\r\n다음 실행부터는 트레이로 시작합니다.\r\n\r\n트레이 아이콘을 왼쪽 클릭하거나 게임 화면의 톱니바퀴를 누르면 창이 다시 열립니다.\r\n트레이 아이콘을 오른쪽 클릭하고 ‘종료’를 선택하면 확인 없이 바로 종료됩니다.\r\n저장하지 않은 변경 사항은 사라질 수 있습니다.",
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
   string prompt=(dirty?"저장하지 않은 과제 변경을 버리고 ":"")+Edition.Name+" 프로그램을 종료할까요?";
   if(Ask(prompt)&&!IsDisposed)ExitProgram();
  }finally{confirmingExit=false;}
 }
 const string AdminRestart="--admin-restart",NormalRestart="--normal-restart",AdminStart="--admin-start";
 const string AdminPreference="RunAsAdmin";
 static void RememberAdmin(string file,bool elevated){
  try{AppSettings.Set(file,elevated);}
  catch(Exception ex){Error(new IOException("다음 실행의 권한 설정을 저장하지 못했습니다.\r\n"+ex.Message));}
 }
 // Check only on a fresh launch. A manual switch must finish before its new setting is saved.
 static bool StartAsAdmin(string file,bool elevated,Action<bool,string> launch,Func<string,bool> ask){
  if(elevated)return false;
  try{
   if(!LegacyInstall.AdminRequested(file))return false;
   launch(true,AdminStart);
   return true;
  }catch(Exception ex){
   var win=ex as System.ComponentModel.Win32Exception;
   if(win!=null&&win.NativeErrorCode==1223){
    if(ask("관리자 권한 요청을 취소해 일반 권한으로 시작합니다.\r\n다음 실행부터 관리자 권한 요청도 끌까요?"))RememberAdmin(file,false);
   }else Error(new IOException("관리자 권한으로 시작하지 못해 일반 권한으로 실행합니다.\r\n"+ex.Message));
  }
  return false;
 }
 static System.Threading.EventWaitHandle resumeChild;
 static string RestartKey(Guid key){return @"Local\CZNGuideSwitch-"+key.ToString("N");}
 static System.Threading.EventWaitHandle OpenSignal(string name){
  return System.Threading.EventWaitHandle.OpenExisting(name,System.Security.AccessControl.EventWaitHandleRights.Synchronize);
 }
 // Each process creates its own signal. The other side only needs read access
 // across the integrity boundary. Don't load preferences until the old HUD exits.
 static bool AcceptRestart(string[] args,bool elevated,out string mode,out bool tasks){
  mode="";tasks=false;
  Guid key;
  if(args.Length!=4||args[0]!=(elevated?AdminRestart:NormalRestart)||
     (args[1]!="idle"&&args[1]!="live"&&args[1]!="together")||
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
    UseShellExecute=true,Verb="runas",WorkingDirectory=Home
   };
   using(var child=Process.Start(info)){
    if(child==null)throw new InvalidOperationException("관리자 권한으로 실행할 수 없습니다.");
   }
  }else{
   dynamic desktop=DesktopShell();
   desktop.ShellExecute(Application.ExecutablePath,arguments,Home,"open",1);
  }
 }
 void RestartHud(bool tasks){
  bool elevate=!CornerSwitches.IsAdmin;
  if(confirmingExit||exiting||changing||loadingOptions||IsDisposed||Disposing||!Enabled)return;
  confirmingExit=true;
  try{
   if(pendingSave!=null){MessageBox.Show("결과 저장이 끝나면 다시 시도해 주세요.",Edition.Name);return;}
   bool unsaved=dirty||grid.IsCurrentCellDirty||alerts.Pending.Count>0||panel.CanAsk||inbox.Open.Any(v=>v.Ask);
   string warning=unsaved?"저장하지 않은 변경 사항과 대기 중인 결과가 사라질 수 있습니다.\r\n":"";
   if(trip.Complete)warning+="재실행 후 전체 지도를 다시 연결해야 합니다.\r\n";
   Control anchor=(!tasks&&corner.Visible)?(Control)corner:this;
   var work=Screen.FromControl(anchor).WorkingArea;
   using(var prompt=new AdminDialog(elevate,warning,work,GetDpiForWindow(anchor.Handle))){
    if(prompt.ShowDialog(this)!=DialogResult.OK)return;
   }
   if(IsDisposed||Disposing||pendingSave!=null)return;
   string level=elevate?"관리자 권한":"일반 권한";
   string mode=live?"live":"idle";
   var key=Guid.NewGuid();string name=RestartKey(key);
   var signal=new System.Threading.EventWaitHandle(false,System.Threading.EventResetMode.ManualReset,name);
   try{
    LaunchHud(elevate,(elevate?AdminRestart:NormalRestart)+" "+mode+(tasks?" tasks ":" overlay ")+key.ToString("N"));
    if(!ChildReady(name))throw new InvalidOperationException(level+"으로 실행된 새 HUD를 확인하지 못했습니다. 현재 HUD를 유지합니다.");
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
  var admin=new MenuItem("관리자 권한으로 실행"){Enabled=!CornerSwitches.IsAdmin};
  admin.Click+=delegate{if(admin.Enabled)RestartHud(false);};
  menu.MenuItems.Add(admin);
  menu.MenuItems.Add("-");
  menu.MenuItems.Add("종료",delegate{
   if(!exiting&&!IsDisposed&&!Disposing)ExitProgram();
  });
  return menu;
 }
 NotifyIcon CreateTrayIcon(ContextMenu menu){
  return new NotifyIcon{Text=Edition.Name,Icon=Icon,ContextMenu=menu};
 }
 void RunApp(bool showTasks=false){
  if(showTasks&&Edition.Full)tabs.SelectedIndex=1;

  using(var menu=CreateTrayMenu())
  using(var tray=CreateTrayIcon(menu)){
   tray.MouseClick+=delegate(object sender,MouseEventArgs e){
    if(e.Button==MouseButtons.Left)RestoreMainWindow();
   };
   startInTray.CheckedChanged+=delegate{tray.Visible=startInTray.Checked;};
   tray.Visible=startInTray.Checked;
   ScheduleUpdates();
   if(showTasks||!startInTray.Checked){Application.Run(this);return;}
   // A close request can come from the overlay before the main form is first shown.
   if(!IsHandleCreated)CreateHandle();
   FormClosed+=delegate{Application.ExitThread();};
   Application.Run();
  }
 }
 void ToggleCorner(int index){
  if(IsDisposed||Disposing||!Enabled||changing||loadingOptions||(!Edition.Full&&(index==1||index==2)))return;
  try{
   if(index==0)ToggleLive(true);
   else if(index==1)navOn.Checked=!navOn.Checked;
   else if(index==2)tasksOn.Checked=!tasksOn.Checked;
   else if(index==CornerSwitches.Gear)RestoreMainWindow();
   else if(index==CornerSwitches.Exit)ConfirmExit();
   else if(index==CornerSwitches.Privilege)RestartHud(false);
  }catch(Exception ex){Error(ex);}
  if(!IsDisposed)corner.Place(TargetWindow.Active(),live,navOn.Checked,tasksOn.Checked);
 }
 void EnableLive(bool fromOverlay){
  if(!navOn.Checked&&!tasksOn.Checked)return;
  string enabled=navOn.Checked?(tasksOn.Checked?"네비게이션 · 도전과제":"네비게이션"):"도전과제";
  bool skipWarning=fromOverlay&&skipLiveWarning.Checked;
  if(!skipWarning&&!Ask(enabled+" 기능을 켭니다.\r\n게임이 앞에 있을 때만 화면을 읽습니다. 화면은 저장하거나 전송하지 않습니다."+
   (tasksOn.Checked&&collectChoices.Checked?"\r\n선택지 문구는 이 기기에 저장됩니다. 결과는 확인 후 저장하세요.":"")+
   "\r\n\r\n운영사의 오버레이 허용 여부는 확인되지 않았습니다. 실시간 인식을 켤까요?"))return;
  StartLiveSession();
 }
 void StartLiveSession(){
  TargetWindow.ClearFit();
  SuspendTasks();routeWait.Reset();trip.Clear();overlay.Hide();epoch++;live=true;expiry=DateTime.MinValue;next=DateTime.MinValue;wasRunning=false;
  deadline=DateTime.UtcNow.AddMinutes(45);liveButton.Text="실시간 끄기";
  status.Text="게임 대기  ·  카제나가 앞에 있을 때만 읽습니다.";WindowState=FormWindowState.Minimized;
 }
 void StopLive(){
  ResetReader();
  SuspendTasks();routeWait.Reset();trip.Clear();epoch++;live=false;expiry=DateTime.MinValue;liveButton.Text="실시간 켜기";overlay.Hide();status.Text="화면 인식 중지  ·  파일 모드";}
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
  get{return tasksOn.Checked&&autoCheck.Checked&&(allTasks.Checked||panel.Prompt&&(hold.Checked?inbox.Open.Any():panel.CanAsk));}
 }
 void PlaceAlerts(Rectangle rect){
  if(!tasksOn.Checked||!live||rect.IsEmpty||!autoCheck.Checked||alerts.Pending.Count==0){if(alerts.Visible)alerts.Hide();return;}
  int offset=panel.TopSpace(rect);
  bool moved=offset!=alerts.Offset||alerts.Game!=rect;
  alerts.Offset=offset;
  if(moved||!alerts.Visible||alerts.NeedsRefresh||alerts.Size!=alerts.LayoutFor(rect.Size)){alerts.Place(rect);alerts.NeedsRefresh=false;}
 }
 void SaveAlerts(){
  if(!tasksOn.Checked)return;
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
 readonly CheckBox allowCapture=new HeaderSwitch{
  Name="allowCapture",Text="오버레이 캡처 허용",AutoSize=true,BackColor=Navy,ForeColor=Color.White,Margin=new Padding(3,2,3,1)
 };
 const string CapturePreference="AllowOverlayCapture";
 GameWindowReader gameReader;
 Bitmap isolatedFrame;
 readonly BitmapSlot frames=new BitmapSlot(),strips=new BitmapSlot();
 Rectangle lastGame;
 Size fitChecked;DateTime nextFit;
 DateTime firstFrameDue;
 bool switchingCapture;
 void ResetReader(){
  frames.Clear();strips.Clear();Recognizer.ClearOcr();MapReader.ReleaseScratch();
  if(isolatedFrame!=null){isolatedFrame.Dispose();isolatedFrame=null;}
  var old=gameReader;gameReader=null;
  if(old!=null)old.Dispose();
  lastGame=Rectangle.Empty;
 }
 void InitCapture(){
  try{
   bool saved=AppSettings.Flag(CapturePreference);
   keyNotice.AllowCapture=routeWait.AllowCapture=overlay.AllowCapture=saved;allowCapture.Checked=saved;
  }catch(Exception ex){status.Text="캡처 설정 읽기 실패 · "+ex.Message;}
  allowCapture.CheckedChanged+=delegate{
   if(switchingCapture)return;
   bool value=allowCapture.Checked;
   switchingCapture=true;
   try{
    ResetReader();keyNotice.AllowCapture=routeWait.AllowCapture=overlay.AllowCapture=value;
    AppSettings.Set(CapturePreference,value);
    epoch++;next=DateTime.MinValue;
    status.Text=value?"오버레이 캡처 허용 · 화면 캡처 Win+Shift+S / 녹화 Win+Shift+R":"오버레이 캡처 허용 해제 · 기존 화면 인식 사용";
   }catch(Exception ex){
    allowCapture.Checked=!value;
    try{keyNotice.AllowCapture=routeWait.AllowCapture=overlay.AllowCapture=!value;}catch{overlay.Hide();}
    status.Text="캡처 설정 변경 실패 · "+ex.Message;
   }finally{switchingCapture=false;}
  };
 }
 bool PrepareFrame(Rectangle rect,bool probeOnly=false){
  if(isolatedFrame!=null)return true;
  IntPtr hwnd=TargetWindow.GameHandle(rect);
  if(hwnd==IntPtr.Zero)return false;
  try{
   if(gameReader==null||!gameReader.Matches(hwnd,rect.Size)){
    ResetReader();lastGame=rect;
    gameReader=new GameWindowReader(hwnd,rect.Size);firstFrameDue=DateTime.UtcNow.AddSeconds(4);
   }
   var frame=probeOnly?gameReader.Read(rect,strips,Recognizer.ChoiceTop(rect.Height)):gameReader.Read(rect,frames);
   if(frame==null){
    if(DateTime.UtcNow>firstFrameDue)throw new TimeoutException("게임 창에서 새 화면을 받지 못했습니다.");
    return false;
   }
   firstFrameDue=DateTime.MaxValue;
   if(TargetWindow.GameHandle(rect)!=hwnd){frame.Dispose();ResetReader();return false;}
   isolatedFrame=frame;return true;
  }catch(Exception ex){
   // Never substitute a desktop frame containing our own marks.
   StopLive();status.Text="실시간 중지 · 오버레이 캡처 허용을 해제한 뒤 다시 켜세요. "+ex.GetBaseException().Message;
   return false;
  }
 }
 Bitmap RecognitionFrame(Rectangle rect){
  if(!allowCapture.Checked)return TargetWindow.Frame(rect,frames);
  if(isolatedFrame!=null&&isolatedFrame.Size!=rect.Size){strips.Put(isolatedFrame);isolatedFrame=null;}
  if(!PrepareFrame(rect)){next=DateTime.UtcNow.AddMilliseconds(60);return null;}
  var result=isolatedFrame;isolatedFrame=null;return result;
 }
 Bitmap ChoiceStrip(Rectangle rect,int top){
  var part=new Rectangle(0,top,rect.Width,rect.Height-top);
  var b=strips.Take(part.Size,System.Drawing.Imaging.PixelFormat.Format32bppArgb);
  try{using(var g=Graphics.FromImage(b))g.CopyFromScreen(rect.X,rect.Y+top,0,0,b.Size);return b;}
  catch{b.Dispose();throw;}
 }
 void TickLive(){
  try{TickGame();}finally{
   if(isolatedFrame!=null){(isolatedFrame.Size==lastGame.Size?frames:strips).Put(isolatedFrame);isolatedFrame=null;}
  }
 }


 bool ItemReceipt(Bitmap strip,Rectangle rect,Point origin=default(Point)){
  if(!Recognizer.ReceiptPrompt(strip,rect.Height))return false;
  var area=Recognizer.ReceiptArea(rect.Size);
  if(strip.Size==rect.Size)return Recognizer.ReceiptHeading(strip,area);
  area.Offset(origin);
  if(allowCapture.Checked)return gameReader!=null&&gameReader.CheckRegion(area,Recognizer.ReceiptHeading);
  // Desktop mode normally reads only the bottom strip. Check this tiny
  // additional region only on a matching close prompt.
  using(var title=new Bitmap(area.Width,area.Height)){
   using(var g=Graphics.FromImage(title))g.CopyFromScreen(rect.X+area.X,rect.Y+area.Y,0,0,title.Size);
   return Recognizer.ReceiptHeading(title,new Rectangle(Point.Empty,title.Size));
  }
 }
 void TickGame(){
  var rect=TargetWindow.Active();
  if(rect.IsEmpty){
   var prior=lastGame;
   if(gameReader!=null||!prior.IsEmpty)ResetReader();
   // Freeze the last overlay for the Windows clipping selector. Do not read the desktop.
   if(allowCapture.Checked&&TargetWindow.SelectingCapture(prior)){lastGame=prior;return;}
  }
  if(rect.Size!=lastGame.Size){
   fitChecked=Size.Empty;
   next=DateTime.MinValue;nextChoiceRead=DateTime.MinValue;
   if(rect.IsEmpty)TargetWindow.ClearFit();
  }
  lastGame=rect;
  corner.Place(rect,live,navOn.Checked,tasksOn.Checked);
  if(!live&&expiry==DateTime.MinValue){
   if(timer.Interval!=250)timer.Interval=250;
   return;
  }
  if(!navOn.Checked&&(!live||!tasksOn.Checked)){StopLive();return;}
  var now=DateTime.UtcNow;
  if(!live){
   if(now>=expiry){StopLive();return;}
   if(rect.IsEmpty||map.Frame==null){overlay.Hide();return;}
   route.MapArea=Rectangle.Empty;
   double ratio=(double)rect.Width/rect.Height;
   if(fileContent.Size!=fileSize&&Math.Abs(ratio-(double)fileSize.Width/fileSize.Height)<=.035){
    route.MapArea=new Rectangle(fileContent.X*rect.Width/fileSize.Width,fileContent.Y*rect.Height/fileSize.Height,
     fileContent.Width*rect.Width/fileSize.Width,fileContent.Height*rect.Height/fileSize.Height);
   }else if(Math.Abs(ratio-(double)map.Frame.Width/map.Frame.Height)>.035){overlay.Hide();return;}
   overlay.Place(rect,route);return;
  }
  routeWait.Advance(rect,navOn.Checked);
  if(keyNotice.Visible)keyNotice.Display(rect,CenterBusy);
  // Observe the button before any slow OCR or map work, including between
  // full scans and while an earlier frame is being processed.
  // A reward or settlement can be the next stop after Continue. On a pending
  // transition reuse the next normal scan to hand off to the new exit cue.
  bool checkExit=navOn.Checked&&!rect.IsEmpty&&(routeWait.Waiting?(!busy&&now>=next):(routeWait.Armed||!overlay.Visible));
  Visit watchVisit=tasksOn.Checked?(hold.Checked?inbox.Current:panel.Visit):null;
  if(pendingSave!=null&&(rect.IsEmpty||pendingSave.Epoch!=epoch))FinishAnswer(false);
  bool watchResult=collectChoices.Checked&&panel.Prompt&&watchVisit!=null&&!watchVisit.Closed&&watchVisit.Scene!=null&&!watchVisit.CompletedOnly&&!watchVisit.Review.Ready;
  bool sampling=watchResult&&!watchVisit.Review.Manual&&!watchVisit.Review.Paused;
  if(rect.IsEmpty){RoomEvidence("","");ClearToasts();if(sampling)watchVisit.Review.Invalidate();}
  else if((watchResult||checkExit)&&(!allowCapture.Checked||
     PrepareFrame(rect,!watchResult&&!routeWait.Armed&&(busy||now<next)))){
   try{
    int top=Recognizer.ChoiceTop(rect.Height);
    var strip=allowCapture.Checked?isolatedFrame:ChoiceStrip(rect,top);
    try{
     using(var views=GameFit.Standard(rect.Size)?null:new GameViews(strip,rect.Height,true)){
     var options=views==null?strip:views.Main;
     var action=views==null?strip:views.Exit;
     int height=views==null?rect.Height:views.Center.Height;
     bool orange=Recognizer.ContinueSurface(action,height);
     if(action!=options&&!orange&&Recognizer.ContinueSurface(options,height)){action=options;orange=true;}
     bool confirmed=orange&&watchResult&&Recognizer.ContinueButton(action,height);
     bool forward=confirmed||orange&&checkExit&&!routeWait.Armed&&Recognizer.ContinueButton(action,height,true);
     if(forward&&Recognizer.Cards(options,height))forward=confirmed=false;
     bool exitPanel=false;
     if(checkExit&&!forward){
      bool travel=orange||Recognizer.TravelSurface(action,height,routeWait.Armed);
      if(routeWait.Armed&&travel)exitPanel=true;
      else if(travel&&Recognizer.TravelCaption(action,height)&&!Recognizer.Cards(options,height))exitPanel=true;
      else exitPanel=Recognizer.SettlementExit(action,height)||(views==null?ItemReceipt(strip,rect):
       ItemReceipt(options,new Rectangle(rect.Location,views.Choices.Size),views.Choices.Location));
      if(!exitPanel&&routeWait.Active&&Recognizer.StoreOpen(action,height))routeWait.Reset();
     }
     if(checkExit&&routeWait.Observe(rect,forward||exitPanel,orange||exitPanel)){
      next=DateTime.MinValue;
      RoomEvidence("","");
      if(panel.DonePlate){panel.Hide();roomPanel.Hide();}
     }
     if(confirmed&&TargetWindow.Active()==rect){
      watchVisit.SeeContinue();next=DateTime.MinValue;ShowTasks(rect);
     }else if(sampling){
      int count;int mark=Recognizer.ChoiceMark(options,height,out count);
      if(TargetWindow.Active()==rect)watchVisit.SampleChoice(mark,count,now);
      else watchVisit.Review.Invalidate();
     }
     }
    }
    finally{if(strip!=null&&strip!=isolatedFrame)strips.Put(strip);}
   }catch{if(watchResult)watchVisit.Review.Invalidate();}
  }
  if(!live)return;
  if(rect.IsEmpty||rewardPanel.Visible&&rewardPanel.Game!=rect||acquisitions.Any(p=>p.Visible&&p.Game!=rect))ClearRewards();
  if(rect.IsEmpty||overlay.Visible&&overlay.Bounds!=rect){overlay.Hide();priorityPanel.Dismiss();}
  bool toastBurst=toastSamples.Values.Any(t=>(now-t.Last).TotalMilliseconds<1100);
  int refresh=sampling&&!rect.IsEmpty?65:checkExit||routeWait.Active?80:HasAcquisition?90:toastBurst&&!rect.IsEmpty?80:overlay.Visible?80:watchVisit!=null&&watchVisit.Scan.Unsure&&!watchVisit.Ask&&!rect.IsEmpty?100:250;
  if(timer.Interval!=refresh)timer.Interval=refresh;
  if(rect.IsEmpty||panel.Game!=rect)panel.Hide();
  if(rect.IsEmpty||roomPanel.Game!=rect)roomPanel.Hide();
  if(roomPanel.Visible&&(!roomPanel.Matches(panel)||panel.Visit.Closed||!tasksOn.Checked))roomPanel.Forget();
  PlaceAlerts(rect);
  if(tasksOn.Checked&&!rect.IsEmpty&&(panel.CompletedExpired||roomPanel.Visible&&roomPanel.CompletedExpired||hold.Checked&&inbox.Head!=null&&!panel.Visible&&!roomPanel.Visible&&CanShowRoom()))ShowTasks(rect);
  if(now<next||busy)return;next=now.AddSeconds(2);
  if(!TargetWindow.Running()){
   if(pendingSave!=null)FinishAnswer(false);
   if((wasRunning&&(now-missingSince).TotalSeconds>9)||(!wasRunning&&now>deadline)){
    StopLive();
   }
   return;
  }
  wasRunning=true;missingSince=now;
  if(!rect.IsEmpty&&(navOn.Checked||tasksOn.Checked))LiveFrame(rect);
 }
 void ApplyFormation(FormationKind formation){
  if(!trip.ApplyFormation(formation))return;
  bool team=formation==FormationKind.Team;
  if(team&&sortieMode.SelectedIndex==Sortie.Manual)SetRemaining(manualPreset);
  routeWait.Reset();priorityPanel.Dismiss();overlay.Hide();
  ClearRewards();roomPanel.Forget();panel.Hide();
  Priorities();
  status.Text=team?"팀 편성 · 앵커 초기화 및 출격 모드 잠금":"전투원 편성 · 출격 모드 잠금 해제";
  try{SavePrefs();}catch(Exception ex){status.Text="편성 상태 저장 실패 · "+ex.Message;}
 }
 async void LiveFrame(Rectangle rect){
  int id=epoch;busy=true;bool processed=false;
  Bitmap frame=null;
  bool deferSave=false;
  try{
   // Keep the current frame visible until a complete replacement is ready.
   bool navigate=navOn.Checked,track=tasksOn.Checked;
   bool grace=navigate&&overlay.Visible&&(DateTime.UtcNow-lastMap).TotalMilliseconds<300;
   if(!live||epoch!=id)return;
   DateTime captured=DateTime.UtcNow;
   frame=RecognitionFrame(rect);
   if(frame==null){
    // A pool may not have another frame on the exact tick a user clicks Save.
    if(allowCapture.Checked&&pendingSave!=null&&live&&epoch==id&&pendingSave.FrameRetries++<4)deferSave=true;
    return;
   }
   bool native=!GameFit.Standard(rect.Size);
   if(native&&(fitChecked!=rect.Size||captured>=nextFit)){
    // Retry a negative result after fades, never re-read a confirmed inset.
    fitChecked=rect.Size;nextFit=captured.AddMilliseconds(800);
    var content=GameFit.Content(frame);
    if(content.Size!=frame.Size){
     // All subsequent desktop, window-capture and hit-test coordinates use
     // the same inset client. Reuse this frame instead of waiting for a new one.
     if(!TargetWindow.SetFit(rect,content)){next=DateTime.MinValue;return;}
     var cropped=GameFit.Crop(frame,content);frame.Dispose();frame=cropped;
     content.Offset(rect.Location);rect=content;native=false;
     lastGame=rect;corner.Place(rect,live,navOn.Checked,tasksOn.Checked);
     routeWait.Advance(rect,navOn.Checked);
    }
   }
   var recognitionSize=native?GameFit.Center(rect.Size).Size:rect.Size;
   FormationKind formation=FormationKind.None;
   Route scanned=null;bool cards=false;int mark=-1,slots=0;
   bool watchRewards=track&&(rewards.Checked||related.Checked)&&rules.Any(r=>RewardHint.CanShow(r,rewards.Checked,related.Checked));
   if(track&&!watchRewards&&related.Checked&&!rewards.Checked)
    watchRewards=Bundle.Read(rules).Any(b=>b.Parent[0]=="0"&&b.Members.Any(a=>a!=null&&RewardHint.CanShow(a,true,false)));
   bool collect=track&&collectChoices.Checked&&choiceLog.Error==""&&rules.Any(Goal.Local);
   var reading=hold.Checked?inbox.Current:panel.Visit;
   bool button=false,sceneVisible=false;
   int transition=routeWait.Revision;
   bool awaitingMap=routeWait.Waiting;
   bool continued=false,watchContinue=panel.Prompt&&reading!=null&&(reading.Seen||reading.Scene!=null)&&!reading.Closed&&!reading.CompletedOnly;
   // Capture the draft identity before leaving the UI thread. A different
   // visit, a revised selection or an explicit correction cancels this read.
   var rolling=collect&&watchContinue&&reading.Scene!=null&&!reading.Scan.Changed&&reading.Review.MonitorRoll?reading.Review:null;
   int rollRevision=rolling==null?-1:rolling.PickRevision,rollResult=0;
   bool rollPanel=false,recentRoll=rolling!=null&&rolling.RecentPanel(captured);
   bool retryMenu=collect&&reading!=null&&(!reading.Closed||reading.Scene!=null)&&(reading.Scene==null||reading.Scan.Unsure);
   bool menuRead=false;
   Point[] tops=null;
   var names=choiceTitles;
   var keys=choiceKeys;int stamp=choiceStamp;var due=nextChoiceRead;
   bool watchToast=WatchToast;string title="";
   bool events=track&&rules.Any(Goal.Local)&&(panel.ShowText||panel.ShowDone||panel.Prompt);
   // A quick toast poll between room reads should not double the cost of header OCR.
   bool checkRoom=panel.Visit.Name!=""||!watchToast||captured>=nextRoomScan;
   bool detect=events&&checkRoom&&(hold.Checked||panel.AllDone||panel.Visit.Name==""||panel.Visit.AtMap||!panel.Visit.Seen&&!panel.Visit.Ask&&!panel.Visit.Closed);
   if(collect&&events&&!hold.Checked&&panel.Visit.Name!=""&&!panel.Visit.Closed&&!panel.Visit.Ask&&panel.Visit.Scene==null)detect=true;
   bool watch=events&&panel.Prompt&&!panel.Visit.Closed;
   bool pinned=events&&visibleRoom!="",stillHere=false;
   if(!allowCapture.Checked)foreach(var mask in new TaskPanel[]{panel,roomPanel,alerts,rewardPanel}.Concat(acquisitions))if(mask.Visible){
    var area=mask.Bounds;area.Offset(-rect.X,-rect.Y);
    using(var g=Graphics.FromImage(frame))g.FillRectangle(Brushes.Black,area);
   }
   var activeRules=detect&&!pinned?RecognitionRules():null;
   var text=await Task.Run(()=>{
    using(var views=native?new GameViews(frame,frame.Height):null){
    var image=native?views.Main:frame;
    // Even at zero anchors the next formation can change the active mode.
    try{if(Edition.Maps)formation=Recognizer.Formation(frame);}catch(Exception){formation=FormationKind.None;}
    if(formation!=FormationKind.None)return new List<Line>();
    if(watchToast){
     try{title=Recognizer.Toast(image);}catch(Exception){title="";} // Optional OCR must not stop manual confirmation.
    }
    // A map can end an encounter even if route calculation is disabled.
    if(navigate||events&&reading!=null&&!reading.Closed&&reading.Name!="")
     scanned=native?views.Scan(tiles,navigate):MapReader.Scan(image,tiles,navigate);
    if(scanned==null&&grace)return new List<Line>();
    bool checkedCards=pinned||watch||watchRewards||collect&&events||awaitingMap;
    if(checkedCards)cards=Recognizer.Cards(image);
    bool checkedMark=cards&&(watchRewards||collect||scanned!=null&&watchContinue);
    if(checkedMark)mark=Recognizer.ChoiceMark(image,image.Height,out slots);
    if(collect&&watchContinue&&scanned==null&&slots==0&&(cards||rolling!=null)){
     try{
      rollPanel=Recognizer.DicePanel(image);
      // The dismissal line below a settled roll also looks like a card edge.
      // Keep filtering it even after a result has been accepted.
      if(rollPanel)cards=false;
      if(rolling!=null&&(rollPanel||recentRoll&&!cards))rollResult=Recognizer.DiceResult(image);
     }catch(Exception){rollResult=0;} // OCR unavailable: leave manual buttons usable.
    }
    if(cards&&scanned!=null&&watchContinue){
     if(slots>=2)scanned=null;
    }
    if(awaitingMap&&scanned==null)sceneVisible=Recognizer.VisibleScene(image);
    if(!cards&&scanned==null&&(watchContinue||navigate)){
     button=Recognizer.ContinueButton(image,image.Height)||native&&Recognizer.ContinueButton(views.Exit,image.Height);
     if(button&&!checkedCards&&Recognizer.Cards(image))button=false;
     continued=watchContinue&&button;
    }
    if(cards&&(watchRewards||collect&&events)&&title==""){
     try{
      int current=Recognizer.ChoiceStamp(image);
      if(watchRewards){
       tops=Recognizer.CardTops(image,slots);
       foreach(var p in tops)current=unchecked(current*31+p.X+4099*p.Y);
      }
      if(keys==null||current!=stamp||captured>=due||retryMenu){
       menuRead=collect&&slots>=2;
       if(!checkedMark)mark=Recognizer.ChoiceMark(image,image.Height,out slots);
       keys=Recognizer.ReadChoices(image,menuRead,out names,mark,slots,tops);stamp=current;due=captured.AddSeconds(5);
      }
     }catch(Exception){keys=null;} // Optional hints must never interrupt the confirmation flow.
    }
    if(native){
     views.RestorePoints(tops);
     if(scanned==null&&(pinned||detect))views.PrepareHeader();
    }
    if(pinned&&scanned==null){
     stillHere=Recognizer.RoomScreen(image,cards,button);
     // Retain story OCR for choice history, never use it to rename a locked room.
     return stillHere&&menuRead?Recognizer.Header(image,null,true):new List<Line>();
    }
    return !continued&&scanned==null&&detect&&title==""?Recognizer.Header(image,activeRules,checkedCards?(bool?)cards:null):new List<Line>();
    }
   });
   if(!live||epoch!=id||IsDisposed||rect!=TargetWindow.Active())return;
   if(formation!=FormationKind.None){
    ApplyFormation(formation);
    next=DateTime.UtcNow.AddMilliseconds(250);processed=true;return;
   }
   // A newer exit cue supersedes a map scan still in flight. Do not feed
   // the old map to the journey or draw it over the next screen.
   if(navigate&&scanned!=null&&transition!=routeWait.Revision){
    if(CheckToast(title,captured))ShowTasks(rect);
    next=DateTime.MinValue;return;
   }
   if(!cards||scanned!=null||grace||!(watchRewards||collect)||title!=""||keys==null)ClearRewards();
   else{choiceTitles=names;choiceKeys=keys;choiceStamp=stamp;nextChoiceRead=due;}
   if(scanned!=null)nextRoomScan=DateTime.MinValue;
   else if(detect&&!grace&&title=="")nextRoomScan=captured.AddMilliseconds(850);
   UpdateRoom(stillHere,!events||scanned!=null||grace||pinned&&!stillHere,text,recognitionSize);
   string region=visibleRoom,scope=visibleScope;
   // A reply from a frame captured before a button transition cannot
   // re-arm, cancel or finish the new loading animation.
   if(transition==routeWait.Revision&&navigate){
    if(button)routeWait.Observe(rect,true,true);
    else if(scanned!=null&&routeWait.Armed)routeWait.Reset();
    else routeWait.OnScene(scanned!=null&&scanned.Mini,scanned!=null||cards||region!="",sceneVisible);
   }
   if(CheckToast(title,captured))ShowTasks(rect);
   if(scanned!=null){
    if(!navigate){
     Observe("",false,true);ShowTasks(rect);processed=true;
     next=DateTime.UtcNow.AddMilliseconds(300);return;
    }
    int beforeFloor=trip.FloorAnchors,beforeTotal=trip.TotalAnchors;
    var guidance=trip.Push(scanned,route.Weight,showSecond.Checked,route.Goals);
    if(beforeFloor!=trip.FloorAnchors||beforeTotal!=trip.TotalAnchors){
     if(Sortie.On(route.Goals)&&Sortie.Mode(route.Goals)==Sortie.Manual&&scanned.Goals!=route.Goals){
      route.Goals=scanned.Goals;SetRemaining(Sortie.Target(route.Goals));
     }
     try{SavePrefs();}catch(Exception ex){guidance.Hint+=" · 앵커 저장 실패 "+ex.Message;}
    }
    status.Text=guidance.Hint;
    lastMap=DateTime.UtcNow;
    next=lastMap.AddMilliseconds(65);
    bool transient=guidance.Best.Count==0&&!scanned.Fresh&&overlay.Visible&&
     overlay.PathMap!=null&&overlay.PathMap.Mini==scanned.Mini&&
     (lastMap-lastLine).TotalMilliseconds<300&&
     (guidance.Hint.Contains("확인 중")||guidance.Hint.Contains("현재 위치를 확인")||guidance.Hint.Contains("미니맵에서 위치 대조"));
    if(guidance.Best.Count>0)lastLine=lastMap;
    if(!transient)overlay.Place(rect,guidance);
    if(transition==routeWait.Revision)
     routeWait.OnPresented(guidance,!transient&&overlay.Visible&&overlay.Bounds==rect);
    if(scanned.Mini)priorityPanel.Dismiss();else priorityPanel.Place(rect,CurrentRanks());
    if(track&&(scanned.Mini||hold.Checked||panel.AllDone)){Observe("",false,true);ShowTasks(rect);}else{panel.Hide();roomPanel.Hide();}
    processed=true;
    return;
   }
   if(grace){processed=true;next=DateTime.UtcNow.AddMilliseconds(65);return;}
   priorityPanel.Dismiss();
   if(overlay.Visible)overlay.Hide();
   if(events){
    Observe(region,watch&&cards,false,scope);
    if(collect&&cards&&menuRead&&choiceTitles!=null&&slots==choiceTitles.Length)CaptureMenu(region,scope,text,recognitionSize);
    else if(collect&&cards&&title==""&&(slots==0||choiceTitles==null)){
     var transientVisit=hold.Checked?inbox.Current:panel.Visit;
     if(transientVisit!=null&&!transientVisit.Closed)transientVisit.Scan.Moving();
    }
    var currentVisit=hold.Checked?inbox.Current:panel.Visit;
    if(rolling!=null&&currentVisit==reading&&!reading.Closed&&reading.Review==rolling)
     rolling.ReadRoll(rollRevision,captured,rollPanel,rollResult);
    if(continued&&currentVisit!=null&&currentVisit==reading)currentVisit.SeeContinue();
    if(collect&&panel.Prompt&&currentVisit!=null&&!currentVisit.Closed&&currentVisit.Scene!=null){
     var draft=currentVisit.Review;
     if(cards)currentVisit.SampleChoice(mark,slots,captured);
     draft.Paused=draft.Ready||currentVisit.Suggested.Count>0||!cards&&currentVisit.Ask;
    }
    if(panel.Asking&&panel.Visit.Suggested.Count>0)panel.ApplySuggestions();
    ShowTasks(rect);processed=true;
   }
   else{panel.Hide();roomPanel.Hide();}
   if(watchRewards&&choiceKeys!=null){
    var room=hold.Checked?inbox.Current:panel.Visit;
    string context=chaos.SelectedIndex>0?chaos.Text:scope!=""?scope:room==null?"":hold.Checked?room.Scope:panel.Chaos;
    int below=alerts.Visible?alerts.Bottom-rect.Y+5:panel.TopSpace(rect);
    var hints=RewardHint.Match(choiceKeys,rules,context,rewards.Checked,related.Checked);
    DisplayAcquisitions(rect,hints,tops);
    var other=hints.Where(h=>String.IsNullOrEmpty(h.Item)).ToList();
    if(panel.DonePlate)other.Clear();
    rewardPanel.Display(rect,other,below);
   }else{
    HideAcquisitions();if(rewardPanel.Visible)rewardPanel.Hide();
   }
   if(HasAcquisition){
    if(timer.Interval>90)timer.Interval=90;
    next=DateTime.UtcNow.AddMilliseconds(75);return;
   }
   if(!events){next=DateTime.UtcNow.AddMilliseconds(title!=""?100:watchToast?400:navigate?250:850);return;}
   status.Text=panel.Visit.Name==""?"실시간 인식  ·  구역 대기":panel.Visit.Name+(panel.Asking?"  ·  직접 완료 확인":"  ·  등록 과제 "+panel.Items.Count+"개");
   var waitingVisit=hold.Checked?inbox.Current:panel.Visit;
   bool needVote=cards&&collect&&waitingVisit!=null&&!waitingVisit.Closed&&waitingVisit.Scan.Unsure;
   bool slow=needVote&&waitingVisit.Scan.Failures>=3;
   bool pollRoll=rolling!=null&&rolling.RecentPanel(captured)&&!reading.Closed;
   if(needVote&&!slow&&timer.Interval>90)timer.Interval=90;
   next=DateTime.UtcNow.AddMilliseconds(pollRoll?80:title!=""?100:slow?500:needVote?75:panel.Visit.Seen&&!panel.Visit.Ask&&!panel.Visit.Closed?310:watchToast?400:panel.Visit.Name==""?850:600);

  }catch(Exception ex){if(!IsDisposed&&live&&epoch==id){StopLive();status.Text="실시간 중지  ·  "+ex.GetBaseException().Message;}}
  finally{
   try{
    if(frame!=null){
     if(live&&epoch==id&&!IsDisposed&&!lastGame.IsEmpty)frames.Put(frame);
     else{frame.Dispose();Recognizer.ClearOcr();MapReader.ReleaseScratch();}
    }
    if(deferSave)next=DateTime.MinValue;
    else
    if(pendingSave!=null&&!IsDisposed){
     FinishAnswer(processed&&live&&epoch==id);
     if(live&&epoch==id&&rect==TargetWindow.Active())ShowTasks(rect);
    }
    if(processed&&live&&epoch==id&&toastSamples.Values.Any(t=>(DateTime.UtcNow-t.Last).TotalMilliseconds<1100)){
     var poll=DateTime.UtcNow.AddMilliseconds(70);
     if(next>poll)next=poll;
    }
    if(live&&epoch==id&&routeWait.Waiting){
     var poll=DateTime.UtcNow.AddMilliseconds(65);
     if(next>poll)next=poll;
    }
   }finally{busy=false;}
  }
 }
 static void Assert(bool ok,string name){if(!ok)throw new Exception(name);}
 static void CheckConvergence(){
  // Three tiles feed a single shop. Only the pin row distinguishes them.
  foreach(bool mini in new[]{true,false})foreach(int row in new[]{1,2,3}){
   var trip=new Journey();var full=new Route{Auto=true};
   var start=new Node(.1f,728/1440f,0);
   var shop=new Node(.5f,728/1440f,8){Shop=true};
   var boss=new Node(.8f,728/1440f,1);
   full.Nodes.Add(start);
   for(int k=1;k<=3;k++){
    var branch=new Node(.3f,(296+k*216)/1440f,7);
    start.Next.Add(branch);branch.Next.Add(shop);full.Nodes.Add(branch);
   }
   shop.Next.Add(boss);full.Nodes.Add(shop);full.Nodes.Add(boss);
   trip.Push(full,Route.Presets[1]);
   var focus=new Route{Auto=true,Mini=mini};
   var here=new Node(.1f,(mini?974+90*row:296+216*row)/1440f,0);
   var next=new Node(.3f,(mini?1154:728)/1440f,8){Shop=true};
   here.Next.Add(next);focus.Nodes.Add(here);focus.Nodes.Add(next);
   if(mini)focus.Arrows.Add(new Point(1617,764));
   var result=trip.Push(focus,Route.Presets[1]);
   Assert(result.Global&&trip.Position==1&&result.Best.Count==2&&(!mini||result.Number==1),"합류 전 위치 확인");
  }
 }
 static void CheckMapRepair(){
  // A highlighted tile tints half of both adjoining links, even on a fresh map.
  using(var shot=new Bitmap(2560,1440))
  using(var g=Graphics.FromImage(shot))
  using(var cyan=new SolidBrush(Color.FromArgb(161,232,244))){
   g.Clear(Color.Black);
   g.FillEllipse(Brushes.LightCyan,112,1102,40,40);
   g.FillEllipse(Brushes.Black,122,1112,20,20);
   foreach(int x in new[]{284,436}){
    g.FillRectangle(Brushes.Crimson,x-30,1140,60,30);
    g.FillRectangle(Brushes.White,x-6,1148,12,12);
   }
   g.FillRectangle(Brushes.White,182,1161,52,3);
   g.FillRectangle(Brushes.White,334,1161,52,3);
   g.FillRectangle(cyan,208,1161,26,3);
   g.FillRectangle(cyan,334,1161,26,3);
   var fresh=MapReader.Scan(shot);
   Assert(fresh!=null&&fresh.Mini&&fresh.Nodes.Count==3&&fresh.Best.Count==3,"강조 열 청록색 양쪽 연결");
   g.FillRectangle(cyan,182,1150,52,25);
   var panel=MapReader.Scan(shot);
   Assert(panel!=null&&panel.Nodes[0].Next.Count==0,"넓은 청록색 배경 연결 제외");
   g.FillRectangle(Brushes.Black,182,1150,52,25);
   var gap=MapReader.Scan(shot);
   Assert(gap!=null&&gap.Nodes[0].Next.Count==0,"미니맵 끊긴 선 제외");
  }
  Func<bool,Route> focus=mini=>{
   var r=new Route{Auto=true,Mini=mini};
   foreach(int kind in new[]{0,3,4,2,9,8}){
    var n=new Node(.12f+r.Nodes.Count*.12f,(mini?1154:728)/1440f,kind){Ingredient=kind==9,Shop=kind==8};
    if(r.Nodes.Count>0)r.Nodes.Last().Next.Add(n);
    r.Nodes.Add(n);
   }
   return r;
  };
  // One exit obscured after a split. The other route still reaches the same tile.
  Func<bool,Route> fork=mini=>{
   var r=new Route{Auto=true,Mini=mini,Fresh=true};
   int[] rows={2,1,3,1,3,2,2,2},columns={0,1,1,2,2,3,4,5};
   for(int i=0;i<(mini?7:8);i++){
    var n=new Node(.1f+columns[i]*.12f,(mini?974+90*rows[i]:296+216*rows[i])/1440f,i==0?0:i==7?1:2);
    r.Nodes.Add(n);
   }
   for(int i=1;i<r.Nodes.Count;i++)r.Nodes[i<3?0:i<5?i-2:i-1].Next.Add(r.Nodes[i]);
   r.Nodes[3].Next.Add(r.Nodes[5]);
   if(mini){r.Arrows.Add(Point.Empty);r.Arrows.Add(Point.Empty);}
   return r;
  };
  Func<Route> covered=()=>{var r=fork(true);r.Nodes[3].Next.Clear();return r;};
  foreach(bool global in new[]{true,false}){
   var journey=new Journey();var weight=Route.Presets[0];
   Assert(journey.Push(covered(),weight).Best.Count==0,"이전 지도 없이 연결 추측 금지");
   var seed=fork(!global);journey.Push(seed,weight);
   var fixedMap=journey.Push(covered(),weight);
   Assert(fixedMap.Global==global&&fixedMap.HasPick&&fixedMap.FirstNumbers.Count==2&&
     fixedMap.Nodes[3].Next.Single()==fixedMap.Nodes[5]&&journey.Position==(global?0:-1),"확인된 단일 연결 복구");
   var different=covered();different.Nodes[6].Kind=4;
   var two=covered();two.Nodes[4].Next.Clear();
   var missing=covered();missing.Nodes[4].Next.Clear();missing.Nodes.RemoveAt(5);
   var choice=fork(true);choice.Nodes[0].Next.RemoveAt(0);
   foreach(var bad in new[]{different,two,missing,choice}){
    var held=journey.Push(bad,weight);
    Assert(held.Best.Count==0&&!held.HasPick&&seed.Nodes[3].Next.Count==1,"지도 불일치·복수 누락·첫 분기 보류");
   }
  }
  var local=focus(true);local.Arrows.Add(new Point(1617,764));
  Assert(new Journey().Push(local,Route.Presets[1]).WarnDisconnected,"보이는 구간 추천 경고");
  local.Arrows.Clear();
  Assert(!local.WarnDisconnected,"번호 미확정 경고 숨김");
  foreach(bool badge in new[]{true,false}){
   var map=focus(false);var boss=new Node(.94f,728/1440f,1);
   map.Nodes.Last().Next.Add(boss);map.Nodes.Add(boss);
   if(badge){
    map.Nodes[4].Kind=3;map.Nodes[4].Ingredient=false;
    map.Nodes[5].Kind=9;map.Nodes[5].Shop=false;
   }else map.Nodes[2].Kind=2;
   var trip=new Journey();var w=Route.Priority(3,8,6);
   trip.Push(map,w);
   var first=trip.Push(focus(true),w);
   Assert(first.Global==badge&&trip.Complete,"지도 표식 검증");
   if(!badge){
    var wrong=focus(false);wrong.Nodes[1].Kind=2;
    Assert(!trip.Push(wrong,w).Global&&trip.Complete&&map.Nodes[2].Kind==2,"구간 보존");
    Assert(trip.Push(focus(false),w).Global&&map.Nodes[2].Kind==4,"구간 복구");
   }
   Assert(trip.Push(focus(true),w).Global&&trip.Count==7&&map.Nodes[4].Ingredient&&
    map.Nodes[4].Kind==9&&map.Nodes[5].Label=="휴식+상점","시즌 표식 복구");
  }
 }
 static void CheckGameFit(){
  Assert(GameFit.Standard(new Size(1366,768))&&GameFit.Standard(new Size(2560,1440)),"기존 화면비 유지");
  foreach(var size in new[]{new Size(1280,800),new Size(1280,960),new Size(1720,720),new Size(2560,720)}){
   var fit=new Rectangle((size.Width-1280)/2,(size.Height-720)/2,1280,720);
   using(var b=new Bitmap(size.Width,size.Height)){
    using(var g=Graphics.FromImage(b))g.Clear(Color.Black);
    Assert(GameFit.Content(b).Size==size,"전환 화면의 잘못된 여백 판정");
    using(var g=Graphics.FromImage(b))g.FillRectangle(Brushes.DarkSlateBlue,fit);
    Assert(GameFit.Content(b)==fit,"게임 영역 복원");
    using(var g=Graphics.FromImage(b))g.Clear(Color.DarkSlateBlue);
    Assert(GameFit.Content(b).Size==size,"확장 화면 유지");
    using(var parts=new GameViews(b,b.Height)){
     var anchors=new[]{new Point(640,540)};parts.RestorePoints(anchors);
     Assert(anchors[0]==new Point(size.Width/2,size.Height-180),"획득 안내 좌표");
    }
   }
  }
 }
 static void CheckAnchors(){
  var a=new Node(.1f,.5f,0);var end=new Node(.5f,.5f,1);
  var x=new Node(.2f,.4f,2){Sortie=true};var y=new Node(.2f,.6f,3){Sortie=true};
  var z=new Node(.2f,.7f,4);
  a.Next.AddRange(new[]{x,y,z});
  foreach(var n in a.Next){
   var next=new Node(.3f,n.Y,8){Sortie=n==y};
   n.Next.Add(next);next.Next.Add(end);
  }
  var r=new Route{Weight=new int[11]};
  Func<int,int,RoutePlan> plan=(flags,total)=>{
   r.Goals=flags;return new RoutePlan(r,a,t=>t==end,0,0,0,total);
  };
  int priority=Sortie.Pack(7,Sortie.Priority,0),manual=Sortie.Pack(7,Sortie.Manual,3);
  var basic=plan(7,3);
  Assert(basic.Path[1]==x&&basic.Values[x]>basic.Values[y]&&!basic.Values.ContainsKey(z),"기본은 미충족 시 최소 한 개, 동점이면 최소 전투");
  Assert(plan(priority,2).Path[1]==x,"한 개 남으면 동점에서 한 개 우선");
  Assert(plan(priority,0).Path[1]==y&&r.GoalText.Contains("앵커 파괴 0/3")&&!r.GoalShortfall,"앵커 우선은 최대 경유 및 파괴 수만 표시");
  Assert(plan(7,2).Path[1]==x&&r.GoalText.Trim().EndsWith("앵커 파괴 2/3")&&!r.GoalShortfall,"기본 누적 표시");
  r.Weight[2]=1;r.Weight[4]=2;
  Assert(plan(priority,1).Path[1]==y&&plan(priority,2).Path[1]==x&&plan(priority,3).Path[1]==z,"누적 세 개부터 기본 순위");
  Assert(plan(manual,3).Path[1]==y&&r.GoalText.Contains("1개 부족"),"수동 목표 부족");
  Assert(plan(Sortie.Pack(7,Sortie.Manual,0),0).Path[1]==z,"수동 영 개 및 다른 조건 잠금");
  var plain=new Node(.5f,.3f,4);var enhanced=new Node(.5f,.6f,4){Sortie=true};
  var flame=Route.Priority(Route.EnhancedRank,0);
  Assert(enhanced.Points(flame)==63001&&plain.Points(flame)==0&&x.Points(flame)==0&&new Node(0,0,7).Points(flame)==0,"강화 엘리트 전용 점수");
  Assert(enhanced.Label=="강화 엘리트"&&plain.Label=="엘리트 전투","엘리트 표식 구분");
  Assert(StoredRanks("4,2,1,1,0",false)=="2,1,0,1,0"&&StoredRanks(StoredRanks("1,4,2,1,4",true),false)=="1,4,2,1,4","기존 기타 및 강화 엘리트 순위 구분");
  var weights=Route.Priority(9,6);
  var meal=new Node(.2f,.4f,8){Cutlery=true};
  Assert(meal.Points(weights,true)==63001&&meal.Points(weights,false)==0,"시즌 6 요리");
  meal.Shop=true;
  var stored=new Route();stored.Nodes.Add(meal);stored.Read(stored.Save());
  Assert(stored.Nodes.Single().Cutlery&&stored.Nodes.Single().Shop,"요리 표식 보존");
  Assert(meal.Points(weights,true)==63252&&new Node(0,0,8){Shop=true}.Points(weights,true)==251&&
    new Node(0,0,9){Ingredient=true}.Points(weights,true)==0,"요리와 상점 구분");
  var trip=new Journey();
  Func<int,Route> frame=pos=>{
   var map=new Route{Auto=true,Mini=pos>0};
   int[] tiles={0,2,3,4,1};
   for(int i=pos;i<tiles.Length;i++){
    var n=new Node(.1f*(i-pos+1),(map.Mini?1154:728)/1440f,i==pos?0:tiles[i]){Sortie=!map.Mini&&(i==1||i==2)};
    if(i>pos)map.Nodes.Last().Next.Add(n);
    map.Nodes.Add(n);
   }
   return map;
  };
  var progress=new Journey();
  progress.Push(frame(0),weights,true,manual);
  var moved=progress.Push(frame(1),weights,true,manual);
  Assert(Sortie.Target(moved.Goals)==2&&progress.Preview(weights,moved.Goals,true).Projected==1,"수동 잔여 차감");
  Assert(progress.Push(frame(1),weights,true,moved.Goals).Goals==moved.Goals,"정지 화면 중복 차감 방지");
  Assert(Sortie.Target(progress.Push(frame(2),weights,true,moved.Goals).Goals)==1,"두 번째 수동 차감");
  trip.Push(frame(0),weights,true,manual);
  var preview=trip.Preview(weights,manual,true);
  Assert(preview!=null&&preview.Projected==2&&trip.TotalAnchors==0,"계획과 실제 경유 분리");
  trip.Push(frame(1),weights,true,0);trip.Push(frame(1),weights,true,priority);
  Assert(trip.TotalAnchors==1&&trip.FloorAnchors==1,"중복 인식 및 모드 전환");
  trip.Push(frame(2),weights,true,priority);
  Assert(trip.TotalAnchors==2,"두 번째 경유");
  trip.Clear();var fresh=frame(0);fresh.Fresh=true;trip.Push(fresh,weights,true,priority);
  Assert(trip.TotalAnchors==2&&trip.FloorAnchors==2,"층 이동 후 두 앵커 기록 보존");
  trip.Push(frame(2),weights,true,priority);
  Assert(trip.TotalAnchors==4,"건너뛴 구간에서 확정된 경유");
  trip.ApplyFormation(FormationKind.None);
  trip.ApplyFormation(FormationKind.Sortie);
  Assert(!trip.ChaosMode&&trip.TotalAnchors==4&&trip.FloorAnchors==4,"전투원 편성 시 기록 유지");
  var miniStart=frame(0);miniStart.Mini=true;miniStart.Fresh=true;
  trip.Push(miniStart,weights,true,priority);
  Assert(trip.TotalAnchors==4&&trip.FloorAnchors==4,"미니맵 시작 위치에서 기록 유지");
  trip.ApplyFormation(FormationKind.Team);
  Assert(trip.ChaosMode&&trip.TotalAnchors==0&&trip.FloorAnchors==0&&trip.Count==0,"카오스 팀 편성 시 초기화");
  var chaosMap=trip.Push(frame(0),weights,true,priority);
  trip.Push(frame(1),weights,true,manual);
  Assert(chaosMap.Goals==3&&!chaosMap.GoalText.Contains("앵커")&&trip.TotalAnchors==0&&trip.FloorAnchors==0,"카오스 경로 조건 및 집계 제외");
  trip.Clear();Assert(trip.ChaosMode,"지도 재연결 시 카오스 유지");
  Assert(!trip.ApplyFormation(FormationKind.Team),"팀 편성 중복 저장 방지");
  trip.RestoreAnchors(1,3,true);
  trip.ApplyFormation(FormationKind.Sortie);
  Assert(!trip.ChaosMode&&trip.TotalAnchors==3&&trip.FloorAnchors==1,"출격 모드 잠금 해제 시 기록 보존");
  trip.ApplyFormation(FormationKind.Team);
  Assert(trip.TotalAnchors==0&&trip.FloorAnchors==0,"팀 편성만으로 초기화");
 }
 static void CheckTaskBindings(){
  var held=new Dictionary<int,Keys>();Keys busyKey=Keys.None;
  var binding=new TaskBindings((hwnd,id,mods,key)=>{
   Assert(mods==0x4000,"보조키와 반복 입력 방지");
   if((Keys)key==busyKey)return false;
   held.Add(id,(Keys)key);return true;
  },(hwnd,id)=>held.Remove(id));
  int first=TaskBindings.FirstId;
  Assert(binding.Bind((IntPtr)1)&&held.Count==1&&binding.Decode(first)==Keys.Tab,"Tab만 할당");
  for(int round=0;round<3;round++){
   Assert(binding.Enable()==Keys.None&&binding.Enabled&&held.Count==6,"단축키 켜기");
   Assert(new[]{Keys.Left,Keys.Right,Keys.Up,Keys.Down,Keys.Enter}.All(k=>held.ContainsValue(k)),"방향키와 Enter");
   binding.Release(true);
   Assert(held.Count==1&&held[first]==Keys.Tab&&binding.Decode(first+5)==Keys.None,"끄면 할당 해제");
  }
  busyKey=Keys.Enter;
  Assert(binding.Enable()==Keys.Enter&&!binding.Enabled&&held.Count==1,"등록 충돌 시 복원");
  binding.Release(false);Assert(held.Count==0&&!binding.Bound,"Tab 해제");
  var area=new Rectangle(0,0,2560,1440);var notice=TaskKeyNotice.Position(area,false);
  Assert(notice.Left+notice.Width/2==1280&&notice.Top+notice.Height/2==720&&!notice.IntersectsWith(TaskKeyNotice.Position(area,true)),"중앙 안내 위치");
 }
 static void Check(string folder){
  CheckAnchors();CheckGameFit();CheckConvergence();CheckMapRepair();CheckChoiceSave(folder);
  LegacyInstall.Ensure();InitializeLibrary();var rules=new SeasonBook(SeasonDir(CurrentName())).Data;
  if(!rules.Any(a=>a[2]=="아낌없이 주는"))rules.Add(new[]{"0","파종된 진화","아낌없이 주는","예제","예제",""});
  using(var frame=Example()){
   var list=Recognizer.Header(frame);
   File.WriteAllLines(Path.Combine(folder,"recognized.txt"),list.Select(x=>x.Text));
   var name=Recognizer.Region(list,frame.Size,rules);
   var goals=Goal.For(name,rules,"파종된 진화");
   Assert(name=="아낌없이 주는"&&goals.Count>=1,"구역 인식");
   var visit=new Visit();visit.Observe(name,true,false,true,true);visit.Observe("",false,false,true,true);
   Assert(!visit.Ask,"일시적 누락");visit.Observe("",false,false,true,true);Assert(!visit.Ask,"선택지 누락은 완료가 아님");
   visit.SeeContinue();Assert(visit.Ask,"계속 진행 확인");
   visit.Observe(name,true,false,true,true);Assert(!visit.Ask&&!visit.Review.Ready,"선택지 재표시");
   visit.SeeContinue();visit.Touched.Add("수동");visit.Observe(name,true,false,true,true);
   Assert(visit.Ask&&visit.Touched.Count==1,"직접 수정 보존");
   Assert(Recognizer.Region(new List<Line>{new Line("새싹을 챙긴다",new Rectangle(0,180,12,10))},frame.Size,rules)=="","선택지 단독 제외");

  }
  var sampleRules=new List<string[]>{new[]{"0","파종된 진화","달콤한 유혹","나는 누구...?","밀렵꾼 구하기",""}};
  var story=new List<Line>{new Line("다코하 호",new Rectangle(160,294,180,36)),new Line("나무 앞에서 밀렵꾼 하나가 열매에게 홀려 있다.",new Rectangle(900,284,740,40))};
  Assert(Recognizer.Region(story,new Size(2560,1440),sampleRules)=="달콤한 유혹","본문 단서");
  story[1].Text="나무 앞에서 밀렵꾼 하나가 서 있다.";
  Assert(Recognizer.Region(story,new Size(2560,1440),sampleRules)=="","단서 부족");
  var garden=new List<string[]>{new[]{"0","파종된 진화","뿌리 내린 정원사","예제","예제",""}};
  var dialogue=new List<Line>{new Line("식물인지 알 수 없다",new Rectangle(152,480,310,40)),new Line("정원사는 꽃 한 송이를 내민다",new Rectangle(156,744,520,40))};
  Assert(Recognizer.Region(dialogue,new Size(2560,1440),garden)=="뿌리 내린 정원사","왼쪽 대화 단서");
  var seasonRoute=new Route{Goals=2,Weight=Route.Priority(3,9,8)};
  seasonRoute.Read("A|100,5000,0,1;2000,5000,9,2;4000,5000,8,3,1;6000,5000,3,4;8000,5000,3,5;9900,5000,1,");
  Assert(seasonRoute.Score==2*63001+251+1&&seasonRoute.GoalText.Contains("1회 부족")&&seasonRoute.Best[2].Label=="휴식+상점","시즌 전용 제외");
  var q=new VisitInbox();
  var sample=new List<string[]>{new[]{"0","A","첫 구역","과제","조건",""},new[]{"0","B","첫 구역","과제","조건",""}};
  q.Observe("A","첫 구역",true,false,true,true,true,sample);
  q.Observe("","",false,true,true,true,true,sample);
  q.Observe("B","첫 구역",false,false,true,true,true,sample);
  q.Observe("B","첫 구역",false,false,true,true,true,sample);
  Assert(q.Waiting==1&&q.Head.Ask&&q.Head.Scope=="A","응답 대기");
  q.Dismiss();Assert(q.Head.Scope=="B"&&q.Waiting==0,"다음 안내");
  sample.Add(new[]{"1","B","완료 구역","과제","조건",""});
  q.Observe("B","완료 구역",true,false,true,true,true,sample);
  Assert(q.Head.Name=="첫 구역"&&q.Waiting==1,"미완료 우선");
  q.Observe("","",false,true,true,true,true,sample);
  Assert(q.Head.Name=="첫 구역"&&q.Waiting==0,"지난 완료 안내 제거");
  q.Dismiss();
  q.Observe("B","완료 구역",true,false,true,true,true,sample);
  q.Observe("","",false,false,true,true,true,sample);
  q.Observe("","",true,false,true,true,true,sample);
  Assert(q.Head!=null&&q.Head.CompletedOnly&&!q.Head.Ask,"완료 구역 선택지 유지");
  using(var notice=new TaskPanel()){
   notice.SetTasks("B","완료 구역",sample);
   Assert(notice.Summary().Contains("등록 과제 모두 완료")&&!notice.ExpiredAt(60000),"완료 구역 기본 시간");
   notice.CompletedSeconds=4;
   Assert(!notice.ExpiredAt(3999)&&notice.ExpiredAt(4000),"완료 구역 제한 시간");
  }
  q.Observe("B","첫 구역",true,false,true,true,true,sample);
  Assert(q.Head.Name=="첫 구역"&&q.Waiting==0,"다른 구역 진입 시 완료 안내 종료");
  CheckTaskBindings();
  using(var upper=new KeyboardTaskPanel()){
   upper.Visit.Name="첫 구역";upper.SetTasks("B","첫 구역",sample);
   upper.RefreshAfterAction=r=>{};
   using(upper.RenderPanel(upper.LayoutFor(new Size(1280,720)))){}
   upper.HandleKey(Keys.Enter);Assert(!upper.Asking,"커서 없는 Enter 무시");
   upper.HandleKey(Keys.Down);Assert(upper.CursorId=="ask","첫 방향키");
   upper.HandleKey(Keys.Right);Assert(upper.CursorId=="skip","건너뛰기로 이동");
   upper.HandleKey(Keys.Left);upper.HandleKey(Keys.Enter);Assert(upper.Asking,"확인 실행");
   using(upper.RenderPanel(upper.LayoutFor(new Size(1280,720)))){}
   Assert(upper.CursorId==null,"사라진 버튼 해제");
   upper.HandleKey(Keys.Down);upper.HandleKey(Keys.Enter);
   Assert(upper.Selected.Contains("과제"),"과제 행 선택");
   upper.CanInput=()=>false;upper.HandleKey(Keys.Enter);
   Assert(upper.CursorId==null&&upper.Selected.Contains("과제"),"조작 중지");
  }
  using(var popup=new CompletionPanel()){
   popup.Add("과제",new[]{"0","구역","","과제","조건","","기타",""},"");
   popup.RefreshAfterAction=r=>{};
   using(popup.RenderPanel(popup.LayoutFor(new Size(1280,720)))){}
   popup.RouteKey(Keys.Left,false);Assert(popup.CursorId=="save","완료 알림 커서");
   popup.RouteKey(Keys.Down,false);popup.RouteKey(Keys.Enter,false);
   Assert(!popup.Pending[0].Chosen,"완료 알림 체크 해제");
  }
  using(var picker=new PriorityPanel()){
   int[] saved=null;picker.Commit=v=>{saved=v;return true;};
   picker.Act("open");picker.Act("elite");picker.Act("unknown");picker.Act("v2");picker.Act("v7");picker.Act("v1");picker.Act("apply");
   Assert(saved.SequenceEqual(new[]{2,7,1,3})&&!picker.Open,"지도 우선순위");
  }
  var route=new Route();route.Read(demo);
  Assert(route.Best.Count==5&&route.Best[1].Kind==2,"전투");
  route.Weight=Route.Presets[1];route.Solve();Assert(route.Best[1].Kind==3,"미확인");
  using(var frame=new Bitmap(1000,540)){using(var g=Graphics.FromImage(frame)){g.Clear(Navy);route.Draw(g,new Rectangle(0,0,1000,540),null,false);}frame.Save(Path.Combine(folder,"path.png"));}
  var restore=new Route();restore.Read(route.Save());Assert(restore.Save()==route.Save(),"지도 저장");
  route.Nodes[6].Next.Add(route.Nodes[0]);route.Solve();Assert(route.Best.Count==0,"순환 연결");
  route.Read(demo);route.Remove(route.Nodes[5]);route.Solve();Assert(route.Best.Count==0,"단절 경로");
  using(var form=new Guide(false)){
   form.panel.Visit.Name="완료 구역";form.panel.SetTasks("B","완료 구역",sample);
   form.panel.ShowDone=true;form.RoomEvidence("완료 구역","B");
   Assert(form.panel.DonePlate&&form.CanShowRoom(),"완료 구역 표시");
   form.roomPanel.Bind(form.panel);
   Assert(!form.roomPanel.Expanded,"완료 구역은 접혀서 시작");
   form.roomPanel.Act("toggle");form.roomPanel.Bind(form.panel);
   Assert(form.roomPanel.Expanded,"같은 구역 목록 유지");
   var pendingRoomGoal=new Goal{Name="남은 과제"};
   form.panel.Items.Add(pendingRoomGoal);form.panel.ShowText=true;
   form.roomPanel.Bind(form.panel);
   Assert(form.roomPanel.Expanded&&form.panel.Rows().SequenceEqual(new[]{pendingRoomGoal}),"미완료만 상단 표시");
   form.roomPanel.Act("toggle");form.roomPanel.Bind(form.panel);
   Assert(!form.roomPanel.Expanded,"같은 구역 접힘 유지");
   form.panel.Items.Remove(pendingRoomGoal);form.roomPanel.Bind(form.panel);
   Assert(!form.roomPanel.Expanded,"전부 완료로 바뀌면 목록 닫기");
   form.roomPanel.Forget();
   form.UpdateRoom(true,false,new List<Line>(),new Size(2560,1440));
   Assert(form.CanShowRoom(),"구역명 접힘 후 완료 표시 유지");
   form.UpdateRoom(false,true,new List<Line>(),new Size(2560,1440));
   Assert(!form.CanShowRoom()&&form.panel.AllDone,"구역 밖에서 완료 표시 숨김");
   form.panel.ClearVisit();
   Assert(form.grid.Rows.Count>=1&&form.tabs.TabPages.Count==3,"UI 초기화");
   for(int i=0;i<form.rules.Count;i++)Assert(Convert.ToString(form.grid.Rows[i].Cells[6].FormattedValue)==form.rules[i][6],"분류 "+(i+1));
   form.trip.ApplyFormation(FormationKind.Sortie);form.DemoMap();form.LoadRanks("2,0,0,1,0");
   Assert(form.primary.Items.Count==8&&form.primary.Text=="미확인"&&form.secondary.Enabled&&form.secondary.Text=="없음","1순위 목록");
   Assert(form.route.Best[1].Kind==3,"UI 경로");
   form.LoadRanks("2,1,7,1");
   Assert(form.route.Weight[3]==63001&&form.route.Weight[10]==251&&form.route.Weight[6]==1&&form.RankPrefs()=="2,1,7,1,0","우선순위");
   form.secondary.SelectedIndex=2;Assert(form.secondary.SelectedIndex==0,"중복 해제");
   form.LoadRanks("8,3,1,1,3");
   Assert(form.route.Goals==3&&form.route.Weight[2]==63001&&form.route.Weight[4]==251&&form.route.Weight[10]==1&&form.RankPrefs()=="8,3,1,1,3","전투 구분 및 추가 조건");
   form.LoadRanks("8,3,1,1,7");
   Assert(form.sortieGoal.Checked&&form.route.Goals==7&&form.RankPrefs()=="8,3,1,1,7","출격 모드 설정 복원");
   form.LoadRanks("8,3,1,1,119");
   Assert(form.sortieMode.SelectedIndex==2&&form.sortieCount.SelectedIndex==3&&!form.eliteGoal.Enabled&&!form.unknownGoal.Enabled,"수동 목표 및 잠금");
   form.trip.ApplyFormation(FormationKind.Team);form.Priorities();
   Assert(form.route.Goals==3&&form.RankPrefs()=="8,3,1,1,119"&&!form.sortieGoal.Enabled&&!form.sortieMode.Enabled&&!form.sortieCount.Enabled&&form.eliteGoal.Enabled&&form.unknownGoal.Enabled,"카오스 앵커 잠금 및 일반 조건 유지");
   form.priorityPanel.Act("open");form.priorityPanel.Act("sortie");
   Assert(!Sortie.On(form.priorityPanel.Draft[3])&&form.priorityPanel.Summary(0)=="카오스 모드","카오스 출격 버튼 차단");
   form.priorityPanel.Dismiss();form.trip.ApplyFormation(FormationKind.Sortie);form.Priorities();
   Assert(form.route.Goals==119&&form.sortieGoal.Enabled&&form.sortieCount.Enabled,"출격 목표 복원");
   form.sortieGoal.Checked=false;
   Assert(form.route.Goals==3&&form.eliteGoal.Checked&&form.unknownGoal.Checked,"기존 조건 복원");
   form.legacyWeights=String.Join(",",Route.Presets[1]);
   form.LoadRanks("0,0,0,0");Assert(!form.route.ShowSecond&&form.PrimaryId==2&&form.route.Weight[3]==63001,"이전 순위 변환");
   for(int i=1;i<kinds.Length;i++){
    form.LoadRanks(i+",0,0,1,4");
    Assert(form.CurrentRanks()[0]==i&&form.route.Weight[kinds[i]]==63001&&form.primary.Text==PriorityPanel.Labels[i],"순위 번호 유지");
   }
   var controls=new Queue<Control>();controls.Enqueue(form);
   var labels=new List<string>();
   while(controls.Count>0){
    var control=controls.Dequeue();
    if(control is Button)labels.Add(control.Text);
    foreach(Control child in control.Controls)controls.Enqueue(child);
   }
   Assert(labels.Contains("기록 폴더 열기")&&!labels.Contains("동기화 확인")&&!labels.Contains("엑셀 불러오기"),"시즌 파일 관리 버튼");
   Assert(form.quickSeason.Text==form.active,"현재 시즌 표시");
   Assert(form.tasksOn.Parent==form.tabs.Parent&&form.navOn.Parent==form.tabs.Parent,"기능 스위치 위치");
   var originalBook=form.season;
   string sampleFile=Path.Combine(folder,"test-"+Guid.NewGuid().ToString("N")+".czn");
   SeasonBook.Create(sampleFile);
   form.season=new SeasonBook(sampleFile);
   form.LoadPrefs();
   Assert(!form.autoSave.Checked&&!form.delay.Enabled,"기본 수동 저장");
   form.trip.RestoreAnchors(1,3);
   form.SavePrefs();form.LoadPrefs();form.ResetTrip();
   form.ApplyFormation(FormationKind.Sortie);
   Assert(form.trip.FloorAnchors==1&&form.trip.TotalAnchors==3,"지도 재인식 및 전투원 편성 후 앵커 보존");
   form.ApplyFormation(FormationKind.Team);form.LoadPrefs();
   Assert(form.trip.ChaosMode&&form.trip.FloorAnchors==0&&form.trip.TotalAnchors==0,"팀 편성 초기화 저장 및 복원");
   form.ApplyFormation(FormationKind.Sortie);
   Assert(!form.trip.ChaosMode,"출격 잠금 해제");
   form.panel.ClearVisit();form.panel.Visit.Name="새 구역";form.panel.Visit.Ask=true;form.panel.Prompt=true;
   form.panel.Items.Add(new Goal{Name="테스트 과제"});
   form.panel.Visit.Suggested.Add("테스트 과제");form.panel.Selected.Add("테스트 과제");
   Assert(form.AutomaticResult(),"완료 인식 시 자동 저장 대상");
   form.panel.Visit.Review.Dice=3;Assert(!form.AutomaticResult(),"주사위 대기 중 저장 차단");
   form.panel.Visit.Review.Dice=0;form.panel.Visit.Touched.Add("테스트 과제");
   Assert(!form.AutomaticResult(),"사용자 변경 후 자동 저장 차단");
   var sampleSize=new Size(2560,1440);var beforeSize=form.panel.LayoutFor(sampleSize);
   form.panel.SecondsLeft=3;form.panel.SaveFraction=.6f;
   var afterSize=form.panel.LayoutFor(sampleSize);
   Assert(afterSize.Height>beforeSize.Height&&afterSize.Width==beforeSize.Width,"자동 저장 막대 배치");
   using(var bitmap=new Bitmap(afterSize.Width,afterSize.Height))
   using(var g=Graphics.FromImage(bitmap))form.panel.Draw(g,new Rectangle(Point.Empty,afterSize),false);
   form.panel.SecondsLeft=0;form.panel.ClearVisit();
   var rowTest=form.grid.Rows.Cast<DataGridViewRow>().First(x=>!x.IsNewRow);
   for(int col=0;col<8;col++){
    string term=col==0?(Object.Equals(rowTest.Cells[0].Value,true)?"완료":"미완료"):Convert.ToString(rowTest.Cells[col].Value);
    if(term=="")continue;
    form.taskQuery.Text=term;
    Assert(rowTest.Visible&&Matches(rowTest.Cells[col],term),"전체 열 검색 "+col);
   }
   form.taskQuery.Clear();
   form.autoSave.Checked=true;form.delay.Value=9;form.doneTime.Value=17;form.SavePrefs();
   form.LoadPrefs();Assert(form.autoSave.Checked&&form.delay.Value==9&&form.DoneSeconds==17,"시간 설정 복원");
   form.autoSave.Checked=false;form.SavePrefs();
   form.season=originalBook;
   form.timer.Stop();form.corner.Dispose();form.routeWait.Dispose();form.overlay.Dispose();form.priorityPanel.Dispose();form.roomPanel.Dispose();form.panel.Dispose();form.alerts.Dispose();form.keyNotice.Dispose();form.rewardPanel.Dispose();foreach(var p in form.acquisitions)p.Dispose();form.preview.Dispose();
  }
  File.WriteAllText(Path.Combine(folder,"PASS.txt"),"PASS");
 }
 [STAThread]static int Main(string[] args){
  TargetWindow.SetProcessDpiAwarenessContext(new IntPtr(-4));
  Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
  if(args.Length>0&&args[0]=="--apply-update")return Updater.RunHelper(args);
  if(args.Length==2&&args[0]=="--check"){
   try{if(Edition.Full)Check(args[1]);CheckEdition(args[1]);return 0;}catch(Exception ex){File.WriteAllText(Path.Combine(args[1],"fail.txt"),ex.ToString());return 1;}
  }
  try{Updater.CleanAfterRestart(args);}catch(Exception ex){Error(ex);}
  string resume="";bool showTasks=false,waitForParent=false;
  bool elevated=CornerSwitches.IsAdmin;
  bool autoStart=args.Length==1&&args[0]==AdminStart;
  if(autoStart&&!elevated)return 1;
  if(args.Length>0&&(args[0]==AdminRestart||args[0]==NormalRestart)&&
     !AcceptRestart(args,elevated,out resume,out showTasks))return 1;
  waitForParent=autoStart||resume!="";
  try{using(var m=new System.Threading.Mutex(false,@"Local\CZNGuideDesktop")){
    bool acquired;
    try{acquired=m.WaitOne(waitForParent?15000:0);}
    catch(System.Threading.AbandonedMutexException){acquired=true;}
    if(!acquired){MessageBox.Show(Edition.Name+" 프로그램이 이미 열려 있습니다.",Edition.Name);return 0;}
    try{
     if(!waitForParent&&StartAsAdmin(AdminPreference,elevated,LaunchHud,Ask))return 0;
     using(var form=new Guide()){
      if(resume!="")RememberAdmin(AdminPreference,elevated);
      if(resume=="live"||resume=="together")form.StartLiveSession();
      form.RunApp(showTasks);
     }
    }finally{m.ReleaseMutex();}
  }}catch(Exception e){Error(e);return 1;}
  ReleaseChild();
  return 0;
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
  if(dirty||grid.IsCurrentCellDirty)throw new InvalidDataException("관리 탭의 편집 내용을 먼저 확인하세요.");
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
   MoveName(v.Touched,row[3],name);MoveName(v.Suggested,row[3],name);MoveName(v.Inferred,row[3],name);MoveName(v.Review.Miss,row[3],name);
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


partial class Guide {
 sealed partial class StyledButton:Button {
  internal bool Primary,TopBar;
  static readonly Dictionary<string,string> icons=new Dictionary<string,string>{
   {"지도 열기","\uE838"},{"지도 연결","\uE71B"},{"예제 지도","\uE909"},{"한 단계 취소","\uE7A7"},{"초기화","\uE72C"},
   {"화면 파일 열기","\uE838"},{"예제 인식","\uEB9F"},{"다시 대조","\uE895"},{"과제 편집","\uE70F"},
   {"변경 저장","\uE74E"},{"변경 취소","\uE7A7"},{"과제 추가","\uE710"},{"과제 삭제","\uE74D"},{"병합 검토","\uE8AB"},
   {"기록 폴더 열기","\uE838"},{"최근 선택지 기록 수정","\uE70F"},{"새로고침","\uE72C"}
  };
  Font owned;
  protected override void Dispose(bool disposing){
   base.Dispose(disposing);if(disposing&&owned!=null){owned.Dispose();owned=null;}
  }
 }
 void StyleControls(Control host){
  foreach(Control ctl in host.Controls){
   var b=ctl as StyledButton;
   if(b!=null)b.Style(uiFont,uiScale);
   else if(ctl is Label&&ctl.BackColor==Mint)ctl.Font=bold;
   else if(ctl is Panel||ctl is TabControl){
    if(ctl is TabPage)ctl.BackColor=Light;
    StyleControls(ctl);
   }else if(ctl is MasterSwitch)ctl.BackColor=Light;
  }
 }
 void StyleMain(){
  var head=Palette.B05;
  BackColor=Light;
  StyleControls(this);
  autoSave.BackColor=adminOn.BackColor=Navy;autoSave.ForeColor=head.C("text");
  title.ForeColor=skipLiveWarning.ForeColor=startInTray.ForeColor=allowCapture.ForeColor=head.C("text");
  skipLiveWarning.BackColor=startInTray.BackColor=allowCapture.BackColor=Navy;
  summary.ForeColor=status.ForeColor=head.C("status");
  var table=Palette.B06;
  grid.BackgroundColor=BackColor;grid.GridColor=Color.FromArgb(190,207,221);
  grid.ColumnHeadersDefaultCellStyle.BackColor=Color.FromArgb(196,241,232);
  grid.ColumnHeadersDefaultCellStyle.ForeColor=DarkMint;
  grid.DefaultCellStyle.BackColor=table.C("surface");
  grid.AlternatingRowsDefaultCellStyle.BackColor=Color.FromArgb(234,245,251);
  view.BackColor=map.BackColor=Color.FromArgb(48,70,89);
 }
}

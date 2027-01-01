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
using HudEvent=System.Threading.EventWaitHandle;
partial class Guide:Form{
 static readonly string Home=AppDomain.CurrentDomain.BaseDirectory;
 static readonly Color Navy=Palette.B05.C("bg"),Teal=Palette.B05.C("status"),Light=Color.White;
 internal static void Write(string file,string value){
  string tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
  try{File.WriteAllText(tmp,value,new UTF8Encoding(true));if(File.Exists(file))File.Replace(tmp,file,null);else File.Move(tmp,file);}
  finally{if(File.Exists(tmp))File.Delete(tmp);}
 }
 static Label L(string s,int w=180){return new Label{Width=w,Height=35,TextAlign=ContentAlignment.MiddleLeft,Text=s,Margin=new Padding(3,2,2,2),AutoEllipsis=true};}
 static Button B(string s,Action click,bool main=false){
  var b=new StyledButton{Primary=main,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,Text=s,Height=34,Padding=new Padding(8,3,8,3),Margin=new Padding(3,2,3,2),BackColor=main?Teal:Color.White,ForeColor=main?Color.White:Navy,FlatStyle=FlatStyle.Flat,Cursor=SystemPointer.Hand};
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
  using(var d=new OpenFileDialog{Filter=Assets.T("Guide282"),RestoreDirectory=true}){
   if(d.ShowDialog()!=DialogResult.OK)return null;
   using(var im=Image.FromFile(d.FileName)){
    if((long)im.Width*im.Height>40000000)throw new Exception(Assets.T("Guide283"));
    return new Bitmap(im);
   }
  }
 }
 readonly Board view=new Board(),map=new Board();
 readonly TextBox info=Info(),words=Info();readonly TabControl tabs=new CleanTabs{Dock=DockStyle.Fill,Padding=new Point(21,9)};
 readonly TaskGrid grid=new TaskGrid{AllowUserToAddRows=true,AllowUserToDeleteRows=true,AutoSizeRowsMode=DataGridViewAutoSizeRowsMode.None,RowHeadersWidth=32,BackgroundColor=Light,BorderStyle=BorderStyle.None,GridColor=Palette.B15.C("editGrid")};
 // Windows owns the glyph, caption, hit testing and focus indication.
 sealed class OptionBox:CheckBox{
  int monitorDpi;
  public OptionBox(){
   FlatStyle=FlatStyle.System;UseMnemonic=false;
   CheckAlign=TextAlign=ContentAlignment.MiddleLeft;
  }
  internal void RefreshDpi(int dpi){
   if(dpi<=0||monitorDpi==dpi)return;
   monitorDpi=dpi;
   if(IsHandleCreated)RecreateHandle();
   if(Parent!=null)Parent.PerformLayout();
  }
  internal int MinimumRowHeight{get{return (16*Math.Max(96,monitorDpi)+95)/96+2;}}
  public override Size GetPreferredSize(Size proposedSize){
   // HUD text can be scaled independently of the Windows checkbox.
   var preferred=base.GetPreferredSize(proposedSize);
   int dpi=monitorDpi>0?monitorDpi:96;
   int text=TextRenderer.MeasureText(Text,Font,Size.Empty,TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix).Width;
   preferred.Width=Math.Max(preferred.Width,text+(19*dpi+95)/96+Padding.Horizontal);
   return preferred;
  }
 }
 // Use the same window scrollbars as the multiline tracking text boxes.
 // The grid keeps its own scroll ranges and row/column snapping. Its separate
 // scrollbar controls stay at their original size outside the visible area.
 sealed partial class TaskGrid:BufferedComboGrid{
  internal Control CreateViewport(){return new GridViewport(this);}
  sealed class GridViewport:Control{
   const int Horizontal=0,Vertical=1,WM_HSCROLL=0x114,WM_VSCROLL=0x115;
   const int SIF_RANGE=1,SIF_PAGE=2,SIF_POS=4,SIF_TRACKPOS=16;
   [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
   struct ScrollInfo{
    internal int size,mask,min,max,page,position,track;
    internal ScrollInfo(int flags):this(){
     size=System.Runtime.InteropServices.Marshal.SizeOf(typeof(ScrollInfo));mask=flags;
    }
   }
   [System.Runtime.InteropServices.DllImport("user32.dll")]
   static extern int SetScrollInfo(IntPtr window,int axis,ref ScrollInfo info,bool redraw);
   [System.Runtime.InteropServices.DllImport("user32.dll")]
   static extern bool GetScrollInfo(IntPtr window,int axis,ref ScrollInfo info);

   // Raise the original ScrollBar event so DataGridView can adjust NewValue
   // for variable-height, filtered and partially visible rows.
   static readonly Action<ScrollBar,ScrollEventArgs> raiseScroll=
    (Action<ScrollBar,ScrollEventArgs>)Delegate.CreateDelegate(typeof(Action<ScrollBar,ScrollEventArgs>),
     typeof(ScrollBar).GetMethod("OnScroll",BindingFlags.NonPublic|BindingFlags.Instance,null,new[]{typeof(ScrollEventArgs)},null));
   readonly TaskGrid table;
   readonly ScrollBar[] bars;
   bool pending,adjusting;
   internal GridViewport(TaskGrid grid){
    table=grid;
    bars=new[]{grid.HorizontalScrollBar,grid.VerticalScrollBar};
    Dock=DockStyle.Fill;Margin=grid.Margin;BackColor=grid.BackgroundColor;
    TabStop=false;SetStyle(ControlStyles.Selectable,false);
    grid.Margin=Padding.Empty;Controls.Add(grid);
    ClientSizeChanged+=RequestFit;VisibleChanged+=RequestFit;HandleCreated+=RequestFit;
    grid.Layout+=delegate{RequestFit();};
    grid.RowsAdded+=delegate{RequestFit();};
    grid.RowsRemoved+=delegate{RequestFit();};
    grid.RowHeightChanged+=delegate{RequestFit();};
    grid.RowStateChanged+=delegate{RequestFit();};
    grid.ColumnWidthChanged+=delegate{RequestFit();};
    foreach(var bar in bars){
     bar.VisibleChanged+=RequestFit;
     bar.SizeChanged+=RequestFit;
     bar.ValueChanged+=RequestFit;
    }
   }
   void RequestFit(object sender=null,EventArgs args=null){
    if(adjusting||pending||!IsHandleCreated||!Visible||Disposing||IsDisposed)return;
    pending=true;
    BeginInvoke((Action)delegate{
     pending=false;
     if(!IsDisposed&&!Disposing&&IsHandleCreated&&Visible)FitBars();
    });
   }
   void FitBars(){
    if(adjusting||Width<1||Height<1)return;
    adjusting=true;
    try{
     // Adding either bar can change whether the other one is needed.
     for(int pass=0;pass<4;pass++){
      for(int axis=Horizontal;axis<=Vertical;axis++){
       var bar=bars[axis];
       var info=new ScrollInfo(SIF_RANGE|SIF_PAGE|SIF_POS);
       if(bar.Visible){
        info.min=bar.Minimum;info.max=bar.Maximum;
        info.page=bar.LargeChange;info.position=bar.Value;
       }
       SetScrollInfo(Handle,axis,ref info,true);
      }
      var size=new Size(ClientSize.Width+(bars[Vertical].Visible?SystemInformation.VerticalScrollBarWidth:0),
                        ClientSize.Height+(bars[Horizontal].Visible?SystemInformation.HorizontalScrollBarHeight:0));
      if(table.Size==size)break;
      table.Size=size;
     }
    }finally{adjusting=false;}
   }
   protected override void WndProc(ref Message m){
    if((m.Msg==WM_HSCROLL||m.Msg==WM_VSCROLL)&&m.LParam==IntPtr.Zero&&bars!=null){
     int axis=m.Msg==WM_VSCROLL?Vertical:Horizontal;
     var bar=bars[axis];
     if(!table.Enabled||!bar.Visible||!bar.Enabled)return;
     var type=(ScrollEventType)(m.WParam.ToInt64()&0xffff);
     int value=bar.Value,last=Math.Max(bar.Minimum,bar.Maximum-bar.LargeChange+1);
     switch(type){
      case ScrollEventType.SmallDecrement:value-=bar.SmallChange;break;
      case ScrollEventType.SmallIncrement:value+=bar.SmallChange;break;
      case ScrollEventType.LargeDecrement:value-=bar.LargeChange;break;
      case ScrollEventType.LargeIncrement:value+=bar.LargeChange;break;
      case ScrollEventType.First:value=bar.Minimum;break;
      case ScrollEventType.Last:value=last;break;
      case ScrollEventType.ThumbTrack:
      case ScrollEventType.ThumbPosition:
       var info=new ScrollInfo(SIF_TRACKPOS);
       if(!GetScrollInfo(Handle,axis,ref info))return;
       value=info.track;break;
     }
     var e=new ScrollEventArgs(type,bar.Value,Math.Max(bar.Minimum,Math.Min(last,value)),
      axis==Vertical?ScrollOrientation.VerticalScroll:ScrollOrientation.HorizontalScroll);
     raiseScroll(bar,e);
     bar.Value=Math.Max(bar.Minimum,Math.Min(bar.Maximum,e.NewValue));
     FitBars();return;
    }
    base.WndProc(ref m);
   }
  }
 }
 static CheckBox Option(string label){return new OptionBox{Text=label,AutoSize=true,Margin=new Padding(10,7,12,6),Checked=true};}
 int DoneSeconds{get{return (int)doneTime.Value;}}
 readonly CheckBox allTasks=Option(Assets.T("Guide284")),warnDone=Option(Assets.T("Guide285"));
 readonly CheckBox autoCheck=Option(Assets.T("Guide286"));
 readonly CheckBox hold=Option(Assets.T("Guide287"));
 readonly CheckBox counts=Option(Assets.T("Guide288"));
 readonly ComboBox chaos=Combo(new[]{Assets.T("Guide289")},190,0);
 bool reloading;
 void ReloadChaos(){
  string prior=chaos.Text;reloading=true;
  try{
   chaos.Items.Clear();chaos.Items.Add(Assets.T("Guide289"));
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
 readonly CheckBox topText=Option(Assets.T("Guide290")),askDone=Option(Assets.T("Guide291")),showDone=Option(Assets.T("Guide292"));
 readonly KeyboardTaskPanel panel=new KeyboardTaskPanel();
 readonly TaskPanel preview=new TaskPanel();
 readonly RoomPanel roomPanel=new RoomPanel();
 readonly Label status=L(Assets.T("Guide293"),500),summary=L("",780);
 readonly ComboBox kind=Combo(Route.Names,150,0);
 readonly ComboBox primary=Combo(PriorityPanel.Labels.Skip(1).ToArray(),152,0);
 readonly ComboBox secondary=Combo(PriorityPanel.Labels,152,0);
 readonly ComboBox third=Combo(PriorityPanel.Labels,152,0);
 internal static readonly int[] kinds={0,10,3,4,Route.EnhancedRank,8,9,6,2};
 // Rank IDs remain one-based on disk and in the overlay. Only ranks 2 and 3 allow zero.
 int PrimaryId{get{return primary.SelectedIndex+1;}}
 readonly CheckBox sortieGoal=Option(Assets.T("Guide294")),eliteGoal=Option(Assets.T("Guide295")),unknownGoal=Option(Assets.T("Guide296"));
 readonly CheckBox showSecond=Option(Assets.T("Guide297"));
 readonly ComboBox sortieMode=Combo(new[]{Assets.T("Guide298"),Assets.T("Guide299"),Assets.T("Guide300")},134,0);
 readonly ComboBox sortieCount=Combo(new[]{Assets.T("Guide301"),Assets.T("Guide302"),Assets.T("Guide303"),Assets.T("Guide304")},76,1);
 // The manual target is independent of the remaining anchor count.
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
  sortieGoal.Enabled=eliteGoal.Enabled=unknownGoal.Enabled=navOn.Checked;
  sortieMode.Enabled=navOn.Checked&&sortieGoal.Checked;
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
   route.Goals=PreferredGoals();
   route.ShowSecond=showSecond.Checked;
   route.Weight=Route.Priority(kinds[PrimaryId],kinds[secondary.SelectedIndex],kinds[third.SelectedIndex]);
  }finally{setting=false;}
  Calculate();
 }
 string RankPrefs(){return PrimaryId+","+secondary.SelectedIndex+","+third.SelectedIndex+","+(showSecond.Checked?"1":"0")+","+PreferredGoals();}
 void LoadRanks(string value){
  string[] parts=value.Split(',');int a,b,c,goals=0;
  if(parts.Length!=5||(!Int32.TryParse(parts[4],out goals)||goals<0||goals>127||Sortie.Mode(goals)>Sortie.Manual))return;
  if(!Int32.TryParse(parts[2],out c)||c<0||c>=kinds.Length||!Int32.TryParse(parts[0],out a)||!Int32.TryParse(parts[1],out b)||a<1||b<0||a>=kinds.Length||b>=kinds.Length)return;
  setting=true;
  try{primary.SelectedIndex=a-1;secondary.SelectedIndex=b;third.SelectedIndex=c;showSecond.Checked=parts[3]!="0";sortieGoal.Checked=Sortie.On(goals);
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
   int goals=ranks[3];
   if(Sortie.On(goals)&&Sortie.Mode(goals)==Sortie.Manual&&(goals&~3)!=(PreferredGoals()&~3))
    manualPreset=Sortie.Target(goals);
   LoadRanks(String.Join(",",ranks.Take(3))+","+(showSecond.Checked?"1":"0")+","+goals);
   SavePrefs();
  }catch(Exception ex){manualPreset=oldPreset;LoadRanks(prior);status.Text=Assets.T("Guide305")+ex.Message;return false;}
  epoch++;next=DateTime.MinValue;
  status.Text=Assets.T("Guide306");
  return true;
 }
 readonly TaskKeyNotice keyNotice=new TaskKeyNotice();
 bool CenterBusy{get{return recognition.Searching||overlay.Visible&&overlay.PathMap!=null&&overlay.PathMap.WarnDisconnected;}}
 readonly Glass overlay=new Glass();readonly Timer timer=new Timer{Interval=250};
 readonly TrackingButton liveButton=new TrackingButton("OFF"){AutoCheck=false,AccessibleName=Assets.T("Guide307")};
 readonly CheckBox skipLiveWarning=new HeaderSwitch{
  Name="skipLiveWarning",Text=Assets.T("Guide308"),AutoSize=true,
  BackColor=Navy,ForeColor=Color.White,Margin=new Padding(3,2,3,1)
 };
 readonly CheckBox startInTray=new HeaderSwitch{
  Name="startInTray",Text=Assets.T("Guide309"),AutoSize=true,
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
 const int BodyPixels=16;
 const int HudWidth=1180,HeaderHeight=142;
 readonly Label title=new HeaderText(Edition.Name,false);
 // Windows reports physical pixels in per-monitor mode. Keep the main
 // window's layout in 96-DPI units; game overlays already use game pixels.
 [System.Runtime.InteropServices.DllImport("user32.dll")]
 static extern uint GetDpiForWindow(IntPtr window);
 float uiScale=1;
 bool fitting,loaded,changingDpi,adjustingBounds;
 Rectangle fittedArea;
 int normalClientHeight,frameWidth;
 float normalScale;
 int FixedWidth{get{return Math.Min(fittedArea.Width,Px(HudWidth)+frameWidth);}}
 [System.Runtime.InteropServices.DllImport("user32.dll")]
 static extern bool SetWindowPos(IntPtr hwnd,IntPtr after,int x,int y,int width,int height,uint flags);
 [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
 struct WindowLimits{
  internal Point Reserved,MaxSize,MaxPosition,MinTrack,MaxTrack;
 }
 // The native frame can change during restore even when the HUD scale stays fixed.
 void AlignWindow(int restoreHeight){
  if(adjustingBounds||WindowState==FormWindowState.Minimized||ClientSize.IsEmpty||fittedArea.IsEmpty)return;
  frameWidth=Math.Max(0,Width-ClientSize.Width);
  int w=FixedWidth;
  int h=restoreHeight>0?Math.Min(fittedArea.Height,restoreHeight+Height-ClientSize.Height):Height;
  if(Width==w&&Height==h)return;
  adjustingBounds=true;
  try{
   if(WindowState==FormWindowState.Maximized){
    // SetBounds only changes the restore rectangle while maximized.
    int x=Math.Max(fittedArea.Left,Math.Min(Left,fittedArea.Right-w));
    SetWindowPos(Handle,IntPtr.Zero,x,Top,w,Height,0x0004|0x0010);
   }else Size=new Size(w,h);
  }finally{adjustingBounds=false;}
 }
 protected override void OnResizeEnd(EventArgs e){
  base.OnResizeEnd(e);
  if(!loaded||fitting||WindowState!=FormWindowState.Normal)return;
  var work=Screen.FromHandle(Handle).WorkingArea;
  if(work!=fittedArea)FitMonitor((int)GetDpiForWindow(Handle),work,Bounds);
 }
 readonly List<Action> metrics=new List<Action>();
 readonly List<OptionBox> nativeOptions=new List<OptionBox>();
 int Px(int n){return (int)Math.Round(n*uiScale);}
 Padding Scaled(Padding p){return new Padding(Px(p.Left),Px(p.Top),Px(p.Right),Px(p.Bottom));}
 void RememberMetrics(Control root){
  foreach(Control item in root.Controls){
   Control ctl=item;
   if(ctl is OptionBox)nativeOptions.Add((OptionBox)ctl);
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
 // Suspending the form alone leaves each nested panel free to remeasure
 // its children on every font, padding and margin change.
 sealed class LayoutBatch:IDisposable{
  readonly List<Control> containers=new List<Control>();
  internal LayoutBatch(Control root){Pause(root);}
  void Pause(Control c){
   c.SuspendLayout();
   containers.Add(c);
   foreach(Control child in c.Controls)
    if(child is Panel||child is TabControl||child is MenuStrip||child is DataGridView)Pause(child);
  }
  public void Dispose(){
   // Let the parent assign final bounds before laying out its children.
   foreach(var c in containers)if(!c.IsDisposed)c.ResumeLayout(true);
  }
 }
 void FitMonitor(int dpi,Rectangle work,Rectangle suggested){
  if(fitting||work.Width<1||work.Height<1)return;
  fitting=true;
  try{
   frameWidth=Math.Max(0,Width-ClientSize.Width);
   int frameH=Math.Max(0,Height-ClientSize.Height);
   float factor=Math.Max(1f,Math.Min(5f,dpi/96f));
   // Fit smaller desktops while keeping room for the map and status bar.
   float available=Capacity(work,frameWidth,frameH);
   var scale=EffectiveScale(scaleChoice,factor,available);
   bool rescale=!loaded||scale!=uiScale;
   using(var batch=changingDpi?null:new LayoutBatch(this)){
    fittedArea=work;
    uiScale=scale;
    int maxH=Math.Max(1,work.Height-Px(16));
    MinimumSize=new Size(0,Math.Min(maxH,Px(620)+frameH));
    if(WindowState==FormWindowState.Normal){
     bool initial=suggested.IsEmpty;
     int w=FixedWidth;
     int h=initial?Px(798)+frameH:suggested.Height;
     h=Math.Max(MinimumSize.Height,Math.Min(h,initial?(int)(work.Height*.94):maxH));
     int x=initial?work.Left+(work.Width-w)/2:suggested.Left;
     int y=initial?work.Top+(work.Height-h)/2:suggested.Top;
     Bounds=new Rectangle(Math.Max(work.Left,Math.Min(x,work.Right-w)),Math.Max(work.Top,Math.Min(y,work.Bottom-h)),w,h);
    }
    AlignWindow(0);
    foreach(var option in nativeOptions)option.RefreshDpi(dpi);
    grid.RefreshCheckDpi(dpi);
    if(!rescale)return;
    foreach(var resize in metrics)resize();
    SizeText();
   }
  }finally{fitting=false;}
 }
 protected override void OnLoad(EventArgs e){
  base.OnLoad(e);
  FitMonitor((int)GetDpiForWindow(Handle),Screen.FromHandle(Handle).WorkingArea,Rectangle.Empty);
  loaded=true;
 }
 protected override void WndProc(ref Message message){
  const int WM_GETMINMAXINFO=0x0024,WM_WINDOWPOSCHANGED=0x0047,WM_NCHITTEST=0x0084,WM_DPICHANGED=0x02E0;
  bool ready=loaded&&!fitting&&!changingDpi&&!adjustingBounds;
  if(message.Msg==WM_NCHITTEST&&ready){
   base.WndProc(ref message);
   // The sides cannot resize. Corners still adjust height.
   const int HTBORDER=18,HTTOP=12,HTBOTTOM=15;
   switch(message.Result.ToInt32()){
    case 10:case 11:message.Result=new IntPtr(HTBORDER);break;
    case 13:case 14:message.Result=new IntPtr(HTTOP);break;
    case 16:case 17:message.Result=new IntPtr(HTBOTTOM);break;
   }
   return;
  }
  if(message.Msg==WM_GETMINMAXINFO&&ready&&message.LParam!=IntPtr.Zero){
   base.WndProc(ref message);
   var limits=(WindowLimits)System.Runtime.InteropServices.Marshal.PtrToStructure(message.LParam,typeof(WindowLimits));
   int w=FixedWidth;
   limits.MinTrack.X=limits.MaxTrack.X=limits.MaxSize.X=w;
   // Leave Windows in charge of vertical tracking and the taskbar.
   var monitor=Screen.FromHandle(Handle);
   int left=WindowState==FormWindowState.Minimized?RestoreBounds.Left:Left;
   limits.MaxPosition.X=Math.Max(fittedArea.Left,Math.Min(left,fittedArea.Right-w))-monitor.Bounds.Left;
   System.Runtime.InteropServices.Marshal.StructureToPtr(limits,message.LParam,false);
   return;
  }
  if(message.Msg==WM_WINDOWPOSCHANGED&&ready){
   // WinForms updates the client size during this message. Keep the normal
   // size, since restoring the same outer bounds can change the frame on mixed DPI.
   int prior=ClientSize.Height;
   base.WndProc(ref message);
   if(IsDisposed||!IsHandleCreated)return;
   if(WindowState!=FormWindowState.Normal&&prior>0&&normalClientHeight==0){
    normalClientHeight=prior;normalScale=uiScale;
   }
   int restore=0;
   if(WindowState==FormWindowState.Normal&&normalClientHeight>0&&!ClientSize.IsEmpty){
    restore=(int)Math.Round(normalClientHeight*uiScale/normalScale);
    normalClientHeight=0;
   }
   AlignWindow(restore);
   return;
  }
  if(message.Msg==WM_DPICHANGED&&ready&&message.LParam!=IntPtr.Zero){
   var coords=new int[4];System.Runtime.InteropServices.Marshal.Copy(message.LParam,coords,0,4);
   var box=Rectangle.FromLTRB(coords[0],coords[1],coords[2],coords[3]);
   int dpi=message.WParam.ToInt32()&65535;
   var work=Screen.FromRectangle(box).WorkingArea;
   int oldHeight=ClientSize.Height;
   float oldScale=uiScale;
   changingDpi=true;
   try{
    using(var batch=new LayoutBatch(this)){
     MinimumSize=Size.Empty;
     base.WndProc(ref message);
     if(WindowState==FormWindowState.Normal&&oldHeight>0){
      int frameH=Height-ClientSize.Height;
      float scale=EffectiveScale(scaleChoice,Math.Max(1f,Math.Min(5f,dpi/96f)),Capacity(work,Width-ClientSize.Width,frameH));
      box.Height=frameH+(int)Math.Round(oldHeight*scale/oldScale);
     }
     FitMonitor(dpi,work,box);
    }
   }finally{changingDpi=false;}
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
  if(updatingTaskRows){update();return;}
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
  int size=BodyPixels;
  var old=uiFont;var oldH=heading;var oldB=bold;
  // WinForms may retain an existing font when the replacement compares equal.
  if(uiFont==null||uiFont.Size!=Px(size)){
   uiFont=new Font("맑은 고딕",Px(size),FontStyle.Regular,GraphicsUnit.Pixel);
   bold=new Font("맑은 고딕",Px(size),FontStyle.Bold,GraphicsUnit.Pixel);
  }
  int headingPx=Px(size+Palette.B05.I("offset"));
  if(heading==null||heading.Size!=headingPx||heading.Style!=Palette.B05.Weight)heading=new Font("맑은 고딕",headingPx,Palette.B05.Weight,GraphicsUnit.Pixel);
  SuspendLayout();
  Font=uiFont;mainMenu.Font=uiFont;mainMenu.Padding=Scaled(new Padding(Palette.B11.I("pad"),Palette.B11.I("py"),Palette.B11.I("pad"),Palette.B11.I("py")));title.Font=heading;versionText.Font=bold;summary.Font=bold;StyleMain();
  map.PreviewScale=uiScale;

  status.BackColor=Palette.B05.C("surface");status.Padding=new Padding(Px(12),0,0,0);status.Margin=Padding.Empty;
  status.Height=summary.Height=Px(Math.Max(35,size+17));
  grid.DefaultCellStyle.Font=uiFont;grid.ColumnHeadersDefaultCellStyle.Font=Palette.B06.I("bold")==1?bold:uiFont;
  grid.DefaultCellStyle.Padding=Scaled(new Padding(Palette.B06.I("pad"),Palette.B06.I("py"),Palette.B06.I("pad"),Palette.B06.I("py")));grid.RowHeadersWidth=Px(32);
  grid.ColumnHeadersHeight=Px(Math.Max(38,size*2+4));
  grid.ColumnHeadersDefaultCellStyle.Padding=new Padding(0,0,Px(21),0);
  grid.ColumnHeadersDefaultCellStyle.WrapMode=DataGridViewTriState.False;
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

  sortieMode.Width=Math.Max(Px(124),TextRenderer.MeasureText(Assets.T("Guide300"),uiFont).Width+Px(33));sortieCount.Width=Px(76);

  ScaleHeader();
  tabs.SizeMode=TabSizeMode.Fixed;
  tabs.ItemSize=new Size(tabs.TabPages.Cast<TabPage>().Max(t=>TextRenderer.MeasureText(t.Text,uiFont).Width)+Px(24),Math.Max(Px(38),uiFont.Height+Px(14)));
  if(!loaded)RefreshDevTools();
  ScaleDevTools();
  tabs.PerformLayout();
  ResumeLayout(true);Invalidate(true);
  if(old!=null&&old!=uiFont){old.Dispose();oldB.Dispose();}
  if(oldH!=null&&oldH!=heading)oldH.Dispose();
 }

 readonly TrackingButton navOn=new TrackingButton(Assets.T("Guide311")),tasksOn=new TrackingButton(Assets.T("Guide312"));
 // The switch reflects this process's actual privilege. A cancelled prompt
 // must never change the display or become a saved startup preference.
 readonly HeaderSwitch adminOn=new HeaderSwitch{
  Name="adminOn",AccessibleName=Assets.T("HudAdmin"),AutoCheck=false,Text=Assets.T("HudAdmin"),
  Checked=CornerSwitches.IsAdmin,
  AccessibleDescription=!CornerSwitches.IsAdmin?Assets.T("Guide313"):Assets.T("Guide314")
 };
 Button resetMap;
 void FeaturePage(string label,TrackingButton toggle,Control body){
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
  tabs.TabPages.Add(new FeatureTab(label,toggle,scroll));
 }
 void SyncFeatures(){
  // Keep the tab selectable. Only its contents follow the tracking button.
  foreach(var page in tabs.TabPages.OfType<FeatureTab>())page.Sync();
  tabs.Invalidate();
  EnableGoals();
  autoSave.Enabled=saveTime.Enabled=tasksOn.Checked;
  resetMap.Enabled=live&&(navOn.Checked||tasksOn.Checked);
  liveButton.Enabled=navOn.Checked||tasksOn.Checked;
 }
 void SetFeature(object sender,EventArgs e){
  if(changing||loadingOptions)return;
  SyncFeatures();epoch++;ResetRecognition();next=DateTime.MinValue;
  var sw=(TrackingButton)sender;
  RoomEvidence("","");
  if(sw==navOn){
   overlay.Hide();priorityPanel.Dismiss();expiry=lastMap=lastLine=DateTime.MinValue;
   trip.Clear();from=null;
  }else{
   if(pendingSave!=null)FinishAnswer(false);
   request++;ClearRewards();roomPanel.Forget();panel.Hide();alerts.Hide();ClearToasts();nextRoomScan=DateTime.MinValue;
   var v=hold.Checked?inbox.Current:panel.Visit;
   if(v!=null)v.Review.Invalidate();
  }
  if(!tasksOn.Checked&&!navOn.Checked&&live)StopLive();
  status.Text=liveButton.Enabled?sw.AccessibleName+" "+(sw.Checked?Assets.T("Guide315"):Assets.T("Guide316"))+(live?Assets.T("Guide317"):Assets.T("Guide318")):Assets.T("Guide319");
  try{SaveHeaderOptions();}catch(Exception ex){status.Text=Assets.T("Guide320")+ex.Message;}
 }
 readonly TextBox taskQuery=new TextBox{AccessibleName=Assets.T("Guide321"),Name="taskQuery",Width=215,Margin=new Padding(3,6,3,1)};
 readonly CheckBox unfinishedOnly=new OptionBox{Name="unfinishedOnly",Text=Assets.T("Guide322"),AutoSize=true,Margin=new Padding(9,8,4,2)};
 readonly Label matchCount=L("",88);
 bool refreshFilterPending;
 void RefreshAfterEdit(){
  // The grid must finish committing the active cell before we can hide its row.
  if(refreshFilterPending||!grid.IsHandleCreated||!HasTaskFilters)return;
  refreshFilterPending=true;
  grid.BeginInvoke((Action)delegate{
   refreshFilterPending=false;
   if(!IsDisposed&&!grid.IsDisposed&&HasTaskFilters)FilterTasks(true);
  });
 }
 void FilterTasks(bool preservePosition=false){
  if(resettingTaskFilters)return;
  string term=taskQuery.Text.Trim();
  bool filtered=HasTaskFilters;
  int count=0,first=-1;
  grid.SuspendLayout();
  try{
   if(!preservePosition)grid.CurrentCell=null;
   grid.AllowUserToAddRows=!filtered;
   UpdateTaskRowBackground();
   foreach(DataGridViewRow row in grid.Rows){
    if(row.IsNewRow)continue;
    bool show=TaskMatches(row,term);
    if(!show&&grid.CurrentRow==row)grid.CurrentCell=null;
    if(row.Visible!=show)row.Visible=show;
    if(show){if(first<0)first=row.Index;count++;}
   }
   if(!preservePosition&&first>=0&&grid.IsHandleCreated&&grid.Visible)grid.FirstDisplayedScrollingRowIndex=first;
   matchCount.Text=filtered?count+Assets.T("Guide323"):"";
   matchCount.ForeColor=count==0?Palette.B15.C("noMatch"):Teal;
  }finally{grid.ResumeLayout();grid.Invalidate();}
 }
 bool loadingOptions;

 void ResetTrip(){
  epoch++;ResetRecognition();trip.Clear();priorityPanel.Dismiss();overlay.Hide();expiry=DateTime.MinValue;next=DateTime.MinValue;
  status.Text=live?Assets.T("Guide324"):Assets.T("Guide325");
 }
 public Guide(){
  Icon=System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath);
  InitBooks();Updater.NoteInstall(false);LoadChoiceLog();Font=new Font("맑은 고딕",16,GraphicsUnit.Pixel);ForeColor=Navy;BackColor=Light;
  AutoScaleMode=AutoScaleMode.None;
  StartPosition=FormStartPosition.CenterScreen;ClientSize=new Size(HudWidth,770);
  title.ForeColor=Palette.B05.C("text");title.Height=40;
  liveButton.Click+=delegate{try{ToggleLive();}catch(Exception ex){Error(ex);}};
  corner.Toggle=ToggleCorner;
  resetMap=B(Assets.T("Guide326"),()=>RestartRecognition());
  ((StyledButton)resetMap).IconOnly=true;resetMap.AccessibleName=Assets.T("Guide326");
  SetupMenu();
  var header=Header();
  status.Dock=DockStyle.Fill;status.Margin=new Padding(13,2,6,4);status.ForeColor=Teal;
  var col=new TableLayoutPanel{Dock=DockStyle.Fill,RowCount=1,ColumnCount=2,MinimumSize=new Size(0,155)};
  col.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,68));col.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,32));col.RowStyles.Add(new RowStyle(SizeType.Percent,100));
  view.Margin=new Padding(0,0,7,0);map.Margin=Padding.Empty;
  var details=Rows(1,SideHeading(Assets.T("Guide327")),info,SideHeading(Assets.T("Guide328")),words);
  details.RowStyles[3]=new RowStyle(SizeType.Percent,100);
  col.Controls.Add(view,0,0);col.Controls.Add(details,1,0);
  info.Text=Assets.T("Guide329");
  var eventbar=Band("events",quickSeason,B(Assets.T("Guide330"),()=>{var im=OpenImage();if(im!=null)Analyze(im);},true),B(Assets.T("Guide331"),()=>Analyze(Example(Package.FromArchive(season.Dir)))),B(Assets.T("Guide332"),RefreshHits),B(Assets.T("Guide333"),()=>tabs.SelectedIndex=2));
  FeaturePage(Assets.T("Guide334"),navOn,MapPanel());
  adminOn.Click+=delegate{RestartHud("tasks");};
#region CZN-Achievements
  {
   var options=Groups(new[]{Assets.T("Guide335"),Assets.T("Guide336"),Assets.T("Guide337"),Assets.T("HudSaveRow")},
    new Control[]{topText,askDone,counts,hold,collectChoices},
    new Control[]{autoCheck,allTasks,warnDone,rewards,related},
    new Control[]{Bar(showDone,AutoLabel(Assets.T("Guide338")),doneTime,AutoLabel(Assets.T("Guide339")))},
    new Control[]{Bar(AutoLabel(Assets.T("HudWait")),delay,AutoLabel(Assets.T("Header510")))});
   FeaturePage(Assets.T("Guide340"),tasksOn,Rows(2,options,eventbar,col));
  }
  {
   var management=RulePanel();
   var wrap=new Panel{Dock=DockStyle.Fill,AutoScroll=true};
   wrap.Controls.Add(management);tabs.TabPages.Add(new FeatureTab(Assets.T("Guide341"),tasksOn,wrap));
   Action fitList=()=>{
    var h=management.Controls.Cast<Control>().Where(c=>c!=grid.Parent).Sum(c=>c.GetPreferredSize(new Size(Math.Max(1,wrap.ClientSize.Width),0)).Height);
    var minimum=new Size(0,h+Px(165));
    if(wrap.AutoScrollMinSize!=minimum)wrap.AutoScrollMinSize=minimum;
   };
   wrap.Resize+=delegate{fitList();};wrap.VisibleChanged+=delegate{fitList();};wrap.FontChanged+=delegate{fitList();};
  }
#endregion
  ShowSeason();
  SetupDevTools();
  Controls.Add(Rows(2,mainMenu,header,TabHost(),status));RememberMetrics(this);LoadPrefs();SizeText();
  navOn.CheckedChanged+=SetFeature;tasksOn.CheckedChanged+=SetFeature;
  SetupTrayPrefs();
  skipLiveWarning.CheckedChanged+=delegate{
   if(!loadingOptions)SaveLiveState();
  };
  doneTime.ValueChanged+=delegate{ChangeSettings();};
  panel.AttachBelow(alerts);
  panel.ShowKeyNotice=alerts.ShowKeyNotice=rect=>keyNotice.Display(rect,CenterBusy);
  panel.RefreshAfterAction=roomPanel.RefreshAfterAction=ShowTasks;
  panel.CanInput=delegate{return live&&tasksOn.Checked&&pendingSave==null&&(!roomPanel.Visible||roomPanel.Expanded);};
  alerts.CanInput=delegate{return live&&tasksOn.Checked&&autoCheck.Checked&&alerts.Pending.Count>0;};
  panel.Unavailable=alerts.Unavailable=key=>status.Text=Assets.T("Guide344")+key+Assets.T("Guide345");
  roomPanel.KeyUnavailable=delegate{status.Text=Assets.T("Guide346");};
  alerts.CommitSelected=SaveAlerts;Configure(panel);panel.Answer=Answer;priorityPanel.Commit=CommitRanks;
  priorityPanel.Trip=trip;priorityPanel.UseMeals=()=>tiles.SeasonMeals;
  chaos.SelectedIndexChanged+=delegate{if(!reloading)ChangeSettings();};
  foreach(var opt in TaskOptions())opt.CheckedChanged+=delegate{ChangeSettings();};
  status.Text=choiceLog.Error!=""?choiceLog.Error:SyncState();
  FormClosing+=delegate(object sender,FormClosingEventArgs e){
   if(!exiting&&e.CloseReason==CloseReason.UserClosing){
    if(closeToTray.Checked){e.Cancel=true;HideToTray();return;}
    if(dirty&&!Ask(Assets.T("Guide347"))){e.Cancel=true;return;}
   }
   closingMain=true;
   ResetReader();
   timer.Stop();epoch++;corner.Dispose();indicator.Dispose();overlay.Close();priorityPanel.Dispose();roomPanel.Dispose();panel.Dispose();alerts.Dispose();keyNotice.Dispose();rewardPanel.Dispose();foreach(var p in acquisitions)p.Dispose();preview.Dispose();try{if(!savedForSwitch)SavePrefs();}catch(Exception ex){Error(ex);}
  };
  InitCapture();
  timer.Tick+=delegate{try{TickLive();}catch(Exception ex){StopLive();status.Text=ex.Message;}};timer.Start();
 }

 void CancelRuleChanges(Func<string,bool> confirm){
  bool inNew=grid.CurrentRow!=null&&grid.CurrentRow.IsNewRow;
  if(!dirty&&!grid.IsCurrentCellDirty&&!inNew&&!grid.IsCurrentCellInEditMode){
   status.Text=Assets.T("Guide351");return;
  }
  if((dirty||grid.IsCurrentCellDirty)&&!confirm(Assets.T("Guide352")))return;
  grid.CancelEdit();grid.CurrentCell=null;
  PopulateGrid();
  status.Text=Assets.T("Guide353");
 }
 void DeleteRules(Func<string,bool> confirm){
  var rows=grid.SelectedRows.Cast<DataGridViewRow>().Where(r=>r.Visible&&!r.IsNewRow).OrderByDescending(r=>r.Index).ToList();
  if(rows.Count==0){
   var row=grid.CurrentRow;
   if(row==null||!row.Visible){status.Text=Assets.T("Guide354");return;}
   if(row.IsNewRow){grid.CancelEdit();grid.CurrentCell=null;status.Text=Assets.T("Guide355");return;}
   rows.Add(row);
  }
  if(!grid.EndEdit())return;
  string names=String.Join("\r\n",rows.Take(5).Select(row=>{
   string title=Convert.ToString(row.Cells[3].Value).Trim();
   return (row.Index+1)+Assets.T("Guide356")+(title==""?Assets.T("Guide357"):title);
  }));
  if(rows.Count>5)names+=Assets.T("Guide358")+(rows.Count-5)+Assets.T("Core201");
  if(!confirm(Assets.T("Guide359")+rows.Count+Assets.T("Guide360")+names+Assets.T("Guide361")))return;
  if(rows.Any(r=>r.DataGridView!=grid||r.IsNewRow||!r.Visible))throw new InvalidOperationException(Assets.T("Guide362"));
  grid.CurrentCell=null;
  foreach(var row in rows)grid.Rows.Remove(row);
  dirty=true;FilterTasks(true);
  status.Text=rows.Count+Assets.T("Guide363");
 }
#region CZN-Achievements
 Control RulePanel(){
  var headers=TaskBook.Header;
  grid.EnableHeadersVisualStyles=false;
  grid.EnabledChanged+=delegate{StyleSeasonGrid();};
  grid.ColumnHeadersHeight=39;grid.DefaultCellStyle.WrapMode=DataGridViewTriState.True;grid.DefaultCellStyle.Padding=new Padding(3,5,3,5);UpdateTaskRowBackground();
  int[] widths={70,145,163,200,310,175,152,360};
  for(int i=0;i<widths.Length;i++){
   DataGridViewColumn c=i==0?(DataGridViewColumn)new DataGridViewCheckBoxColumn{CellTemplate=new TaskGrid.StatusCell()}:new DataGridViewTextBoxColumn();
   if(i==6){
    var combo=new DataGridViewComboBoxColumn{FlatStyle=FlatStyle.Flat};
    combo.Items.AddRange(TaskBook.Categories.Cast<object>().ToArray());c=combo;
   }
   c.HeaderText=headers[i];c.Width=widths[i];c.SortMode=DataGridViewColumnSortMode.NotSortable;grid.Columns.Add(c);
  }
  grid.DataError+=(sender,e)=>{
   status.Text=Assets.T("Guide364")+(e.RowIndex+1)+Assets.T("Guide365")+(e.ColumnIndex<0?"":grid.Columns[e.ColumnIndex].HeaderText)+Assets.T("Guide366");
   e.ThrowException=false;e.Cancel=true;
  };
  grid.Columns[6].DisplayIndex=1;
  grid.TopLeftHeaderCell.ToolTipText=Assets.T("GridReset");
  grid.ResetFilters=delegate{if(HasTaskFilters)ClearTaskFilters();};
  grid.CellPainting+=FilterHeading;
  grid.ColumnHeaderMouseClick+=OpenTaskFilter;
  grid.DefaultValuesNeeded+=(sender,e)=>{e.Row.Cells[6].Value=Assets.T("Core188");};
  taskQuery.TextChanged+=delegate{FilterTasks();};
  unfinishedOnly.CheckedChanged+=delegate{FilterTasks();};
  taskQuery.KeyDown+=delegate(object sender,KeyEventArgs e){if(e.KeyCode==Keys.Escape){taskQuery.Clear();e.SuppressKeyPress=true;}};
  grid.VisibleChanged+=delegate{MeasureTaskRowsIfVisible();};
  ReloadChaos();PopulateGrid();
  grid.CellValueChanged+=(sender,e)=>{
   dirty=true;
   if(e.RowIndex>=0&&(taskFilters.ContainsKey(e.ColumnIndex)||e.ColumnIndex==0&&unfinishedOnly.Checked||taskQuery.TextLength!=0))RefreshAfterEdit();
  };
  grid.UserDeletedRow+=delegate{dirty=true;RefreshAfterEdit();};
  grid.CurrentCellDirtyStateChanged+=delegate{if(grid.CurrentCell is DataGridViewCheckBoxCell&&grid.IsCurrentCellDirty)grid.CommitEdit(DataGridViewDataErrorContexts.Commit);};
  seasonButton=B(Assets.T("Guide367"),ManageSeasons,true);
  var edits=Band("edits",B(Assets.T("Guide368"),SaveRules,true),B(Assets.T("Guide369"),()=>CancelRuleChanges(Ask)),B(Assets.T("Guide370"),()=>{if(!ClearTaskFilters())return;grid.Focus();grid.CurrentCell=grid.Rows[grid.NewRowIndex].Cells[6];grid.BeginEdit(true);}),B(Assets.T("Guide371"),()=>DeleteRules(Ask)),B(Assets.T("Guide372"),ReviewTasks,true),new SearchBox(taskQuery),unfinishedOnly,matchCount);
  
  return Rows(2,Band("manage",B(Assets.T("Guide373"),SearchTasks,true),B(Assets.T("Guide374"),ShowBundles),B(Assets.T("Choices060"),ShowChoices),B(Assets.T("Guide375"),ShowRecent,true),seasonButton,totals),edits,grid.CreateViewport(),Bar(L(Assets.T("Guide377"),865)));
 }
#endregion
 void ShowBundles(){
  var sets=Bundle.Read(rules).OrderBy(b=>b.Parent[0]).ToList();
  if(sets.Count==0){MessageBox.Show(this,Assets.T("Guide378"),Assets.T("Guide374"));return;}
  using(var form=new Form{Text=active+Assets.T("Guide379"),Font=uiFont,StartPosition=FormStartPosition.CenterParent,ShowInTaskbar=false,MinimizeBox=false}){
   var screen=Screen.FromControl(this).WorkingArea;
   form.Size=new Size(Math.Min(Px(880),screen.Width-20),Math.Min(Px(650),screen.Height-30));
   var pick=new CleanCombo{Dock=DockStyle.Top,DropDownStyle=ComboBoxStyle.DropDownList,MaxDropDownItems=15};
   var body=new TextBox{Dock=DockStyle.Fill,Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical,BackColor=Color.White,ForeColor=Navy,BorderStyle=BorderStyle.None};
   var note=new Label{Dock=DockStyle.Bottom,Height=Px(52),TextAlign=ContentAlignment.MiddleLeft,Text=Assets.T("Guide380")};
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
   TaskBook.Validate(a,seen,(row.Index+1)+Assets.T("Guide356"));
   fresh.Add(a);keys.Add(row.Tag as string??Guid.NewGuid().ToString("N"));
  }
  if(fresh.Count==0&&season.Data.Count>0&&!Ask(Assets.T("Guide381")))return;
  if(fresh.Count>5000)throw new Exception(Assets.T("Guide382"));
  if(fresh.Any(a=>a.Any(v=>v.Length>4096)))throw new Exception(Assets.T("Guide383"));
  season.CommitGrid(fresh,keys);choiceLog.SyncReferences();
  ReloadLists();RefreshSeasonList();status.Text=Assets.T("Guide384")+fresh.Count+Assets.T("Guide385")+SyncState();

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
  try{SaveCommon();status.Text=Assets.T("Guide386");}catch(Exception ex){status.Text=Assets.T("Guide320")+ex.Message;}
 }
 void RefreshHits(){
  string scope;var name=Detect(lines,view.Frame==null?Size.Empty:view.Frame.Size,out scope);
  preview.ClearVisit();Configure(preview);preview.Prompt=false;
  preview.Visit.Name=name;preview.SetTasks(scope,name,rules);
  view.Preview=preview;view.Invalidate();
  words.Text=String.Join("\r\n",lines.Select(x=>x.Text));
  var rows=preview.Rows();
  info.Text=name==""?Assets.T("Guide387"):
   rows.Count==0?name+Assets.T("Guide388"):
   scope+"  /  "+name+(counts.Checked?"\r\n"+preview.Summary():"") +(!counts.Checked&&showDone.Checked&&rows.All(x=>x.Done)&&preview.Items.All(x=>x.Done)?Assets.T("Guide389"):"")+"\r\n\r\n"+
    String.Join("\r\n\r\n",rows.Select(x=>(x.Done?Assets.T("Core175"):"")+x.DisplayName+"\r\n"+x.Condition));
  status.Text=name==""?Assets.T("Guide390"):Assets.T("Guide391")+name+Assets.T("Guide392")+rows.Count+Assets.T("Core201");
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
   panel.Notice=Assets.T("Guide393");return;
  }
  panel.ApplySuggestions();
  if(request.Confirm!=null&&!panel.Visit.Touched.Contains(request.Confirm)&&!panel.Selected.Contains(request.Confirm)){
   panel.Notice=Assets.T("Guide394");return;
  }
  if(!panel.Selected.SetEquals(request.Approved)){
   panel.Notice=Assets.T("Guide395");return;
  }
  // Do not save an automatic negative over an unconfirmed completion.
  var candidate=UnconfirmedGoal();
  if(candidate!=null){
   request.Confirm=candidate;pendingSave=request;
   panel.Notice=Assets.T("Guide396");next=DateTime.MinValue;return;
  }
  CommitAnswer(panel.Selected.ToArray());
 }
 void Answer(string[] chosen){
  if(!tasksOn.Checked)return;
  if(chosen==null){if(panel.CanSkip){status.Text=Assets.T("Guide397");EndTask();}return;}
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
   panel.Notice=Assets.T("Guide398");next=DateTime.MinValue;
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
   panel.Notice=Assets.T("Guide399");return;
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
   panel.Notice=choiceLog.Error!=""?choiceLog.Error:Assets.T("Guide400");
   status.Text=ex.Message;return;
  }
  if(chosen.Length>0){
   rules=season.Data;PopulateGrid();UpdateSummary();
   if(view.Frame!=null)RefreshHits();
  }
  status.Text=chosen.Length==0?Assets.T("Guide401"):Assets.T("Guide402")+String.Join(", ",chosen)+"  ·  "+SyncState();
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
  StopLive();int id=++request;view.Replace(frame);lines.Clear();words.Clear();info.Text=Assets.T("Guide403");status.Text=Assets.T("Guide404");
  var copy=new Bitmap(frame);var activeRules=RecognitionRules();
  try{var recognized=await Task.Run(()=>{using(copy)return Recognizer.Header(copy,activeRules);});if(IsDisposed||request!=id)return;lines=recognized;RefreshHits();}
  catch(Exception ex){if(!IsDisposed)info.Text=Assets.T("Guide405")+ex.GetBaseException().Message;}
 }
 static Bitmap Example(Package catalog){
  var b=new Bitmap(1600,900);
  using(var g=Graphics.FromImage(b))using(var h=new Font("맑은 고딕",43,FontStyle.Bold,GraphicsUnit.Pixel))using(var t=new Font("맑은 고딕",31,GraphicsUnit.Pixel))using(var bg=new SolidBrush(Color.FromArgb(36,59,83))){
   g.Clear(Navy);g.DrawString(Assets.T("Guide406"),t,Brushes.LightSteelBlue,82,75);
   g.DrawString(catalog==null||catalog.Sample==""?Assets.T("Guide407"):catalog.Sample,h,Brushes.White,82,178);
   
   int y=340;foreach(var s in (catalog==null||catalog.Answers.Length==0?new[]{Assets.T("Guide408"),Assets.T("Guide409"),Assets.T("Guide410")}:catalog.Answers)){g.FillRectangle(bg,712,y,806,112);g.DrawString(s,t,Brushes.White,752,y+29);y+=160;}
  }return b;
 }
#region CZN-Navigation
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
   if(route.Nodes.Count>=250){status.Text=Assets.T("Guide411");return;}
   int type=kind.SelectedIndex;var fit=map.Fit;Remember();
   if(type<2)foreach(var n in route.Nodes)if(n.Kind==type)n.Kind=7;
   var node=new Node((float)(e.X-fit.X)/fit.Width,(float)(e.Y-fit.Y)/fit.Height,type);
   route.Nodes.Add(node);map.Pick=null;if(type==0)kind.SelectedIndex=2;Calculate();
  };
  map.MouseUp+=delegate(object s,MouseEventArgs e){var n=Near(e.Location);if(from!=null&&n!=null&&n!=from)Toggle(from,n);from=null;};
  summary.Dock=DockStyle.Fill;summary.ForeColor=Teal;
  Priorities();
  var options=Groups(new[]{Assets.T("Guide412"),Assets.T("Guide413")},
   new Control[]{Bar(AutoLabel(Assets.T("Guide414")),primary),Bar(AutoLabel(Assets.T("Guide415")),secondary),Bar(AutoLabel(Assets.T("Guide416")),third)},
   new Control[]{Bar(sortieGoal,sortieMode,sortieCount),eliteGoal,unknownGoal});
  var hints=new Label{Text=Assets.T("Guide417"),AutoSize=true,TextAlign=ContentAlignment.MiddleCenter,Margin=Padding.Empty,Dock=DockStyle.Fill,BackColor=Palette.B19.C("bg"),ForeColor=Palette.B19.C("text"),Padding=new Padding(8,9,8,9)};
  hints.EnabledChanged+=delegate{hints.BackColor=hints.Enabled?Palette.B19.C("bg"):Palette.B19.C("disabled");};
  return Rows(2,options,Band("map",B(Assets.T("Guide418"),()=>{var im=OpenImage();if(im==null)return;LoadMap(im);}),
    B(Assets.T("Guide419"),MergeMaps),B(Assets.T("Guide420"),DemoMap),kind,B(Assets.T("Guide421"),()=>{if(history.Count>0){route.Read(history.Pop());map.Pick=null;Calculate();}}),
    B(Assets.T("Guide422"),()=>{Remember();route.Nodes.Clear();route.Mini=route.Auto=false;map.Pick=null;Calculate();}),showSecond,B(Assets.T("Guide423"),ShowRoute,true)),map,
    hints,summary);
 }

#endregion
 void SetMap(Bitmap frame,Route result){
  StopLive();request++;map.Replace(frame);history.Clear();map.Pick=from=null;
  route.Auto=result!=null;route.Mini=result!=null&&result.Mini;
  route.Nodes=result==null?new List<Node>():result.Nodes;Calculate();
  status.Text=result==null?Assets.T("Guide424"):
   (frame==null?Assets.T("Guide425"):result.Mini?Assets.T("Guide426"):Assets.T("Guide427"))+Assets.T("Guide428")+route.Nodes.Count+Assets.T("Guide429")+route.Nodes.Sum(n=>n.Next.Count)+Assets.T("Guide430");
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
  using(var dialog=new OpenFileDialog{Title=Assets.T("Guide431"),Filter=Assets.T("Guide432"),RestoreDirectory=true,Multiselect=true}){
   if(dialog.ShowDialog()!=DialogResult.OK)return;
   if(dialog.FileNames.Length<2||dialog.FileNames.Length>10)throw new Exception(Assets.T("Guide433"));
   var parts=new List<Route>();
   foreach(string file in dialog.FileNames)using(var b=new Bitmap(file)){
    if((long)b.Width*b.Height>40000000)throw new Exception(Assets.T("Guide283"));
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
  if(route.Best.Count>0)s=route.ScoreText()+"  ·  "+(route.Best.Count-1)+Assets.T("Guide434");
  summary.Text="  "+s;map.Invalidate();
 }

 static string demo="850,5000,0,1.2;3000,2700,2,3;3000,7300,3,4;5150,2700,2,5;5150,7300,3,5;7130,5000,5,6;9200,5000,1,";
 void DemoMap(){StopLive();request++;map.Replace(null);history.Clear();route.Read(demo);map.Pick=null;Calculate();status.Text=Assets.T("Guide435");}
 CheckBox[] TaskOptions(){return new[]{topText,askDone,showDone,counts,hold,autoCheck,allTasks,warnDone,rewards,related,collectChoices};}
 bool resumeLive;
 void ShowRoute(){
  if(!navOn.Checked)return;
  if(route.Best.Count<2||map.Frame==null)throw new Exception(Assets.T("Guide437"));
  if(!Ask(Assets.T("Guide438")))return;
  StopLive();expiry=DateTime.UtcNow.AddSeconds(20);status.Text=Assets.T("Guide439");WindowState=FormWindowState.Minimized;
 }
 void ToggleLive(){
  if(live)StopLive();else EnableLive();
 }
 void ExitProgram(){
  exiting=true;
  try{Close();}finally{exiting=false;}
 }
 void ConfirmExit(){
  if(confirmingExit||exiting)return;
  confirmingExit=true;
  try{
   string prompt=(dirty?Assets.T("Guide441"):"")+Edition.Name+Assets.T("Guide442");
   if(Ask(prompt)&&!IsDisposed)ExitProgram();
  }finally{confirmingExit=false;}
 }
 const string AdminRestart="--admin-restart",NormalRestart="--normal-restart",AdminStart="--admin-start";
 const string AdminPreference="RunAsAdmin";
 // The launcher's broker supplies this only for an automatic game session.
 // Consume it before starting any tools or helpers. Shell elevation and
 // Explorer do not inherit our environment, so pass it only to our successor.
 const string LauncherVariable="CZN_HUD_LAUNCH_ID",OwnerArgument="--hud-owner=";
 static string launchId;
 static string TakeLaunchId(ref string[] args){
  string value=Environment.GetEnvironmentVariable(LauncherVariable);
  if(value!=null)Environment.SetEnvironmentVariable(LauncherVariable,null);
  if(args.Length!=0){
   bool handoff=args.Length==2&&args[0]==AdminStart||
     args.Length==5&&(args[0]==AdminRestart||args[0]==NormalRestart);
   if(!handoff||!args[args.Length-1].StartsWith(OwnerArgument,StringComparison.Ordinal))return null;
   value=args[args.Length-1].Substring(OwnerArgument.Length);
   Array.Resize(ref args,args.Length-1);
  }
  Guid id;
  return value!=null&&value.Length==32&&Guid.TryParseExact(value,"N",out id)&&id!=Guid.Empty?id.ToString("N"):null;
 }
 static string SuccessorArgs(string args){
  return launchId==null?args:args+" "+OwnerArgument+launchId;
 }
 static void RememberAdmin(string file,bool elevated){
  try{AppSettings.Set(file,elevated);}
  catch(Exception ex){Error(new IOException(Assets.T("Guide443")+ex.Message));}
 }
 // Check only on a fresh launch. A manual switch must finish before its new setting is saved.
 static bool StartAsAdmin(string file,bool elevated,Action<bool,string> launch,Func<string,bool> ask){
  if(elevated)return false;
  try{
   if(!AppSettings.Flag(file))return false;
   launch(true,SuccessorArgs(AdminStart));
   return true;
  }catch(Exception ex){
   var win=ex as System.ComponentModel.Win32Exception;
   if(win!=null&&win.NativeErrorCode==1223){
    if(ask(Assets.T("Guide444")))RememberAdmin(file,false);
   }else Error(new IOException(Assets.T("Guide445")+ex.Message));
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
 static bool AcceptRestart(string[] args,bool elevated,out string mode,out string destination){
  mode="";destination="";
  Guid key;
  if(args.Length!=4||args[0]!=(elevated?AdminRestart:NormalRestart)||
     (args[1]!="idle"&&args[1]!="live"&&args[1]!="together")||
     (args[2]!="tasks"&&args[2]!="overlay"&&args[2]!="tools")||!Guid.TryParseExact(args[3],"N",out key))return false;
  string name=RestartKey(key);
  try{
   using(var go=OpenSignal(name))
   using(var ready=new System.Threading.EventWaitHandle(true,System.Threading.EventResetMode.ManualReset,name+"-ready")){
    if(!go.WaitOne(20000))return false;
   }
   mode=args[1];destination=args[2];return true;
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
  if(desktop==null)throw new InvalidOperationException(Assets.T("Guide446"));
  return desktop.Document.Application;
 }
 static void LaunchHud(bool elevate,string arguments){
  if(elevate){
   var info=new ProcessStartInfo(Application.ExecutablePath,arguments){
    UseShellExecute=true,Verb="runas",WorkingDirectory=Home
   };
   using(var child=Process.Start(info)){
    if(child==null)throw new InvalidOperationException(Assets.T("Guide447"));
   }
  }else{
   dynamic desktop=DesktopShell();
   desktop.ShellExecute(Application.ExecutablePath,arguments,Home,"open",1);
  }
 }
 bool PendingForSwitch(){
  return dirty||grid.IsCurrentCellDirty||grid.IsCurrentCellInEditMode||TrayReviewPending()||
    alerts.Pending.Count>0||panel.CanAsk||inbox.Open.Any(v=>v.Ask);
 }
 void RestartHud(string destination){
  bool tools=destination=="tools";
  bool elevate=tools?CornerSwitches.IsAdmin:!CornerSwitches.IsAdmin;
  if(confirmingExit||exiting||changing||loadingOptions||IsDisposed||Disposing||!Enabled)return;
  confirmingExit=true;
  try{
   if(pendingSave!=null){MessageBox.Show(Assets.T("Guide448"),Edition.Name);return;}
   if(tools){
    if(trip.Complete&&!Ask(Assets.T("DevToolsRestartMap")))return;
   }else{
    bool unsaved=dirty||grid.IsCurrentCellDirty||alerts.Pending.Count>0||panel.CanAsk||inbox.Open.Any(v=>v.Ask);
    string warning=unsaved?Assets.T("Guide449"):"";
    if(trip.Complete)warning+=Assets.T("Guide450");
    Control anchor=(destination=="overlay"&&corner.Visible)?(Control)corner:this;
    if(!AdminDialog.Confirm(anchor,elevate,warning))return;
   }
   if(IsDisposed||Disposing||pendingSave!=null)return;
   string level=elevate?Assets.T("AdminDialog001"):Assets.T("AdminDialog002");
   string mode=live?"live":"idle";
   var key=Guid.NewGuid();string name=RestartKey(key);
   var signal=new System.Threading.EventWaitHandle(false,System.Threading.EventResetMode.ManualReset,name);
   try{
    string args=SuccessorArgs((elevate?AdminRestart:NormalRestart)+" "+mode+" "+destination+" "+key.ToString("N"));
    if(tools){
     if(checkingUpdate){MessageBox.Show(this,Assets.T("UpdateWindow749"),Edition.Name);return;}
     if(PendingForSwitch()){MessageBox.Show(this,Assets.T("DevToolsRestartPending"),Edition.Name);return;}
     SavePrefs();
     using(Process.Start(new ProcessStartInfo(Application.ExecutablePath,args){UseShellExecute=false,WorkingDirectory=Home})){}
    }else LaunchHud(elevate,args);
    if(!ChildReady(name))throw new InvalidOperationException(tools?Assets.T("DevToolsRestartFailed"):level+Assets.T("Guide451"));
    savedForSwitch=tools;
    resumeChild=signal;
    try{ExitProgram();}finally{savedForSwitch=false;}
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
  if(trayIcon!=null)trayIcon.Visible=closeToTray.Checked;
  BringToFront();Activate();
 }
 bool TrayReviewPending(){
  if(!live||!tasksOn.Checked)return false;
  if(pendingSave!=null||panel.Asking||panel.ChoosingAgain)return true;
  if(!panel.Visit.Closed&&panel.WithMenu)return true;
  if(hold.Checked&&inbox.Open.Any(v=>v.Picking>=0||panel.Prompt&&v.Ask))return true;
  return autoCheck.Checked&&alerts.Pending.Any(a=>!a.Warning);
 }
 void TrayExit(Func<string,bool> confirm){
  if(confirmingExit||exiting||IsDisposed||Disposing)return;
  confirmingExit=true;
  try{
   if(TrayReviewPending()&&!confirm(Assets.T("TrayActiveReview")))return;
   if(!IsDisposed&&!Disposing)ExitProgram();
  }finally{confirmingExit=false;}
 }
 ContextMenu CreateTrayMenu(){
  var menu=new ContextMenu();
  var admin=new MenuItem(Assets.T("Guide452")){Enabled=!CornerSwitches.IsAdmin};
  admin.Click+=delegate{if(admin.Enabled)RestartHud("overlay");};
  menu.MenuItems.Add(admin);
  menu.MenuItems.Add("-");
  menu.MenuItems.Add(Assets.T("Guide453"),delegate{
   TrayExit(Ask);
  });
  return menu;
 }
 NotifyIcon CreateTrayIcon(ContextMenu menu){
  return new NotifyIcon{Text=Edition.Name,Icon=Icon,ContextMenu=menu};
 }
 bool savedForSwitch;
 // The launcher and Operations share the same PID-scoped stop request.
 // Only the process that owns the desktop mutex and will run the UI listens.
 sealed class HudSignals:IDisposable {
  internal HudEvent Show,Stop,Refused,Started,Owner;
  static HudEvent Create(string name,bool manual=false,bool signaled=false){
   bool created;
   var signal=new HudEvent(signaled,manual?System.Threading.EventResetMode.ManualReset:System.Threading.EventResetMode.AutoReset,name,out created);
   if(created)return signal;
   // Never consume a stale request from a previous owner of this PID.
   signal.Dispose();return null;
  }
  internal static HudSignals Open(){
   var signals=new HudSignals();
   try{
    string prefix;
    using(var self=Process.GetCurrentProcess())prefix=@"Local\CZN-HUD-"+self.Id+"-";
    signals.Show=Create(prefix+"Show");
    signals.Refused=Create(prefix+"Refused");
    if(signals.Refused!=null)signals.Stop=Create(prefix+"Stop");
    if(signals.Show!=null&&signals.Stop!=null){
     if(launchId!=null)signals.Owner=Create(prefix+"Owner-"+launchId,true,true);
     string root=Application.StartupPath;
     if(Directory.Exists(Path.Combine(root,"_Dev","_DevTools"))||File.Exists(Path.Combine(root,".czn-test")))
      signals.Started=Create(prefix+"Started",true);
     return signals;
    }
   }catch(Exception ex){
    signals.Dispose();
    if(!(ex is UnauthorizedAccessException||ex is IOException||ex is System.Threading.WaitHandleCannotBeOpenedException||
         ex is System.Security.SecurityException))throw;
    return null;
   }
   signals.Dispose();return null;
  }
  public void Dispose(){
   if(Owner!=null)Owner.Dispose();
   if(Started!=null)Started.Dispose();
   if(Stop!=null)Stop.Dispose();
   if(Refused!=null)Refused.Dispose();
   if(Show!=null)Show.Dispose();
  }
 }

 bool closingMain;
 bool TryLinkedExit(){
  if(pendingSave!=null||countdownKey!=null||checkingUpdate||switchingCapture||PendingForSwitch())return false;
  try{
   SavePrefs();
   savedForSwitch=true;
   try{ExitProgram();}finally{savedForSwitch=false;}
  }catch(Exception ex){if(!IsDisposed)status.Text=ex.Message;}
  return IsDisposed;
 }
 void WatchOperations(HudSignals signals){
  if(signals==null)return;
  // Poll on the UI thread. A caller that timed out can still retract Stop.
  var monitor=new System.Windows.Forms.Timer{Interval=200};
  bool ready=false,showPending=false,handling=false,modal=false;
  EventHandler enter=delegate{modal=true;},leave=delegate{modal=false;};
  Application.EnterThreadModal+=enter;
  Application.LeaveThreadModal+=leave;
  monitor.Tick+=delegate{
   if(handling||IsDisposed||Disposing||closingMain)return;
   handling=true;
   try{
    if(!ready){
     if(signals.Started!=null)signals.Started.Set();
     ready=true;
    }
    bool blocked=modal||!Enabled||changing||loadingOptions||confirmingExit||exiting||resumeChild!=null;
    if(signals.Stop.WaitOne(0)){
     if(!blocked&&TryLinkedExit())return;
     signals.Refused.Set();
    }
    // A simultaneous Stop wins. After a refusal, let the user finish editing.
    if(signals.Show.WaitOne(0)){
     showPending=true;
     var dialog=Form.ActiveForm;
     if(modal&&dialog!=null&&dialog.Modal)dialog.Activate();
    }
    if(showPending&&!blocked){
     showPending=false;
     RestoreMainWindow();
    }
   }finally{handling=false;}
  };
  Disposed+=delegate{
   monitor.Dispose();
   Application.EnterThreadModal-=enter;
   Application.LeaveThreadModal-=leave;
  };
  monitor.Start();
 }
 void RunApp(string destination,HudSignals signals){
  if(destination=="tasks")tabs.SelectedIndex=1;
  if(destination=="tools"){
   RefreshDevTools();
   if(toolsPage!=null)tabs.SelectedTab=toolsPage;
  }

  using(var menu=CreateTrayMenu())
  using(var tray=CreateTrayIcon(menu)){
   tray.MouseClick+=delegate(object sender,MouseEventArgs e){
    if(e.Button==MouseButtons.Left)RestoreMainWindow();
   };
   trayIcon=tray;
   closeToTray.CheckedChanged+=delegate{tray.Visible=closeToTray.Checked||!Visible;};
   tray.Visible=closeToTray.Checked;
   WatchOperations(signals);
   ScheduleUpdates();
   if(destination=="tasks"||destination=="tools"||!startInTray.Checked){Application.Run(this);return;}
   // A close request can come from the overlay before the main form is first shown.
   if(!IsHandleCreated)CreateHandle();
   FormClosed+=delegate{Application.ExitThread();};
   Application.Run();
  }
 }
 void ToggleCorner(int index){
  if(IsDisposed||Disposing||!Enabled||changing||loadingOptions)return;
  try{
   if(index==0)ToggleLive();
   else if(index==1)navOn.Checked=!navOn.Checked;
   else if(index==2)tasksOn.Checked=!tasksOn.Checked;
   else if(index==CornerSwitches.Gear)RestoreMainWindow();
   else if(index==CornerSwitches.Exit)ConfirmExit();
   else if(index==CornerSwitches.Privilege)RestartHud("overlay");
   else if(index==CornerSwitches.Reload&&RestartRecognition())corner.SpinReload();
  }catch(Exception ex){Error(ex);}
  if(!IsDisposed)corner.Place(TargetWindow.Active(),live,navOn.Checked,tasksOn.Checked);
 }
 void EnableLive(){
  if(!navOn.Checked&&!tasksOn.Checked)return;
  string enabled=navOn.Checked?(tasksOn.Checked?Assets.T("Guide454"):Assets.T("Guide311")):Assets.T("Guide312");
  if(!skipLiveWarning.Checked&&!Ask(enabled+Assets.T("Guide455")+
   (tasksOn.Checked&&collectChoices.Checked?Assets.T("Guide456"):"")+
   Assets.T("Guide457")))return;
  StartLiveSession();
 }
 void RestoreLive(string restart){
  bool requested=resumeLive;
  resumeLive=false;
  if(!navOn.Checked&&!tasksOn.Checked){if(requested)SaveLiveState();return;}
  if(restart=="live"||restart=="together")StartLiveSession();
  else if(restart==""&&skipLiveWarning.Checked&&requested)BeginRecognition();
  else if(requested)SaveLiveState();
 }
 void SaveLiveState(){
  try{AppSettings.SaveLive(skipLiveWarning.Checked,live);}
  catch(Exception ex){status.Text=Assets.T("Guide320")+ex.Message;}
 }
 void StartLiveSession(){
  BeginRecognition();
  if(skipLiveWarning.Checked)SaveLiveState();
  WindowState=FormWindowState.Minimized;
 }
 bool RestartRecognition(){
  if(!live||!liveButton.Enabled)return false;
  if(pendingSave!=null){status.Text=Assets.T("Guide448");return false;}
  StartLiveSession();
  return true;
 }
 // Invalidate outstanding frames before releasing capture. Only a user stop persists OFF.
 void EndRecognition(){
  live=false;epoch++;
  ResetReader();SuspendTasks();ResetRecognition();trip.Clear();overlay.Hide();
  expiry=lastMap=lastLine=DateTime.MinValue;
  fitChecked=Size.Empty;nextChoiceRead=DateTime.MinValue;
  counting=null;countdownKey=null;elapsed.Reset();panel.SecondsLeft=0;panel.SaveFraction=0;
 }
 void BeginRecognition(){
  EndRecognition();
  TargetWindow.ClearFit();
  live=true;next=DateTime.MinValue;wasRunning=false;
  deadline=DateTime.UtcNow.AddMinutes(45);liveButton.Checked=true;liveButton.Text="ON";
  resetMap.Enabled=true;
  status.Text=Assets.T("Guide458");
 }
 void StopLive(){
  bool wasLive=live;
  EndRecognition();
  liveButton.Checked=false;liveButton.Text="OFF";resetMap.Enabled=false;
  status.Text=Assets.T("Guide459");
  if(wasLive&&skipLiveWarning.Checked)SaveLiveState();
 }
 readonly CheckBox related=Option(Assets.T("Guide460"));
 readonly CheckBox rewards=Option(Assets.T("Guide461"));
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
  if(parent[0]!="0"||parent[2]!=Assets.T("Core185")||!Bundle.Has(parent))return null;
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
   alerts.Add(raw,null,matches.Count==0?"":Assets.T("Guide462")+matches.Count+Assets.T("Guide463"));
   return true;
  }
  var task=matches[0];
  Visit visit=VisitFor(task);
  if(task[0]=="1"){
   if(!warnDone.Checked||!allTasks.Checked&&visit==null)return false;
   alerts.Add(task[3],task,Assets.T("Guide464"));
   return true;
  }
  if(visit!=null)return SuggestCompletion(task,visit,false);
  bool changed=false;
  var member=RemainingMember(task);
  if(member!=null){
   Visit target=VisitFor(member);
   if(target!=null)changed=SuggestCompletion(member,target,true);
   else if(allTasks.Checked&&!alerts.ContainsTitle(Recognizer.TitleKey(member[3]))){
    alerts.Add(member[3],member,"",task[3]+Assets.T("Guide465"));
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
  if(dirty||grid.IsCurrentCellDirty||grid.IsCurrentCellInEditMode){alerts.Notice=Assets.T("Guide466");return;}

  var selected=alerts.Pending.Where(e=>e.Chosen&&!e.Warning).ToArray();
  if(selected.Length==0)return;
  var copy=season.Data.Select(r=>r.ToArray()).ToList();
  foreach(var e in selected){
   var rows=copy.Where(r=>Recognizer.TitleKey(r[3])==e.Key).ToList();
   if(e.Unknown&&rows.Count==0){
    copy.Add(new[]{"1","","",e.Name,Assets.T("Guide467"),"",Assets.T("Guide468"),""});
   }else if(!e.Unknown&&rows.Count==1&&Goal.Id(rows[0])==e.Id&&rows[0][0]=="0"){
    rows[0][0]="1";
   }else{alerts.Notice=Assets.T("Guide469");return;}
  }
  if(copy.Count>5000){alerts.Notice=Assets.T("Guide470");return;}
  try{
   var seen=new HashSet<string>();foreach(var a in copy)TaskBook.Validate(a,seen,Assets.T("Guide350"));
   season.Commit(copy);
  }catch(Exception ex){alerts.Notice=Assets.T("Guide471");status.Text=ex.Message;return;}
  alerts.RemoveSaved();
  rules=season.Data;PopulateGrid();UpdateSummary();
  if(hold.Checked){inbox.Refresh(rules);BindHead(true);}
  else if(panel.Visit.Name!=""){
   panel.SetTasks(panel.Chaos,panel.Visit.Name,rules);
   panel.Selected.RemoveWhere(name=>!panel.Items.Any(t=>!t.Done&&t.Name==name));
  }
  if(live)ShowTasks(TargetWindow.Active());
  if(view.Frame!=null)RefreshHits();
  status.Text=Assets.T("Guide472")+selected.Length+Assets.T("Guide473")+SyncState();
 }
 readonly ToolStripMenuItem allowCapture=new ToolStripMenuItem(Assets.T("Guide474")){Name="allowCapture",CheckOnClick=true};
 const string CapturePreference="AllowOverlayCapture";
 GameWindowReader gameReader;
 long readerRevision,lastWindowVersion;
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
   keyNotice.AllowCapture=indicator.AllowCapture=overlay.AllowCapture=saved;allowCapture.Checked=saved;
  }catch(Exception ex){status.Text=Assets.T("Guide475")+ex.Message;}
  allowCapture.CheckedChanged+=delegate{
   if(switchingCapture)return;
   bool value=allowCapture.Checked;
   switchingCapture=true;
   try{
    ResetReader();ResetRecognition();keyNotice.AllowCapture=indicator.AllowCapture=overlay.AllowCapture=value;
    AppSettings.Set(CapturePreference,value);
    epoch++;next=DateTime.MinValue;
    status.Text=value?Assets.T("Guide476"):Assets.T("Guide477");
   }catch(Exception ex){
    allowCapture.Checked=!value;
    try{keyNotice.AllowCapture=indicator.AllowCapture=overlay.AllowCapture=!value;}catch{overlay.Hide();}
    status.Text=Assets.T("Guide478")+ex.Message;
   }finally{switchingCapture=false;}
  };
 }
 bool PrepareFrame(Rectangle rect,bool probeOnly=false){
  IntPtr hwnd=TargetWindow.GameHandle(rect);
  long version=TargetWindow.Revision;
  if(hwnd==IntPtr.Zero)return false;
  try{
   if(gameReader==null||readerRevision!=version||!gameReader.Matches(hwnd,rect.Size)){
    ResetReader();lastGame=rect;
    gameReader=new GameWindowReader(hwnd,rect.Size);readerRevision=version;
    firstFrameDue=DateTime.UtcNow.AddSeconds(4);
   }else if(isolatedFrame!=null)return true;
   var frame=probeOnly?gameReader.Read(rect,strips,Recognizer.ChoiceTop(rect.Height)):gameReader.Read(rect,frames);
   if(frame==null){
    if(DateTime.UtcNow>firstFrameDue)throw new TimeoutException(Assets.T("Guide479"));
    return false;
   }
   firstFrameDue=DateTime.MaxValue;
   if(TargetWindow.GameHandle(rect)!=hwnd||TargetWindow.Revision!=version){frame.Dispose();ResetReader();return false;}
   isolatedFrame=frame;return true;
  }catch(Exception ex){
   // Never substitute a desktop frame containing our own marks.
   StopLive();status.Text=Assets.T("Guide480")+ex.GetBaseException().Message;
   return false;
  }
 }
 Bitmap RecognitionFrame(Rectangle rect){
  if(!allowCapture.Checked)return TargetWindow.Frame(rect,frames);
  if(isolatedFrame!=null&&isolatedFrame.Size!=rect.Size){strips.Put(isolatedFrame);isolatedFrame=null;}
  if(!PrepareFrame(rect)){next=DateTime.UtcNow.AddMilliseconds(60);return null;}
  var result=isolatedFrame;isolatedFrame=null;return result;
 }
 void TickLive(){
  try{TickGame();}finally{
   RefreshIndicator();
   if(isolatedFrame!=null){(isolatedFrame.Size==lastGame.Size?frames:strips).Put(isolatedFrame);isolatedFrame=null;}
  }
 }


 void TickGame(){
  var rect=TargetWindow.Active();
  long windowVersion=TargetWindow.Revision;
  if(!rect.IsEmpty&&lastWindowVersion!=windowVersion){
   if(lastWindowVersion!=0){
    ResetReader();recognition.Target(Rectangle.Empty);
   }
   lastWindowVersion=windowVersion;
  }
  if(recognition.Target(live?rect:Rectangle.Empty)){
   trip.CancelStartCheck();next=DateTime.MinValue;
  }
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
  if(keyNotice.Visible)keyNotice.Display(rect,CenterBusy);
  Visit watchVisit=tasksOn.Checked?(hold.Checked?inbox.Current:panel.Visit):null;
  if(pendingSave!=null&&(rect.IsEmpty||pendingSave.Epoch!=epoch))FinishAnswer(false);
  bool watchResult=collectChoices.Checked&&panel.Prompt&&watchVisit!=null&&!watchVisit.Closed&&watchVisit.Scene!=null&&!watchVisit.CompletedOnly&&!watchVisit.Review.Ready;
  bool sampling=watchResult&&!watchVisit.Review.Manual&&!watchVisit.Review.Paused;
  if(rect.IsEmpty){RoomEvidence("","");ClearToasts();if(sampling)watchVisit.Review.Invalidate();}
  else if(watchResult&&(!allowCapture.Checked||PrepareFrame(rect,busy||now<next))){
   try{
    int top=Recognizer.ChoiceTop(rect.Height);
    var strip=allowCapture.Checked?isolatedFrame:TargetWindow.Frame(rect,strips,top);
    try{
     if(strip==null||windowVersion!=TargetWindow.Revision){if(sampling)watchVisit.Review.Invalidate();return;}
     using(var views=GameFit.Standard(rect.Size)?null:new GameViews(strip,rect.Height,true)){
     var options=views==null?strip:views.Main;
     int height=views==null?rect.Height:views.Center.Height;
     // Achievement confirmation still requires the actual Continue caption.
     var action=views==null?strip:views.Exit;
     if(action!=options&&!Recognizer.ContinueSurface(action,height))action=options;
     bool confirmed=Recognizer.ContinueButton(action,height)&&!Recognizer.Cards(options,height);
     if(confirmed&&TargetWindow.Active()==rect&&TargetWindow.Revision==windowVersion){
      watchVisit.SeeContinue();next=DateTime.MinValue;ShowTasks(rect);
     }else if(sampling){
      int count;int mark=Recognizer.ChoiceMark(options,height,out count);
      if(TargetWindow.Active()==rect&&TargetWindow.Revision==windowVersion)watchVisit.SampleChoice(mark,count,now);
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
  int refresh=sampling&&!rect.IsEmpty?65:navOn.Checked&&!rect.IsEmpty?80:HasAcquisition?90:toastBurst&&!rect.IsEmpty?80:overlay.Visible?80:watchVisit!=null&&watchVisit.Scan.Unsure&&!watchVisit.Ask&&!rect.IsEmpty?100:250;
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
 void OnTeamFormation(){
  priorityPanel.Dismiss();overlay.Hide();
  ClearRewards();roomPanel.Forget();panel.Hide();
  bool restore=sortieMode.SelectedIndex==Sortie.Manual&&sortieCount.SelectedIndex!=manualPreset;
  if(!trip.ResetAnchors()&&!restore)return;
  if(restore)SetRemaining(manualPreset);
  Priorities();
  status.Text=Assets.T("Guide481");
  try{SaveCommon();}catch(Exception ex){status.Text=Assets.T("Guide483")+ex.Message;}
 }
 async void LiveFrame(Rectangle rect){
  long windowVersion=lastWindowVersion;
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
   if(frame==null||TargetWindow.Revision!=windowVersion){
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
     if(!TargetWindow.SetFit(rect,content)||TargetWindow.Revision!=windowVersion){next=DateTime.MinValue;return;}
     var cropped=GameFit.Crop(frame,content);frame.Dispose();frame=cropped;
     content.Offset(rect.Location);rect=content;native=false;
     lastGame=rect;corner.Place(rect,live,navOn.Checked,tasksOn.Checked);
     recognition.Target(rect);
    }
   }
   var recognitionSize=native?GameFit.Center(rect.Size).Size:rect.Size;
   bool teamFormation=false;
   Route scanned=null;bool cards=false;int mark=-1,slots=0;
   bool watchRewards=track&&(rewards.Checked||related.Checked)&&rules.Any(r=>RewardHint.CanShow(r,rewards.Checked,related.Checked));
   if(track&&!watchRewards&&related.Checked&&!rewards.Checked)
    watchRewards=Bundle.Read(rules).Any(b=>b.Parent[0]=="0"&&b.Members.Any(a=>a!=null&&RewardHint.CanShow(a,true,false)));
   bool localTasks=track&&rules.Any(Goal.Local);
   bool collect=localTasks&&collectChoices.Checked&&choiceLog.Error=="";
   var reading=hold.Checked?inbox.Current:panel.Visit;
   bool button=false;
   int revision=recognition.Revision;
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
   bool events=localTasks&&(panel.ShowText||panel.ShowDone||panel.Prompt);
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
   // The probe and the accurate reader share this capture. Only the UI thread
   // touches the overlay. A late notification cannot reopen a completed frame.
   bool accepting=true;
   bool? previousView=recognition.View,candidate=null;
   Action<bool> onMap=null;
   if(navigate)onMap=mini=>{
    if(candidate==mini)return;
    candidate=mini;
    if(previousView==mini)return;
    try{
     BeginInvoke((Action)delegate{
      if(!accepting||IsDisposed||!live||!navOn.Checked||epoch!=id||
         recognition.Revision!=revision||TargetWindow.Active()!=rect||TargetWindow.Revision!=windowVersion)return;
      recognition.Enter(revision,mini);
      RefreshIndicator();
     });
    }catch(InvalidOperationException){ /* Window closed during capture. */ }
   };
   var text=await Task.Run(()=>{
    using(var views=native?new GameViews(frame,frame.Height):null){
    var image=native?views.Main:frame;
    try{teamFormation=Recognizer.IsTeamFormation(frame);}catch(Exception){teamFormation=false;}
    if(teamFormation)return new List<Line>();
    // A map can end an encounter even when route tracking is off.
    if(navigate||events&&reading!=null&&!reading.Closed&&reading.Name!="")
     scanned=native?views.Scan(tiles,navigate,onMap):MapReader.Scan(image,tiles,navigate,onMap);
    if(watchToast){
     try{title=Recognizer.Toast(image);}catch(Exception){title="";}
    }
    if(scanned==null&&grace)return new List<Line>();
    bool checkedCards=pinned||watch||watchRewards||collect&&events;
    if(checkedCards)cards=Recognizer.Cards(image);
    if(cards&&(watchRewards||collect||scanned!=null&&watchContinue))
     mark=Recognizer.ChoiceMark(image,image.Height,out slots);
    if(collect&&watchContinue&&scanned==null&&slots==0&&(cards||rolling!=null)){
     try{
      rollPanel=Recognizer.DicePanel(image);
      // The dismissal line below a settled roll also looks like a card edge.
      // Keep filtering it even after a result has been accepted.
      if(rollPanel)cards=false;
      if(rolling!=null&&(rollPanel||recentRoll&&!cards))rollResult=Recognizer.DiceResult(image);
     }catch(Exception){rollResult=0;} // OCR unavailable: leave manual buttons usable.
    }
    if(cards&&scanned!=null&&watchContinue&&slots>=2)scanned=null;
    if(!cards&&scanned==null&&(pinned||watchContinue)){
     button=Recognizer.ContinueButton(image,image.Height)||native&&views.Exit!=image&&Recognizer.ContinueButton(views.Exit,image.Height);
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
   accepting=false;
   if(!live||epoch!=id||IsDisposed||rect!=TargetWindow.Active()||TargetWindow.Revision!=windowVersion)return;
   if(revision!=recognition.Revision){
    if(pendingSave!=null&&pendingSave.Epoch==id)deferSave=true;
    next=DateTime.MinValue;return;
   }
   if(scanned==null||!navigate)trip.CancelStartCheck();
   if(teamFormation){
    recognition.Clear();
    OnTeamFormation();
    next=DateTime.UtcNow.AddMilliseconds(250);processed=true;return;
   }
   if(!cards||scanned!=null||grace||!(watchRewards||collect)||title!=""||keys==null)ClearRewards();
   else{choiceTitles=names;choiceKeys=keys;choiceStamp=stamp;nextChoiceRead=due;}
   if(scanned!=null)nextRoomScan=DateTime.MinValue;
   else if(detect&&!grace&&title=="")nextRoomScan=captured.AddMilliseconds(850);
   UpdateRoom(stillHere,!events||scanned!=null||grace||pinned&&!stillHere,text,recognitionSize);
   string region=visibleRoom,scope=visibleScope;
   if(scanned==null){
    if(!navigate||cards||button||region!=""||rollPanel||rollResult!=0)recognition.Clear();
    else if(candidate.HasValue)recognition.Enter(revision,candidate.Value);
    else if(!grace||recognition.Searching)recognition.Clear();
   }
   if(CheckToast(title,captured))ShowTasks(rect);
   if(scanned!=null){
    if(!navigate){
     recognition.Clear();
     Observe("",false,true);ShowTasks(rect);processed=true;
     next=DateTime.UtcNow.AddMilliseconds(300);return;
    }
    if(recognition.View!=scanned.Mini){
     recognition.Enter(revision,scanned.Mini);
     RefreshIndicator();
    }
    int beforeFloor=trip.FloorAnchors,beforeTotal=trip.TotalAnchors;
    var guidance=trip.Push(scanned,route.Weight,showSecond.Checked,route.Goals);
    if(beforeFloor!=trip.FloorAnchors||beforeTotal!=trip.TotalAnchors){
     if(Sortie.On(route.Goals)&&Sortie.Mode(route.Goals)==Sortie.Manual&&scanned.Goals!=route.Goals){
      route.Goals=scanned.Goals;SetRemaining(Sortie.Target(route.Goals));
     }
     try{SaveCommon();}catch(Exception ex){guidance.Hint+=Assets.T("Guide484")+ex.Message;}
    }
    status.Text=guidance.Hint;
    lastMap=DateTime.UtcNow;
    next=lastMap.AddMilliseconds(65);
    bool transient=guidance.Best.Count==0&&!scanned.Fresh&&overlay.Visible&&
     overlay.PathMap!=null&&overlay.PathMap.Mini==scanned.Mini&&
     (lastMap-lastLine).TotalMilliseconds<300&&
     (guidance.Hint.Contains(Assets.T("Guide485"))||guidance.Hint.Contains(Assets.T("Guide486"))||guidance.Hint.Contains(Assets.T("Guide487")));
    if(guidance.Best.Count>0)lastLine=lastMap;
    // Don't show a disconnected warning or stale route while confirming a new map.
    if(guidance.RecheckingMap)overlay.Hide();
    else if(!transient)overlay.Place(rect,guidance);
    recognition.Presented(revision,guidance,!transient&&overlay.Visible&&overlay.Bounds==rect);
    if(scanned.Mini||guidance.RecheckingMap)priorityPanel.Dismiss();else priorityPanel.Place(rect,CurrentRanks());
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
   status.Text=panel.Visit.Name==""?Assets.T("Guide488"):panel.Visit.Name+(panel.Asking?Assets.T("Guide489"):Assets.T("Guide490")+panel.Items.Count+Assets.T("Core201"));
   var waitingVisit=hold.Checked?inbox.Current:panel.Visit;
   bool needVote=cards&&collect&&waitingVisit!=null&&!waitingVisit.Closed&&waitingVisit.Scan.Unsure;
   bool slow=needVote&&waitingVisit.Scan.Failures>=3;
   bool pollRoll=rolling!=null&&rolling.RecentPanel(captured)&&!reading.Closed;
   if(needVote&&!slow&&timer.Interval>90)timer.Interval=90;
   next=DateTime.UtcNow.AddMilliseconds(pollRoll?80:title!=""?100:slow?500:needVote?75:panel.Visit.Seen&&!panel.Visit.Ask&&!panel.Visit.Closed?310:watchToast?400:panel.Visit.Name==""?850:600);

  }catch(Exception ex){if(!IsDisposed&&live&&epoch==id){StopLive();status.Text=Assets.T("Guide491")+ex.GetBaseException().Message;}}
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
     if(live&&epoch==id&&rect==TargetWindow.Active()&&TargetWindow.Revision==windowVersion)ShowTasks(rect);
    }
    if(processed&&live&&epoch==id&&toastSamples.Values.Any(t=>(DateTime.UtcNow-t.Last).TotalMilliseconds<1100)){
     var poll=DateTime.UtcNow.AddMilliseconds(70);
     if(next>poll)next=poll;
    }
    RefreshIndicator();
    if(live&&epoch==id&&navOn.Checked&&!lastGame.IsEmpty){
     var poll=DateTime.UtcNow.AddMilliseconds(recognition.Searching?80:160);
     if(next>poll)next=poll;
    }
   }finally{busy=false;}
  }
 }
 [STAThread]static int Main(string[] args){
  launchId=TakeLaunchId(ref args);
  TargetWindow.SetProcessDpiAwarenessContext(new IntPtr(-4));
  Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
  if(args.Length>0&&args[0]=="--apply-update")return Updater.RunHelper(args);
  bool recovered=args.Length==1&&args[0]=="--recovered";
  string resume="",destination="";bool waitForParent=false;
  bool elevated=CornerSwitches.IsAdmin;
  bool autoStart=args.Length==1&&args[0]==AdminStart;
  if(autoStart&&!elevated)return 1;
  if(args.Length>0&&(args[0]==AdminRestart||args[0]==NormalRestart)&&
     !AcceptRestart(args,elevated,out resume,out destination))return 1;
  waitForParent=autoStart||resume!="";
  try{using(var m=new System.Threading.Mutex(false,@"Local\CZNGuideDesktop")){
    bool acquired;
    try{acquired=m.WaitOne(waitForParent||recovered||args.Length>0&&args[0]=="--updated"?15000:0);}
    catch(System.Threading.AbandonedMutexException){acquired=true;}
    if(!acquired){MessageBox.Show(Edition.Name+"가 이미 실행 중입니다.",Edition.Name);return 0;}
    try{
     try{
      if(Updater.CheckStartup(recovered,Ask,args)){
       Process.Start(new ProcessStartInfo(Application.ExecutablePath,"--recovered"){WorkingDirectory=Updater.Root,UseShellExecute=false});
       return 0;
      }
      Assets.Validate();
     }catch(OperationCanceledException){return 0;}
     catch(Exception e){MessageBox.Show(e.Message+"\n\n복구를 완료하지 못했습니다. 사용자 기록은 초기화하지 않습니다. 설치 파일은 동일 버전 설치 ZIP에서, 사용자 기록은 백업에서 복원해 주세요.",Edition.Name,MessageBoxButtons.OK,MessageBoxIcon.Warning);return 1;}
     try{Updater.CleanAfterRestart(args);}catch(Exception ex){Error(ex);}
     if(!waitForParent&&StartAsAdmin(AdminPreference,elevated,LaunchHud,Ask))return 0;
     using(var signals=HudSignals.Open())
     using(var form=new Guide()){
      if(resume!=""&&destination!="tools")RememberAdmin(AdminPreference,elevated);
      form.RestoreLive(resume);
      form.RunApp(destination,signals);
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
  if(name.Length==0||name.IndexOfAny(new[]{'|','\r','\n','\t'})>=0||Bundle.Locked(name))throw new InvalidDataException(Assets.T("Guide493"));
  if(dirty||grid.IsCurrentCellDirty)throw new InvalidDataException(Assets.T("Guide494"));
  int index=season.Data.IndexOf(row);
  if(index<0)throw new InvalidDataException(Assets.T("Guide495"));
  if(name==row[3])return;
  if(season.Data.Any(a=>a!=row&&SearchText(a[3])==SearchText(name)))throw new InvalidDataException(Assets.T("Guide496"));
  var fresh=season.Data.Select(a=>a.ToArray()).ToList();
  fresh[index][3]=name;
  foreach(var bundle in Bundle.Read(season.Data)){
   bool changed=false;
   for(int i=0;i<bundle.Slots.Length;i++)if(bundle.Members[i]==row){bundle.Slots[i]=name;changed=true;}
   if(changed)fresh[season.Data.IndexOf(bundle.Parent)][7]=String.Join(" | ",bundle.Slots);
  }
  var seen=new HashSet<string>();
  foreach(var a in fresh)TaskBook.Validate(a,seen,Assets.T("Guide497"));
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
   e.Warning=row[0]=="1";e.Chosen=!e.Warning;e.Detail=e.Warning?Assets.T("Guide464"):row[6];
  }
  alerts.NeedsRefresh=true;ReloadLists();status.Text=Assets.T("Guide498")+name+"  ·  "+SyncState();
 }
 void SearchTasks(){
  if(!grid.EndEdit()||dirty||grid.IsCurrentCellDirty)throw new InvalidOperationException(Assets.T("Guide499"));
  using(var form=new Form{Text=active+Assets.T("Guide500"),StartPosition=FormStartPosition.CenterParent,
   ShowInTaskbar=false,MinimizeBox=false,Font=uiFont,Padding=new Padding(Px(14)),BackColor=Light}){
   var area=Screen.FromControl(this).WorkingArea;
   form.Size=new Size(Math.Min(Px(900),area.Width-20),Math.Min(Px(580),area.Height-20));
   var query=new TextBox{Width=Px(395)};
   var count=L("",Px(120));
   var list=new ListBox{Dock=DockStyle.Fill,HorizontalScrollbar=true,IntegralHeight=false};
   var name=new TextBox{Width=Px(395)};
   var info=L("",Px(820));info.Height=Px(58);
   var note=L(Assets.T("Guide501"),Px(820));
   var found=new List<string[]>();
   Action select=()=>{
    int i=list.SelectedIndex;
    var a=i<0?null:found[i];name.Enabled=a!=null;name.Text=a==null?"":a[3];
    info.Text=a==null?Assets.T("Guide502"):a[3]+"  ·  "+a[4];
   };
   Action reload=()=>{
    found=Matches(query.Text).ToList();
    list.BeginUpdate();list.Items.Clear();
    foreach(var a in found)list.Items.Add((a[0]=="1"?Assets.T("Guide503"):Assets.T("Guide504"))+a[3]+"     ·     "+String.Join(" / ",new[]{a[6],a[1],a[2]}.Where(s=>s!="")));
    list.EndUpdate();count.Text=found.Count+Assets.T("Core201");
    if(found.Count>0)list.SelectedIndex=0;select();
   };
   query.TextChanged+=delegate{reload();};list.SelectedIndexChanged+=delegate{select();};
   var save=B(Assets.T("Guide505"),()=>{
    int i=list.SelectedIndex;if(i<0)return;
    string updated=name.Text.Trim();var row=found[i];
    if(updated==row[3]){note.Text=Assets.T("Guide506");return;}
    RenameTask(row,updated);query.Text=updated;reload();note.Text=status.Text;
   },true);
   list.DoubleClick+=delegate{name.Focus();name.SelectAll();};
   name.KeyDown+=(sender,e)=>{if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;save.PerformClick();}};
   form.Controls.Add(Rows(1,Bar(L(Assets.T("Guide507"),Px(160)),query,count),list,info,
    Bar(L(Assets.T("Guide508"),Px(105)),name,save,B(Assets.T("Choices169"),form.Close)),note));
   reload();form.Shown+=delegate{query.Focus();};form.ShowDialog(this);
  }
 }
}


partial class Guide {
 sealed partial class StyledButton:Button {
  internal bool Primary,TopBar;
  static readonly Dictionary<string,string> icons=new Dictionary<string,string>{
   {Assets.T("Guide418"),"\uE838"},{Assets.T("Guide419"),"\uE71B"},{Assets.T("Guide420"),"\uE909"},{Assets.T("Guide421"),"\uE7A7"},{Assets.T("Guide422"),"\uE72C"},
   {Assets.T("Guide330"),"\uE838"},{Assets.T("Guide331"),"\uEB9F"},{Assets.T("Guide332"),"\uE895"},{Assets.T("Guide333"),"\uE70F"},
   {Assets.T("Guide368"),"\uE74E"},{Assets.T("Guide369"),"\uE7A7"},{Assets.T("Guide370"),"\uE710"},{Assets.T("Guide371"),"\uE74D"},{Assets.T("Guide372"),ReviewGlyph},
   {Assets.T("Guide375"),"\uE70F"},{Assets.T("Guide326"),"\uE72C"}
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
   else if(ctl is TrackingButton)ctl.Font=Palette.B09.I("bold")==1?bold:uiFont;
   else if(ctl is Panel||ctl is TabControl){
    if(ctl is TabPage)ctl.BackColor=Light;
    StyleControls(ctl);
   }
  }
 }
 void StyleMain(){
  var head=Palette.B05;
  BackColor=Light;
  StyleControls(this);
  title.ForeColor=head.C("text");
  summary.ForeColor=status.ForeColor=head.C("status");
  StyleSeasonGrid();
  view.BackColor=map.BackColor=Palette.B07.C("bg");
 }
 void StyleSeasonGrid(){
  bool on=grid.Enabled;
  grid.BackgroundColor=Light;grid.GridColor=on?Palette.B06.C("grid"):InactiveEdge;
  grid.ColumnHeadersDefaultCellStyle.BackColor=on?Palette.B06.C("bg"):InactiveHeading;
  grid.ColumnHeadersDefaultCellStyle.ForeColor=on?Palette.B06.C("text"):InactiveInk;
  grid.DefaultCellStyle.BackColor=Palette.B06.C("surface");
  grid.DefaultCellStyle.ForeColor=on?Palette.B06.C("ink"):InactiveInk;
  grid.DefaultCellStyle.SelectionBackColor=on?SystemColors.Highlight:InactiveHeading;
  grid.DefaultCellStyle.SelectionForeColor=on?SystemColors.HighlightText:InactiveInk;
  UpdateTaskRowBackground();
  grid.Invalidate();
 }
}

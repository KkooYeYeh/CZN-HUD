using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

partial class Guide {
 readonly NumericUpDown doneTime=Seconds(0,0),delay=Seconds(1,5);
 static NumericUpDown Seconds(int min,int n){return new NumericUpDown{Minimum=min,Maximum=86400,Value=n,Width=96,TextAlign=HorizontalAlignment.Right,Margin=new Padding(4,7,4,2)};}
 readonly CheckBox autoSave=new HeaderSwitch{Text="도전과제 결과 자동 저장",AutoSize=true,ForeColor=Color.White,BackColor=Navy,Margin=new Padding(4,8,4,2)};
 readonly ComboBox quickSeason=Combo(new string[0],220,-1);

 static bool Matches(DataGridViewCell c,string term){
  if(term.Length==0)return false;
  if(c.ColumnIndex==0)return (Object.Equals(c.Value,true)?"완료":"미완료")==term;
  return Convert.ToString(c.Value).IndexOf(term,StringComparison.OrdinalIgnoreCase)>=0;
 }
 void Highlight(object sender,DataGridViewCellFormattingEventArgs e){
  if(e.RowIndex<0||e.ColumnIndex<0||taskQuery.TextLength==0||grid.Rows[e.RowIndex].IsNewRow||
     !Matches(grid.Rows[e.RowIndex].Cells[e.ColumnIndex],taskQuery.Text.Trim()))return;
  e.CellStyle.BackColor=Color.FromArgb(255,243,194);e.CellStyle.SelectionBackColor=Color.FromArgb(255,227,146);
  e.CellStyle.ForeColor=e.CellStyle.SelectionForeColor=Navy;
 }
 readonly System.Collections.Generic.Dictionary<string,string> captions=new System.Collections.Generic.Dictionary<string,string>();
 string SeasonLabel(string name){string value;return captions.TryGetValue(name,out value)?value:name;}
 void RefreshSeasonList(){
  var names=Seasons();
  captions.Clear();
  foreach(string name in names){
   try{
    var dir=SeasonDir(name);
    string caption=(SeasonArchive.Read(Path.Combine(dir,"Chaos.txt"))??"").Trim();
    if(caption.Length==0)caption=String.Join(", ",(name==active?season:new SeasonBook(dir)).Data.Select(a=>a[1].Trim()).Where(a=>a.Length>0).Distinct());
    captions[name]=(name+" "+caption).Trim();
   }catch(Exception ex){if(name==active)throw;System.Diagnostics.Trace.WriteLine(ex.Message);captions[name]=name;}
  }
  quickSeason.BeginUpdate();
  try{
   quickSeason.Items.Clear();
   quickSeason.Items.AddRange(names);
   quickSeason.SelectedItem=active;
  }finally{quickSeason.EndUpdate();}
  if(uiFont!=null)ScaleHeader();
 }
 Control Header(){
  var head=new HeaderPanel(this);
  var check=UpdateControls();check.Name="checkUpdate";
  foreach(StyledButton b in new[]{liveButton,resetMap,check}){
   b.TopBar=true;b.AutoSize=false;b.FlatAppearance.MouseOverBackColor=b==check?Teal:Color.FromArgb(210,235,231);
   if(b==liveButton)b.FlatAppearance.MouseOverBackColor=Color.FromArgb(0,130,122);
  }
  head.Controls.AddRange(new Control[]{title,versionText,liveButton,check,autoUpdates,skipLiveWarning,startInTray,allowCapture,adminOn,fontSize});
  if(Edition.Maps)head.Controls.Add(resetMap);
  if(Edition.Tasks)head.Controls.AddRange(new Control[]{autoSave,delay});
  title.Cursor=Cursors.Hand;title.AccessibleDescription="정식 버전과 개발 버전 전환";
  updateVersionLabel=()=>versionText.Text=showBuild?"Dev "+Edition.Build:Updater.PublicLabel();
  title.Click+=delegate{ToggleVersion();};updateVersionLabel();
  delay.ValueChanged+=delegate{head.PerformLayout();};
  delay.Enabled=false;
  autoSave.CheckedChanged+=delegate{delay.Enabled=autoSave.Checked;SaveDelay();};
  delay.ValueChanged+=delegate{SaveDelay();};
  doneTime.AccessibleName="완료 구역 표시 시간(초)";delay.AccessibleName="자동 저장 대기 시간(초)";
  grid.CellFormatting+=Highlight;
  quickSeason.AccessibleName="시즌 선택";
  quickSeason.SelectionChangeCommitted+=delegate{
   try{string name=quickSeason.SelectedItem as string;if(name!=null&&name!=active)SwitchSeason(name);}
   catch(Exception ex){Error(ex);}finally{RefreshSeasonList();}
  };
  return head;
 }
 void SaveDelay(){
  if(changing||loadingOptions||season==null)return;
  countdownKey=null;
  try{SavePrefs();}catch(Exception ex){status.Text="자동 저장 설정 저장 실패  ·  "+ex.Message;}
 }
 string[] PreferenceLines(){
  if(season==null){
   string nav=AppSettings.Get("Navigation");
   return nav==null?new string[0]:nav.Replace("\r","").Split('\n');
  }
  return SeasonArchive.Lines(Prefs);
 }
 void WriteOptions(string value){
  var lines=value.Replace("\r","").Split('\n').ToList();
  while(lines.Count<12){
   lines.Add("");
  }
  lines.RemoveAll(x=>x.StartsWith("auto="));
  lines.Add("auto="+(autoSave.Checked?"1":"0")+","+delay.Value);
  if(!Edition.Full){
   var prior=PreferenceLines();
   // A dedicated app never overwrites the HUD switches or the other feature's state.
   int[] keep=Edition.Maps?new[]{1,4,5,7,8,12}:new[]{0,2,6,8,10,11};
   foreach(int i in keep)if(prior.Length>i)lines[i]=prior[i];
   if(prior.Length<=8||prior[8]=="")lines[8]="1,1";
   if(prior.Length>lines.Count)lines.AddRange(prior.Skip(lines.Count));
  }
  string text=String.Join("\r\n",lines);
  if(season==null)AppSettings.Set("Navigation",text);else SeasonArchive.Write(Prefs,text);
 }
 void ReadDelay(string[] lines){
  var option=lines.LastOrDefault(s=>s.StartsWith("auto="))??"auto=0,5";
  var values=option.Substring(5).Split(',');int seconds;
  bool valid=values.Length==2&&Int32.TryParse(values[1],out seconds)&&seconds>=1&&seconds<=delay.Maximum;
  delay.Value=valid?Int32.Parse(values[1]):5;autoSave.Checked=valid&&values[0]=="1";delay.Enabled=autoSave.Checked;
 }
 void ScaleHeader(){
  doneTime.Width=Px(86);
  if(title.Parent!=null)title.Parent.PerformLayout();
  quickSeason.Width=Px(205);
  quickSeason.DropDownWidth=Math.Min(Screen.FromControl(this).WorkingArea.Width,Math.Max(quickSeason.Width,quickSeason.Items.Cast<string>().Select(s=>TextRenderer.MeasureText(SeasonLabel(s),uiFont).Width+Px(45)).DefaultIfEmpty(0).Max()));
  if(quickSeason.Parent!=null){
   var button=quickSeason.Parent.Controls.OfType<Button>().FirstOrDefault();
   if(button!=null){
    quickSeason.DrawMode=DrawMode.OwnerDrawFixed;
    quickSeason.ItemHeight=Math.Min(255,Math.Max(uiFont.Height,button.GetPreferredSize(Size.Empty).Height-(quickSeason.Height-quickSeason.ItemHeight)));
    quickSeason.Margin=button.Margin;
   }
  }
 }
 sealed class Wash:Panel{
  public Wash(){Dock=DockStyle.Fill;TabStop=false;SetStyle(ControlStyles.Opaque,true);}
  protected override CreateParams CreateParams{get{var p=base.CreateParams;p.ExStyle|=32;return p;}}
  protected override void OnPaint(PaintEventArgs e){using(var b=new SolidBrush(Color.FromArgb(36,142,151,162)))e.Graphics.FillRectangle(b,ClientRectangle);}
 }
 void FeatureBody(string label,MasterSwitch toggle,Panel scroll,Control body){
  featureControls[toggle]=new[]{body};
  Page(label,scroll);
  var tab=tabs.TabPages[tabs.TabPages.Count-1];
  if(!Edition.Full)return;
  var wash=new Wash{Visible=!toggle.Checked};tab.Controls.Add(wash);wash.BringToFront();
  toggle.CheckedChanged+=delegate{wash.Visible=!toggle.Checked;tab.Invalidate(true);};
 }
 Control TabHost(){
  var host=new Panel{Dock=DockStyle.Fill,Margin=Padding.Empty};
  host.Controls.Add(tabs);
  foreach(var sw in Edition.Full?new[]{navOn,tasksOn}:new MasterSwitch[0]){
   host.Controls.Add(sw);sw.BringToFront();sw.Text=sw.Checked?"ON":"OFF";
  }
  Action align=delegate{
   foreach(var sw in Edition.Full?new[]{navOn,tasksOn}:new MasterSwitch[0]){
    sw.Visible=tabs.SelectedIndex==(sw==navOn?0:1);
    sw.Left=Math.Max(0,host.ClientSize.Width-sw.Width-Px(12));sw.Top=0;
    if(tabs.IsHandleCreated&&tabs.TabCount>0)sw.Height=Math.Max(1,tabs.GetTabRect(0).Bottom-1);
   }
  };
  host.Resize+=delegate{align();};tabs.SelectedIndexChanged+=delegate{align();};tabs.Layout+=delegate{align();};align();
  ((CleanCombo)quickSeason).Display=SeasonLabel;
  if(!Edition.Tasks)return host;
  var clock=new Timer{Interval=90};
  clock.Tick+=delegate{TickSave();};
  Disposed+=delegate{clock.Dispose();};
  clock.Start();return host;
 }
 Visit counting;
 string countdownKey;
 readonly System.Diagnostics.Stopwatch elapsed=new System.Diagnostics.Stopwatch();
 bool AutomaticResult(){
  var v=panel.Visit;var d=v.Review;
  if(!panel.Asking||v.OpenedManually||v.Touched.Count!=0||d.Manual||d.DiceManual||d.Dice==3||panel.NeedsChoiceCheck||panel.Notice!=""||choiceLog.Error!="")return false;
  if(panel.HasPick)return (d.Ready||d.DiceAutomatic||v.Suggested.Count>0)&&!panel.Targets.Any(n=>panel.Log.Labels(v.Scene,n).Contains("충돌 확인"));
  return !panel.WithMenu&&panel.Selected.Count>0&&panel.Selected.All(v.Suggested.Contains);
 }
 void TickSave(){
  bool ok=autoSave.Checked&&tasksOn.Checked&&live&&Enabled&&panel.Visible&&pendingSave==null&&!dirty&&!grid.IsCurrentCellDirty&&
   !grid.IsCurrentCellInEditMode&&AutomaticResult()&&TargetWindow.Active()==panel.Game;
  if(!ok){
   counting=null;countdownKey=null;elapsed.Reset();
   if(panel.SecondsLeft>0){panel.SecondsLeft=0;if(panel.Visible)panel.Place(panel.Game);}
   return;
  }
  var v=panel.Visit;var d=v.Review;
  string key=epoch+"|"+v.Name+"|"+d.Index+"|"+d.PickRevision+"|"+d.Dice+"|"+String.Join("\n",panel.Selected.OrderBy(s=>s));
  if(v!=counting||key!=countdownKey){counting=v;countdownKey=key;elapsed.Restart();}
  double total=(double)delay.Value,remaining=total-elapsed.Elapsed.TotalSeconds;
  if(remaining<=0){
   panel.SecondsLeft=0;countdownKey=null;Answer(panel.Selected.ToArray());return;
  }
  panel.SecondsLeft=(int)Math.Ceiling(remaining);panel.SaveFraction=(float)(remaining/total);panel.Place(panel.Game);
 }
}


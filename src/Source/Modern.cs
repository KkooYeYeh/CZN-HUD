using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

partial class Guide {
 readonly NumericUpDown doneTime=Seconds(0,0),delay=Seconds(1,5);
 static NumericUpDown Seconds(int min,int n){return new NumericUpDown{Minimum=min,Maximum=86400,Value=n,Width=96,TextAlign=HorizontalAlignment.Right,Margin=new Padding(4,7,4,2)};}
 readonly CheckBox autoSave=new HeaderSwitch{AccessibleName=Assets.T("Modern521"),AutoSize=true,ForeColor=Color.White,BackColor=Navy,Margin=new Padding(4,8,4,2)};
 readonly ComboBox quickSeason=Combo(new string[0],220,-1);

 static bool Matches(DataGridViewCell c,string term){
  if(term.Length==0)return false;
  if(c.ColumnIndex==0)return (Object.Equals(c.Value,true)?Assets.T("Choices092"):Assets.T("Modern522"))==term;
  return Convert.ToString(c.Value).IndexOf(term,StringComparison.OrdinalIgnoreCase)>=0;
 }
 void Highlight(object sender,DataGridViewCellFormattingEventArgs e){
  if(!grid.Enabled||e.RowIndex<0||e.ColumnIndex<0||taskQuery.TextLength==0||grid.Rows[e.RowIndex].IsNewRow||
     !Matches(grid.Rows[e.RowIndex].Cells[e.ColumnIndex],taskQuery.Text.Trim()))return;
  e.CellStyle.BackColor=Palette.B15.C("bg");e.CellStyle.SelectionBackColor=Palette.B15.C("selected");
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
    string caption=File.Exists(dir)?(SeasonArchive.Read(Path.Combine(dir,"Chaos.txt"))??"").Trim():"";
    if(caption.Length==0)caption=String.Join(", ",DisplayRows(name).Select(a=>a[1].Trim()).Where(a=>a.Length>0).Distinct());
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
  UpdateControls();
  var refresh=(StyledButton)resetMap;
  refresh.TopBar=true;refresh.AutoSize=false;
  head.Controls.AddRange(new Control[]{title,versionText,buildText,liveButton});
  head.Controls.AddRange(new Control[]{navOn,tasksOn});
  head.Controls.Add(resetMap);
  head.Controls.AddRange(new Control[]{autoUpdates,skipLiveWarning,autoSave,saveTime,adminOn,closeToTray,startInTray});
  InstallLegacy(head);
  updateVersionLabel=()=>{
   versionText.Text=Updater.PublicLabel();
   head.PerformLayout();
  };
  updateVersionLabel();
  saveTime.Click+=delegate{EditDelay();};
  autoSave.CheckedChanged+=delegate{SaveDelay();};
  Action showTime=()=>{saveTime.Text=Assets.T("Modern521")+" "+delay.Value+Assets.T("Header510");head.PerformLayout();};
  delay.ValueChanged+=delegate{showTime();SaveDelay();};
  showTime();
  doneTime.AccessibleName=Assets.T("Modern523");delay.AccessibleName=Assets.T("Modern524");
  grid.CellFormatting+=Highlight;
  quickSeason.AccessibleName=Assets.T("Modern525");
  quickSeason.SelectionChangeCommitted+=delegate{
   try{string name=quickSeason.SelectedItem as string;if(name!=null&&name!=active)SwitchSeason(name);}
   catch(Exception ex){Error(ex);}finally{RefreshSeasonList();}
  };
  return head;
 }
 void SaveDelay(){
  if(changing||loadingOptions||season==null)return;
  countdownKey=null;
  try{SaveHeaderOptions();}catch(Exception ex){status.Text=Assets.T("Modern526")+ex.Message;}
 }
 void ScaleHeader(){
  doneTime.Width=delay.Width=Math.Max(Px(86),TextRenderer.MeasureText("86400",uiFont).Width+SystemInformation.VerticalScrollBarWidth+Px(8));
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
 sealed class FeatureTab:TabPage{
  internal readonly TrackingButton Toggle;
  readonly Control content;
  internal FeatureTab(string title,TrackingButton toggle,Control body):base(title){
   Padding=new Padding(12,12,12,8);BackColor=Light;
   Toggle=toggle;content=body;Controls.Add(body);
  }
  internal void Sync(){
   content.Enabled=Toggle.Checked;
   Invalidate(true);
  }
 }
 Control TabHost(){
  var host=new Panel{Dock=DockStyle.Fill,Margin=Padding.Empty};
  host.Controls.Add(tabs);
  ((CleanCombo)quickSeason).Display=SeasonLabel;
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
  if(panel.HasPick)return (d.Ready||d.DiceAutomatic||v.Suggested.Count>0)&&!panel.Targets.Any(n=>panel.Log.Labels(v.Scene,n).Contains(Assets.T("Choices047")));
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


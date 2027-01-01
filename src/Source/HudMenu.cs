using System;
using System.Drawing;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows.Forms;

partial class Guide {
 readonly MenuStrip mainMenu=new MenuStrip{Dock=DockStyle.Fill,AutoSize=true,BackColor=Palette.B11.C("bg"),ForeColor=Palette.B11.C("text"),Margin=Padding.Empty,GripStyle=ToolStripGripStyle.Hidden};
 readonly ToolStripMenuItem dataMenu=new ToolStripMenuItem(Assets.T("HudData"));
 readonly ToolStripMenuItem scaleMenu=new ToolStripMenuItem(Assets.T("HudScale"));
 readonly HeaderSwitch closeToTray=new HeaderSwitch{Name="closeToTray",Text=Assets.T("HudClose")};
 NotifyIcon trayIcon;
 static readonly int[] scales={0,75,100,125,150,200};
 int scaleChoice;
 static float Capacity(Rectangle work,int frameW,int frameH){
  return Math.Min((work.Width-frameW)/(float)HudWidth,(work.Height-frameH)/665f);
 }
 static float EffectiveScale(int selected,float system,float available){
  if(selected>0){
   int fit=scales.Last(s=>s==0||s<=selected&&s/100f<=available);
   if(fit>0)return fit/100f;
  }
  return Math.Max(.75f,Math.Min(system,available));
 }
 void ApplyScale(int percent){
  if(!scales.Contains(percent))return;
  var work=Screen.FromHandle(Handle).WorkingArea;
  if(percent/100f>Capacity(work,Width-ClientSize.Width,Height-ClientSize.Height)&&percent!=0)return;
  AppSettings.Set("UiScale",percent);
  scaleChoice=percent;
  FitMonitor((int)GetDpiForWindow(Handle),work,Rectangle.Empty);
  RefreshScaleMenu();
 }
 void RefreshScaleMenu(){
  var work=Screen.FromControl(this).WorkingArea;
  float room=Capacity(work,Width-ClientSize.Width,Height-ClientSize.Height);
  foreach(ToolStripMenuItem item in scaleMenu.DropDownItems){
   int value=(int)item.Tag;
   item.Checked=value==scaleChoice;
   item.Text=value==0?Assets.T("HudDefault"):value+"%";
   if(item.Checked&&value>0&&value/100f>room)item.Text+=" ("+Math.Round(uiScale*100)+"%)";
   item.Enabled=value==0||value/100f<=room;
  }
 }
 static ToolStripMenuItem Command(string key,Action run){
  var item=new ToolStripMenuItem(Assets.T(key)){Name=key};
  item.Click+=delegate{try{run();}catch(Exception ex){Error(ex);}};
  return item;
 }
 static void OpenBackupFolder(){
  string path=Updater.Local(Updater.Root,"DB/Backup");
  Directory.CreateDirectory(path);
  Process.Start(new ProcessStartInfo(path){UseShellExecute=true});
 }
 const string ProjectUrl="https://github.com/"+Updater.Repo;
 const string GuideUrl="https://kkooyeyeh.github.io/CZN-HUD/";
 static void OpenPage(string url){
  using(Process.Start(new ProcessStartInfo(url){UseShellExecute=true})){}
 }
 void SetupMenu(){
  MainMenuStrip=mainMenu;
  var file=new ToolStripMenuItem(Assets.T("HudFile"));
  file.DropDownItems.Add(Command("HudMinimize",HideToTray));
  file.DropDownItems.Add(new ToolStripSeparator());
  file.DropDownItems.Add(Command("Guide453",ConfirmExit));
  dataMenu.DropDownItems.Add(Command("Guide376",OpenRecordFolder));
  dataMenu.DropDownItems.Add(Command("HudBackups",OpenBackupFolder));
  var settings=new ToolStripMenuItem(Assets.T("Header509"));
  settings.DropDownItems.Add(allowCapture);
  settings.DropDownItems.Add(scaleMenu);
  object saved;
  if(AppSettings.Snapshot().TryGetValue("UiScale",out saved)&&saved is int&&scales.Contains((int)saved))scaleChoice=(int)saved;
  foreach(int step in scales){
   int value=step;
   var option=new ToolStripMenuItem(value==0?Assets.T("HudDefault"):value+"%"){Tag=value,Checked=scaleChoice==value};
   option.Click+=delegate{try{ApplyScale(value);}catch(Exception ex){Error(ex);}};
   scaleMenu.DropDownItems.Add(option);
  }
  scaleMenu.DropDownOpening+=delegate{RefreshScaleMenu();};
  var help=new ToolStripMenuItem(Assets.T("Header511"));
  help.DropDownItems.Add(Command("HudGuide",()=>OpenPage(GuideUrl)));
  help.DropDownItems.Add(Command("Header512",()=>CheckUpdates(true)));
  help.DropDownItems.Add(Command("HudHistory",()=>OpenPage(ProjectUrl+"/releases")));
  help.DropDownItems.Add(new ToolStripSeparator());
  help.DropDownItems.Add(Command("HudAbout",()=>{using(var f=AboutWindow())f.ShowDialog(this);}));
  mainMenu.Items.AddRange(new ToolStripItem[]{file,dataMenu,settings,help});
 }
 Form AboutWindow(){
  var f=Popup(Assets.T("HudAbout"),400,238);
  f.Icon=Icon;f.MaximizeBox=false;f.FormBorderStyle=FormBorderStyle.FixedDialog;
  var name=L(Edition.Name);name.Font=heading;name.Dock=DockStyle.Fill;
  var credit=L(Assets.T("HudCredit"));credit.Dock=DockStyle.Fill;credit.ForeColor=Palette.B11.C("accent");
  var versions=L((versionText.Text.Length==0?"":Assets.T("HudRelease")+"   "+versionText.Text+Environment.NewLine)+Assets.T("HudBuild")+"   "+buildText.Text);
  versions.Dock=DockStyle.Fill;
  var ok=B(Assets.T("HudOK"),f.Close,true);
  var buttons=Bar(ok,B("GitHub",()=>OpenPage(ProjectUrl)));
  buttons.FlowDirection=FlowDirection.RightToLeft;
  var content=Rows(2,name,credit,versions,buttons);
  content.RowStyles[0]=new RowStyle(SizeType.Absolute,Px(43));
  content.RowStyles[1]=new RowStyle(SizeType.Absolute,Px(30));
  f.Controls.Add(content);f.AcceptButton=f.CancelButton=ok;StyleControls(f);
  return f;
 }
 void EditDelay(){
  if(!tasksOn.Checked)return;
  tabs.SelectedIndex=1;
  BeginInvoke((Action)delegate{
   if(!IsDisposed&&tasksOn.Checked&&tabs.SelectedIndex==1&&delay.CanFocus){
    delay.Focus();delay.Select(0,delay.Text.Length);
   }
  });
 }
 void HideToTray(){
  if(trayIcon==null)return;
  trayIcon.Visible=true;Hide();
 }
 void SetupTrayPrefs(){
  try{
   var settings=AppSettings.Snapshot();
   bool start=OptionFlag(settings,TrayPreference);
   closeToTray.Checked=OptionFlag(settings,"CloseToTray",start);
   startInTray.Checked=closeToTray.Checked&&start;
  }catch(Exception ex){status.Text=Assets.T("Guide342")+ex.Message;}
  startInTray.Enabled=closeToTray.Checked;
  closeToTray.Click+=delegate{
   try{AppSettings.Set("CloseToTray",closeToTray.Checked);}
   catch(Exception ex){closeToTray.Checked=!closeToTray.Checked;status.Text=Assets.T("Guide343")+ex.Message;return;}
   startInTray.Enabled=closeToTray.Checked;
   if(!closeToTray.Checked)startInTray.Checked=false;
  };
  startInTray.Click+=delegate{
   try{AppSettings.Set(TrayPreference,startInTray.Checked);}
   catch(Exception ex){startInTray.Checked=!startInTray.Checked;status.Text=Assets.T("Guide343")+ex.Message;}
  };
 }
}

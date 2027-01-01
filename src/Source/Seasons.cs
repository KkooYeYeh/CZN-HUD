using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

sealed class TileProfile{
 public int[] BadgeRule{get;private set;}
 public bool SeasonMeals{get;private set;}
 public readonly int Badge,Meal,Diamond;
 public static readonly int[] Kinds=Assets.Game.tileKinds;
 public TileProfile():this(Assets.Game.tileDefaults[0],Assets.Game.tileDefaults[1],Assets.Game.tileDefaults[2]){}
 public TileProfile(int badge,int meal,int diamond){
  Badge=badge;Meal=meal;Diamond=diamond;
  if(!new[]{badge,meal,diamond}.All(Kinds.Contains))throw new InvalidDataException(Assets.T("Seasons598"));
 }
 public static TileProfile Open(string dir){
  var pack=Package.FromArchive(dir);
  string raw=SeasonArchive.CommonTiles;
  var a=raw.Trim().Split(',').Select(Int32.Parse).ToArray();
  return new TileProfile(a[0],a[1],a[2]){BadgeRule=pack==null?null:pack.BadgeRule,SeasonMeals=pack!=null&&pack.Meals};
 }
 public string Save(){return Badge+","+Meal+","+Diamond;}
}

partial class Guide{
 static string Library{get{return Updater.Local(Updater.Root,"DB/Archv");}}
 static string Selection{get{return AppSettings.Get("Selected");}}
 SeasonBook season;
 TileProfile tiles;
 string active;
 bool changing;
 readonly TextBox chaosNames=new TextBox{Width=390};
 readonly Label totals=L("",405);
 Button seasonButton;
 readonly ComboBox badgePick=TileCombo(),mealPick=TileCombo(),diamondPick=TileCombo();

 static ComboBox TileCombo(){return Combo(TileProfile.Kinds.Select(i=>Route.Names[i]).ToArray(),160,0);}
 internal static string SeasonDir(string name){
  if(String.IsNullOrWhiteSpace(name)||name!=name.Trim()||name.Length>36||name.StartsWith(".")||name.EndsWith(".")||
     !Regex.IsMatch(name,@"^[가-힣A-Za-z0-9_. -]+$")||Regex.IsMatch(name,@"^(CON|NUL|PRN|AUX|COM[1-9]|LPT[1-9])(\.|$)",RegexOptions.IgnoreCase))
    throw new InvalidDataException(Assets.T("Seasons599"));
  var dir=Path.Combine(Library,Storage.Folder(name)+".czn");
  if(File.Exists(dir)&&(File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException(Assets.T("Seasons600"));
  return dir;
 }
 static string[] Seasons(){
  return Directory.GetFiles(Library).Where(x=>(x.EndsWith(".czn",StringComparison.OrdinalIgnoreCase)||x.EndsWith(".cnlist",StringComparison.OrdinalIgnoreCase))&&!Path.GetFileName(x).StartsWith(".")&&(File.GetAttributes(x)&FileAttributes.ReparsePoint)==0)
   .Select(Path.GetFileNameWithoutExtension).Distinct(StringComparer.OrdinalIgnoreCase).Select(Storage.Display).OrderBy(n=>n.Length).ThenBy(n=>n).ToArray();
 }
 static string CurrentName(){
  string n=Storage.Display(Selection??"");
  if(!Seasons().Contains(n))throw new InvalidDataException(Assets.T("Seasons601"));
  return n;
 }
 static string EnsureRecord(string name){
  string file=SeasonDir(name);
  if(!File.Exists(file)){
   byte[] bytes=Package.ReadBytes(SeasonArchive.ListPath(file));
   var p=Package.Open(bytes);
   if(p.Version==null)throw new InvalidDataException(Assets.T("Seasons602"));
   SeasonBook.Create(file,p.Items,p.Code,p.Version,Package.Digest(bytes),bytes);
  }
  return file;
 }
 List<string[]> DisplayRows(string name){
  if(name==active)return season.Data;
  string dir=SeasonDir(name);
  return File.Exists(dir)?new SeasonBook(dir).Data:Package.Unused(dir).Items.Values.ToList();
 }
 static void InitializeLibrary(){
  Directory.CreateDirectory(Library);
  var names=Seasons();
  if(names.Length==0)throw new IOException(Assets.T("Seasons603"));
  if(Selection==null)AppSettings.Set("Selected",Storage.Folder(names[names.Length-1]));
  var selected=EnsureRecord(CurrentName());
  SeasonArchive.OpenCommon(selected);
 }
 void InitBooks(){
  InitializeLibrary();
  active=CurrentName();
  season=new SeasonBook(SeasonDir(active));
  Recognizer.SetProfile(Package.FromArchive(season.Dir));
  tiles=TileProfile.Open(season.Dir);
  rules=season.Data;
 }
 static string ProgressText(List<string[]> rows){
  int done=rows.Count(a=>a[0]=="1");
  return Assets.T("Seasons604")+rows.Count+Assets.T("Seasons605")+done+Assets.T("Seasons606")+(rows.Count-done)+Assets.T("Core201");
 }
 string SyncState(){return active+"  ·  "+ProgressText(season.Data);}
 void PopulateGrid(){BatchTaskRows(FillTaskGrid);}
 void FillTaskGrid(){
  grid.Rows.Clear();
  foreach(var rule in season.Data){
   object[] a=rule.Cast<object>().ToArray();a[0]=rule[0]=="1";int i=grid.Rows.Add(a);grid.Rows[i].Tag=season.Keys[i];
  }
  FilterTasks();dirty=false;
 }
 void ReloadLists(){
  ClearRewards();rules=season.Data;
  BatchTaskRows(delegate{FillTaskGrid();ReloadChaos();ApplyTextSize();});
  epoch++;
  if(hold.Checked){inbox.Refresh(rules);BindHead(true);}else panel.ClearVisit();
  if(view.Frame!=null)RefreshHits();
  UpdateSummary();
 }
 List<string[]> PrepareAnswers(string[] chosen){
  var selected=rules.Where(row=>row[1]==panel.Chaos&&row[2]==panel.Visit.Name&&chosen.Contains(row[3])).ToList();
  if(selected.Count!=chosen.Length)throw new InvalidDataException(Assets.T("Seasons607"));
  var copy=season.Data.Select(a=>(string[])a.Clone()).ToList();
  for(int i=0;i<season.Data.Count;i++)if(selected.Contains(season.Data[i]))copy[i][0]="1";
  return copy;
 }
 void UpdateSummary(){
  Text=Edition.Name+" "+Assets.T("HudCredit");
  totals.Text=ProgressText(season.Data);
  if(seasonButton!=null)seasonButton.Text="⚙ "+active;
 }

 readonly TextBox seasonName=new TextBox{Width=240,MaxLength=36};
 string DeletionTarget(string name){
  if(String.Equals(active,name,StringComparison.OrdinalIgnoreCase)||String.Equals(CurrentName(),name,StringComparison.OrdinalIgnoreCase))
   throw new InvalidOperationException(Assets.T("Seasons608"));
  if(!Seasons().Contains(name))throw new InvalidOperationException(Assets.T("Seasons609"));
  var dir=SeasonDir(name);
  if(!File.Exists(dir)){Package.Unused(dir);return dir;}
  if((File.GetAttributes(Library)&FileAttributes.ReparsePoint)!=0)throw new IOException(Assets.T("Seasons610"));
  using(File.Open(dir,FileMode.Open,FileAccess.Read,FileShare.None)){}
  return dir;
 }
 void DeleteSeason(string name,Func<string,bool> confirm){
  string dir=DeletionTarget(name);
  if(!File.Exists(dir)){
   string list=SeasonArchive.ListPath(dir),digest=Updater.Digest(list);
   if(!confirm(name+Assets.T("Seasons611")))return;
   if(File.Exists(dir)||Updater.Digest(list)!=digest)throw new IOException(Assets.T("Seasons612"));
   Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(list,Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs,Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
   RefreshSeasonList();Updater.NoteInstall();return;
  }
  var target=new SeasonBook(dir);
  bool paired=SeasonArchive.Describe(dir).format==2;
  var prompt="‘"+name+Assets.T("Seasons613")+ProgressText(target.Data)+
    Assets.T("Seasons614")+dir+(paired?"\r\n"+SeasonArchive.ListPath(dir):"");
  if(!confirm(prompt))return;
  DeletionTarget(name);target.CheckDisk();
  if(paired)SeasonArchive.Backup(dir);
  Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(dir,Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs,
    Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin,Microsoft.VisualBasic.FileIO.UICancelOption.ThrowException);
  if(File.Exists(dir))throw new IOException(Assets.T("Seasons615"));
  if(paired)Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(SeasonArchive.ListPath(dir),Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs,
    Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin,Microsoft.VisualBasic.FileIO.UICancelOption.ThrowException);
  RefreshSeasonList();
  Updater.NoteInstall();UpdateSummary();status.Text=name+Assets.T("Seasons616")+active;
 }
 void ShowSeason(){
  RefreshSeasonList();
  seasonName.Text=active;chaosNames.Text=SeasonLabel(active).Substring(active.Length).Trim();
  badgePick.SelectedIndex=Array.IndexOf(TileProfile.Kinds,tiles.Badge);
  mealPick.SelectedIndex=Array.IndexOf(TileProfile.Kinds,tiles.Meal);
  diamondPick.SelectedIndex=Array.IndexOf(TileProfile.Kinds,tiles.Diamond);
  UpdateSummary();
 }
 void SaveChaos(){
  SeasonArchive.Write(Path.Combine(season.Dir,"Chaos.txt"),chaosNames.Text.Trim());
  RefreshSeasonList();status.Text=active+Assets.T("Seasons617");
 }
 void SaveTiles(){
  var t=new TileProfile(TileProfile.Kinds[badgePick.SelectedIndex],TileProfile.Kinds[mealPick.SelectedIndex],TileProfile.Kinds[diamondPick.SelectedIndex]);
  if(t.Save()!=tiles.Save()){
   SeasonArchive.SetTiles(t.Save());tiles=TileProfile.Open(season.Dir);
   ResetTrip();request++;map.Replace(null);history.Clear();map.Pick=from=null;route.Read("");Calculate();SavePrefs();
  }
  status.Text=Assets.T("Seasons622");
 }
 bool PrepareSeason(){
  grid.EndEdit();
  if(dirty||grid.IsCurrentCellDirty)throw new InvalidOperationException(Assets.T("Seasons623"));
  if((!panel.Visit.Closed&&panel.Visit.Name!=""||inbox.Head!=null||alerts.Pending.Count>0)&&!Ask(Assets.T("Seasons624")))return false;
  SavePrefs();return true;
 }
 static string NewDir(string name){
  string path=SeasonDir(name);
  if(Directory.Exists(path)||File.Exists(path)||File.Exists(SeasonArchive.ListPath(path)))throw new InvalidOperationException(Assets.T("Seasons625"));
  return path;
 }
 void CreateSeason(string name){
  name=Storage.Display(name);
  string dir=NewDir(name);
  if(!PrepareSeason())return;
  SeasonBook.Create(dir);
  Updater.NoteInstall();OpenSeason(name);
 }
 void RenameSeason(string name){
  name=Storage.Display(name);
  string dir=NewDir(name);
  if(!PrepareSeason())return;
  string old=season.Dir;
  bool paired=SeasonArchive.Describe(old).format==2;
  SeasonArchive.Rename(old,dir);
  try{OpenSeason(name);}
  catch{if(active!=name){File.Delete(dir);if(paired)File.Delete(SeasonArchive.ListPath(dir));}throw;}
  SeasonArchive.Backup(old);File.Delete(old);if(paired)File.Delete(SeasonArchive.ListPath(old));Updater.NoteInstall();
 }
 void SwitchSeason(string name){
  if(!Seasons().Contains(name))throw new InvalidOperationException(Assets.T("Seasons626"));
  if(!PrepareSeason())return;OpenSeason(name);
 }
 void OpenSeason(string name){
  var target=new SeasonBook(EnsureRecord(name));
  var profile=TileProfile.Open(target.Dir);
  AppSettings.Set("Selected",Storage.Folder(name));
  Updater.NoteInstall(false);
  changing=true;
  try{
   Recognizer.SetProfile(Package.FromArchive(target.Dir));
   if(active!=name)taskFilters.Clear();
   active=name;season=target;tiles=profile;LoadChoiceLog();ClearRewards();
   epoch++;ResetRecognition();priorityPanel.Dismiss();overlay.Hide();expiry=DateTime.MinValue;next=DateTime.MinValue;
   request++;alerts.ResetPending();ClearToasts();roomPanel.Forget();RoomEvidence("","");inbox.Clear();panel.ClearVisit();preview.ClearVisit();view.Replace(null);
   lines.Clear();words.Clear();info.Clear();
   string msg=SyncState();ReloadLists();chaos.SelectedIndex=0;
   Priorities();
   Configure(panel);ShowSeason();status.Text=choiceLog.Error!=""?choiceLog.Error:msg;
  }finally{changing=false;}
 }
}

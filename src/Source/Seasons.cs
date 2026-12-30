using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

sealed class TileProfile{
 public bool SeasonMeals{get;private set;}
 public readonly int Badge,Meal,Diamond;
 public static readonly int[] Kinds={9,8,7,3,2,4};
 public TileProfile(int badge=9,int meal=8,int diamond=7){
  Badge=badge;Meal=meal;Diamond=diamond;
  if(!new[]{badge,meal,diamond}.All(Kinds.Contains))throw new InvalidDataException("타일 종류를 확인하세요.");
 }
 public static TileProfile Open(string dir){
  string file=Path.Combine(dir,"Tiles.txt");
  var a=SeasonArchive.Read(file)!=null?SeasonArchive.Read(file).Trim().Split(',').Select(Int32.Parse).ToArray():new[]{9,8,7};
  return new TileProfile(a[0],a[1],a[2]){SeasonMeals=SeasonArchive.Describe(dir).season=="S06"};
 }
 public static TileProfile DefaultSeason(){return new TileProfile{SeasonMeals=true};}
 public string Save(){return Badge+","+Meal+","+Diamond;}
}

partial class Guide{
 const string LegacySharedName="시즌 공통";
 static readonly string Library=Path.Combine(Home,"Data");
 static string Selection{get{return AppSettings.Get("Selected");}}
 string startupNote="";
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
    throw new InvalidDataException("한글, 영문, 숫자, 공백, 마침표, 밑줄, 붙임표를 사용해 36자 이내로 입력하세요.");
  var dir=Path.Combine(Library,Storage.Folder(name)+".czn");
  if(File.Exists(dir)&&(File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException("연결된 폴더는 시즌으로 사용할 수 없습니다.");
  return dir;
 }
 static string[] Seasons(){
  return Directory.GetFiles(Library,"*.czn").Where(x=>!Path.GetFileName(x).StartsWith(".")&&(File.GetAttributes(x)&FileAttributes.ReparsePoint)==0)
   .Select(Path.GetFileNameWithoutExtension).Select(Storage.Display).Where(x=>x!=LegacySharedName).OrderBy(n=>n.Length).ThenBy(n=>n).ToArray();
 }
 static string CurrentName(){
  string n=Selection??"시즌6";
  n=Storage.Display(n);
  if(!Seasons().Contains(n))throw new InvalidDataException("선택한 시즌 파일이 없습니다. Data 폴더의 Settings.json와 시즌 이름을 확인하세요.");
  return n;
 }
 string Prefs{get{return Path.Combine(season.Dir,"Options.txt");}}
 static void InitializeLibrary(){
  Directory.CreateDirectory(Library);
  var names=Seasons();
  if(names.Length==0){
   if(Selection!=null)throw new IOException("시즌 파일이 없습니다. Data 폴더에 .czn 파일을 복원하세요.");
   SeasonBook.Create(SeasonDir("시즌6"),SeasonBook.Defaults(Resource("Default.tsv")),"S06");
   names=Seasons();
  }
  if(Selection==null||!names.Contains(Storage.Display(Selection)))
   AppSettings.Set("Selected",Storage.Folder(names[0]));
 }
 void InitBooks(){
  LegacyInstall.Ensure();
  if(!Edition.Tasks&&(!Directory.Exists(Library)||Seasons().Length==0)){
   active="시즌6";tiles=TileProfile.DefaultSeason();rules=new List<string[]>();return;
  }
  InitializeLibrary();
  active=CurrentName();
  season=new SeasonBook(SeasonDir(active));
  string nav=AppSettings.Get("Navigation");
  if(nav!=null&&season.Code=="S06"&&String.IsNullOrEmpty(SeasonArchive.Read(Prefs))){
   SeasonArchive.Write(Prefs,nav);AppSettings.Set("Navigation",null);
  }
  tiles=TileProfile.Open(season.Dir);
  rules=season.Data;
 }
 static string ProgressText(List<string[]> rows){
  int done=rows.Count(a=>a[0]=="1");
  return "전체 "+rows.Count+"개   완료 "+done+"개   미완료 "+(rows.Count-done)+"개";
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
  if(selected.Count!=chosen.Length)throw new InvalidDataException("선택한 과제를 다시 확인해 주세요.");
  var copy=season.Data.Select(a=>(string[])a.Clone()).ToList();
  for(int i=0;i<season.Data.Count;i++)if(selected.Contains(season.Data[i]))copy[i][0]="1";
  return copy;
 }
 void UpdateSummary(){
  Text=Edition.Name+"   |   "+active;
  totals.Text=ProgressText(season.Data);
  if(seasonButton!=null)seasonButton.Text="⚙ "+active;
 }

 readonly TextBox seasonName=new TextBox{Width=240,MaxLength=36};
 string DeletionTarget(string name){
  if(String.Equals(active,name,StringComparison.OrdinalIgnoreCase)||String.Equals(CurrentName(),name,StringComparison.OrdinalIgnoreCase))
   throw new InvalidOperationException("사용 중인 시즌입니다. 다른 시즌으로 전환한 뒤 삭제하세요.");
  if(!Seasons().Contains(name))throw new InvalidOperationException("삭제할 시즌을 다시 선택하세요.");
  var dir=SeasonDir(name);
  if((File.GetAttributes(Library)&FileAttributes.ReparsePoint)!=0)throw new IOException("Data 폴더를 확인하세요.");
  using(File.Open(dir,FileMode.Open,FileAccess.Read,FileShare.None)){}
  return dir;
 }
 void DeleteSeason(string name,Func<string,bool> confirm){
  string dir=DeletionTarget(name);
  var target=new SeasonBook(dir);
  var prompt="‘"+name+"’ 시즌을 삭제할까요?\r\n\r\n저장된 기록   "+ProgressText(target.Data)+
    "\r\n\r\n이 시즌의 과제 목록, 완료 기록, 선택지 기록, 설정이 포함된 파일을 휴지통으로 보냅니다.\r\n"+dir;
  if(!confirm(prompt))return;
  DeletionTarget(name);target.CheckDisk();
  Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(dir,Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs,
    Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin,Microsoft.VisualBasic.FileIO.UICancelOption.ThrowException);
  if(File.Exists(dir))throw new IOException("시즌을 삭제하지 못했습니다.");
  RefreshSeasonList();
  Updater.NoteInstall();UpdateSummary();status.Text=name+" 시즌을 삭제했습니다.  ·  현재 시즌  "+active;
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
  RefreshSeasonList();status.Text=active+" 카오스 이름 저장 완료";
 }
 void SavePrompt(){
  SaveChaos();
  string file=Path.Combine(Library,Storage.Folder(active)+"-List Prompt.txt");
  var names=string.Join(", ",rules.Select(x=>x[1]).Concat(chaosNames.Text.Split(',','，')).Select(x=>x.Trim()).Where(x=>x!="").Distinct());
  Write(file,"대상 시즌  "+active+"\r\n대상 카오스  "+names+"\r\n화면에서 확인한 도전과제를 분류, 카오스, 미확인 구역, 도전과제, 조건, 인식 단서, 하위 과제로 정리하세요. 진행 기록은 제외하세요.");
  status.Text=file+" 저장 완료";
 }
 void SaveTiles(){
  var t=new TileProfile(TileProfile.Kinds[badgePick.SelectedIndex],TileProfile.Kinds[mealPick.SelectedIndex],TileProfile.Kinds[diamondPick.SelectedIndex]);
  if(t.Save()!=tiles.Save()){
   SeasonArchive.Write(Path.Combine(season.Dir,"Tiles.txt"),t.Save());tiles=TileProfile.Open(season.Dir);
   ResetTrip();request++;map.Replace(null);history.Clear();map.Pick=from=null;route.Read("");Calculate();SavePrefs();
  }
  status.Text=active+" 타일 설정 저장 완료  ·  다음 지도 인식부터 적용합니다.";
 }
 bool PrepareSeason(){
  grid.EndEdit();
  if(dirty||grid.IsCurrentCellDirty)throw new InvalidOperationException("편집한 과제를 먼저 저장하세요.");
  if((!panel.Visit.Closed&&panel.Visit.Name!=""||inbox.Head!=null||alerts.Pending.Count>0)&&!Ask("대기 중인 과제 안내를 모두 건너뛰고 계속할까요? 완료 기록은 변경되지 않습니다."))return false;
  SavePrefs();return true;
 }
 static string NewDir(string name){
  string path=SeasonDir(name);
  if(Directory.Exists(path)||File.Exists(path)||name==LegacySharedName)throw new InvalidOperationException("이미 사용하는 이름입니다. 다른 이름을 입력하세요.");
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
  SeasonArchive.Rename(old,dir);
  try{OpenSeason(name);}
  catch{if(active!=name)File.Delete(dir);throw;}
  SeasonArchive.Backup(old);File.Delete(old);Updater.NoteInstall();
 }
 void SwitchSeason(string name){
  if(!Seasons().Contains(name))throw new InvalidOperationException("시즌 목록을 확인하세요.");
  if(!PrepareSeason())return;OpenSeason(name);
 }
 void OpenSeason(string name){
  var target=new SeasonBook(SeasonDir(name));
  var profile=TileProfile.Open(target.Dir);
  AppSettings.Set("Selected",Storage.Folder(name));
  changing=true;
  try{
   active=name;season=target;tiles=profile;LoadChoiceLog();ClearRewards();
   ResetTrip();request++;alerts.ResetPending();ClearToasts();roomPanel.Forget();RoomEvidence("","");inbox.Clear();panel.ClearVisit();preview.ClearVisit();view.Replace(null);map.Replace(null);
   lines.Clear();history.Clear();map.Pick=from=null;words.Clear();info.Clear();route.Read("");
   string msg=SyncState();ReloadLists();chaos.SelectedIndex=0;
   LoadPrefs();
   Configure(panel);ShowSeason();status.Text=choiceLog.Error!=""?choiceLog.Error:msg;
  }finally{changing=false;}
 }
}

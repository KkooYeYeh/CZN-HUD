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
  var a=File.Exists(file)?File.ReadAllText(file).Trim().Split(',').Select(Int32.Parse).ToArray():new[]{9,8,7};
  return new TileProfile(a[0],a[1],a[2]){SeasonMeals=String.Equals(Path.GetFileName(dir),"Season6",StringComparison.OrdinalIgnoreCase)};
 }
 public string Save(){return Badge+","+Meal+","+Diamond;}
}

partial class Guide{
 const string LegacySharedName="시즌 공통";
 static readonly string Library=Path.Combine(Home,Storage.Library);
 static readonly string Selection=Path.Combine(Library,Storage.Selection);
 string startupNote="";
 SeasonBook season;
 TileProfile tiles;
 string active;
 bool changing;
 readonly ComboBox seasonPick=Combo(new string[0],230,-1);
 readonly Label totals=L("",405);
 readonly Label seasonTitle=L("",810);
 readonly ComboBox badgePick=TileCombo(),mealPick=TileCombo(),diamondPick=TileCombo();
 readonly TextBox seasonInfo=Info();
 static ComboBox TileCombo(){return Combo(TileProfile.Kinds.Select(i=>Route.Names[i]).ToArray(),160,0);}
 static string SeasonDir(string name){
  if(String.IsNullOrWhiteSpace(name)||name!=name.Trim()||name.Length>36||name.StartsWith(".")||name.EndsWith(".")||
     !Regex.IsMatch(name,@"^[가-힣A-Za-z0-9_. -]+$")||Regex.IsMatch(name,@"^(CON|NUL|PRN|AUX|COM[1-9]|LPT[1-9])(\.|$)",RegexOptions.IgnoreCase))
    throw new InvalidDataException("한글, 영문, 숫자, 공백, 마침표, 밑줄, 붙임표를 사용해 36자 이내로 입력하세요.");
  var dir=Path.Combine(Library,Storage.Folder(name));
  if(Directory.Exists(dir)&&(File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException("연결된 폴더는 시즌으로 사용할 수 없습니다.");
  return dir;
 }
 static string[] Seasons(){
  return Directory.GetDirectories(Library).Where(p=>!Path.GetFileName(p).StartsWith(".")&&
   (File.GetAttributes(p)&FileAttributes.ReparsePoint)==0&&File.Exists(Path.Combine(p,SeasonBook.FileName)))
   .Select(Path.GetFileName).Select(Storage.Display).Where(x=>x!=LegacySharedName).OrderBy(n=>n.Length).ThenBy(n=>n).ToArray();
 }
 static string CurrentName(){
  string n=File.Exists(Selection)?File.ReadAllText(Selection).Trim():"시즌6";
  n=Storage.Display(n);
  if(!Seasons().Contains(n))throw new InvalidDataException("선택한 시즌 폴더가 없습니다. Seasons 폴더의 Selected.txt와 시즌 이름을 확인하세요.");
  return n;
 }
 string Prefs{get{return Path.Combine(season.Dir,"Options.txt");}}
 static void InitializeLibrary(){
  Directory.CreateDirectory(Library);
  if(File.Exists(Selection))return;
  string dir=SeasonDir("시즌6");
  Directory.CreateDirectory(dir);
  if(!File.Exists(Path.Combine(dir,SeasonBook.FileName))){
   if(Seasons().Length>0||Directory.GetFileSystemEntries(dir).Length!=0)throw new InvalidDataException("기존 시즌의 저장 파일을 확인하세요.");
   SeasonBook.Create(dir,SeasonBook.Defaults(Resource("Default.tsv")),"S06");
  }
  Write(Selection,Storage.Folder("시즌6"));
 }
 void InitBooks(){
  InitializeLibrary();
  active=CurrentName();
  season=new SeasonBook(SeasonDir(active));
  tiles=TileProfile.Open(season.Dir);
  rules=season.Data;
 }
 static string ProgressText(List<string[]> rows){
  int done=rows.Count(a=>a[0]=="1");
  return "전체 "+rows.Count+"개   완료 "+done+"개   미완료 "+(rows.Count-done)+"개";
 }
 string SyncState(){return active+"  ·  "+ProgressText(season.Data);}
 void PopulateGrid(){
  grid.Rows.Clear();
  foreach(var rule in season.Data){
   object[] a=rule.Cast<object>().ToArray();a[0]=rule[0]=="1";int i=grid.Rows.Add(a);grid.Rows[i].Tag=season.Keys[i];
  }
  FilterTasks();dirty=false;
 }
 void ReloadLists(){
  ClearRewards();rules=season.Data;PopulateGrid();ReloadChaos();SizeText();epoch++;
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
  Text=Edition.Caption+"   |   "+active;
  totals.Text=active+"    "+ProgressText(season.Data);
  seasonTitle.Text="사용 중   "+active+"     "+ProgressText(season.Data);
  var lines=new List<string>{"시즌별 진행 현황", ""};
  foreach(var name in Seasons()){
   try{lines.Add(name+"     "+ProgressText(name==active?season.Data:new SeasonBook(SeasonDir(name)).Data));}
   catch{lines.Add(name+"     목록 확인 필요");}
  }
  lines.Add("\r\n시즌을 삭제하려면 목록에서 사용 중이 아닌 시즌을 선택하고 ‘선택 시즌 삭제’를 누르세요.");
  lines.Add("삭제한 시즌은 윈도우 휴지통에서 복원한 후 프로그램을 다시 열면 목록에 표시됩니다.");
#if !ACHV
  lines.Add("시즌 전환 시 실시간 지도가 초기화됩니다. 이전 시즌의 목록과 설정은 보존됩니다.");
#else
  lines.Add("시즌을 전환해도 이전 시즌의 목록과 설정은 보존됩니다.");
#endif
  lines.Add("새 시즌을 만든 뒤 ‘도전과제 관리’에서 과제를 추가하세요.");
  seasonInfo.Text=String.Join("\r\n",lines);
 }

 readonly TextBox seasonName=new TextBox{Width=240,MaxLength=36};
 Control SeasonPage(){
  var remove=B("선택 시즌 삭제",()=>DeleteSeason(seasonPick.Text,Ask));
  remove.ForeColor=Color.Firebrick;remove.Enabled=false;
  seasonPick.SelectedIndexChanged+=delegate{
   remove.Enabled=seasonPick.SelectedIndex>=0&&!String.Equals(active,seasonPick.Text,StringComparison.OrdinalIgnoreCase);
  };
#if !ACHV
  var page=Rows(4,Bar(seasonTitle),
#else
  var page=Rows(3,Bar(seasonTitle),
#endif
   Bar(seasonPick,B("시즌 전환",()=>SwitchSeason(seasonPick.Text),true),remove),
   Bar(L("새 이름",92),seasonName,B("새 시즌 만들기",()=>CreateSeason(seasonName.Text.Trim())),B("현재 시즌 이름 변경",()=>RenameSeason(seasonName.Text.Trim()))),
#if !ACHV
   Bar(L("노란 느낌표",120),badgePick,L("식기",59),mealPick,L("주황 마름모",125),diamondPick,B("타일 저장",SaveTiles)),
#endif
   seasonInfo);
  ShowSeason();return page;
 }
 static readonly string[] ManagedFiles={SeasonBook.FileName,"Options.txt","Tiles.txt",ChoiceLog.FileName};
 string DeletionTarget(string name){
  if(String.Equals(active,name,StringComparison.OrdinalIgnoreCase)||String.Equals(CurrentName(),name,StringComparison.OrdinalIgnoreCase))
   throw new InvalidOperationException("사용 중인 시즌입니다. 다른 시즌으로 전환한 뒤 삭제하세요.");
  if(!Seasons().Contains(name))throw new InvalidOperationException("삭제할 시즌을 다시 선택하세요.");
  var dir=SeasonDir(name);
  if((File.GetAttributes(Library)&FileAttributes.ReparsePoint)!=0)throw new IOException("Seasons 폴더를 확인하세요.");
  foreach(var file in Directory.GetFileSystemEntries(dir)){
   if((File.GetAttributes(file)&(FileAttributes.Directory|FileAttributes.ReparsePoint))!=0||!ManagedFiles.Contains(Path.GetFileName(file),StringComparer.OrdinalIgnoreCase))
    throw new IOException("시즌 폴더에 다른 파일이나 폴더가 있습니다. 확인하세요.\r\n"+file);
   using(File.Open(file,FileMode.Open,FileAccess.Read,FileShare.None)){}
  }
  return dir;
 }
 void DeleteSeason(string name,Func<string,bool> confirm){
  string dir=DeletionTarget(name);
  var target=new SeasonBook(dir);
  var prompt="‘"+name+"’ 시즌을 삭제할까요?\r\n\r\n저장된 기록   "+ProgressText(target.Data)+
    "\r\n\r\n이 시즌의 과제 목록, 완료 기록, 선택지 기록, 설정가 포함된 폴더를 휴지통으로 보냅니다.\r\n"+dir;
  if(!confirm(prompt))return;
  DeletionTarget(name);target.CheckDisk();
  Microsoft.VisualBasic.FileIO.FileSystem.DeleteDirectory(dir,Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs,
    Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin,Microsoft.VisualBasic.FileIO.UICancelOption.ThrowException);
  if(Directory.Exists(dir))throw new IOException("시즌을 삭제하지 못했습니다.");
  seasonPick.Items.Clear();seasonPick.Items.AddRange(Seasons());seasonPick.SelectedItem=active;
  UpdateSummary();status.Text=name+" 시즌을 삭제했습니다.  ·  현재 시즌  "+active;
 }
 void ShowSeason(){
  seasonPick.Items.Clear();seasonPick.Items.AddRange(Seasons());seasonPick.SelectedItem=active;
  seasonName.Clear();
  badgePick.SelectedIndex=Array.IndexOf(TileProfile.Kinds,tiles.Badge);
  mealPick.SelectedIndex=Array.IndexOf(TileProfile.Kinds,tiles.Meal);
  diamondPick.SelectedIndex=Array.IndexOf(TileProfile.Kinds,tiles.Diamond);
  UpdateSummary();
 }
#if !ACHV
 void SaveTiles(){
  var t=new TileProfile(TileProfile.Kinds[badgePick.SelectedIndex],TileProfile.Kinds[mealPick.SelectedIndex],TileProfile.Kinds[diamondPick.SelectedIndex]);
  if(t.Save()!=tiles.Save()){
   Write(Path.Combine(season.Dir,"Tiles.txt"),t.Save());tiles=TileProfile.Open(season.Dir);
   ResetTrip();request++;map.Replace(null);history.Clear();map.Pick=from=null;route.Read("");Calculate();SavePrefs();
  }
  status.Text=active+" 타일 설정 저장 완료  ·  다음 지도 인식부터 적용합니다.";
 }
#endif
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
  var tmp=Path.Combine(Library,".new-"+Guid.NewGuid().ToString("N"));
  Directory.CreateDirectory(tmp);
  try{
   SeasonBook.Create(tmp);
   Write(Path.Combine(tmp,"Tiles.txt"),new TileProfile().Save());
   Directory.Move(tmp,dir);
  }finally{
   if(Directory.Exists(tmp)){
    foreach(string f in new[]{SeasonBook.FileName,"Tiles.txt"})File.Delete(Path.Combine(tmp,f));
    Directory.Delete(tmp);
   }
  }
  OpenSeason(name);
 }
 void RenameSeason(string name){
  name=Storage.Display(name);
  string dir=NewDir(name);
  if(!PrepareSeason())return;
  string old=season.Dir;
  Directory.Move(old,dir);
  try{OpenSeason(name);}
  catch{if(active!=name)Directory.Move(dir,old);throw;}
 }
 void SwitchSeason(string name){
  if(!Seasons().Contains(name))throw new InvalidOperationException("시즌 목록을 확인하세요.");
  if(!PrepareSeason())return;OpenSeason(name);
 }
 void OpenSeason(string name){
  var target=new SeasonBook(SeasonDir(name));
  var profile=TileProfile.Open(target.Dir);
  Write(Selection,Storage.Folder(name));
  changing=true;
  try{
   active=name;season=target;tiles=profile;LoadChoiceLog();ClearRewards();
#if !ACHV
   ResetTrip();request++;alerts.ResetPending();ClearToasts();roomPanel.Forget();RoomEvidence("","");inbox.Clear();panel.ClearVisit();preview.ClearVisit();view.Replace(null);map.Replace(null);
#else
   ResetTrip();request++;alerts.ResetPending();ClearToasts();roomPanel.Forget();RoomEvidence("","");inbox.Clear();panel.ClearVisit();preview.ClearVisit();view.Replace(null);
#endif
#if !ACHV
   lines.Clear();history.Clear();map.Pick=from=null;words.Clear();info.Clear();route.Read("");
#else
  lines.Clear();words.Clear();info.Clear();
#endif
   string msg=SyncState();ReloadLists();chaos.SelectedIndex=0;
   LoadPrefs();
   Configure(panel);ShowSeason();status.Text=choiceLog.Error!=""?choiceLog.Error:msg;
  }finally{changing=false;}
 }
}

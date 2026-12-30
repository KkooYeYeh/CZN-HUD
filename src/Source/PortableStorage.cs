using System;
using System.IO;
using System.Text.RegularExpressions;

// Retain the on-disk names used by existing season archives.
static class Storage {
 public const string Home="Data", Library="Seasons", Selection="Selected.txt",
  Catalog="Catalog.xml", Choices="Choices.xml", Ocr="KoreanOCR.txt", Backups="Catalog Backups";

 // Keep the season title and .cnlist metadata in Korean. The filename is reversible
 // for custom titles too. A tilde is not allowed in a user-entered season title.
 public static string Folder(string title){
  if(Regex.IsMatch(title,@"^시즌[0-9]+$"))return "Season"+title.Substring(2);
  return Regex.Replace(title,@"[가-힣]",m=>"~"+((int)m.Value[0]).ToString("X4"));
 }
 public static string Display(string folder){
  if(Regex.IsMatch(folder,@"^Season[0-9]+$",RegexOptions.IgnoreCase))return "시즌"+folder.Substring(6);
  return Regex.Replace(folder,@"~[0-9A-Fa-f]{4}",m=>{
   char c=(char)Convert.ToInt32(m.Value.Substring(1),16);
   return c>='가'&&c<='힣'?c.ToString():m.Value;
  });
 }
 static string Translate(string relative,string name){
  if(relative==""){
   if(name=="도전과제")return Library;
   if(name=="한국어 OCR 확인.txt")return Ocr;
   if(name=="목록 백업")return Backups;
  }else if(relative==Library){
   if(name=="선택.txt")return Selection;
   if(!name.StartsWith("."))return Folder(name);
  }else if(Path.GetDirectoryName(relative)==Library){
   if(name=="목록.xml")return Catalog;
   if(name=="선택지기록.xml")return Choices;
  }else if(relative==Backups){
   var m=Regex.Match(name,@"^(.+)(_\d{8}_\d{6}_\d{7}\.xml)$");
   if(m.Success)return Folder(m.Groups[1].Value)+m.Groups[2].Value;
  }
  return name;
 }
 static void Plain(string path){
  if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)
   throw new IOException("연결된 경로는 자동으로 복사할 수 없습니다.\r\n"+path);
 }
 static void CopyTree(string source,string dest,string relative){
  Plain(source);
  foreach(string entry in Directory.GetFileSystemEntries(source)){
   Plain(entry);
   string name=Path.GetFileName(entry),target=Translate(relative,name);
   string path=Path.Combine(dest,target);
   if(Directory.Exists(path)||File.Exists(path))
    throw new IOException("같은 이름으로 변환되는 기록이 있어 복사를 중지했습니다.\r\n"+entry);
   if(Directory.Exists(entry)){
    Directory.CreateDirectory(path);
    CopyTree(entry,path,Path.Combine(relative,target));
   }else File.Copy(entry,path,false);
  }
 }
 static void ConvertSelection(string dir){
  string file=Path.Combine(dir,Library,Selection);
  if(!File.Exists(file))return;
  string selected=File.ReadAllText(file).Trim(),key=Folder(selected);
  if(!Regex.IsMatch(key,@"\A[A-Za-z0-9_~ -][A-Za-z0-9_~ .-]*\z")||
     !File.Exists(Path.Combine(dir,Library,key,Catalog)))
   throw new InvalidDataException("기존 시즌의 목록을 찾지 못했습니다. 한글 폴더의 선택.txt와 시즌 폴더를 확인하세요.");
  // Keep the imported file intact until AppSettings verifies the JSON copy.
 }
 static void Archive(string source,string backup){
  if(!Directory.Exists(source))return;
  Plain(source);
  Directory.CreateDirectory(backup);
  Plain(backup);
  string basis=Path.Combine(backup,Path.GetFileName(source)),target=basis;
  for(int n=2;Directory.Exists(target)||File.Exists(target);n++)target=basis+" ("+n+")";
  Directory.Move(source,target);
 }
 public static void Upgrade(string home){
  // Never retire an unrelated source when a newer Data directory already exists.
  using(var mutex=new System.Threading.Mutex(false,@"Local\CZNDistributionDataImport")){
   try{mutex.WaitOne();}catch(System.Threading.AbandonedMutexException){}
   try{
    if(Directory.Exists(home))Plain(home);
    string parent=Path.GetDirectoryName(home);
    string full=Path.Combine(parent,"통합판 데이터"),nav=Path.Combine(parent,"전용판 데이터");
    if(!Directory.Exists(full)&&!Directory.Exists(nav))return;
    if(Directory.Exists(home))return;
    {
     string temp=Path.Combine(parent,".import-"+Guid.NewGuid().ToString("N"));
     Directory.CreateDirectory(temp);
     try{
      if(Directory.Exists(full))CopyTree(full,temp,"");
      if(Directory.Exists(nav))CopyTree(nav,temp,"");
      ConvertSelection(temp);
      Directory.Move(temp,home);
     }finally{
      if(Directory.Exists(temp)){Plain(temp);Directory.Delete(temp,true);}
     }
    }
    string backup=Updater.Local(parent,"Data/Backup/Legacy-"+Guid.NewGuid().ToString("N"));
    foreach(string source in new[]{full,nav}){
     try{Archive(source,backup);}
     catch(IOException e){System.Diagnostics.Trace.WriteLine(e);}
     catch(UnauthorizedAccessException e){System.Diagnostics.Trace.WriteLine(e);}
    }
   }finally{mutex.ReleaseMutex();}
  }
 }
}

using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Collections.Generic;

partial class Guide {
 Action updateVersionLabel;
 bool checkingUpdate;
 readonly CheckBox autoUpdates=new HeaderSwitch{Text="자동 업데이트"};
 Button UpdateControls(){
  autoUpdates.Checked=!AppSettings.Has("AutoUpdateCheck")||AppSettings.Flag("AutoUpdateCheck");
  autoUpdates.Click+=delegate{
   try{AppSettings.Set("AutoUpdateCheck",autoUpdates.Checked);}
   catch(Exception e){autoUpdates.Checked=!autoUpdates.Checked;Error(e);}
  };
  return B("지금 확인",()=>CheckUpdates(true));
 }
 void ScheduleUpdates(){
  if(!autoUpdates.Checked)return;
  var poll=new Timer{Interval=1600};
  poll.Tick+=delegate{poll.Dispose();CheckUpdates(false);};
  Disposed+=delegate{poll.Dispose();};
  poll.Start();
 }
 bool ReadyForUpdate(){
  return !live&&!exiting&&!changing&&!confirmingExit&&!IsDisposed&&!Disposing&&Enabled&&
    !dirty&&!grid.IsCurrentCellInEditMode&&pendingSave==null&&inbox.Head==null&&alerts.Pending.Count==0&&!panel.Asking;
 }
 static byte[] Fetch(Updater.Offer plan,Updater.Item item){
  return Updater.Download(plan.Commit,item.path,item.season==null?105000000:32000000);
 }
 static void ApplyList(Updater.Item item,byte[] bytes,string library){
  InstallList(item,bytes,library,null);
 }
 static void InstallList(Updater.Item item,byte[] bytes,string library,Action<List<SeasonBook.Candidate>> review){
  using(var s=new MemoryStream(bytes))Updater.Require(Updater.Hash(s)==item.sha256,"시즌 목록 해시 불일치");
  var incoming=Package.Open(bytes);
  Updater.Require(incoming.Code==item.season,"시즌 번호 불일치");
  Directory.CreateDirectory(library);
  var file=Directory.GetFiles(library,"*.czn").Where(f=>!Path.GetFileName(f).StartsWith(".")).SingleOrDefault(f=>SeasonArchive.Inspect(f).season==item.season);
  if(file==null){
   string target=Updater.Local(library,Storage.Folder(incoming.Name)+".czn");
   SeasonBook.Create(target,incoming.Items,item.season,item.version);
  }else{
   if(new Version(SeasonArchive.Describe(file).version)>=new Version(item.version))return;
   var book=new SeasonBook(file);
   var merge=book.Plan(incoming.Items,new List<string>(),review);
   SeasonArchive.Revise(file,item.version,merge);
  }
 }
 void OfferUpdate(Updater.Offer plan){
  using(var prompt=new Form{Text=Edition.Name+" 업데이트",StartPosition=FormStartPosition.CenterScreen,
   Font=Font,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,
   BackColor=Light,ForeColor=Navy,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,Padding=new Padding(16)}){
   var box=new FlowLayoutPanel{AutoSize=true,WrapContents=false,FlowDirection=FlowDirection.TopDown};
   box.Controls.Add(new Label{Text="업데이트할 항목을 선택하세요",AutoSize=true,ForeColor=Teal});
   var list=new CheckedListBox{Width=510,Height=170,CheckOnClick=true,BorderStyle=BorderStyle.FixedSingle};
   foreach(var change in plan.Changes)list.Items.Add("CZN "+change.Key+"  "+(change.From=="0.0.0.0"?"구버전":"V"+change.From)+(change.Repair?"   폴더·파일 갱신":" → V"+change.To),true);
   if(plan.Warnings.Count>0)box.Controls.Add(new Label{Text=String.Join(" · ",plan.Warnings),AutoSize=true});
   foreach(var item in plan.Lists)list.Items.Add("시즌 "+item.season.Substring(1).TrimStart('0')+" 도전과제 목록  V"+item.version,true);
   box.Controls.Add(list);
   box.Controls.Add(new Label{Text="앱 파일을 교체할 때는 저장 후 자동으로 다시 시작합니다.",AutoSize=true,Margin=new Padding(4,8,4,8)});
   var ok=B("업데이트",()=>{if(list.CheckedItems.Count!=0)prompt.DialogResult=DialogResult.OK;},true);
   var later=B("나중에",()=>prompt.DialogResult=DialogResult.Cancel);
   var buttons=Bar(ok,later);buttons.Dock=DockStyle.None;box.Controls.Add(buttons);
   prompt.Controls.Add(box);prompt.CancelButton=later;
   if(prompt.ShowDialog()!=DialogResult.OK||!ReadyForUpdate())return;
   var selected=plan.Changes.Where((x,i)=>list.GetItemChecked(i)).Select(x=>x.Key).ToArray();
   bool app=selected.Length>0;
   var items=plan.Lists.Where((x,i)=>list.GetItemChecked(i+plan.Changes.Count)).ToList();
   string stage=null;
   try{
    var packages=new Dictionary<Updater.Item,byte[]>();
    Exception error=null;
    using(var progress=new Form{Text=Edition.Name,StartPosition=FormStartPosition.CenterScreen,ControlBox=false,Width=440,Height=115}){
     progress.Controls.Add(new Label{Text="업데이트 파일을 확인하고 있습니다.",Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleCenter});
     progress.Shown+=async delegate{
      try{await Task.Run(()=>{
       foreach(var item in items)packages.Add(item,Fetch(plan,item));
       if(app)stage=Updater.Stage(plan,item=>Fetch(plan,item),selected);
      });}catch(Exception e){error=e;}
      progress.Close();
     };
     progress.ShowDialog();
    }
    if(error!=null)throw error;
    if(!ReadyForUpdate())return;
    SavePrefs();
    foreach(var item in items){
     InstallList(item,packages[item],Library,ReviewCandidates);Updater.NoteInstall();
     if(Edition.Tasks){if(item.season==season.Code)OpenSeason(active);else ShowSeason();}
     else if(season!=null&&season.Code==item.season){season=new SeasonBook(season.Dir);rules=season.Data;}
    }
    if(app){
     Updater.Start(stage,plan.Commit);stage=null;ExitProgram();
    }else status.Text="시즌 목록 업데이트 완료";
   }finally{if(stage!=null)Updater.Clean(stage);}
  }
 }
 async void CheckUpdates(bool manual){
  if(!manual&&!autoUpdates.Checked)return;
  if(checkingUpdate){if(manual)status.Text="업데이트 확인 중입니다.";return;}
  checkingUpdate=true;
  bool available=false;
  try{
   if(manual)status.Text="업데이트 확인 중입니다.";
   var plan=await Task.Run(()=>Updater.Find(manual));
   if(IsDisposed||Disposing||(!manual&&!autoUpdates.Checked))return;
   if(updateVersionLabel!=null)updateVersionLabel();
   available=plan.AppChange||plan.Lists.Count>0;
   if(!available){if(manual)status.Text=plan.Warnings.Count==0?"최신 상태입니다.":String.Join(" · ",plan.Warnings);return;}
   status.Text="업데이트 가능  ·  실시간 인식을 끄고 결과를 저장한 뒤 설정에서 ‘지금 확인’을 누르세요.";
   if(ReadyForUpdate())OfferUpdate(plan);
   else if(!manual){
    var wait=new Timer{Interval=2000};
    wait.Tick+=delegate{
     if(autoUpdates.Checked&&!exiting&&!checkingUpdate&&!ReadyForUpdate())return;
     wait.Dispose();
     if(autoUpdates.Checked&&!exiting&&!checkingUpdate)CheckUpdates(false);
    };
    Disposed+=delegate{wait.Dispose();};wait.Start();
   }
  }catch(Exception ex){
   if(IsDisposed||Disposing)return;
   if(available)Error(ex);
   else if(manual){
    var web=ex as WebException;
    var response=web==null?null:web.Response as HttpWebResponse;
    status.Text=response!=null&&response.StatusCode==HttpStatusCode.NotFound?"공개된 업데이트 목록이 없습니다.":"업데이트 확인 실패 · "+ex.Message;
   }
  }finally{checkingUpdate=false;}
 }
}
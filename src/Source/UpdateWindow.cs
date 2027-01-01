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
 readonly CheckBox autoUpdates=new HeaderSwitch{Text=Assets.T("UpdateWindow738")};
 void UpdateControls(){
  autoUpdates.Checked=OptionFlag(AppSettings.Snapshot(),"AutoUpdateCheck",true);
  autoUpdates.Click+=delegate{
   try{AppSettings.Set("AutoUpdateCheck",autoUpdates.Checked);}
   catch(Exception e){autoUpdates.Checked=!autoUpdates.Checked;Error(e);}
  };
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
 void OfferUpdate(Updater.Offer plan){
  using(var prompt=new Form{Text=Edition.Name+Assets.T("UpdateWindow739"),StartPosition=FormStartPosition.CenterScreen,
   Font=Font,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,
   BackColor=Light,ForeColor=Navy,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,Padding=new Padding(16)}){
   var box=new FlowLayoutPanel{AutoSize=true,WrapContents=false,FlowDirection=FlowDirection.TopDown};
   box.Controls.Add(new Label{Text=Assets.T("UpdateWindow740"),AutoSize=true,ForeColor=Teal});
   var list=new CheckedListBox{Width=510,Height=170,CheckOnClick=true,BorderStyle=BorderStyle.FixedSingle};
   foreach(var change in plan.Changes)list.Items.Add("CZN "+change.Key+"  "+"v"+change.From+(change.Repair?Assets.T("UpdateWindow742"):" → v"+change.To),true);
   if(plan.Warnings.Count>0)box.Controls.Add(new Label{Text=String.Join(" · ",plan.Warnings),AutoSize=true});
   foreach(var item in plan.Lists)list.Items.Add(Assets.T("UpdateWindow743")+item.season.Substring(1).TrimStart('0')+"  v"+item.version,true);
   box.Controls.Add(list);
   box.Controls.Add(new Label{Text=Assets.T("UpdateWindow744"),AutoSize=true,Margin=new Padding(4,8,4,8)});
   var ok=B(Assets.T("UpdateWindow745"),()=>{if(list.CheckedItems.Count!=0)prompt.DialogResult=DialogResult.OK;},true);
   var later=B(Assets.T("UpdateWindow746"),()=>prompt.DialogResult=DialogResult.Cancel);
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
     progress.Controls.Add(new Label{Text=Assets.T("UpdateWindow747"),Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleCenter});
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
    if(stage==null)stage=Updater.NewStage();
    string lists=Updater.StageLists(Updater.Root,stage,packages,ReviewCandidates);
    if(app){
     Updater.Start(stage,plan.Commit,lists);stage=null;ExitProgram();
    }else{
     Updater.CommitLists(Updater.Root,stage,plan.Data,lists,()=>{});
     Updater.NoteInstall();
     if(items.Any(i=>i.season==season.Code))OpenSeason(active);else ShowSeason();
     status.Text=Assets.T("UpdateWindow748");
    }
   }finally{if(stage!=null)Updater.Clean(stage);}
  }
 }
 async void CheckUpdates(bool manual){
  if(!manual&&!autoUpdates.Checked)return;
  if(checkingUpdate){if(manual)status.Text=Assets.T("UpdateWindow749");return;}
  checkingUpdate=true;
  bool available=false;
  try{
   if(manual)status.Text=Assets.T("UpdateWindow749");
   var plan=await Task.Run(()=>Updater.Find(manual));
   if(IsDisposed||Disposing||(!manual&&!autoUpdates.Checked))return;
   if(updateVersionLabel!=null)updateVersionLabel();
   available=plan.AppChange||plan.Lists.Count>0;
   if(!available){if(manual)status.Text=plan.Warnings.Count==0?Assets.T("UpdateWindow750"):String.Join(" · ",plan.Warnings);return;}
   status.Text=Assets.T("UpdateWindow751");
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
    status.Text=response!=null&&response.StatusCode==HttpStatusCode.NotFound?Assets.T("UpdateWindow752"):Assets.T("UpdateWindow753")+ex.Message;
   }
  }finally{checkingUpdate=false;}
 }
}
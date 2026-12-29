using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;

partial class Guide {
 // Installing OCR elevates the Windows servicing tool separately.
 static ProcessStartInfo OcrInstaller(){
  return new ProcessStartInfo{
   FileName=Path.Combine(Environment.SystemDirectory,"dism.exe"),
   WorkingDirectory=Environment.SystemDirectory,
   Arguments="/Online /Add-Capability /CapabilityName:Language.Basic~~~ko-KR~0.0.1.0 /CapabilityName:Language.OCR~~~ko-KR~0.0.1.0 /Quiet /NoRestart",
   UseShellExecute=true,Verb="runas",WindowStyle=ProcessWindowStyle.Hidden
  };
 }
 static int InstallWindowsOcr(){
  using(var p=Process.Start(OcrInstaller())){
   if(p==null)throw new InvalidOperationException("윈도우 설치 도구를 시작할 수 없습니다.");
   p.WaitForExit();
   return p.ExitCode;
  }
 }

 static readonly string OcrMarker=Path.Combine(Home,Storage.Ocr);
 Func<bool> probeOcr=Recognizer.HasKoreanOcr;
 Func<int> installOcr=InstallWindowsOcr;
 bool ocrReady=true,installingOcr,ocrMissing;
 bool Tracking {get{return tasksOn.Checked&&ocrReady;}}
 DateTime nextOcrRetry;
 Button ocrInstall,ocrRetry,ocrCheck,openScreen,readExample;
 Label ocrMessage;
 TableLayoutPanel ocrBanner;

 void BuildOcrControls(){
  ocrMessage=new Label{AutoSize=true,Anchor=AnchorStyles.Left,Margin=new Padding(14,6,5,6),
   ForeColor=Color.FromArgb(111,61,7),UseMnemonic=false};
  ocrInstall=B("한국어 OCR 설치",StartOcrInstall,true);
  ocrRetry=B("다시 확인",ManualOcrCheck);
  ocrCheck=B("OCR 다시 확인",ManualOcrCheck);
  ocrBanner=new TableLayoutPanel{ColumnCount=3,RowCount=1,Dock=DockStyle.Fill,Margin=Padding.Empty,
   AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,BackColor=Color.FromArgb(255,244,218),Visible=false};
  ocrBanner.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
  ocrBanner.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
  ocrBanner.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
  ocrBanner.RowStyles.Add(new RowStyle(SizeType.AutoSize));
  ocrBanner.Controls.Add(ocrMessage,0,0);
  ocrInstall.Margin=new Padding(4,5,4,5);ocrRetry.Margin=new Padding(4,5,14,5);
  ocrInstall.Anchor=ocrRetry.Anchor=AnchorStyles.Right;
  ocrBanner.Controls.Add(ocrInstall,1,0);
  ocrBanner.Controls.Add(ocrRetry,2,0);
 }

 void FirstOcrCheck(){
  // A positive result belongs to this portable data folder, not to a season.
  try{if(File.Exists(OcrMarker)&&File.ReadAllText(OcrMarker).Trim()=="ko-ok")return;}
  catch(IOException){}catch(UnauthorizedAccessException){}
  CheckOcr();
 }

 void DisplayOcr(string message,bool missing){
  SuspendLayout();ocrBanner.SuspendLayout();
  ocrMessage.Text=message;
  ocrInstall.Visible=missing&&!installingOcr;
  ocrRetry.Visible=!installingOcr;
  ocrCheck.Visible=message=="";
  ocrBanner.Visible=message!="";
  ocrBanner.ResumeLayout(true);ResumeLayout(true);
 }

 void SyncOcrControls(){
  openScreen.Enabled=readExample.Enabled=ocrReady;
  liveButton.Enabled=navOn.Checked||Tracking;
 }
 // Missing language data and failure to query Windows require different actions.
 bool CheckOcr(){
  bool available=false,known=false;
  try{available=probeOcr();known=true;}catch(Exception){}
  if(available!=ocrReady){
   epoch++;request++;next=DateTime.MinValue;
   if(!available){
    if(pendingSave!=null)FinishAnswer(false);
    ClearRewards();panel.Hide();roomPanel.Forget();RoomEvidence("","");ClearToasts();alerts.Hide();
    if(live&&!navOn.Checked)StopLive();
   }
  }
  ocrReady=available;ocrMissing=known&&!available;
  if(!available)nextOcrRetry=DateTime.MinValue;
  SyncOcrControls();
  DisplayOcr(available?"":known?"도전과제 자동 인식에 한국어 OCR이 필요합니다.":
   "윈도우에서 한국어 OCR 상태를 확인할 수 없습니다. 잠시 후 다시 확인하세요.",known&&!available);
  try{
   if(available)Write(OcrMarker,"ko-ok");
   else if(File.Exists(OcrMarker))Write(OcrMarker,"");
  }catch(IOException){status.Text="OCR 확인 결과를 저장하지 못해 다음 실행 때 다시 확인합니다.";}
   catch(UnauthorizedAccessException){status.Text="OCR 확인 결과를 저장할 권한이 없습니다.";}
  return available;
 }

 void ManualOcrCheck(){
  if(installingOcr)return;
  if(CheckOcr())status.Text="한국어 OCR을 사용할 수 있습니다.";
 }
 void OcrFailed(){
  if(IsDisposed||Disposing||installingOcr||!ocrReady||DateTime.UtcNow<nextOcrRetry)return;
  // A blank frame is normal. Only a recognition exception initiates a new probe.
  nextOcrRetry=DateTime.UtcNow.AddSeconds(30);
  if(CheckOcr())DisplayOcr("한국어 OCR은 설치돼 있습니다. ‘도전과제’의 ‘예제 인식’으로 작동 여부를 확인하세요.",false);
 }

 async void StartOcrInstall(){
  if(installingOcr||ocrReady)return;
  if(!Ask("윈도우의 한국어 기본 기능과 문자 인식(OCR)을 설치합니다.\r\n인터넷 연결과 관리자 승인이 필요할 수 있습니다.\r\n컴퓨터를 자동으로 다시 시작하지 않습니다.\r\n\r\n설치하시겠습니까?"))return;
  await RunOcrInstall();
 }

 async Task RunOcrInstall(){
  if(installingOcr||ocrReady)return;
  // The user may already have finished installing from Windows Settings.
  if(CheckOcr()||!ocrMissing)return;
  installingOcr=true;
  DisplayOcr("윈도우에서 한국어 OCR을 설치하고 있습니다. 설치가 끝나면 자동으로 확인합니다.",false);
  int code=-1;
  try{code=await Task.Run(installOcr);}
  catch(Win32Exception ex){code=ex.NativeErrorCode;}
  catch(Exception ex){code=ex.HResult;}
  finally{installingOcr=false;}
  if(IsDisposed||Disposing)return;
  bool ready=CheckOcr();
  if(code==3010){
   DisplayOcr("설치를 마치려면 윈도우를 다시 시작하세요. 작업을 먼저 저장해 주세요.",false);
  }else if(ready){
   status.Text="한국어 OCR 설치 완료  ·  도전과제 자동 인식을 사용할 수 있습니다.";
  }else if(ocrMissing){
   string message=code==1223?"관리자 승인이 취소되었습니다. 필요할 때 다시 설치하세요.":
    code==0?"설치 후 한국어 OCR이 아직 감지되지 않았습니다. 윈도우를 다시 시작한 뒤 확인하세요.":
    "설치 실패 (0x"+code.ToString("X8")+")  ·  인터넷 연결과 윈도우 업데이트 설정을 확인하세요.";
   DisplayOcr(message,code!=0);
  }
 }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;

partial class Guide {
 static void CheckEdition(string folder){
  using(var form=new Guide(false)){
   form.timer.Stop();
   string[] tabs=form.tabs.TabPages.Cast<TabPage>().Select(t=>t.Text).ToArray();
   Assert(tabs.Contains("네비게이션")==Edition.Maps&&tabs.Contains("도전과제")==Edition.Tasks&&tabs.Contains("도전과제 관리")==Edition.Tasks&&tabs.Length==(Edition.Full?3:Edition.Tasks?2:1),"기능 탭");
   Assert((form.navOn.Parent!=null)==Edition.Full&&(form.tasksOn.Parent!=null)==Edition.Full,"기능 스위치");
   Assert((form.resetMap.Parent!=null)==Edition.Maps&&(form.delay.Parent!=null)==Edition.Tasks,"제외 버튼");
   Assert(form.adminOn.Parent!=null&&form.autoUpdates.Parent!=null&&form.allowCapture.Parent!=null,"공통 설정");
   Assert(form.versionText.Text==Updater.PublicLabel(),"정식 버전 표시");
   form.ToggleVersion();Assert(form.versionText.Text=="Dev "+Edition.Build,"개발 번호 전환");
   form.ToggleVersion();Assert(form.versionText.Text==Updater.PublicLabel(),"정식 버전 복귀");
   Assert(form.adminOn.Right==form.fontSize.Right&&form.adminOn.Span==form.fontSize.Width,"관리자 권한 및 글자 크기 정렬");
   Assert(form.Text.StartsWith(Edition.Name),"앱 제목");
   using(var menu=form.CreateTrayMenu())
   using(var tray=form.CreateTrayIcon(menu)){
    Assert(form.Icon!=null&&tray.Icon==form.Icon&&tray.Text==Edition.Name,"앱과 트레이 아이콘");
   }
   var s=CornerSwitches.BoxFor(new Rectangle(0,0,2560,1440)).Size;
   for(int i=0;i<6;i++){
    var box=CornerSwitches.Cell(s,i);
    if(!Edition.Full&&(i==1||i==2)){Assert(box.IsEmpty,"제외 클릭 영역");continue;}
    Assert(CornerSwitches.Hit(s,new Point(box.Left+box.Width/2,box.Top+box.Height/2))==i,"버튼 위치");
   }
   if(!Edition.Full){
    form.ToggleCorner(1);form.ToggleCorner(2);
    Assert(form.navOn.Checked==Edition.Maps&&form.tasksOn.Checked==Edition.Tasks,"전용 앱 기능 고정");
   }
   if(Edition.Maps){
    form.DemoMap();form.LoadRanks("2,0,0,1,0");
    Assert(form.route.Best[1].Kind==3,"경로 계산");
   }
   if(Edition.Tasks){
    int formatted=0;
    DataGridViewCellFormattingEventHandler count=(sender,e)=>formatted++;
    form.grid.CellFormatting+=count;
    decimal previous=form.fontSize.Value;
    form.fontSize.Value=previous==20?19:20;
    form.fontSize.Value=previous;
    form.grid.CellFormatting-=count;
    Assert(formatted==0&&form.grid.AutoSizeRowsMode==DataGridViewAutoSizeRowsMode.None,"숨겨진 과제 목록 행 높이 계산 지연");
    Assert(form.grid.Rows.Count>0&&form.choiceLog.Error==""&&form.quickSeason.Text==form.active,"목록 및 기록");
    Assert(form.SeasonLabel(form.active).StartsWith("시즌6 파종된 진화"),"시즌 카오스 이름");
    Assert(form.season.Data.Any(a=>a[2]=="아낌없이 주는"),"과제 조회");
   }
   form.SavePrefs();
   form.LoadPrefs();
   if(!Edition.Full)Assert(form.navOn.Checked==Edition.Maps&&form.tasksOn.Checked==Edition.Tasks,"기능 설정 복원");
   var handle=form.Handle;
   form.ExitProgram();
   Assert(form.IsDisposed,"앱 종료");
  }
  File.WriteAllText(Path.Combine(folder,"EditionPass.txt"),Edition.Info);
 }
}
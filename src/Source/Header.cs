using System;
using System.Drawing;
using System.Windows.Forms;

partial class Guide {
 static readonly Color Mint=Color.FromArgb(216,244,240),DarkMint=Color.FromArgb(0,88,77);
 bool showBuild;
 readonly Label versionText=new Label{ForeColor=Color.White,TextAlign=ContentAlignment.MiddleRight,AutoEllipsis=true};
 void ToggleVersion(){showBuild=!showBuild;updateVersionLabel();}
 static int TrackWidth(Guide ui){return 2*ui.Px(24);}
 class HeaderSwitch:CheckBox{
  internal bool RightSide;
  internal int Span=48;
  internal Rectangle Track{get{return new Rectangle(RightSide?Width-Span:0,(Height-Span/2)/2,Span,Span/2);}}
  public HeaderSwitch(){
   SetStyle(ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
   Cursor=Cursors.Hand;BackColor=Navy;ForeColor=Color.White;
  }
  protected override void OnPaint(PaintEventArgs e){
   var g=e.Graphics;g.Clear(BackColor);
   g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
   var box=Track;int h=box.Height,p=Math.Max(2,h/10),gap=Math.Max(4,h/3);
   Color ink=Checked?Teal:Color.FromArgb(101,118,136);
   using(var path=Round(box,h/2f))
   using(var b=new SolidBrush(ink))g.FillPath(b,path);
   g.FillEllipse(Brushes.White,box.X+p+(Checked?Span-h:0),box.Y+p,h-2*p,h-2*p);
   var label=new Rectangle(RightSide?0:Span+gap,0,Math.Max(1,Width-Span-gap),Height);
   bool master=this is MasterSwitch;
   TextRenderer.DrawText(g,Text,Font,label,master?ink:ForeColor,LineFlags|(master?TextFormatFlags.Right:TextFormatFlags.Left));
   if(Focused&&ShowFocusCues)ControlPaint.DrawFocusRectangle(g,ClientRectangle,ForeColor,BackColor);
  }
 }
 sealed class HeaderPanel:Panel{
  readonly Guide ui;
  readonly Label settings=L("설정"),unit=L("초"),size=L("글자 크기");
  readonly Label help=new Label{AccessibleName="도움말 (준비 중)",Enabled=false};
  int left,right;
  internal HeaderPanel(Guide owner){
   ui=owner;Dock=DockStyle.Fill;Margin=Padding.Empty;BackColor=Navy;ForeColor=Color.White;
   AutoSize=true;AutoSizeMode=AutoSizeMode.GrowAndShrink;DoubleBuffered=true;
   Controls.AddRange(new Control[]{settings,size,help});
   if(Edition.Tasks)Controls.Add(unit);
   help.Paint+=delegate(object sender,PaintEventArgs e){
    int d=help.Width-3;
    e.Graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
    e.Graphics.DrawEllipse(Pens.LightSteelBlue,1,1,d,d);
    TextRenderer.DrawText(e.Graphics,"?",Font,help.ClientRectangle,Color.LightSteelBlue,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
   };
   foreach(var c in new[]{ui.autoSave,ui.startInTray,ui.skipLiveWarning,ui.allowCapture,ui.autoUpdates,ui.adminOn})c.AutoSize=false;
   ui.adminOn.RightSide=true;
  }
  int Row{get{return Math.Max(ui.Px(32),Math.Max(ui.fontSize.Height+ui.Px(2),Font.Height+ui.Px(8)));}}
  int T(string text){return TextRenderer.MeasureText(text,Font).Width;}
  int LeftWidth{get{return TextRenderer.MeasureText(ui.title.Text,ui.heading??Font).Width+T("Dev "+Edition.Build)+ui.Px(46);}}
  int RightWidth{get{return Math.Max(T("관리자 권한"),T("글자 크기"))+TrackWidth(ui)+ui.Px(39);}}
  int DelayWidth{get{return Math.Max(ui.Px(50),TextRenderer.MeasureText("88888".Substring(0,Math.Min(5,ui.delay.Value.ToString().Length)),Font).Width+SystemInformation.VerticalScrollBarWidth+ui.Px(5));}}
  int ToggleSpace{get{return TrackWidth(ui)+ui.Px(10);}}
  int CheckWidth{get{return T("지금 확인")+ui.Px(26);}}
  int MainWidth{get{
   int value=Math.Max(T(ui.autoUpdates.Text)+ui.Px(25)+CheckWidth,T(ui.skipLiveWarning.Text));
   if(Edition.Tasks)value=Math.Max(value,T(ui.autoSave.Text)+DelayWidth+T("초")+ui.Px(8));
   return ToggleSpace+value;
  }}
  int LastWidth{get{return ToggleSpace+Math.Max(T(ui.startInTray.Text),T(ui.allowCapture.Text));}}
  int CenterWidth{get{return MainWidth+LastWidth+ui.Px(40);}}
  int Extra{get{return Math.Max(0,(ui.heading??Font).Height+ui.Px(3)-Row);}}
  bool Compact(int w){
   int min=Edition.Tasks?Math.Min(LeftWidth,2*Math.Max(((StyledButton)ui.liveButton).ContentWidth,((StyledButton)ui.resetMap).ContentWidth)+ui.Px(44)):LeftWidth;
   return w<min+CenterWidth+RightWidth;
  }
  public override Size GetPreferredSize(Size proposed){
   int w=proposed.Width;if(w<200||w>30000)w=Parent==null?Width:Parent.ClientSize.Width;
   return new Size(w,Row*((Compact(w)?6:4)-(Edition.Tasks?0:1))+ui.Px(14)+(Compact(w)?Extra:0));
  }
  protected override void OnLayout(LayoutEventArgs e){
   base.OnLayout(e);
   if(ui==null||ui.uiFont==null||Controls["checkUpdate"]==null||Width<200)return;
   Func<int,int> px=ui.Px;
   int w=ClientSize.Width,p=px(14),r=Row,y=px(7);
   bool compact=Compact(w);
   left=compact?w/2:Math.Min(Math.Max(LeftWidth,px(370)),w-RightWidth-CenterWidth);
   right=compact?left:w-RightWidth;
   int a=left-2*p,mid=compact?p:left+p,top=compact?y+2*r+Extra:y;
   int end=compact?w-p:right-p;
   int col=Math.Min(end-LastWidth,mid+Math.Max(MainWidth+px(12),(int)((end-mid)*.60)));
   int span=TrackWidth(ui);
   foreach(HeaderSwitch c in new[]{ui.autoSave,ui.startInTray,ui.skipLiveWarning,ui.allowCapture,ui.autoUpdates,ui.adminOn})c.Span=span;
   int name=TextRenderer.MeasureText(ui.title.Text,ui.heading).Width+px(3);
   bool stacked=!compact&&left<LeftWidth;
   int by=compact?y+r+Extra:Edition.Tasks?y+2*r:y+r+r/2,bh=compact?r:r+px(10);
   if(stacked){
    ui.title.SetBounds(p,y,name,ui.heading.Height);
    ui.versionText.SetBounds(p,ui.title.Bottom,a,by-ui.title.Bottom);
   }else{
    ui.title.SetBounds(p,y,name,by-y);
    ui.versionText.SetBounds(p+name,y,Math.Max(1,a-name),ui.title.Height);
   }

   ui.liveButton.SetBounds(p,by,Edition.Maps?a/2-px(3):a,bh);
   if(Edition.Maps)ui.resetMap.SetBounds(p+a/2+px(3),by,a-a/2-px(3),bh);
   settings.SetBounds(mid,top,TextRenderer.MeasureText("설정",Font).Width+px(4),r);
   help.SetBounds(settings.Right,top+px(2),r-px(4),r-px(4));
   ui.autoUpdates.SetBounds(mid,top+r,ToggleSpace+T(ui.autoUpdates.Text),r);
   Controls["checkUpdate"].SetBounds(ui.autoUpdates.Right+px(23),top+r,CheckWidth,r);
   ui.skipLiveWarning.SetBounds(mid,top+2*r,col-mid,r);
   int bottom=Edition.Tasks?3:2;
   ui.startInTray.SetBounds(col,top+(bottom-1)*r,end-col,r);
   ui.allowCapture.SetBounds(col,top+bottom*r,end-col,r);
   if(Edition.Tasks){
    ui.autoSave.SetBounds(mid,top+3*r,ToggleSpace+T(ui.autoSave.Text),r);
    ui.delay.SetBounds(ui.autoSave.Right,top+3*r+(r-ui.delay.Height)/2,DelayWidth,ui.delay.Height);
    unit.SetBounds(ui.delay.Right+px(3),top+3*r,T("초")+px(3),r);
   }
   int ay=compact?y:y+(bottom-1)*r;
   ui.adminOn.SetBounds(right+p,ay,w-right-p*2,r);
   size.SetBounds(right+p,ay+r,w-right-p*2-span,r);
   ui.fontSize.SetBounds(w-p-span,ay+r+(r-ui.fontSize.Height)/2,span,ui.fontSize.Height);
   settings.Font=ui.bold;Invalidate();
  }
  protected override void OnPaint(PaintEventArgs e){
   base.OnPaint(e);
   using(var line=new Pen(Color.FromArgb(110,143,161))){
    int bottom=Compact(Width)?Row*2+Extra+ui.Px(7):Height-ui.Px(10);
    var check=Controls["checkUpdate"];
    if(check!=null)e.Graphics.DrawLine(line,check.Left-ui.Px(13),check.Top+ui.Px(6),check.Left-ui.Px(13),check.Bottom-ui.Px(6));
    e.Graphics.DrawLine(line,left,ui.Px(9),left,bottom);
    e.Graphics.DrawLine(line,right,ui.Px(9),right,bottom);
   }
  }
 }
}

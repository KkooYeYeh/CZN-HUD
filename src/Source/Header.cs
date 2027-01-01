using System;
using System.Drawing;
using System.Windows.Forms;

partial class Guide {
 static readonly Color Mint=Palette.B01.C("bg"),DarkMint=Palette.B01.C("text");
 // Owner-drawn children must repaint their own buffer even when only the switch invalidates.
 static void PaintSurface(Control c,Graphics g){
  var panel=c.Parent as HeaderPanel;
  if(panel!=null)panel.DrawSurface(g,c.Bounds);
  else g.Clear(c.Parent==null?Color.White:c.Parent.BackColor);
 }
 // Align the visible glyphs, not the extra left/right bearings added by WinForms labels.
 sealed class HeaderText:Label{
  readonly bool right;
  Rectangle ink;
  const TextFormatFlags Flags=TextFormatFlags.NoPadding|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix;
  internal HeaderText(string text,bool alignRight){
   right=alignRight;Text=text;ForeColor=Color.White;BackColor=Color.Transparent;
   SetStyle(ControlStyles.UserPaint|ControlStyles.ResizeRedraw|ControlStyles.OptimizedDoubleBuffer,true);
  }
  protected override void OnTextChanged(EventArgs e){ink=Rectangle.Empty;base.OnTextChanged(e);}
  protected override void OnFontChanged(EventArgs e){ink=Rectangle.Empty;base.OnFontChanged(e);}
  Rectangle MeasureInk(){
   var size=TextRenderer.MeasureText(Text,Font);
   using(var bmp=new Bitmap(size.Width+8,size.Height+8)){
    using(var g=Graphics.FromImage(bmp)){
     g.Clear(Navy);
     TextRenderer.DrawText(g,Text,Font,new Point(4,4),ForeColor,Navy,Flags);
    }
    int l=bmp.Width,t=bmp.Height,r=-1,b=-1,bg=Navy.ToArgb();
    for(int y=0;y<bmp.Height;y++)for(int x=0;x<bmp.Width;x++){
     if(bmp.GetPixel(x,y).ToArgb()==bg)continue;
     l=Math.Min(l,x);r=Math.Max(r,x);t=Math.Min(t,y);b=Math.Max(b,y);
    }
    return r<0?new Rectangle(Point.Empty,size):new Rectangle(l-4,t-4,r-l+1,b-t+1);
   }
  }
  protected override void OnPaint(PaintEventArgs e){
   PaintSurface(this,e.Graphics);
   if(Text.Length==0)return;
   if(ink.IsEmpty)ink=MeasureInk();
   var start=new Point((right?Width-ink.Width:0)-ink.X,(Height-ink.Height)/2-ink.Y);
   TextRenderer.DrawText(e.Graphics,Text,Font,start,ForeColor,Flags);
  }
 }
 readonly Label versionText=new HeaderText("",true);
 readonly Label buildText=new HeaderText(Edition.DisplayBuild(Edition.Build),true){ForeColor=Palette.B10.C("build")};
 static int TrackWidth(Guide ui){return 2*ui.Px(Palette.B03.I("height"));}
 class HeaderSwitch:CheckBox{
  internal bool RightSide;
  internal int Span=48;
  internal Rectangle Track{get{return new Rectangle(RightSide?Width-Span:0,(Height-Span/2)/2,Span,Span/2);}}
  public HeaderSwitch(){
   SetStyle(ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
   Cursor=SystemPointer.Hand;BackColor=Navy;ForeColor=Color.White;
  }
  protected override void OnPaint(PaintEventArgs e){
   var g=e.Graphics;PaintSurface(this,g);
   g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
   var box=Track;int h=box.Height,p=Math.Max(2,h/10),gap=Math.Max(4,h/3);
   Color ink=!Enabled?Palette.B03.C("disabled"):Checked?Palette.B03.C("on"):Palette.B03.C("off");
   using(var path=Round(box,h/2f))
   using(var b=new SolidBrush(ink))g.FillPath(b,path);
   using(var knob=new SolidBrush(Palette.B03.C(Enabled?"knob":"inactiveKnob")))g.FillEllipse(knob,box.X+p+(Checked?Span-h:0),box.Y+p,h-2*p,h-2*p);
   var label=new Rectangle(RightSide?0:Span+gap,0,Math.Max(1,Width-Span-gap),Height);
   if(Text.Length!=0)TextRenderer.DrawText(g,Text,Font,label,Enabled?ForeColor:Palette.B03.C("muted"),LineFlags|TextFormatFlags.NoPadding);
   if(Focused&&ShowFocusCues)ControlPaint.DrawFocusRectangle(g,ClientRectangle,ForeColor,BackColor);
  }
 }
 // Feature buttons share their checked state with the overlay and season preferences.
 sealed class TrackingButton:CheckBox{
  internal TrackingButton(string label){
   Text=AccessibleName=label;Appearance=Appearance.Button;FlatStyle=FlatStyle.Flat;
   Cursor=SystemPointer.Hand;AutoSize=false;Margin=Padding.Empty;ForeColor=Color.White;
   SetStyle(ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
  }
  internal Color Face{get{return Checked?Palette.B09.C("on"):Palette.B09.C("off");}}
  protected override void OnCheckedChanged(EventArgs e){base.OnCheckedChanged(e);Invalidate();}
  protected override void OnPaint(PaintEventArgs e){
   if(Width<4||Height<4)return;
   var g=e.Graphics;PaintSurface(this,g);g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
   var bg=Enabled?Face:Palette.B09.C("disabled");
   var fg=Enabled?Palette.B09.C("text"):Palette.B09.C("muted");
   using(var path=Round(new Rectangle(0,0,Width-1,Height-1),Math.Max(3,Height/14f)))
   using(var brush=new SolidBrush(bg)){
    g.FillPath(brush,path);
    if(Enabled&&ClientRectangle.Contains(PointToClient(MousePosition)))using(var pen=new Pen(Palette.B09.C("hover")))g.DrawPath(pen,path);
   }
   TextRenderer.DrawText(g,Text,Font,ClientRectangle,fg,LineFlags|TextFormatFlags.HorizontalCenter);
   if(Focused&&ShowFocusCues)ControlPaint.DrawFocusRectangle(g,Rectangle.Inflate(ClientRectangle,-4,-4),fg,bg);
  }
 }
 readonly TimeButton saveTime=new TimeButton();
 sealed class TimeButton:Button{
  internal int ContentWidth{get{return TextRenderer.MeasureText(Text,Font,Size.Empty,TextFormatFlags.NoPadding).Width+Height/2+2;}}
  internal TimeButton(){
   AccessibleName=Assets.T("HudEdit");Name="editDelay";Cursor=SystemPointer.Hand;
   FlatStyle=FlatStyle.Flat;BackColor=Color.Transparent;ForeColor=Palette.B10.C("text");
   SetStyle(ControlStyles.UserPaint|ControlStyles.ResizeRedraw|ControlStyles.OptimizedDoubleBuffer,true);
  }
  protected override void OnPaint(PaintEventArgs e){
   var color=Enabled?ForeColor:Palette.B03.C("muted");
   int side=Math.Max(9,Height/2),p=side/4,x=Width-side-2,y=(Height-side)/2;
   var g=e.Graphics;PaintSurface(this,g);
   TextRenderer.DrawText(g,Text,Font,new Rectangle(0,0,x,Height),color,LineFlags|TextFormatFlags.NoPadding);
   g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
   using(var pen=new Pen(color,Math.Max(1,side/11f))){
    g.DrawLines(pen,new[]{new Point(x+2*p,y+p),new Point(x,y+p),new Point(x,y+side),new Point(x+side-p,y+side),new Point(x+side-p,y+2*p)});
    g.DrawLines(pen,new[]{new Point(x+side-2*p,y),new Point(x+side,y),new Point(x+side,y+2*p)});
    g.DrawLine(pen,x+p,y+side-p,x+side,y);
   }
   if(Focused&&ShowFocusCues)ControlPaint.DrawFocusRectangle(g,ClientRectangle);
  }
 }
 sealed class HeaderPanel:Panel{
  readonly Guide ui;
  readonly Label settings=L(Assets.T("Header509"));
  readonly HeaderSwitch[] switches;
  readonly Bitmap original;
  Bitmap scaled;
  int left;
  internal HeaderPanel(Guide owner){
   ui=owner;Dock=DockStyle.Fill;Margin=Padding.Empty;BackColor=Navy;ForeColor=Color.White;
   AutoSize=true;AutoSizeMode=AutoSizeMode.GrowAndShrink;DoubleBuffered=true;
   try{
    var file=Updater.Local(Updater.Root,"DB/Header.png");
    if(System.IO.File.Exists(file)){
     using(var stream=new System.IO.FileStream(file,System.IO.FileMode.Open,System.IO.FileAccess.Read,System.IO.FileShare.ReadWrite|System.IO.FileShare.Delete))
     using(var image=Image.FromStream(stream,false,true))original=new Bitmap(image);
    }
   }catch(Exception ex){
    if(!(ex is System.IO.IOException||ex is System.IO.InvalidDataException||ex is UnauthorizedAccessException||
     ex is ArgumentException||ex is System.Runtime.InteropServices.ExternalException||ex is OutOfMemoryException))throw;
    System.Diagnostics.Trace.WriteLine(ex.Message);
   }
   settings.ForeColor=Palette.B10.C("text");settings.Name="settings";settings.BackColor=Color.Transparent;
   Controls.Add(settings);
   switches=new[]{(HeaderSwitch)ui.autoUpdates,(HeaderSwitch)ui.skipLiveWarning,(HeaderSwitch)ui.autoSave,ui.adminOn,ui.closeToTray,(HeaderSwitch)ui.startInTray};
   foreach(var c in switches){c.ForeColor=Palette.B10.C("text");c.AutoSize=false;c.RightSide=true;c.BackColor=Color.Transparent;}
  }
  protected override void Dispose(bool disposing){
   if(disposing){if(scaled!=null)scaled.Dispose();if(original!=null)original.Dispose();}
   base.Dispose(disposing);
  }
  protected override void OnSizeChanged(EventArgs e){
   base.OnSizeChanged(e);
   Invalidate(true);
  }
  protected override void OnPaintBackground(PaintEventArgs e){DrawSurface(e.Graphics,ClientRectangle);}
  internal void DrawSurface(Graphics target,Rectangle area){
   using(var fill=new SolidBrush(Navy))target.FillRectangle(fill,0,0,area.Width,area.Height);
   if(original==null||ClientSize.Width<=0||ClientSize.Height<=0)return;
   if(scaled==null||scaled.Size!=ClientSize){
    if(scaled!=null)scaled.Dispose();
    scaled=new Bitmap(ClientSize.Width,ClientSize.Height);
    using(var g=Graphics.FromImage(scaled))
    using(var attr=new System.Drawing.Imaging.ImageAttributes()){
     g.Clear(Navy);
     g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
     g.PixelOffsetMode=System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
     attr.SetWrapMode(System.Drawing.Drawing2D.WrapMode.TileFlipXY);
     // Keep all four corners at the design ratio, allowing for pixel rounding.
     // For other aspect ratios, fill from the center without stretching.
     float w=original.Width,h=original.Height;
     float aspect=ClientSize.Width/(float)ClientSize.Height;
     if(Math.Abs(ClientSize.Width*h/w-ClientSize.Height)>1f){
      if(w/h>aspect)w=h*aspect;
      else h=w/aspect;
     }
     g.DrawImage(original,ClientRectangle,(original.Width-w)/2,(original.Height-h)/2,w,h,GraphicsUnit.Pixel,attr);
    }
   }
   var src=Rectangle.Intersect(area,ClientRectangle);
   if(src.Width<=0||src.Height<=0)return;
   var visible=src;
   visible.Offset(-area.Left,-area.Top);
   target.DrawImage(scaled,visible,src,GraphicsUnit.Pixel);
  }
  int T(string text){return TextRenderer.MeasureText(text,Font).Width;}
  public override Size GetPreferredSize(Size proposed){
   return new Size(1,ui==null?HeaderHeight:(int)Math.Round(HeaderHeight*ui.uiScale,MidpointRounding.AwayFromZero));
  }
  protected override void OnLayout(LayoutEventArgs e){
   base.OnLayout(e);
   if(ui==null||ui.uiFont==null||switches==null||Width<ui.Px(700))return;
   Func<int,int> px=ui.Px;
   int p=px(14),r=px(Palette.B10.I("row")),y=px(7),span=TrackWidth(ui);
   left=Math.Min(px(370),Math.Max(px(326),Width-2*p-px(580)));
   int a=left-2*p,by=px(71),bh=px(Palette.B09.I("height")),gap=px(6);
   int name=TextRenderer.MeasureText(ui.title.Text,ui.heading??Font).Width+px(3);
   int rowHeight=Font.Height,releaseHeight=ui.versionText.Text.Length==0?0:ui.versionText.Font.Height;
   int first=y+(by-y-rowHeight-releaseHeight)/2;
   ui.title.SetBounds(p,y,name,by-y);
   ui.versionText.Visible=releaseHeight>0;
   ui.versionText.SetBounds(p+name,first,a-name,releaseHeight);
   ui.buildText.SetBounds(p+name,first+releaseHeight,a-name,rowHeight);
   int room=a-bh-3*gap,pair=room*3/8;
   ui.liveButton.SetBounds(p,by,room-2*pair,bh);
   ui.navOn.SetBounds(ui.liveButton.Right+gap,by,pair,bh);
   ui.tasksOn.SetBounds(ui.navOn.Right+gap,by,pair,bh);
   ui.resetMap.SetBounds(p+a-bh,by,bh,bh);
   int mid=left+p,gutter=px(20);
   int width=Math.Min(px(280),(Width-p-mid-gutter)/2),col=mid+width+gutter;
   settings.SetBounds(mid,y,T(settings.Text)+px(4),r);
   ui.PlaceLegacy(settings,col);
   for(int i=0;i<switches.Length;i++){
    var c=switches[i];c.Span=span;
    int x=i<3?mid:col,top=y+(i%3+1)*r;
    if(c==ui.autoSave){
     ui.saveTime.SetBounds(x,top,Math.Min(width-span-px(5),T(ui.saveTime.Text)+px(20)),r);
     c.SetBounds(x+width-span,top,span,r);
    }else c.SetBounds(x,top,width,r);
   }
   Invalidate();
  }
  protected override void OnPaint(PaintEventArgs e){
   base.OnPaint(e);
   using(var line=new Pen(Palette.B10.C("divider")))
    e.Graphics.DrawLine(line,left,ui.Px(9),left,Height-ui.Px(10));
   int x=(switches[0].Right+switches[3].Left)/2;
   int top=switches[0].Top+switches[0].Track.Top;
   int bottom=switches[2].Top+switches[2].Track.Bottom;
   using(var line=new Pen(Palette.B10.C("rim"),Math.Max(1,ui.uiScale)))
    e.Graphics.DrawLine(line,x,top,x,bottom-1);
  }
 }
}

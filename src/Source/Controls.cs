using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Linq;

partial class Guide {
 static readonly Color Edge=Palette.B02.C("edge"),Ink=Palette.B02.C("text");
 static readonly Color InactiveInk=Palette.B14.C("text"),InactiveEdge=Palette.B14.C("edge"),
  InactiveSurface=Palette.B14.C("bg"),InactiveHeading=Palette.B14.C("header");
 const TextFormatFlags LineFlags=TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis|TextFormatFlags.VerticalCenter;
 static GraphicsPath Round(Rectangle r,float radius){
  var path=new GraphicsPath();
  float d=Math.Max(1,Math.Min(Math.Min(r.Width,r.Height),radius*2));
  path.AddArc(r.Left,r.Top,d,d,180,90);
  path.AddArc(r.Right-d,r.Top,d,d,270,90);
  path.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);
  path.AddArc(r.Left,r.Bottom-d,d,d,90,90);
  path.CloseFigure();return path;
 }
 static Label SideHeading(string text){
  var label=Caption(text);label.TextAlign=ContentAlignment.MiddleLeft;
  label.Padding=new Padding(10,0,0,0);label.Margin=new Padding(3,2,3,0);return label;
 }
 sealed class SearchBox:Panel{
  readonly TextBox query;
  [System.Runtime.InteropServices.DllImport("user32.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode)]
  static extern IntPtr SendMessage(IntPtr window,int msg,IntPtr showWhenFocused,string cue);
  internal SearchBox(TextBox input){
   DoubleBuffered=true;query=input;input.BorderStyle=BorderStyle.None;
   input.HandleCreated+=delegate{SendMessage(input.Handle,0x1501,IntPtr.Zero,Assets.T("Choices084"));};
   input.Enter+=delegate{Invalidate();};input.Leave+=delegate{Invalidate();};
   Controls.Add(input);Click+=delegate{input.Focus();};
  }
  protected override void OnLayout(LayoutEventArgs e){
   base.OnLayout(e);if(query==null)return;
   query.SetBounds(Height,(Height-query.PreferredHeight)/2,Math.Max(1,Width-Height-5),query.PreferredHeight);
  }
  protected override void OnPaint(PaintEventArgs e){
   base.OnPaint(e);var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
   using(var path=Round(new Rectangle(0,0,Width-1,Height-1),3))
   using(var p=new Pen(!Enabled?InactiveEdge:ContainsFocus?Palette.B12.C("focus"):Palette.B12.C("edge")))g.DrawPath(p,path);
   using(var font=new Font("Segoe MDL2 Assets",Font.Size,GraphicsUnit.Pixel))
    TextRenderer.DrawText(g,"\uE721",font,new Rectangle(0,0,Height,Height),Enabled?Palette.B12.C("text"):InactiveInk,LineFlags|TextFormatFlags.HorizontalCenter);
  }
 }
 sealed class CleanTabs:TabControl{
  public CleanTabs(){
   SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
  }
  protected override void OnSelectedIndexChanged(EventArgs e){base.OnSelectedIndexChanged(e);Invalidate();}
  protected override void OnPaint(PaintEventArgs e){
   var g=e.Graphics;g.Clear(Palette.B08.C("bg"));
   if(TabCount==0)return;
   g.SmoothingMode=SmoothingMode.AntiAlias;
   int h=GetTabRect(0).Bottom;
   using(var border=new Pen(Palette.B08.C("edge"))){
    g.DrawLine(border,0,h,Width,h);
    for(int i=0;i<TabCount;i++){
     var r=GetTabRect(i);bool selected=SelectedIndex==i;
     r.Inflate(-1,-1);
     if(selected){
      var feature=TabPages[i] as FeatureTab;
      Color fill=feature==null?Teal:feature.Toggle.Face;
      using(var face=Round(r,3))using(var b=new SolidBrush(fill))g.FillPath(b,face);
      if(Focused&&ShowFocusCues)ControlPaint.DrawFocusRectangle(g,Rectangle.Inflate(r,-3,-3),Color.White,fill);
     }else g.DrawLine(border,r.Right,5,r.Right,h-5);
     TextRenderer.DrawText(g,TabPages[i].Text,Font,r,Palette.B08.C(selected?"active":"text"),LineFlags|TextFormatFlags.HorizontalCenter);
    }
   }
  }
 }
 // Buffer the selection change before the native combo editor appears.
 // Keep the same button style when the editor takes over the cell.
 class BufferedComboGrid:DataGridView{
  internal BufferedComboGrid(){
   SetStyle(ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);
  }
 }
 // The native list retains keyboard navigation, selection and accessibility.
 sealed class CleanCombo:ComboBox{
  internal Func<string,string> Display;
  internal CleanCombo(){
   // Paint the closed face once. Native hover painting followed by a second
   // pass on the window DC briefly exposed the system button and border.
   DrawMode=DrawMode.OwnerDrawFixed;
   SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|
    ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
   BackColor=Color.White;ForeColor=Ink;IntegralHeight=true;
   SelectedIndexChanged+=delegate{Invalidate();};
   GotFocus+=delegate{Invalidate();};
   LostFocus+=delegate{Invalidate();};
   DropDown+=delegate{Invalidate();};
   DropDownClosed+=delegate{Invalidate();};
  }
  string CaptionAt(int i){
   if(i<0||i>=Items.Count)return "";
   string item=GetItemText(Items[i]);return Display==null?item:Display(item);
  }
  protected override void OnFontChanged(EventArgs e){
   base.OnFontChanged(e);
   ItemHeight=Math.Min(255,Font.Height+Math.Max(3,(int)(Font.Size*.27f)));
  }
  protected override void OnDrawItem(DrawItemEventArgs e){
   if(e.Index<0||(e.State&DrawItemState.ComboBoxEdit)!=0)return;
   bool hot=Enabled&&(e.State&DrawItemState.Selected)!=0;
   using(var b=new SolidBrush(Palette.B12.C(hot?"selected":"bg")))e.Graphics.FillRectangle(b,e.Bounds);
   TextRenderer.DrawText(e.Graphics,CaptionAt(e.Index),Font,Rectangle.Inflate(e.Bounds,-3,0),!Enabled?InactiveInk:Palette.B12.C(hot?"active":"text"),LineFlags);
  }
  protected override void OnPaint(PaintEventArgs e){
   if(Width<10||Height<8)return;
   var g=e.Graphics;
   g.SmoothingMode=SmoothingMode.AntiAlias;
   int h=Height,w=Width,gap=Math.Max(4,h/6),x=w-gap*2-2,y=h/2;
   Color color=Enabled?Palette.B12.C("text"):InactiveInk;
   using(var path=Round(new Rectangle(0,0,w-1,h-1),3))
   using(var bg=new SolidBrush(Enabled?Palette.B12.C("bg"):InactiveSurface))
   using(var edge=new Pen(!Enabled?InactiveEdge:Focused||DroppedDown?Palette.B12.C("focus"):Palette.B12.C("edge"),Math.Max(1,h/34f)))
   using(var p=new Pen(color,Math.Max(1.4f,h/20f))){
    g.FillPath(bg,path);g.DrawPath(edge,path);
    g.DrawLines(p,new[]{new Point(x-gap,y-gap/2),new Point(x,y+gap/2),new Point(x+gap,y-gap/2)});
   }
   TextRenderer.DrawText(g,CaptionAt(SelectedIndex),Font,new Rectangle(gap,0,Math.Max(1,x-3*gap),h),color,LineFlags);
  }
 }
 sealed partial class StyledButton {
  bool hot,down;
  internal bool IconOnly;
  internal float scale=1;
  void DrawIcon(Graphics g,string symbol,Color ink,int start){
   float side=Math.Min(Height-4,Font.Size*1.12f);
   if(symbol=="\uE838"||symbol=="\uE909"||symbol=="\uE72C"||symbol=="\uE7A7"){
    var state=g.Save();
    try{
     g.TranslateTransform(start+(IconSpace-side)/2,(Height-side)/2);g.ScaleTransform(side/20,side/20);
     using(var pen=new Pen(ink,1.8f){LineJoin=LineJoin.Round,StartCap=LineCap.Round,EndCap=LineCap.Round}){
      if(symbol=="\uE838"){
       g.DrawPolygon(pen,new[]{new Point(1,4),new Point(7,4),new Point(10,7),new Point(19,7),new Point(19,17),new Point(1,17)});
       g.DrawLine(pen,1,7,10,7);
      }else if(symbol=="\uE909"){
       g.DrawPolygon(pen,new[]{new Point(1,5),new Point(7,2),new Point(13,5),new Point(19,2),new Point(19,16),new Point(13,19),new Point(7,16),new Point(1,19)});
       g.DrawLine(pen,7,2,7,16);g.DrawLine(pen,13,5,13,19);
      }else if(symbol=="\uE72C"){
       g.DrawArc(pen,2,2,16,16,15,315);g.DrawLines(pen,new[]{new Point(18,1),new Point(18,7),new Point(12,7)});
      }else{
       g.DrawArc(pen,6,5,12,12,-90,180);g.DrawLine(pen,2,5,12,5);g.DrawLine(pen,4,17,12,17);
       g.DrawLines(pen,new[]{new Point(6,1),new Point(2,5),new Point(6,9)});
      }
     }
    }finally{g.Restore(state);}
    return;
   }
   using(var iconFont=new Font("Segoe MDL2 Assets",Font.Size*1.04f,GraphicsUnit.Pixel))
    TextRenderer.DrawText(g,symbol,iconFont,new Rectangle(start,0,IconSpace-2,Height),ink,LineFlags|TextFormatFlags.NoPadding|TextFormatFlags.HorizontalCenter);
  }
  protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);hot=true;Invalidate();}
  protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hot=false;Invalidate();}
  protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);down=true;Invalidate();}
  protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);down=false;Invalidate();}
  protected override void OnMouseCaptureChanged(EventArgs e){base.OnMouseCaptureChanged(e);down=false;Invalidate();}
  Palette FaceStyle{get{return Primary?(TopBar?Palette.B20:Palette.B01):Palette.B02;}}
  internal int IconSpace{get{return icons.ContainsKey(Text)?(int)Math.Round(Font.Size*1.32):0;}}
  internal int ContentWidth{get{return IconOnly?IconSpace:TextRenderer.MeasureText(Text,Font).Width+IconSpace;}}
  public override Size GetPreferredSize(Size proposed){
   return new Size(ContentWidth+(int)Math.Round(scale*2*(Primary?Palette.B01:Palette.B02).I("pad")),Math.Max((int)Math.Round((Primary?Palette.B01:Palette.B02).I("height")*scale),Font.Height+(int)Math.Round(scale*13)));
  }
  protected override void OnPaint(PaintEventArgs e){
   if(Width<4||Height<4)return;
   var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
   PaintSurface(this,g);
   Color background=Enabled?BackColor:InactiveSurface,ink=Enabled?ForeColor:InactiveInk;
   bool dark=TopBar&&Primary;
   if(hot&&Enabled)background=dark?(down?Palette.B20.C("pressed"):Palette.B20.C("bg")):(down?Palette.B21.C("pressed"):Palette.B21.C("hover"));
   float stroke=Math.Max(1,scale*(Primary?Palette.B01:Palette.B02).I("stroke"));
   using(var path=Round(new Rectangle(0,0,Width-1,Height-1),Math.Max(3,scale*3)))
   using(var brush=new SolidBrush(background))
   using(var pen=new Pen(!Enabled?InactiveEdge:hot?Palette.B21.C("edge"):FlatAppearance.BorderColor,stroke)){
    g.FillPath(brush,path);g.DrawPath(pen,path);
   }
   var rect=ClientRectangle;rect.Inflate(-2,0);
   string symbol;
   if(icons.TryGetValue(Text,out symbol)){
    int start=Math.Max(1,(Width-ContentWidth)/2);
    DrawIcon(g,symbol,ink,start);
    rect.X=start+IconSpace;rect.Width=Math.Max(1,Width-rect.X-1);
    if(!IconOnly)TextRenderer.DrawText(g,Text,Font,rect,ink,LineFlags);
   }else TextRenderer.DrawText(g,Text,Font,rect,ink,LineFlags|TextFormatFlags.HorizontalCenter);
   if(Focused&&ShowFocusCues)ControlPaint.DrawFocusRectangle(g,Rectangle.Inflate(ClientRectangle,-4,-4),ink,background);
  }
  internal void Style(Font basis,float factor){
   scale=factor;
   BackColor=FaceStyle.C("bg");
   ForeColor=FaceStyle.C("text");
   FlatAppearance.BorderColor=FaceStyle.C("edge");
   Padding=Padding.Empty;
   Margin=new Padding((int)(factor*3),(int)(factor*2),(int)(factor*3),(int)(factor*2));
   bool heavy=(TopBar||FaceStyle.I("bold")==1)&&basis.Unit==GraphicsUnit.Pixel;
   if(heavy?(owned==null||owned.Size!=basis.Size):owned!=null){
    var prev=owned;owned=heavy?new Font(basis,FontStyle.Bold):null;
    Font=owned;
    if(prev!=null)prev.Dispose();
   }
   Invalidate();
  }
 }
}

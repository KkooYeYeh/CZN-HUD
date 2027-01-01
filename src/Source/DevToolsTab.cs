using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

partial class Guide {
 static string devRoot{get{return Path.Combine(Home,"_Dev");}}
 static string devBin{get{return Path.Combine(devRoot,"_DevTools");}}
 TabPage toolsPage;
 string toolStamp="";
 static bool PlainDirectory(string dir){
  return Directory.Exists(dir)&&(File.GetAttributes(dir)&FileAttributes.ReparsePoint)==0;
 }
 static FileInfo[] ToolFiles(){
  try{
   if(PlainDirectory(devRoot)&&PlainDirectory(devBin))
    return new DirectoryInfo(devBin).EnumerateFiles("*.exe",SearchOption.TopDirectoryOnly)
     .Where(f=>f.Extension.Equals(".exe",StringComparison.OrdinalIgnoreCase)&&
       (f.Attributes&(FileAttributes.ReparsePoint|FileAttributes.Hidden|FileAttributes.System))==0)
     .OrderBy(f=>f.Name,StringComparer.CurrentCultureIgnoreCase).ToArray();
  }catch(IOException){}catch(UnauthorizedAccessException){}
  return new FileInfo[0];
 }
 static string ToolId(FileInfo f){return f.FullName+"|"+f.Length+"|"+f.LastWriteTimeUtc.Ticks;}
 void RunDeveloperTool(string stamp){
  var f=ToolFiles().FirstOrDefault(x=>ToolId(x)==stamp);
  if(f==null){RefreshDevTools();throw new IOException(Assets.T("DevToolsRefresh"));}
  if(CornerSwitches.IsAdmin){
   dynamic desktop=DesktopShell();
   desktop.ShellExecute(f.FullName,"",devBin,"open",1);
  }else{
   using(Process.Start(new ProcessStartInfo(f.FullName){WorkingDirectory=devBin,UseShellExecute=false})){}
  }
 }
 Button ToolButton(string title,Action run,Bitmap original){
  var button=new Button{AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,
   Text=title,UseMnemonic=false,TextImageRelation=TextImageRelation.ImageBeforeText,
   TextAlign=ContentAlignment.MiddleCenter,Tag=original,ForeColor=Palette.B18.C("text"),
   FlatStyle=FlatStyle.Flat,BackColor=Palette.B18.C("bg"),Cursor=SystemPointer.Hand};
  button.FlatAppearance.BorderColor=Palette.B18.C("edge");
  button.FlatAppearance.MouseOverBackColor=Palette.B18.C("hover");
  button.Disposed+=delegate{if(button.Image!=null)button.Image.Dispose();if(original!=null)original.Dispose();};
  button.Click+=delegate{try{run();}catch(Exception e){Error(e);}};
  return button;
 }
 static Bitmap RestartIcon(int side){
  var icon=new Bitmap(side,side);
  using(var g=Graphics.FromImage(icon))
  using(var pen=new Pen(Color.White,2)){
   g.Clear(Navy);
   g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
   g.ScaleTransform(side/26f,side/26f);
   pen.LineJoin=System.Drawing.Drawing2D.LineJoin.Round;
   g.DrawArc(pen,5,5,16,16,15,315);
   g.DrawLines(pen,new[]{new Point(21,4),new Point(21,10),new Point(15,10)});
  }
  return icon;
 }
 void ScaleDevTools(){
  if(toolsPage==null)return;
  toolsPage.Padding=new Padding(Px(12));
  int side=Px(Palette.B18.I("icon"));
  foreach(Button button in toolsPage.Controls[0].Controls){
   button.Padding=Scaled(new Padding(12,7,12,7));
   button.Margin=new Padding(Px(5));
   button.MinimumSize=new Size(Px(Palette.B18.I("width")),Px(Palette.B18.I("height")));
   var previous=button.Image;
   if(previous!=null&&previous.Width==side)continue;
   var original=button.Tag as Bitmap;
   button.Image=original==null?RestartIcon(side):new Bitmap(original,side,side);
   if(previous!=null)previous.Dispose();
  }
 }
 void RefreshDevTools(){
  if(Disposing||IsDisposed)return;
  var files=ToolFiles();
  string stamp=String.Join("\n",files.Select(ToolId));
  if(stamp==toolStamp)return;
  bool selected=toolsPage!=null&&tabs.SelectedTab==toolsPage;
  if(toolsPage!=null){
   tabs.TabPages.Remove(toolsPage);toolsPage.Dispose();toolsPage=null;
  }
  toolStamp=stamp;
  if(files.Length==0)return;
  toolsPage=new TabPage(Assets.T("DevToolsTab")){BackColor=Light,Padding=new Padding(Px(12))};
  var list=new FlowLayoutPanel{Dock=DockStyle.Fill,BackColor=Light,AutoScroll=true,WrapContents=true};
  foreach(var file in files){
   var id=ToolId(file);
   Bitmap original;
   try{
    using(var icon=Icon.ExtractAssociatedIcon(file.FullName)??SystemIcons.Application)
     original=icon.ToBitmap();
   }catch(Exception){original=SystemIcons.Application.ToBitmap();}
   list.Controls.Add(ToolButton(Path.GetFileNameWithoutExtension(file.Name),()=>RunDeveloperTool(id),original));
  }
  list.Controls.Add(ToolButton(Assets.T("DevToolsRestart"),()=>RestartHud("tools"),null));
  toolsPage.Controls.Add(list);ScaleDevTools();tabs.TabPages.Add(toolsPage);
  if(selected)tabs.SelectedTab=toolsPage;
 }
 void SetupDevTools(){
  var refresh=new Timer{Interval=2500};
  Activated+=delegate{RefreshDevTools();if(Directory.Exists(devRoot))refresh.Start();};
  Deactivate+=delegate{refresh.Stop();};
  refresh.Tick+=delegate{RefreshDevTools();};
  Disposed+=delegate{refresh.Dispose();};
 }
}

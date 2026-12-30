using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Runtime.InteropServices;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
[assembly:System.Reflection.AssemblyTitle(Edition.Name)]
[assembly:System.Reflection.AssemblyProduct(Edition.Name)]
#if ACHV
[assembly:System.Reflection.AssemblyVersion(Edition.Achv+".0")]
#elif !FULL
[assembly:System.Reflection.AssemblyVersion(Edition.Navi+".0")]
#endif
sealed class TileProfile{
 public bool SeasonMeals{get{return true;}}
 public readonly int Badge,Meal,Diamond;
 public static readonly int[] Kinds={9,8,7,3,2,4};
 public TileProfile(int badge=9,int meal=8,int diamond=7){
  Badge=badge;Meal=meal;Diamond=diamond;
  if(!new[]{badge,meal,diamond}.All(Kinds.Contains))throw new InvalidDataException("타일 종류를 확인하세요.");
 }
 public static TileProfile Open(string dir){
  string file=Path.Combine(dir,"Tiles.txt");
  if(!File.Exists(file))return new TileProfile();
  var a=File.ReadAllText(file).Trim().Split(',').Select(Int32.Parse).ToArray();
  return new TileProfile(a[0],a[1],a[2]);
 }
 public string Save(){return Badge+","+Meal+","+Diamond;}
}

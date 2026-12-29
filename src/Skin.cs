using System;
using System.Drawing;
using System.Collections.Generic;
sealed class Skin {
 readonly Dictionary<string,Color> colors=new Dictionary<string,Color>();
 readonly Dictionary<string,int> values=new Dictionary<string,int>();
 internal Color C(string key){return colors[key];}
 internal int I(string key){return values[key];}
 internal float K(string key){return values[key]/100f;}
 internal int Scale(int value){return (int)Math.Round(value*K("scale"));}
 internal FontStyle Weight{get{return I("bold")==1?FontStyle.Bold:FontStyle.Regular;}}
 internal Color Fill(Color color,string key="transparency"){
  return Color.FromArgb((255*(100-I(key))+50)/100,color);
 }
 static readonly Dictionary<string,Skin> current=new Dictionary<string,Skin>();
 static Skin(){
  Skin s;
  s=current["B07"]=new Skin();
  s.colors["bg"]=Color.FromArgb(unchecked((int)0xFF0F1826));
  s.colors["text"]=Color.FromArgb(unchecked((int)0xFFB0C4DE));
  s=current["O01"]=new Skin();
  s.colors["on"]=Color.FromArgb(unchecked((int)0xFFA134FF));
  s.colors["off"]=Color.FromArgb(unchecked((int)0xFF005547));
  s.colors["active"]=Color.FromArgb(unchecked((int)0xFFF0DAFF));
  s.colors["normal"]=Color.FromArgb(unchecked((int)0xFF84CDB6));
  s.colors["lit"]=Color.FromArgb(unchecked((int)0xFFD392FF));
  s.colors["edge"]=Color.FromArgb(unchecked((int)0xFF248F77));
  s.values["transparency"]=30;
  s.values["stroke"]=1;
  s.values["font"]=100;
  s.values["bold"]=1;
  s.values["scale"]=100;
  s.values["widthScale"]=100;
  s.values["spacing"]=100;
  s=current["O02"]=new Skin();
  s.colors["bg"]=Color.FromArgb(unchecked((int)0xFFB41E2E));
  s.colors["edge"]=Color.FromArgb(unchecked((int)0xFFF65B68));
  s.colors["gear"]=Color.FromArgb(unchecked((int)0xFF005547));
  s.colors["rim"]=Color.FromArgb(unchecked((int)0xFF248F77));
  s.colors["text"]=Color.FromArgb(unchecked((int)0xFFFFFFFF));
  s.values["transparency"]=30;
  s.values["stroke"]=1;
  s.values["icon"]=100;
  s=current["N01"]=new Skin();
  s.colors["on"]=Color.FromArgb(unchecked((int)0xFF003E50));
  s.colors["off"]=Color.FromArgb(unchecked((int)0xFF001622));
  s.colors["lit"]=Color.FromArgb(unchecked((int)0xFF00E8F3));
  s.colors["edge"]=Color.FromArgb(unchecked((int)0xFF005474));
  s.colors["text"]=Color.FromArgb(unchecked((int)0xFFFFFFFF));
  s.colors["flame"]=Color.FromArgb(unchecked((int)0xFFD892FF));
  s.values["lockedTransparency"]=7;
  s.values["transparency"]=30;
  s.values["border"]=100;
  s.values["font"]=100;
  s.values["bold"]=0;
  s=current["N02"]=new Skin();
  s.colors["on"]=Color.FromArgb(unchecked((int)0xFF003E50));
  s.colors["off"]=Color.FromArgb(unchecked((int)0xFF001622));
  s.colors["lit"]=Color.FromArgb(unchecked((int)0xFF00E8F3));
  s.colors["edge"]=Color.FromArgb(unchecked((int)0xFF005474));
  s.colors["active"]=Color.FromArgb(unchecked((int)0xFFFFFFFF));
  s.colors["normal"]=Color.FromArgb(unchecked((int)0xFFFFFFFF));
  s.colors["muted"]=Color.FromArgb(unchecked((int)0xFFADB6BF));
  s.values["transparency"]=30;
  s.values["border"]=100;
  s.values["font"]=100;
  s.values["bold"]=0;
  s.values["scale"]=100;
  s=current["N03"]=new Skin();
  s.colors["bg"]=Color.FromArgb(unchecked((int)0xFF001622));
  s.colors["on"]=Color.FromArgb(unchecked((int)0xFF30EFD2));
  s.colors["off"]=Color.FromArgb(unchecked((int)0xFFFFD57E));
  s.colors["text"]=Color.FromArgb(unchecked((int)0xFFFFFFFF));
  s.colors["divider"]=Color.FromArgb(unchecked((int)0xFF18D6D5));
  s.colors["lit"]=Color.FromArgb(unchecked((int)0xFF00E8F3));
  s.colors["outline"]=Color.FromArgb(unchecked((int)0xFF020819));
  s.values["transparency"]=30;
  s.values["stroke"]=1;
  s.values["stripe"]=3;
  s.values["font"]=17;
  s.values["bold"]=0;
  s.values["pad"]=16;
  s.values["gap"]=22;
  s.values["height"]=36;
  s=current["N04"]=new Skin();
  s.colors["text"]=Color.FromArgb(unchecked((int)0xFFE9D1FF));
  s.colors["flame"]=Color.FromArgb(unchecked((int)0xFFD892FF));
  s.colors["done"]=Color.FromArgb(unchecked((int)0xFF7DFFDC));
  s.colors["warn"]=Color.FromArgb(unchecked((int)0xFFFFD57E));
  s.values["icon"]=100;
  s=current["N05"]=new Skin();
  s.colors["bg"]=Color.FromArgb(unchecked((int)0xFF0A0203));
  s.colors["tieBg"]=Color.FromArgb(unchecked((int)0xFF010907));
  s.colors["secondBg"]=Color.FromArgb(unchecked((int)0xFF0A0601));
  s.colors["first"]=Color.FromArgb(unchecked((int)0xFFFF4652));
  s.colors["tie"]=Color.FromArgb(unchecked((int)0xFF4AF6C7));
  s.colors["second"]=Color.FromArgb(unchecked((int)0xFFFFC357));
  s.colors["text"]=Color.FromArgb(unchecked((int)0xFFFFFFFF));
  s.colors["outline"]=Color.FromArgb(unchecked((int)0xFF020819));
  s.values["transparency"]=30;
  s.values["stroke"]=2;
  s.values["stripe"]=3;
  s.values["font"]=17;
  s.values["bold"]=0;
  s.values["pad"]=18;
  s.values["gap"]=9;
  s.values["height"]=36;
  s=current["N06"]=new Skin();
  s.colors["bg"]=Color.FromArgb(unchecked((int)0xFF001622));
  s.colors["first"]=Color.FromArgb(unchecked((int)0xFFFF5863));
  s.colors["tie"]=Color.FromArgb(unchecked((int)0xFF30EFD2));
  s.colors["second"]=Color.FromArgb(unchecked((int)0xFFFFC357));
  s.colors["text"]=Color.FromArgb(unchecked((int)0xFFFFFFFF));
  s.colors["divider"]=Color.FromArgb(unchecked((int)0xFF18D6D5));
  s.colors["outline"]=Color.FromArgb(unchecked((int)0xFF020819));
  s.values["transparency"]=30;
  s.values["stroke"]=1;
  s.values["stripe"]=3;
  s.values["font"]=14;
  s.values["bold"]=0;
  s.values["pad"]=9;
  s.values["gap"]=6;
  s.values["height"]=28;
  s=current["N07"]=new Skin();
  s.colors["first"]=Color.FromArgb(unchecked((int)0xFFFF4652));
  s.colors["tie"]=Color.FromArgb(unchecked((int)0xFF4AF6C7));
  s.colors["second"]=Color.FromArgb(unchecked((int)0xFFFFC357));
  s.colors["shadow"]=Color.FromArgb(unchecked((int)0xFF030D1A));
  s.values["stroke"]=4;
  s.values["thin"]=3;
  s.values["arm"]=21;
  s=current["N08"]=new Skin();
  s.colors["first"]=Color.FromArgb(unchecked((int)0xFF14E78F));
  s.colors["core"]=Color.FromArgb(unchecked((int)0xFF004D31));
  s.colors["second"]=Color.FromArgb(unchecked((int)0xFFFFAC45));
  s.colors["link"]=Color.FromArgb(unchecked((int)0xFF8FAABF));
  s.colors["shadow"]=Color.FromArgb(unchecked((int)0xFF020D0A));
  s.values["stroke"]=4;
  s.values["rail"]=2;
  s.values["thin"]=4;
  s.values["linkWidth"]=2;
  s.values["opacity"]=70;
  s.values["contact"]=15;
  s=current["N09"]=new Skin();
  s.colors["bg"]=Color.FromArgb(unchecked((int)0xFF03221F));
  s.colors["edge"]=Color.FromArgb(unchecked((int)0xFF50F2CE));
  s.colors["text"]=Color.FromArgb(unchecked((int)0xFFFFFFFF));
  s.values["transparency"]=30;
  s.values["stroke"]=2;
  s.values["font"]=100;
  s.values["bold"]=0;
  s.values["scale"]=100;
  s=current["N10"]=new Skin();
  s.colors["bg"]=Color.FromArgb(unchecked((int)0xFF542400));
  s.colors["edge"]=Color.FromArgb(unchecked((int)0xFFFFA33E));
  s.colors["text"]=Color.FromArgb(unchecked((int)0xFFFFFFFF));
  s.values["transparency"]=30;
  s.values["stroke"]=2;
  s.values["font"]=100;
  s.values["bold"]=0;
  s.values["scale"]=100;
#if FULL || ACHV
  s=current["A01"]=new Skin();
  s.colors["bg"]=Color.FromArgb(unchecked((int)0xFF001622));
  s.colors["header"]=Color.FromArgb(unchecked((int)0xFF05293A));
  s.colors["finished"]=Color.FromArgb(unchecked((int)0xFF0F412B));
  s.colors["text"]=Color.FromArgb(unchecked((int)0xFFFFFFFF));
  s.colors["accent"]=Color.FromArgb(unchecked((int)0xFF85FFE1));
  s.colors["done"]=Color.FromArgb(unchecked((int)0xFF74F891));
  s.colors["subdued"]=Color.FromArgb(unchecked((int)0xFFC1D9E6));
  s.colors["pending"]=Color.FromArgb(unchecked((int)0xFFFFD375));
  s.colors["edge"]=Color.FromArgb(unchecked((int)0xFF30EFD2));
  s.colors["divider"]=Color.FromArgb(unchecked((int)0xFF005474));
  s.values["transparency"]=30;
  s.values["stripe"]=1;
  s.values["font"]=100;
  s.values["bold"]=0;
  s.values["bodyBold"]=0;
  s.values["scale"]=100;
#endif
#if FULL || ACHV
  s=current["A02"]=new Skin();
  s.colors["bg"]=Color.FromArgb(unchecked((int)0xFF123040));
  s.colors["text"]=Color.FromArgb(unchecked((int)0xFFFFFFFF));
  s.colors["on"]=Color.FromArgb(unchecked((int)0xFF30EFD2));
  s.colors["done"]=Color.FromArgb(unchecked((int)0xFF74F891));
  s.colors["active"]=Color.FromArgb(unchecked((int)0xFF001622));
  s.colors["edge"]=Color.FromArgb(unchecked((int)0xFFC9E5EF));
  s.values["transparency"]=30;
  s.values["pad"]=100;
  s.values["gap"]=6;
#endif
#if FULL || ACHV
  s=current["A03"]=new Skin();
  s.colors["bg"]=Color.FromArgb(unchecked((int)0xFF001C2B));
  s.colors["done"]=Color.FromArgb(unchecked((int)0xFF30EFD2));
  s.colors["no"]=Color.FromArgb(unchecked((int)0xFFFFA39A));
  s.colors["wait"]=Color.FromArgb(unchecked((int)0xFFFFDA7A));
  s.colors["active"]=Color.FromArgb(unchecked((int)0xFF081A28));
  s.colors["muted"]=Color.FromArgb(unchecked((int)0xFFADB6BF));
  s.colors["locked"]=Color.FromArgb(unchecked((int)0xFF1B2D39));
  s.colors["edge"]=Color.FromArgb(unchecked((int)0xFF70CDD8));
  s.values["lockedTransparency"]=0;
  s.values["transparency"]=30;
  s.values["gap"]=2;
#endif
#if FULL || ACHV
  s=current["A04"]=new Skin();
  s.colors["bg"]=Color.FromArgb(unchecked((int)0xFF001C2B));
  s.colors["idle"]=Color.FromArgb(unchecked((int)0xFF001622));
  s.colors["done"]=Color.FromArgb(unchecked((int)0xFF67FFD5));
  s.colors["wait"]=Color.FromArgb(unchecked((int)0xFFFFD778));
  s.colors["no"]=Color.FromArgb(unchecked((int)0xFFFF9790));
  s.colors["text"]=Color.FromArgb(unchecked((int)0xFFC3D8E9));
  s.values["transparency"]=30;
  s.values["gap"]=3;
#endif
#if FULL || ACHV
  s=current["A05"]=new Skin();
  s.colors["bg"]=Color.FromArgb(unchecked((int)0xFF001622));
  s.colors["header"]=Color.FromArgb(unchecked((int)0xFF05293A));
  s.colors["selected"]=Color.FromArgb(unchecked((int)0xFF074342));
  s.colors["alert"]=Color.FromArgb(unchecked((int)0xFF362A1B));
  s.colors["accent"]=Color.FromArgb(unchecked((int)0xFF85FFE1));
  s.colors["warn"]=Color.FromArgb(unchecked((int)0xFFFFD764));
  s.colors["text"]=Color.FromArgb(unchecked((int)0xFFFFFFFF));
  s.colors["button"]=Color.FromArgb(unchecked((int)0xFF123040));
  s.values["transparency"]=30;
  s.values["font"]=100;
  s.values["bold"]=0;
  s.values["scale"]=100;
#endif
#if FULL || ACHV
  s=current["A06"]=new Skin();
  s.colors["bg"]=Color.FromArgb(unchecked((int)0xFF0D1C2D));
  s.colors["text"]=Color.FromArgb(unchecked((int)0xFFFFCF63));
  s.values["transparency"]=30;
  s.values["lower"]=30;
  s.values["stripe"]=5;
  s.values["font"]=100;
  s.values["bold"]=1;
  s.values["scale"]=100;
#endif
#if FULL || ACHV
  s=current["A07"]=new Skin();
  s.colors["bg"]=Color.FromArgb(unchecked((int)0xFF032818));
  s.colors["edge"]=Color.FromArgb(unchecked((int)0xFF3AE479));
  s.colors["on"]=Color.FromArgb(unchecked((int)0xFF55EB96));
  s.colors["active"]=Color.FromArgb(unchecked((int)0xFF042717));
  s.colors["text"]=Color.FromArgb(unchecked((int)0xFF6CF89A));
  s.values["transparency"]=30;
  s.values["stroke"]=2;
  s.values["font"]=100;
  s.values["bold"]=0;
  s.values["width"]=154;
  s.values["height"]=60;
  s.values["gap"]=14;
#endif
#if FULL || ACHV
  s=current["A08"]=new Skin();
  s.colors["bg"]=Color.FromArgb(unchecked((int)0xFF241A04));
  s.colors["edge"]=Color.FromArgb(unchecked((int)0xFFFFD044));
  s.colors["text"]=Color.FromArgb(unchecked((int)0xFFFFFFFF));
  s.values["transparency"]=30;
  s.values["stroke"]=2;
  s.values["font"]=100;
  s.values["bold"]=0;
  s.values["pad"]=16;
  s.values["height"]=60;
  s.values["gap"]=64;
#endif
#if FULL || ACHV
  s=current["A09"]=new Skin();
  s.colors["bg"]=Color.FromArgb(unchecked((int)0xFF261B05));
  s.colors["edge"]=Color.FromArgb(unchecked((int)0xFFFFDA62));
  s.colors["on"]=Color.FromArgb(unchecked((int)0xFFFFDC66));
  s.colors["active"]=Color.FromArgb(unchecked((int)0xFF322100));
  s.colors["text"]=Color.FromArgb(unchecked((int)0xFFFFDE68));
  s.values["transparency"]=30;
  s.values["stroke"]=2;
  s.values["font"]=100;
  s.values["bold"]=1;
  s.values["width"]=174;
  s.values["height"]=60;
  s.values["gap"]=14;
#endif
#if FULL || ACHV
  s=current["A10"]=new Skin();
  s.colors["bg"]=Color.FromArgb(unchecked((int)0xFF021D17));
  s.colors["edge"]=Color.FromArgb(unchecked((int)0xFF67F499));
  s.colors["text"]=Color.FromArgb(unchecked((int)0xFFFFFFFF));
  s.values["transparency"]=30;
  s.values["stroke"]=2;
  s.values["font"]=100;
  s.values["bold"]=0;
  s.values["width"]=490;
  s.values["height"]=54;
  s.values["gap"]=14;
#endif
 }
 internal static Skin B07{get{return current["B07"];}}
 internal static Skin O01{get{return current["O01"];}}
 internal static Skin O02{get{return current["O02"];}}
 internal static Skin N01{get{return current["N01"];}}
 internal static Skin N02{get{return current["N02"];}}
 internal static Skin N03{get{return current["N03"];}}
 internal static Skin N04{get{return current["N04"];}}
 internal static Skin N05{get{return current["N05"];}}
 internal static Skin N06{get{return current["N06"];}}
 internal static Skin N07{get{return current["N07"];}}
 internal static Skin N08{get{return current["N08"];}}
 internal static Skin N09{get{return current["N09"];}}
 internal static Skin N10{get{return current["N10"];}}
#if FULL || ACHV
 internal static Skin A01{get{return current["A01"];}}
#endif
#if FULL || ACHV
 internal static Skin A02{get{return current["A02"];}}
#endif
#if FULL || ACHV
 internal static Skin A03{get{return current["A03"];}}
#endif
#if FULL || ACHV
 internal static Skin A04{get{return current["A04"];}}
#endif
#if FULL || ACHV
 internal static Skin A05{get{return current["A05"];}}
#endif
#if FULL || ACHV
 internal static Skin A06{get{return current["A06"];}}
#endif
#if FULL || ACHV
 internal static Skin A07{get{return current["A07"];}}
#endif
#if FULL || ACHV
 internal static Skin A08{get{return current["A08"];}}
#endif
#if FULL || ACHV
 internal static Skin A09{get{return current["A09"];}}
#endif
#if FULL || ACHV
 internal static Skin A10{get{return current["A10"];}}
#endif
}

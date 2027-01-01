using System.Text.RegularExpressions;

static class Storage {
 public const string Catalog="Catalog.xml";
 // Keep the season title and .cnlist metadata in Korean. The filename is reversible
 // for custom titles too. A tilde is not allowed in a user-entered season title.
 public static string Folder(string title){
  if(Regex.IsMatch(title,@"^시즌[0-9]+$"))return "Season"+title.Substring(2);
  return Regex.Replace(title,@"[가-힣]",m=>"~"+((int)m.Value[0]).ToString("X4"));
 }
 public static string Display(string folder){
  if(Regex.IsMatch(folder,@"^Season[0-9]+$",RegexOptions.IgnoreCase))return Assets.T("Core209")+folder.Substring(6);
  return Regex.Replace(folder,@"~[0-9A-Fa-f]{4}",m=>{
   char c=(char)System.Convert.ToInt32(m.Value.Substring(1),16);
   return c>='가'&&c<='힣'?c.ToString():m.Value;
  });
 }
}


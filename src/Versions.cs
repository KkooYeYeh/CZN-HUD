// Version each module independently. The combined HUD only displays the two component versions.
static class Edition {
 public const string Navi="1.0.9";
 public const string Achv="1.0.10";
#if ACHV
 public const string Name="CZN Achv", Caption=Name+" "+Achv, VersionInfo="CZN Achv  "+Achv;
#elif FULL
 public const string Name="CZN HUD", Caption=Name, VersionInfo="CZN Navi  "+Navi+"     /     CZN Achv  "+Achv;
#else
 public const string Name="CZN Navi", Caption=Name+" "+Navi, VersionInfo="CZN Navi  "+Navi;
#endif
}

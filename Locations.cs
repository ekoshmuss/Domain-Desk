using System;
using System.IO;
using Microsoft.Win32;

internal static class Locations {
 public static readonly string Root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"DomainDesk");
 public static string Current(string root){
  string marker=Path.Combine(root,"active-profile");
  if(!File.Exists(marker))return root;
  Guid id=Guid.ParseExact(File.ReadAllText(marker),"N");
  return Path.Combine(root,"Profiles",id.ToString("N"));
 }
 public static bool HasData(string root){
  string path=Current(root);
  foreach(string file in new[]{"account.bin","profile.bin","account.bin.signin","events.tsv","favorites.txt"})
   if(File.Exists(Path.Combine(path,file)))return true;
  return false;
 }
 public static void StartNew(string root){
  string id=Guid.NewGuid().ToString("N"),marker=Path.Combine(root,"active-profile");
  Directory.CreateDirectory(Path.Combine(root,"Profiles",id));
  string temp=Path.Combine(root,id+".tmp");
  try{
   File.WriteAllText(temp,id);
   if(File.Exists(marker))File.Replace(temp,marker,null);else File.Move(temp,marker);
  }finally{if(File.Exists(temp))File.Delete(temp);}
 }
 public static string Installed(RegistryKey hive,string key,string fallback){
  using(var reg=hive.OpenSubKey(key)){
   string path=reg==null?null:reg.GetValue("InstallLocation") as string;
   return String.IsNullOrWhiteSpace(path)?fallback:path;
  }
 }
}

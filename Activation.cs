using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Security.Cryptography;
using System.Diagnostics;
using System.Threading.Tasks;
partial class Desk {
 const string ConfigBranch="client-config";
 static string ActivationFile{get{return Path.Combine(folder,"client.config");}}
 static byte[] Mac(byte[] key,byte[] data){
  using(var h=new HMACSHA256(key))return h.ComputeHash(data);
 }
 static byte[] Subkey(byte[] key,string purpose){return Mac(key,Encoding.UTF8.GetBytes("DDC1/"+purpose));}
 static bool SameBytes(byte[] a,byte[] b){
  if(a.Length!=b.Length)return false;
  int diff=0;for(int i=0;i<a.Length;i++)diff|=a[i]^b[i];return diff==0;
 }
 static string TokenText(byte[] token){return "DDC1-"+Convert.ToBase64String(token).Replace('/','_').Replace('+','-');}
 static byte[] ReadToken(string text){
  string value=text.Trim();
  if(value.Length!=69||!value.StartsWith("DDC1-",StringComparison.Ordinal))throw new FormatException("Проверьте ключ активации.");
  var token=Convert.FromBase64String(value.Substring(5).Replace('_','/').Replace('-','+'));
  if(token.Length!=48||TokenText(token)!=value)throw new FormatException("Неверный формат ключа.");
  return token;
 }
 static string PublicName(byte[] token){
  if(token.Length!=48)throw new InvalidDataException();
  return BitConverter.ToString(token,0,16).Replace("-","").ToLowerInvariant()+".ddc";
 }
 static byte[] NewToken(string login){
  return Subkey(sessionKey,"id/"+login.ToUpperInvariant()).Take(16).Concat(RandomBytes(32)).ToArray();
 }
 static byte[] EncryptBundle(byte[] token,byte[] salt,byte[] passwordKey,byte[] payload){
  if(token.Length!=48||salt.Length!=16||passwordKey.Length!=32)throw new InvalidDataException();
  var root=Mac(token,passwordKey);
  using(var aes=Aes.Create()){
   aes.Key=Subkey(root,"encryption");aes.GenerateIV();
   using(var encrypt=aes.CreateEncryptor()){
    var cipher=encrypt.TransformFinalBlock(payload,0,payload.Length);
    var content=salt.Concat(aes.IV).Concat(cipher).ToArray();
    var signed=content.Concat(Mac(Subkey(root,"login"),content)).ToArray();
    return signed.Concat(Mac(Subkey(token,"activation"),signed)).ToArray();
   }
  }
 }
 static void CheckBundle(byte[] token,byte[] packet){
  if(token.Length!=48||packet.Length<112||packet.Length>65536||packet.Length%16!=0)throw new InvalidDataException("Неверный формат конфигурации.");
  var signed=packet.Take(packet.Length-32).ToArray();
  if(!SameBytes(Mac(Subkey(token,"activation"),signed),packet.Skip(signed.Length).ToArray()))
   throw new CryptographicException("Ключ отозван или конфигурация изменена.");
 }
 static byte[] DecryptBundle(byte[] token,byte[] packet,string password){
  CheckBundle(token,packet);
  var root=Mac(token,Key(password,packet.Take(16).ToArray()));
  var data=packet.Take(packet.Length-64).ToArray();
  if(!SameBytes(Mac(Subkey(root,"login"),data),packet.Skip(data.Length).Take(32).ToArray()))throw new CryptographicException();
  using(var aes=Aes.Create()){
   aes.Key=Subkey(root,"encryption");aes.IV=data.Skip(16).Take(16).ToArray();
   using(var decrypt=aes.CreateDecryptor())return decrypt.TransformFinalBlock(data,32,data.Length-32);
  }
 }
 static byte[] DownloadBundle(byte[] token){
  string url="https://api.github.com/repos/"+BuildInfo.Repository+"/contents/"+PublicName(token)+"?ref="+ConfigBranch;
  try{return ReadGithub(url,65536,"application/vnd.github.raw+json");}
  catch(WebException e){
   var res=e.Response as HttpWebResponse;
   if(res!=null&&res.StatusCode==HttpStatusCode.NotFound)throw new InvalidDataException("Ключ не найден или отозван.");
   if(res!=null&&res.StatusCode==HttpStatusCode.Forbidden)throw new InvalidDataException("GitHub ограничил доступ. Повторите запрос позже.");
   throw new IOException("Нет связи с GitHub. Проверьте доступ в интернет.");
  }
 }
#if !CLIENT
 static string RunGit(string directory,string arguments){
  string git=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"Git","cmd","git.exe");
  if(!File.Exists(git))throw new IOException("Для публикации установите Git for Windows с Git Credential Manager.");
  var psi=new ProcessStartInfo(git,arguments){
   WorkingDirectory=directory,UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true
  };
  using(var process=Process.Start(psi)){
   var output=process.StandardOutput.ReadToEndAsync();
   var errors=process.StandardError.ReadToEndAsync();
   if(!process.WaitForExit(120000)){process.Kill();throw new TimeoutException("Превышено время ожидания GitHub.");}
   Task.WaitAll(output,errors);
   if(process.ExitCode!=0)throw new IOException("Не удалось записать конфигурацию. Проверьте подключение и доступ Git к ветке client-config.");
   return output.Result.Trim();
  }
 }
 static void PublishBundle(byte[] token,byte[] packet){
  string file=PublicName(token),remote="https://github.com/"+BuildInfo.Repository+".git";
  string cache=Path.Combine(folder,"publication");
  Directory.CreateDirectory(cache);
  RunGit(cache,"init -q");
  RunGit(cache,"fetch -q --depth=1 --no-tags "+remote+" refs/heads/"+ConfigBranch);
  RunGit(cache,"read-tree FETCH_HEAD");
  if(packet!=null){
   string path=Path.Combine(cache,file);
   File.WriteAllBytes(path,packet);
   string hash=RunGit(cache,"hash-object -w --no-filters "+file);
   RunGit(cache,"update-index --add --cacheinfo 100644,"+hash+","+file);
  }else RunGit(cache,"update-index --force-remove -- "+file);
  string tree=RunGit(cache,"write-tree");
  string commit=RunGit(cache,"-c user.name=DomainDesktop -c user.email=desktop@users.noreply.github.com commit-tree "+tree+" -p FETCH_HEAD -m \"Update encrypted configuration\"");
  RunGit(cache,"push -q "+remote+" "+commit+":refs/heads/"+ConfigBranch);
 }
#endif
}

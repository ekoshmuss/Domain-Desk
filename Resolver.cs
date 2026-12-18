using System;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.ComponentModel;
using System.Linq;
partial class Desk {
 [StructLayout(LayoutKind.Sequential)]struct DnsServers {public uint count,ip;}
 [StructLayout(LayoutKind.Sequential)]struct RecordA {
  public IntPtr next,name;
  public ushort type,length;
  public uint flags,ttl,reserved,address;
 }
 [DllImport("dnsapi.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
 static extern int DnsQuery_W(string name,ushort type,uint options,ref DnsServers servers,out IntPtr result,IntPtr reserved);
 [DllImport("dnsapi.dll",ExactSpelling=true)]static extern void DnsRecordListFree(IntPtr list,int type);
 static string DirectA(string name,IPAddress dns){
  var servers=new DnsServers{count=1,ip=BitConverter.ToUInt32(dns.GetAddressBytes(),0)};
  IntPtr records;
  int code=DnsQuery_W(name+".",1,0x1008,ref servers,out records,IntPtr.Zero);
  if(code!=0)throw new Exception("DNS "+dns+" не вернул адрес "+name+" (код "+code+"). Проверьте запись компьютера в DNS.");
  try{
   string found=null;
   for(var p=records;p!=IntPtr.Zero;){
    var r=(RecordA)Marshal.PtrToStructure(p,typeof(RecordA));
    if(r.type==1&&r.length==4&&(r.flags&3)==1&&String.Equals(Marshal.PtrToStringUni(r.name).TrimEnd('.'),name,StringComparison.OrdinalIgnoreCase)){
     string value=new IPAddress(BitConverter.GetBytes(r.address)).ToString();
     if(found!=null&&found!=value)throw new Exception("Для "+name+" найдено несколько IP. Проверьте внутренний DNS.");
     found=value;
    }
    p=r.next;
   }
   if(found==null)throw new Exception("Нет записи IPv4 для "+name+" на DNS "+dns+".");
   return found;
  }finally{if(records!=IntPtr.Zero)DnsRecordListFree(records,1);}
 }
 static string ResolveTarget(string host,string dnsAddress){
  try{if(Dns.GetHostAddresses(host).Length>0)return host;}catch(SocketException){}
  IPAddress dns;
  if(!IPAddress.TryParse(dnsAddress,out dns)||dns.AddressFamily!=AddressFamily.InterNetwork)
   throw new Exception("Windows не находит "+host+". Укажите IPv4 внутреннего DNS в настройках.");
  return DirectA(host,dns);
 }
 static string DescribeConnectionError(Exception e,string target){
  var win=e as Win32Exception;
  if(win==null)return e.Message;
  string prefix=target+" • "+win.NativeErrorCode+" • "+win.Message;
  if(win.NativeErrorCode==1722)return prefix+"\r\nНе удалось получить сеансы Windows. Проверьте, включён ли компьютер, доступна ли служба удалённых рабочих столов и разрешён ли RPC от вашего ПК.";
  if(win.NativeErrorCode==5)return prefix+"\r\nПроверьте права учётной записи на запрос сеансов этого компьютера.";
  return prefix;
 }
}

using System;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Linq;
using Microsoft.Win32;
partial class Desk {
 // Windows MIB_IPNET_ROW2. Only request the one IPv4 entry for the responding host.
 [StructLayout(LayoutKind.Explicit,Size=88)]
 struct NeighborRow {
  [FieldOffset(0)] public ushort Family;
  [FieldOffset(4)] public uint Address;
  [FieldOffset(28)] public uint Index;
  [FieldOffset(40)] public ulong Hardware;
  [FieldOffset(72)] public uint Length;
  [FieldOffset(76)] public int State;
  [FieldOffset(80)] public byte Flags;
 }
 [DllImport("iphlpapi.dll")]static extern uint GetIpNetEntry2(ref NeighborRow row);
 [DllImport("iphlpapi.dll")]static extern uint GetBestInterface(uint destination,out uint index);
 static uint V4(IPAddress address){return BitConverter.ToUInt32(address.GetAddressBytes(),0);}
 static bool SameLan(IPAddress local,IPAddress mask,IPAddress remote){
  if(local==null||mask==null||remote==null||local.AddressFamily!=AddressFamily.InterNetwork||
     mask.AddressFamily!=AddressFamily.InterNetwork||remote.AddressFamily!=AddressFamily.InterNetwork||
     IPAddress.IsLoopback(remote)||local.Equals(remote))return false;
  uint m=V4(mask),ip=V4(remote);
  return m!=0&&(ip&m)==(V4(local)&m)&&(ip&~m)!=0&&(ip&~m)!=~m&&remote.GetAddressBytes()[0]<224;
 }
 static string ReadNeighbor(uint index,IPAddress address,bool gateway){
  var row=new NeighborRow{Index=index,Family=2,Address=V4(address)};
  if(GetIpNetEntry2(ref row)!=0||row.Length!=6||row.Index!=index||row.Address!=V4(address))return "";
  if(!gateway&&((row.Flags&3)!=0||row.State<2||row.State>6))return "";
  return NormalizeMac(BitConverter.ToString(BitConverter.GetBytes(row.Hardware),0,6));
 }
 static string NormalizeMac(string text){
  if(String.IsNullOrWhiteSpace(text))return "";
  try{return BitConverter.ToString(MagicPacket(text),6,6);}catch(Exception){return "";}
 }
 static string LanMac(IPAddress address){
  if(address.AddressFamily!=AddressFamily.InterNetwork||IPAddress.IsLoopback(address))return "";
  uint index;
  if(GetBestInterface(V4(address),out index)!=0)return "";
  foreach(var nic in NetworkInterface.GetAllNetworkInterfaces()){
   if(nic.OperationalStatus!=OperationalStatus.Up||nic.NetworkInterfaceType==NetworkInterfaceType.Loopback||
       nic.NetworkInterfaceType==NetworkInterfaceType.Tunnel||!nic.Supports(NetworkInterfaceComponent.IPv4))continue;
   var props=nic.GetIPProperties();var v4=props.GetIPv4Properties();
   if(v4==null||v4.Index!=index)continue;
   if(!props.UnicastAddresses.Any(a=>a.Address.AddressFamily==AddressFamily.InterNetwork&&SameLan(a.Address,a.IPv4Mask,address)))return "";
   string mac=ReadNeighbor(index,address,false);
   if(mac==""||mac==NormalizeMac(nic.GetPhysicalAddress().ToString()))return "";
   foreach(var gw in props.GatewayAddresses){
    if(gw.Address.AddressFamily!=AddressFamily.InterNetwork)continue;
    if(gw.Address.Equals(address)||ReadNeighbor(index,gw.Address,true)==mac)return "";
   }
   return mac;
  }
  return "";
 }
 static string ReadSaved(string host,string field){
  if(!Host(host))return "";
  return NormalizeMac(Convert.ToString(Registry.GetValue(MacKey(host),field,"")));
 }
 static string KnownMac(string host){
  var pinned=ReadSaved(host,"MAC");return pinned!=""?pinned:ReadSaved(host,"AutoMAC");
 }
 static void RememberAuto(string host,string value){
  string mac=NormalizeMac(value);
  if(!Host(host)||mac==""||ReadSaved(host,"AutoMAC")==mac)return;
  Registry.SetValue(MacKey(host),"AutoMAC",mac);
 }
 static void LearnOnline(string host,IPAddress ip,MachineInfo info){
  try{
   string mac=LanMac(ip);
   if(mac!="")RememberAuto(host,mac);
  }catch(Exception e){info.Detail+=" MAC — "+e.Message;}
 }
}

using System.Reflection;
[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]
[assembly: AssemblyVersion(BuildInfo.Version)]
[assembly: AssemblyFileVersion(BuildInfo.Version)]
[assembly: AssemblyProduct("DomainDesk")]
internal static class BuildInfo {
 public const string Version="1.6.19";
 public const string PublicKey="<RSAKeyValue><Modulus>xElJr8Un5lF3h955BH725dBLVsh01izgaeIAv7mIPlTidbXsWZgbDWgmCD/hctPNVP8dqeoqrt8oBktDwZ1xQgoybh0sy4jOX0X6JYM8kIvezH2CMhqjWCE/rpVrJ6k1S8tsEeKdknWKUdp2G/tVJEAn/HGoS6yTVnGd/tTqqEvFGzHQmlfFv4u0QIboqibsM8X0e8Q8cCWzivT+Q4AERR6xpL0MSJIkWc3Cp7WGnHB+oz5bg/pq19qdcdcATpydJGBaNp7iSE7xenJZOxaAcdvIEtM5L76EgrAsjulo0uFUYJvfQF6POeudotprSBEsbehNy5sB6gYTGotueNndSLIR+RuBHLSTL4zYd/otbFZtqsZBwHtRtGH5vZTR65J0vcN+cVDgJ5bQ+CfUaEcORoe+Wpxjq3kxROmbWSmsOJxGoDLlpRtO1nY/x8QsbIZ+KmpYefwE1P6gbiOZRM+uA6qPZZDDNQNanhE4oTmM4YMswvncdHCfisjL8NUOZNjB</Modulus><Exponent>AQAB</Exponent></RSAKeyValue>";
 public const string Repository="ekoshmuss/Domain-Desk";
}
internal static class Brand {
 [System.Runtime.InteropServices.DllImport("user32.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode)]
 static extern uint PrivateExtractIcons(string file,int index,int width,int height,out System.IntPtr handle,out uint id,uint count,uint flags);
 [System.Runtime.InteropServices.DllImport("user32.dll")]
 static extern bool DestroyIcon(System.IntPtr handle);
 public static System.Drawing.Bitmap Image(int size){
  System.IntPtr handle;uint id;
  if(PrivateExtractIcons(Assembly.GetExecutingAssembly().Location,0,size,size,out handle,out id,1,0)!=1||handle==System.IntPtr.Zero)
   return System.Drawing.SystemIcons.Application.ToBitmap();
  try{using(var icon=System.Drawing.Icon.FromHandle(handle))return icon.ToBitmap();}
  finally{DestroyIcon(handle);}
 }
}

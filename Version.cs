using System.Reflection;
[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]
[assembly: AssemblyVersion(BuildInfo.Version)]
[assembly: AssemblyFileVersion(BuildInfo.Version)]
[assembly: AssemblyProduct(BuildInfo.Title)]
internal static class BuildInfo {
 public const string Version="2.0.0";
#if CLIENT
 public const string Title="Domain Desktop Client", DirectoryName="DomainDeskClient", ProgramName="DomainDeskClient.exe";
 public const string Installer="DomainDeskClient-Setup.exe", SignPrefix="DomainDeskClient\n";
 public static readonly bool Client=true;
#else
 public const string Title="Domain Desktop Admin", DirectoryName="DomainDesk", ProgramName="DomainDesk.exe";
 public const string Installer="DomainDesk-Setup.exe", SignPrefix="";
 public static readonly bool Client=false;
#endif
 public const string PublicKey="<RSAKeyValue><Modulus>xElJr8Un5lF3h955BH725dBLVsh01izgaeIAv7mIPlTidbXsWZgbDWgmCD/hctPNVP8dqeoqrt8oBktDwZ1xQgoybh0sy4jOX0X6JYM8kIvezH2CMhqjWCE/rpVrJ6k1S8tsEeKdknWKUdp2G/tVJEAn/HGoS6yTVnGd/tTqqEvFGzHQmlfFv4u0QIboqibsM8X0e8Q8cCWzivT+Q4AERR6xpL0MSJIkWc3Cp7WGnHB+oz5bg/pq19qdcdcATpydJGBaNp7iSE7xenJZOxaAcdvIEtM5L76EgrAsjulo0uFUYJvfQF6POeudotprSBEsbehNy5sB6gYTGotueNndSLIR+RuBHLSTL4zYd/otbFZtqsZBwHtRtGH5vZTR65J0vcN+cVDgJ5bQ+CfUaEcORoe+Wpxjq3kxROmbWSmsOJxGoDLlpRtO1nY/x8QsbIZ+KmpYefwE1P6gbiOZRM+uA6qPZZDDNQNanhE4oTmM4YMswvncdHCfisjL8NUOZNjB</Modulus><Exponent>AQAB</Exponent></RSAKeyValue>";
 public const string Repository="ekoshmuss/Domain-Desk";
}

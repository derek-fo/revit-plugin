using System;
using System.IO;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

// Lê a versão do System.Runtime que o Revit pede. O mesmo ano do Revit pode usar .NET 8 ou .NET 10.
// A RevitAPI.dll pode citar mais de uma versão; vale a maior.
var net = 0;
foreach (var nome in new[] { "RevitAPI.dll", "RevitAPIUI.dll" })
{
    using var pe = new PEReader(File.OpenRead(Path.Combine(args[0], nome)));
    var md = pe.GetMetadataReader();
    foreach (var h in md.AssemblyReferences)
    {
        var r = md.GetAssemblyReference(h);
        if (md.GetString(r.Name) != "System.Runtime") continue;
        Console.WriteLine($"  {nome} pede System.Runtime {r.Version}");
        net = Math.Max(net, r.Version.Major);
    }
}
Console.WriteLine($"REVIT_NET={(net >= 8 ? net : 48)}");

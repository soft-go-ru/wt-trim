// installer/VSCodeHelper.cs
using System;
using System.Security.Principal;

internal static class VSCodeHelper
{
  [STAThread]
  private static int Main(string[] args)
  {
    try
    {
      using (WindowsIdentity identity = WindowsIdentity.GetCurrent())
      {
        var principal = new WindowsPrincipal(identity);

        if (principal.IsInRole(WindowsBuiltInRole.Administrator))
          return 2;
      }

      if (args.Length != 1)
        return 3;

      switch (args[0])
      {
      case "--install":
        VSCodeIntegration.Install();
        return 0;

      case "--uninstall":
        VSCodeIntegration.Uninstall();
        return 0;

      default:
        return 3;
      }
    }
    catch
    {
      return 1;
    }
  }
}

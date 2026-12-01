// installer/VSCodeHelper.cs
using System;
using System.IO;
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
    catch (Exception exception)
    {
      try
      {
        string directory = Path.Combine(
          Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WTTrim");

        Directory.CreateDirectory(directory);

        File.WriteAllText(Path.Combine(directory, "VSCodeIntegration.log"),
          DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + Environment.NewLine +
            exception.ToString());
      }
      catch
      {
        // Preserve the original failure exit code.
      }

      return 1;
    }
  }
}

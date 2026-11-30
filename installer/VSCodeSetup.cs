// installer/VSCodeSetup.cs
using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Security.Principal;
using System.Threading;

internal static class VSCodeSetup
{
  private const string ResourceName = "WTTrimVSCode.exe";

  internal static void Run(string installDir, string operation)
  {
    if (operation != "--install" && operation != "--uninstall")
      throw new ArgumentException("Invalid operation.");

    string id = Guid.NewGuid().ToString("N");
    string taskName = "WTTrim-VSCode-" + id;

    string helperPath = Path.Combine(installDir, "WTTrimVSCode-" + id + ".exe");

    dynamic folder = null;
    dynamic registeredTask = null;

    try
    {
      ExtractHelper(helperPath);

      string user;

      using (WindowsIdentity identity = WindowsIdentity.GetCurrent())
      {
        user = identity.Name;
      }

      Type serviceType = Type.GetTypeFromProgID("Schedule.Service");

      if (serviceType == null)
        throw new InvalidOperationException("Windows Task Scheduler is unavailable.");

      dynamic service = Activator.CreateInstance(serviceType);
      service.Connect();

      folder = service.GetFolder("\\");

      dynamic task = service.NewTask(0);

      task.RegistrationInfo.Description = "WT Trim VS Code integration";

      task.Principal.UserId = user;
      task.Principal.LogonType = 3;
      task.Principal.RunLevel = 0;

      task.Settings.Enabled = true;
      task.Settings.AllowDemandStart = true;
      task.Settings.DisallowStartIfOnBatteries = false;
      task.Settings.StopIfGoingOnBatteries = false;
      task.Settings.ExecutionTimeLimit = "PT3M";

      dynamic action = task.Actions.Create(0);

      action.Path = helperPath;
      action.Arguments = operation;
      action.WorkingDirectory = installDir;

      registeredTask = folder.RegisterTaskDefinition(taskName, task, 2, user, null, 3, null);

      DateTime previousRun = registeredTask.LastRunTime;

      registeredTask.Run(null);

      var timer = Stopwatch.StartNew();

      while (timer.ElapsedMilliseconds < 150000)
      {
        int state = registeredTask.State;
        int result = registeredTask.LastTaskResult;
        DateTime lastRun = registeredTask.LastRunTime;

        if (lastRun != previousRun && state != 2 && state != 4 && result != 0x41301 &&
            result != 0x41303)
        {
          if (result != 0)
            throw new InvalidOperationException("VS Code integration failed. Code: " + result);

          return;
        }

        Thread.Sleep(100);
      }

      throw new TimeoutException("VS Code integration timed out.");
    }
    finally
    {
      if (registeredTask != null)
      {
        try
        {
          registeredTask.Stop(0);
        }
        finally
        {
          folder.DeleteTask(taskName, 0);
        }
      }

      if (File.Exists(helperPath))
        File.Delete(helperPath);
    }
  }

  private static void ExtractHelper(string path)
  {
    Assembly assembly = Assembly.GetExecutingAssembly();

    using (Stream resource = assembly.GetManifestResourceStream(ResourceName))
    {
      if (resource == null)
        throw new InvalidOperationException("Embedded VS Code helper not found.");

      using (var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write))
      {
        resource.CopyTo(output);
      }
    }
  }
}

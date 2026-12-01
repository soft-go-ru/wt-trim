// installer/Program.cs
using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Windows.Forms;
using Microsoft.Win32;

internal static class Program
{
  private const string AppName = "WT Trim";
  private const string AppVersion = "0.0.6";
  private const string TaskName = "WT Trim";
  private const string ExeName = "WTTrim.exe";
  private const string SetupName = "WTTrimSetup.exe";

  private const string RegistryPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\WTTrim";

  private static readonly string InstallDir =
    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), AppName);

  private static readonly string InstallPath = Path.Combine(InstallDir, ExeName);

  private static readonly string SetupPath = Path.Combine(InstallDir, SetupName);

  [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
  private static extern bool MoveFileEx(string existingFileName, string newFileName, int flags);

  [STAThread]
  private static void Main(string[] args)
  {
    Application.EnableVisualStyles();

    try
    {
      if (args.Length > 0 && args[0] == "--uninstall")
      {
        Uninstall();
        return;
      }

      Install();
    }
    catch (Exception error)
    {
      MessageBox.Show(
        error.ToString(), AppName + " Setup", MessageBoxButtons.OK, MessageBoxIcon.Error);

      Environment.ExitCode = 1;
    }
  }

  private static void Install()
  {
    bool installed = File.Exists(InstallPath);
    string operation = installed ? "Update" : "Install";

    DialogResult result =
      MessageBox.Show(operation + " WT Trim " + AppVersion + "?\n\n" + "Location: " + InstallDir +
                        "\n\n" + "Start automatically with administrator privileges.",
        AppName + " Setup", MessageBoxButtons.YesNo, MessageBoxIcon.Question);

    if (result != DialogResult.Yes)
      return;

    StopApplication();
    InstallApplication();
    InstallLicense();
    InstallUninstaller();
    RegisterStartupTask();
    RegisterUninstaller();
    VSCodeSetup.Run(InstallDir, "--install");
    RemoveLegacyStartupShortcut();
    StartApplication();

    MessageBox.Show(AppName + " " + AppVersion + " installed successfully.", AppName + " Setup",
      MessageBoxButtons.OK, MessageBoxIcon.Information);
  }

  private static dynamic ConnectTaskService()
  {
    Type serviceType = Type.GetTypeFromProgID("Schedule.Service");

    if (serviceType == null)
      throw new InvalidOperationException("Windows Task Scheduler is unavailable.");

    dynamic service = Activator.CreateInstance(serviceType);
    service.Connect();

    return service;
  }

  private static dynamic FindStartupTask()
  {
    dynamic service = ConnectTaskService();
    dynamic folder = service.GetFolder("\\");

    try
    {
      return folder.GetTask(TaskName);
    }
    catch (Exception error)
    {
      if (error.HResult == unchecked((int)0x80070002))
        return null;

      throw;
    }
  }

  private static void StopApplication()
  {
    dynamic task = FindStartupTask();

    if (task != null)
    {
      int state = task.State;

      if (state == 2 || state == 4)
        task.Stop(0);
    }

    foreach (Process process in Process.GetProcessesByName("WTTrim"))
    {
      using (process)
      {
        if (process.HasExited)
          continue;

        string processPath;

        try
        {
          processPath = process.MainModule.FileName;
        }
        catch (InvalidOperationException)
        {
          continue;
        }

        if (!string.Equals(processPath, InstallPath, StringComparison.OrdinalIgnoreCase))
        {
          throw new InvalidOperationException("Close the development instance of WT Trim first.");
        }

        if (!process.WaitForExit(2000))
        {
          process.Kill();

          if (!process.WaitForExit(5000))
            throw new InvalidOperationException("Unable to stop WT Trim.");
        }
      }
    }
  }

  private static void InstallApplication()
  {
    Directory.CreateDirectory(InstallDir);

    string temporaryPath = InstallPath + ".tmp";
    Assembly assembly = Assembly.GetExecutingAssembly();

    try
    {
      using (Stream resource = assembly.GetManifestResourceStream(ExeName))
      {
        if (resource == null)
          throw new InvalidOperationException("Embedded WTTrim.exe not found.");

        using (FileStream output = new FileStream(temporaryPath, FileMode.Create, FileAccess.Write))
        {
          resource.CopyTo(output);
        }
      }

      if (File.Exists(InstallPath))
        File.Replace(temporaryPath, InstallPath, null);
      else
        File.Move(temporaryPath, InstallPath);
    }
    finally
    {
      if (File.Exists(temporaryPath))
        File.Delete(temporaryPath);
    }
  }

  private static void InstallLicense()
  {
    using (Stream resource = Assembly.GetExecutingAssembly()
      .GetManifestResourceStream("LICENSE"))
    {
      if (resource == null)
        throw new InvalidOperationException("Embedded license not found.");

      using (FileStream output = File.Create(
        Path.Combine(InstallDir, "LICENSE")))
      {
        resource.CopyTo(output);
      }
    }
  }

  private static void InstallUninstaller()
  {
    string currentPath = Assembly.GetExecutingAssembly().Location;

    if (!string.Equals(currentPath, SetupPath, StringComparison.OrdinalIgnoreCase))
    {
      File.Copy(currentPath, SetupPath, true);
    }
  }

  private static void RegisterStartupTask()
  {
    string user;

    using (WindowsIdentity identity = WindowsIdentity.GetCurrent())
    {
      user = identity.Name;
    }

    dynamic service = ConnectTaskService();
    dynamic folder = service.GetFolder("\\");
    dynamic task = service.NewTask(0);

    task.RegistrationInfo.Description = "Windows Terminal clipboard formatter";

    task.Principal.UserId = user;
    task.Principal.LogonType = 3;
    task.Principal.RunLevel = 1;

    task.Settings.Enabled = true;
    task.Settings.AllowDemandStart = true;
    task.Settings.StartWhenAvailable = true;
    task.Settings.DisallowStartIfOnBatteries = false;
    task.Settings.StopIfGoingOnBatteries = false;
    task.Settings.ExecutionTimeLimit = "PT0S";
    task.Settings.MultipleInstances = 2;

    dynamic trigger = task.Triggers.Create(9);

    trigger.UserId = user;
    trigger.Enabled = true;

    dynamic action = task.Actions.Create(0);

    action.Path = InstallPath;
    action.WorkingDirectory = InstallDir;

    folder.RegisterTaskDefinition(TaskName, task, 6, user, null, 3, null);
  }

  private static void RegisterUninstaller()
  {
    using (RegistryKey key = Registry.LocalMachine.CreateSubKey(RegistryPath))
    {
      key.SetValue("DisplayName", AppName);
      key.SetValue("DisplayVersion", AppVersion);
      key.SetValue("Publisher", "Soft-Go");
      key.SetValue("InstallLocation", InstallDir);
      key.SetValue("DisplayIcon", InstallPath);

      key.SetValue("UninstallString", "\"" + SetupPath + "\" --uninstall");

      key.SetValue("NoModify", 1, RegistryValueKind.DWord);
      key.SetValue("NoRepair", 1, RegistryValueKind.DWord);

      long size = new FileInfo(InstallPath).Length + new FileInfo(SetupPath).Length;

      key.SetValue("EstimatedSize", (int)((size + 1023) / 1024), RegistryValueKind.DWord);
    }
  }

  private static void RemoveLegacyStartupShortcut()
  {
    string startup = Environment.GetFolderPath(Environment.SpecialFolder.Startup);

    string shortcut = Path.Combine(startup, AppName + ".lnk");

    if (File.Exists(shortcut))
      File.Delete(shortcut);
  }

  private static void StartApplication()
  {
    dynamic task = FindStartupTask();

    if (task == null)
      throw new InvalidOperationException("Startup task not found.");

    task.Run(null);
  }

  private static void Uninstall()
  {
    DialogResult result = MessageBox.Show("Remove WT Trim from this computer?",
      AppName + " Uninstall", MessageBoxButtons.YesNo, MessageBoxIcon.Question);

    if (result != DialogResult.Yes)
      return;

    StopApplication();

    dynamic task = FindStartupTask();

    if (task != null)
    {
      dynamic service = ConnectTaskService();
      dynamic folder = service.GetFolder("\\");

      folder.DeleteTask(TaskName, 0);
    }

    RemoveLegacyStartupShortcut();
    VSCodeSetup.Run(InstallDir, "--uninstall");
    File.Delete(Path.Combine(InstallDir, "LICENSE"));

    if (File.Exists(InstallPath))
      File.Delete(InstallPath);

    bool restartRequired = false;

    if (File.Exists(SetupPath))
    {
      string currentPath = Assembly.GetExecutingAssembly().Location;

      if (string.Equals(currentPath, SetupPath, StringComparison.OrdinalIgnoreCase))
      {
        string pendingPath =
          Path.Combine(InstallDir, "WTTrimSetup-" + Guid.NewGuid().ToString("N") + ".delete");

        File.Move(SetupPath, pendingPath);

        if (!MoveFileEx(pendingPath, null, 4))
          throw new Win32Exception(Marshal.GetLastWin32Error());

        restartRequired = true;
      }
      else
      {
        File.Delete(SetupPath);
      }
    }

    Registry.LocalMachine.DeleteSubKeyTree(RegistryPath, false);

    if (Directory.Exists(InstallDir) && Directory.GetFileSystemEntries(InstallDir).Length == 0)
    {
      Directory.Delete(InstallDir);
    }

    string message = AppName + " removed successfully.";

    if (restartRequired)
      message += "\n\nRemaining setup file will be removed after restart.";

    MessageBox.Show(
      message, AppName + " Uninstall", MessageBoxButtons.OK, MessageBoxIcon.Information);
  }
}

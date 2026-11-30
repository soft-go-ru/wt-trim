// installer/VSCodeIntegration.cs
using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;

internal static class VSCodeIntegration
{
  private const string ExtensionId = "soft-go.wt-trim";

  private static string FindCode()
  {
    string[] directories = { Path.Combine(Environment.GetFolderPath(
                                            Environment.SpecialFolder.LocalApplicationData),
                               @"Programs\Microsoft VS Code"),

      Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Microsoft VS Code") };

    foreach (string directory in directories)
    {
      string command = Path.Combine(directory, @"bin\code.cmd");

      if (File.Exists(command))
        return command;
    }

    return null;
  }

  private static string Run(string command, string arguments)
  {
    var startInfo = new ProcessStartInfo();

    startInfo.FileName = Path.Combine(Environment.SystemDirectory, "cmd.exe");

    startInfo.Arguments = "/d /s /v:off /c \"\"" + command + "\" " + arguments + "\"";

    startInfo.WorkingDirectory = Path.GetDirectoryName(command);
    startInfo.UseShellExecute = false;
    startInfo.CreateNoWindow = true;
    startInfo.RedirectStandardOutput = true;
    startInfo.RedirectStandardError = true;

    startInfo.EnvironmentVariables.Remove("VSCODE_DEV");
    startInfo.EnvironmentVariables.Remove("VSCODE_IPC_HOOK_CLI");
    startInfo.EnvironmentVariables.Remove("ELECTRON_RUN_AS_NODE");

    using (Process process = Process.Start(startInfo))
    {
      var output = process.StandardOutput.ReadToEndAsync();
      var errors = process.StandardError.ReadToEndAsync();

      if (!process.WaitForExit(60000))
      {
        process.Kill();
        throw new TimeoutException("VS Code operation timed out.");
      }

      process.WaitForExit();

      if (process.ExitCode != 0)
      {
        throw new InvalidOperationException(output.Result + "\n" + errors.Result);
      }

      return output.Result;
    }
  }

  private static bool IsInstalled(string command)
  {
    string extensions = Run(command, "--list-extensions");

    foreach (string extension in extensions.Split('\n'))
    {
      if (string.Equals(extension.Trim(), ExtensionId, StringComparison.OrdinalIgnoreCase))
      {
        return true;
      }
    }

    return false;
  }

  internal static bool Install()
  {
    string command = FindCode();

    if (command == null)
      return false;

    string directory = Path.Combine(Path.GetTempPath(), "WTTrim-" + Guid.NewGuid().ToString("N"));

    Directory.CreateDirectory(directory);

    string vsixPath = Path.Combine(directory, "WTTrim.vsix");

    try
    {
      using (
        Stream resource = Assembly.GetExecutingAssembly().GetManifestResourceStream("WTTrim.vsix"))
      {
        if (resource == null)
        {
          throw new InvalidOperationException("Embedded WTTrim.vsix not found.");
        }

        using (FileStream output = File.Create(vsixPath)) resource.CopyTo(output);
      }

      Run(command, "--install-extension \"" + vsixPath + "\" --force");

      if (!IsInstalled(command))
      {
        throw new InvalidOperationException("WT Trim extension installation verification failed.");
      }

      return true;
    }
    finally
    {
      Directory.Delete(directory, true);
    }
  }

  internal static void Uninstall()
  {
    string command = FindCode();

    if (command == null)
      return;

    if (IsInstalled(command))
    {
      Run(command, "--uninstall-extension " + ExtensionId);

      if (IsInstalled(command))
      {
        throw new InvalidOperationException("WT Trim extension removal failed.");
      }
    }
  }
}

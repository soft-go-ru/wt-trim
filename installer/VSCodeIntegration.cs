// installer/VSCodeIntegration.cs
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Web.Script.Serialization;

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

  private static string QuoteArgument(string value)
  {
    if (value.IndexOfAny(new char[] { '"', '%', '\r', '\n', '\0' }) >= 0 || value.EndsWith("\\"))
    {
      throw new InvalidOperationException("Unsupported characters in VS Code argument.");
    }

    return "\"" + value + "\"";
  }

  private static string Run(string command, string arguments)
  {
    var startInfo = new ProcessStartInfo();

    startInfo.FileName = Path.Combine(Environment.SystemDirectory, "cmd.exe");

    startInfo.Arguments = "/d /s /v:off /c \"" + QuoteArgument(command) + " " + arguments + "\"";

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

  private static List<string> GetProfiles()
  {
    var profiles = new List<string>();

    // The default profile does not require --profile.
    profiles.Add(null);

    string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
      @"Code\User\globalStorage\storage.json");

    if (!File.Exists(path))
      return profiles;

    var serializer = new JavaScriptSerializer();

    serializer.MaxJsonLength = int.MaxValue;
    serializer.RecursionLimit = 256;

    var storage = serializer.Deserialize<Dictionary<string, object>>(File.ReadAllText(path));

    object profilesValue;

    if (!storage.TryGetValue("userDataProfiles", out profilesValue))
    {
      return profiles;
    }

    var entries = profilesValue as System.Collections.IList;

    if (entries == null)
    {
      throw new InvalidOperationException("Invalid VS Code profiles data.");
    }

    foreach (object entry in entries)
    {
      var profile = entry as Dictionary<string, object>;

      if (profile == null)
        continue;

      object nameValue;

      if (!profile.TryGetValue("name", out nameValue))
        continue;

      string name = nameValue as string;

      if (string.IsNullOrWhiteSpace(name))
        continue;

      if (name.StartsWith("-"))
      {
        throw new InvalidOperationException("Unsupported VS Code profile name.");
      }

      QuoteArgument(name);

      if (!profiles.Contains(name))
        profiles.Add(name);
    }

    return profiles;
  }

  private static string ProfileArguments(string profile)
  {
    if (profile == null)
      return "";

    return " --profile " + QuoteArgument(profile);
  }

  private static string GetProfileName(string profile)
  {
    return profile ?? "Default";
  }

  private static bool IsInstalled(string command, string profile)
  {
    string extensions = Run(command, "--list-extensions" + ProfileArguments(profile));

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

    List<string> profiles = GetProfiles();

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

      foreach (string profile in profiles)
      {
        Run(command, "--install-extension " + QuoteArgument(vsixPath) + " --force" +
                       ProfileArguments(profile));

        if (!IsInstalled(command, profile))
        {
          throw new InvalidOperationException(
            "WT Trim installation failed in profile: " + GetProfileName(profile));
        }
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

    List<string> profiles = GetProfiles();

    foreach (string profile in profiles)
    {
      if (!IsInstalled(command, profile))
        continue;

      Run(command, "--uninstall-extension " + ExtensionId + ProfileArguments(profile));

      if (IsInstalled(command, profile))
      {
        throw new InvalidOperationException(
          "WT Trim removal failed in profile: " + GetProfileName(profile));
      }
    }
  }
}

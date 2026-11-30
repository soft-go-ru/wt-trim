// Program.cs
using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Automation;
using System.Windows.Forms;

internal static class Program
{
  private const int WH_KEYBOARD_LL = 13;
  private const int WM_KEYDOWN = 0x0100;
  private const int WM_KEYUP = 0x0101;

  private const int VK_C = 0x43;
  private const int VK_CONTROL = 0x11;
  private const int VK_SHIFT = 0x10;
  private const int VK_MENU = 0x12;

  private static IntPtr hook;
  private static bool captured;
  private static int copying;

  private static readonly HookProc callback = KeyboardHook;

  private delegate IntPtr HookProc(int code, IntPtr wParam, IntPtr lParam);

  [DllImport("user32.dll", SetLastError = true)]
  private static extern IntPtr SetWindowsHookEx(
    int idHook, HookProc proc, IntPtr module, uint threadId);

  [DllImport("user32.dll")]
  private static extern bool UnhookWindowsHookEx(IntPtr hook);

  [DllImport("user32.dll")]
  private static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr wParam, IntPtr lParam);

  [DllImport("user32.dll")]
  private static extern short GetAsyncKeyState(int key);

  [DllImport("user32.dll")]
  private static extern IntPtr GetForegroundWindow();

  [DllImport("user32.dll")]
  private static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);

  [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
  private static extern IntPtr GetModuleHandle(string name);

  [STAThread]
  private static void Main()
  {
    bool created;

    using (var mutex = new Mutex(true, "WTTrim", out created))
    {
      if (!created)
        return;

      using (var trayIcon = System.Drawing.Icon.ExtractAssociatedIcon(System.Windows.Forms.Application.ExecutablePath))
      using (var tray = new NotifyIcon())
      {
        tray.Icon = trayIcon ?? SystemIcons.Application;
        tray.Text = "WT Trim";
        tray.ContextMenuStrip = new ContextMenuStrip();

        tray.ContextMenuStrip.Items.Add("Exit", null, delegate { Application.Exit(); });

        hook = SetWindowsHookEx(WH_KEYBOARD_LL, callback, GetModuleHandle(null), 0);

        if (hook == IntPtr.Zero)
        {
          MessageBox.Show("Cannot register keyboard hook.");
          return;
        }

        tray.Visible = true;

        try
        {
          Application.Run();
        }
        finally
        {
          tray.Visible = false;
          UnhookWindowsHookEx(hook);
        }
      }
    }
  }

  private static bool IsKeyDown(int key)
  {
    return (GetAsyncKeyState(key) & 0x8000) != 0;
  }

  private static bool IsWindowsTerminal(IntPtr window)
  {
    uint processId;

    GetWindowThreadProcessId(window, out processId);

    try
    {
      using (var process = Process.GetProcessById((int)processId))
      {
        return process.ProcessName.Equals("WindowsTerminal", StringComparison.OrdinalIgnoreCase);
      }
    }
    catch
    {
      return false;
    }
  }

  private static IntPtr KeyboardHook(int code, IntPtr wParam, IntPtr lParam)
  {
    if (code >= 0 && Marshal.ReadInt32(lParam) == VK_C)
    {
      int message = wParam.ToInt32();

      if (message == WM_KEYUP && captured)
      {
        captured = false;
        return new IntPtr(1);
      }

      if (message == WM_KEYDOWN)
      {
        if (captured)
          return new IntPtr(1);

        if (IsKeyDown(VK_CONTROL) && IsKeyDown(VK_SHIFT) && !IsKeyDown(VK_MENU) &&
            !IsKeyDown(0x5B) && !IsKeyDown(0x5C))
        {
          IntPtr window = GetForegroundWindow();

          if (IsWindowsTerminal(window))
          {
            captured = true;

            if (Interlocked.Exchange(ref copying, 1) == 0)
            {
              var worker = new Thread(delegate() { CopyTerminal(window); });

              worker.IsBackground = true;
              worker.SetApartmentState(ApartmentState.STA);
              worker.Start();
            }

            return new IntPtr(1);
          }
        }
      }
    }

    return CallNextHookEx(hook, code, wParam, lParam);
  }

  private static void CopyTerminal(IntPtr window)
  {
    try
    {
      if (GetForegroundWindow() != window)
        return;

      var element = AutomationElement.FocusedElement;

      if (element == null)
        return;

      object pattern;

      if (!element.TryGetCurrentPattern(TextPattern.Pattern, out pattern))
        return;

      string text = ((TextPattern)pattern).DocumentRange.GetText(-1);

      text = Regex.Replace(text, @"[ \t]+(?=\r?$)", "", RegexOptions.Multiline);
      text = Regex.Replace(text, @"(?:\r\n|\n|\r)[ \t\r\n]*\z", "");

      if (GetForegroundWindow() != window)
        return;

      if (!string.IsNullOrEmpty(text))
        Clipboard.SetDataObject(text, true, 5, 50);
    }
    catch (Exception error)
    {
      MessageBox.Show(error.Message, "WT Trim");
    }
    finally
    {
      Interlocked.Exchange(ref copying, 0);
    }
  }
}

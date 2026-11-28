using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Media;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Security;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace WinterDesktop;

internal static class Program
{
	[STAThread]
	private static void Main(string[] args)
	{
		if (args.Length > 0 && args[0] == "--apply-update")
		{
			GitHubUpdates.Apply(args);
			return;
		}
		bool createdNew;
		using (new Mutex(initiallyOwned: true, "Local\\WinterDesktop.SoftSnow.v2", out createdNew))
		{
			if (!createdNew)
			{
				return;
			}
			Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
			try
			{
				try
				{
					Native.SetProcessDpiAwarenessContext(new IntPtr(-4));
				}
				catch (EntryPointNotFoundException)
				{
					Native.SetProcessDPIAware();
				}
				Application.EnableVisualStyles();
				Application.SetCompatibleTextRenderingDefault(defaultValue: false);
				GitHubUpdates.Cleanup();
				Application.Run(new SnowWindow());
			}
			catch (Exception ex2)
			{
				try
				{
					string directoryName = Path.GetDirectoryName(Preferences.FilePath);
					Directory.CreateDirectory(directoryName);
					File.WriteAllText(Path.Combine(directoryName, "error.log"), string.Concat(DateTime.Now, Environment.NewLine, ex2));
				}
				catch (IOException)
				{
				}
				catch (UnauthorizedAccessException)
				{
				}
				MessageBox.Show("Не удалось продолжить работу. Перезапустите приложение.\nЕсли журнал удалось сохранить, он находится в %LOCALAPPDATA%\\QuietSnow\\error.log.", "Тихий снег", MessageBoxButtons.OK, MessageBoxIcon.Hand);
			}
		}
	}
}

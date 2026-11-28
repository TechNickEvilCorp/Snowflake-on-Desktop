using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace WinterDesktop;

internal static class DisplayTools
{
	[DllImport("user32.dll")]
	private static extern IntPtr MonitorFromPoint(Point point, uint flags);

	[DllImport("shcore.dll")]
	private static extern int GetDpiForMonitor(IntPtr monitor, int type, out uint x, out uint y);

	internal static string Scale(Screen screen)
	{
		try
		{
			if (GetDpiForMonitor(MonitorFromPoint(screen.Bounds.Location, 2), 0, out uint x, out _) == 0)
				return Math.Round(x * 100.0 / 96) + "%";
		}
		catch (DllNotFoundException) { }
		catch (EntryPointNotFoundException) { }
		return "—";
	}

	internal static void Settings(FlowLayoutPanel panel, Preferences prefs)
	{
		var identify = new Button { Text = "Показать номера экранов", AutoSize = true };
		identify.Click += (sender, args) => Identify();
		panel.Controls.Add(identify);
		int number = 0;
		foreach (Screen screen in Screen.AllScreens)
		{
			string id = screen.DeviceName;
			var group = new GroupBox
			{
				Text = "Экран " + ++number + (screen.Primary ? " · основной" : "") +
					" · " + screen.Bounds.Width + " × " + screen.Bounds.Height,
				Width = 465, Height = 70
			};
			var snow = new CheckBox { Text = "Снег", Checked = (prefs.DisplayMask(id) & 1) != 0, AutoSize = true, Left = 14, Top = 28 };
			var lights = new CheckBox { Text = "Гирлянды", Checked = (prefs.DisplayMask(id) & 2) != 0, AutoSize = true, Left = 160, Top = 28 };
			void Save(object sender, EventArgs args) => prefs.DisplayMasks[id] = (snow.Checked ? 1 : 0) | (lights.Checked ? 2 : 0);
			snow.CheckedChanged += Save;
			lights.CheckedChanged += Save;
			group.Controls.Add(snow);
			group.Controls.Add(lights);
			panel.Controls.Add(group);
		}
	}

	private static void Identify()
	{
		int number = 0;
		foreach (Screen screen in Screen.AllScreens)
		{
			var display = new Form
			{
				FormBorderStyle = FormBorderStyle.None, TopMost = true, ShowInTaskbar = false,
				StartPosition = FormStartPosition.Manual,
				Bounds = new Rectangle(screen.WorkingArea.Left + 22, screen.WorkingArea.Top + 22, 108, 92),
				BackColor = Color.FromArgb(24, 35, 51)
			};
			display.Controls.Add(new Label
			{
				Text = (++number).ToString(), Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter,
				ForeColor = Color.White, Font = new Font("Segoe UI", 36f, FontStyle.Bold)
			});
			var timer = new Timer { Interval = 3000 };
			timer.Tick += (sender, args) => display.Close();
			display.FormClosed += (sender, args) => timer.Dispose();
			display.Show();
			timer.Start();
		}
	}

	internal static void Report(string text)
	{
		using var dialog = new Form
		{
			Text = "Тихий снег · Экраны", ClientSize = new Size(530, 320),
			StartPosition = FormStartPosition.CenterScreen, TopMost = true
		};
		var report = new TextBox
		{
			Text = text.Replace("\r", "").Replace("\n", Environment.NewLine), Dock = DockStyle.Fill,
			Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical
		};
		var action = new Button { Text = "Скопировать отчёт", Height = 34, Dock = DockStyle.Bottom };
		action.Click += (sender, args) => { Clipboard.SetText(text); action.Text = "Скопировано"; };
		dialog.Controls.Add(report);
		dialog.Controls.Add(action);
		dialog.ShowDialog();
	}

	internal static Control GarlandPreview(Preferences prefs)
	{
		var panel = new Panel { Size = new Size(465, 100), BackColor = Color.FromArgb(30, 37, 47) };
		var surface = new Surface("preview", new Rectangle(12, 12, 441, 2), false);
		var preview = new World(0) { EffectPreferences = prefs };
		panel.Paint += (sender, e) =>
		{
			if (!prefs.Garland)
				return;
			e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
			preview.GarlandTheme = prefs.Theme;
			preview.LampScale = prefs.LampSize / 100f;
			preview.LightLevel = prefs.Brightness / 100f;
			Painter.DrawGarland(e.Graphics, surface, 0, preview);
		};
		return panel;
	}
}

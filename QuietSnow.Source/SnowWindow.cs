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

public sealed class SnowWindow : Form
{
	private const int Transparent = 32;

	private const int ToolWindow = 128;

	private const int NoActivate = 134217728;

	private const int Layered = 524288;

	public readonly World world = new World(5721);

	private readonly Preferences preferences = Preferences.Load(Preferences.FilePath);

	private ToolStripMenuItem pauseItem;
	private ToolStripMenuItem snowDriveItem;
	private readonly System.Windows.Forms.Timer pauseTimer = new System.Windows.Forms.Timer { Interval = 1000 };
	private DateTime? resumeAt;
	private readonly System.Windows.Forms.Timer updateTimer = new System.Windows.Forms.Timer { Interval = 5000 };
	private bool updateBusy;

	private ToolStripMenuItem exitItem;

	private Icon appIcon;

	private Native.WinEventProc locationCallback;

	public IntPtr locationHook;

	private bool locationPending;

	private System.Threading.Timer frameTimer;

	private int framePending;

	private volatile bool closing;

	public readonly Stopwatch clock = Stopwatch.StartNew();

	private readonly NotifyIcon tray = new NotifyIcon();

	private readonly uint processId = (uint)Process.GetCurrentProcess().Id;

	private LayerCanvas canvas;

	public Rectangle desktop;

	private string screenLayout;

	private bool paused;

	private bool clockPeriod;

	private bool mousePassThrough = true;

	private double last;

	private PointF previous;

	internal int PresentedFrames;

	internal int LocationRefreshes;

	internal double RenderMilliseconds;

	private OptionsWindow options;

	private bool sessionLocked;

	private bool sleeping;

	private bool sessionRegistered;

	private int frameInterval = 16;

	private double lastPresent = -1.0;

	private int lastRenderedLayout = -1;

	private bool lastInactive;

	private readonly uint taskbarCreated = Native.RegisterWindowMessage("TaskbarCreated");

	public readonly Dictionary<IntPtr, Rectangle> frameInsets = new Dictionary<IntPtr, Rectangle>();

	public readonly Dictionary<IntPtr, Rectangle> lastNativeRects = new Dictionary<IntPtr, Rectangle>();

	private readonly Dictionary<uint, string> inputProcesses = new Dictionary<uint, string>();

	private bool Suspended
	{
		get
		{
			if (!sessionLocked)
			{
				return sleeping;
			}
			return true;
		}
	}

	private bool AllCovered
	{
		get
		{
			if (world.Screens.Count == 0)
			{
				return false;
			}
			foreach (ScreenArea screen in world.Screens)
			{
				bool flag = false;
				foreach (Rectangle fullScreenCover in world.FullScreenCovers)
				{
					if (fullScreenCover.Contains(screen.SnowArea))
					{
						flag = true;
						break;
					}
				}
				if (!flag)
				{
					return false;
				}
			}
			return true;
		}
	}

	protected override bool ShowWithoutActivation => true;

	protected override CreateParams CreateParams
	{
		get
		{
			CreateParams createParams = base.CreateParams;
			createParams.ExStyle |= 134742176;
			return createParams;
		}
	}

	private void ApplyPreferences()
	{
		world.EffectPreferences = preferences;
		VehicleOptions.Apply(world, preferences);
		world.GarlandEnabled = preferences.Garland;
		world.SetIntensity(preferences.Intensity);
		world.SetAccumulation(preferences.Ground, preferences.Windows);
		world.MeltSnow = preferences.Melt;
		world.NaturalSnow = preferences.Settle;
		world.GarlandTheme = preferences.Theme;
		world.LampScale = (float)preferences.LampSize / 100f;
		world.LightLevel = (float)preferences.Brightness / 100f;
		world.TwinkleSpeed = (float)preferences.Twinkle / 100f;
		world.SwayStrength = (float)preferences.Sway / 100f;
		if (preferences.Sway == 0)
		{
			foreach (Surface surface in world.Surfaces)
			{
				surface.GarlandSwing = (surface.GarlandVelocity = 0f);
				Array.Clear(surface.CordSway, 0, 16);
				Array.Clear(surface.CordSwaySpeed, 0, 16);
				Array.Clear(surface.CordSpeed, 0, 16);
			}
		}
		world.Release();
		base.Capture = false;
	}

	private void ShowScreenStatus()
	{
		RefreshWindows();
		StringBuilder stringBuilder = new StringBuilder("Тихий снег V2 · Проверка экранов\n\n");
		int num = 0;
		Screen[] allScreens = Screen.AllScreens;
		foreach (Screen screen in allScreens)
		{
			Rectangle workingArea = screen.WorkingArea;
			workingArea.Offset(-desktop.X, -desktop.Y);
			bool flag = false;
			foreach (Rectangle fullScreenCover in world.FullScreenCovers)
			{
				if (fullScreenCover.Contains(workingArea))
				{
					flag = true;
				}
			}
			stringBuilder.AppendLine("Экран " + ++num + (screen.Primary ? " · основной" : ""));
			stringBuilder.AppendLine(screen.Bounds.Width + " × " + screen.Bounds.Height + ", положение " + screen.Bounds.X + ", " + screen.Bounds.Y);
			stringBuilder.AppendLine("Масштаб Windows " + DisplayTools.Scale(screen));
			int mask = preferences.DisplayMask(screen.DeviceName);
			stringBuilder.AppendLine("Снег " + ((mask & 1) != 0 ? "включён" : "выключен") +
				", гирлянды " + ((mask & 2) != 0 && preferences.Garland ? "включены" : "выключены") + ".");
			if (flag)
				stringBuilder.AppendLine("Эффекты скрыты активным полноэкранным окном.");
			stringBuilder.AppendLine();
		}
		stringBuilder.AppendLine("Снег: " + preferences.Intensity + "%. Гирлянда: " + (preferences.Garland ? "включена" : "выключена") + ".");
		DisplayTools.Report(stringBuilder.ToString());
	}

	private void OpenOptions()
	{
		if (options != null && !options.IsDisposed)
		{
			PresentOptions(options);
			return;
		}
		options = new OptionsWindow(preferences, delegate(Preferences next, bool startup)
		{
			Preferences preferences = this.preferences.Copy();
			if (!next.Save(Preferences.FilePath))
			{
				MessageBox.Show(options, "Не удалось сохранить настройки.", "Тихий снег");
				return false;
			}
			try
			{
				if (startup || RunAtLogin.Enabled)
				{
					RunAtLogin.Set(startup);
				}
			}
			catch (Exception ex)
			{
				if (!(ex is IOException) && !(ex is UnauthorizedAccessException) && !(ex is SecurityException))
				{
					throw;
				}
				preferences.Save(Preferences.FilePath);
				MessageBox.Show(options, "Не удалось изменить автозапуск: " + ex.Message, "Тихий снег");
				return false;
			}
			this.preferences.CopyFrom(next);
			if (next.AutoUpdate && !preferences.AutoUpdate)
				updateTimer.Interval = 5000;
			ApplyPreferences();
			Render();
			return true;
		});
		PresentOptions(options);
	}

	private static void PresentOptions(OptionsWindow form)
	{
		Rectangle visible = Rectangle.Intersect(form.Bounds, Screen.FromRectangle(form.Bounds).WorkingArea);
		if (!form.Visible || visible.Width < 140 || visible.Height < 80)
		{
			Rectangle area = Screen.FromPoint(Cursor.Position).WorkingArea;
			form.StartPosition = FormStartPosition.Manual;
			form.Location = new Point(area.Left + Math.Max(0, (area.Width - form.Width) / 2),
				area.Top + Math.Max(0, (area.Height - form.Height) / 2));
		}
		form.TopMost = true;
		if (form.WindowState == FormWindowState.Minimized)
			form.WindowState = FormWindowState.Normal;
		if (!form.Visible)
			form.Show();
		form.BringToFront();
		form.Activate();
	}

	public SnowWindow()
	{
		Text = "Тихий снег";
		base.FormBorderStyle = FormBorderStyle.None;
		base.ShowInTaskbar = false;
		base.TopMost = true;
		base.AutoScaleMode = AutoScaleMode.None;
		ContextMenuStrip contextMenuStrip = new ContextMenuStrip();
		contextMenuStrip.Items.Add("Тихий снег · V2").Enabled = false;
		pauseItem = new ToolStripMenuItem("Приостановить снег");
		ToolStripMenuItem toolStripMenuItem = pauseItem;
		EventHandler value = delegate
		{
			TogglePause();
		};
		toolStripMenuItem.Click += value;
		contextMenuStrip.Items.Add(pauseItem);
		contextMenuStrip.Items.Add("Настройки…", null, delegate
		{
			BeginInvoke((Action)OpenOptions);
		});
		var snowMenu = new ToolStripMenuItem("Снег");
		contextMenuStrip.Items.Add(snowMenu);
		snowMenu.DropDownItems.Add("Пауза на 30 минут", null, (s, e) => PauseFor(TimeSpan.FromMinutes(30)));
		snowMenu.DropDownItems.Add("Пауза на 2 часа", null, (s, e) => PauseFor(TimeSpan.FromHours(2)));
		snowDriveItem = new ToolStripMenuItem("Показать событие: машина в снегу", null, (s, e) => ShowSnowDrive());
		snowMenu.DropDownItems.Add(snowDriveItem);
		snowMenu.DropDownItems.Add("Очистить снег и снеговиков", null, delegate
		{
			world.Clear();
			Render();
		});
		var helpMenu = new ToolStripMenuItem("Справка и обновления");
		contextMenuStrip.Items.Add(helpMenu);
		helpMenu.DropDownItems.Add("Проверить экраны…", null, delegate
		{
			ShowScreenStatus();
		});
		helpMenu.DropDownItems.Add("Проверить обновления…", null, delegate
		{
			CheckUpdates(true);
		});
		helpMenu.DropDownItems.Add("Что нового?", null, delegate
		{
			string version = Assembly.GetExecutingAssembly().GetName().Version.ToString(3);
			Process.Start(new ProcessStartInfo("https://github.com/TechNickEvilCorp/Snowflake-on-Desktop/releases/tag/v" + version) { UseShellExecute = true });
		});
		helpMenu.DropDownItems.Add("Краткая справка", null, delegate
		{
			MessageBox.Show("Запуск: достаточно одного EXE. Установка и интернет не нужны.\n\nПравый щелчок по снежинке в трее — меню.\nДвойной щелчок — пауза; Ctrl+Shift+Q — выход, если сочетание свободно.\n\nВ настройках: снег, накопление, таяние, гирлянда и экономия ресурсов. Параметры общие для всех экранов.\nНа развёрнутых окнах гирлянды нет. Активное полноэкранное окно скрывает эффект на своём мониторе.\n\nДля обновления завершите старую версию через трей. Если включён автозапуск, нажмите «Применить» в настройках новой версии.\nНастройки сохраняются в %LOCALAPPDATA%\\QuietSnow. Перед удалением отключите автозапуск.", "Тихий снег · Справка", MessageBoxButtons.OK, MessageBoxIcon.Asterisk);
		});
		helpMenu.DropDownItems.Add("О приложении", null, delegate
		{
			MessageBox.Show("Тихий снег V2\nСделали Codex, Василий и Никитос\n\nСнег и снеговики на рабочем столе.\n\nДвойной щелчок по значку — пауза.\nCtrl+Shift+Q — выход.\nНастройки сохраняются автоматически.\nРаботает без интернета и установки.", "Тихий снег", MessageBoxButtons.OK, MessageBoxIcon.Asterisk);
		});
		exitItem = new ToolStripMenuItem("Выход · Ctrl+Shift+Q", null, delegate
		{
			Close();
		});
		contextMenuStrip.Items.Add(exitItem);
		appIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
		tray.Icon = appIcon;
		tray.Text = "Тихий снег · снег идёт";
		tray.ContextMenuStrip = contextMenuStrip;
		tray.DoubleClick += delegate
		{
			TogglePause();
		};
		tray.Visible = true;
		ApplyPreferences();
		base.MouseDown += Press;
		base.MouseMove += Drag;
		base.MouseUp += Release;
		base.MouseCaptureChanged += delegate
		{
			if (!base.Capture)
			{
				world.Release();
			}
		};
		SetupScreens();
	}

	private void SavePreferences()
	{
		if (!preferences.Save(Preferences.FilePath))
		{
			tray.ShowBalloonTip(4000, "Тихий снег", "Не удалось сохранить настройки. Они действуют до выхода.", ToolTipIcon.Warning);
		}
	}

	private void TogglePause()
	{
		resumeAt = null;
		pauseTimer.Stop();
		paused = !paused;
		snowDriveItem.Enabled = !paused;
		ExtraScenes.CancelInput(world);
		world.MotionEffectsEnabled = !paused && !Suspended;
		world.Release();
		base.Capture = false;
		pauseItem.Text = (paused ? "Продолжить снег" : "Приостановить снег");
		pauseItem.Checked = paused;
		tray.Text = (paused ? "Тихий снег · пауза" : "Тихий снег · снег идёт");
		UpdateMouseAccess();
		TowRecovery.PauseIcon(tray, paused);
	}

	private void PauseFor(TimeSpan duration)
	{
		if (!paused)
			TogglePause();
		resumeAt = DateTime.UtcNow + duration;
		pauseTimer.Start();
	}

	private void ShowSnowDrive()
	{
		if (paused || Suspended)
			return;
		RefreshWindows();
		Point cursor = Cursor.Position;
		cursor.Offset(-desktop.X, -desktop.Y);
		if (!world.SnowDrive.Start(world, true, cursor))
			tray.ShowBalloonTip(3200, "Тихий снег", "Нужен свободный участок у нижнего края экрана. Если заезд уже идёт, дождитесь его окончания.", ToolTipIcon.Info);
		else
			Render();
	}

	protected override void OnShown(EventArgs e)
	{
		base.OnShown(e);
		pauseTimer.Tick += (s, args) =>
		{
			if (resumeAt.HasValue && DateTime.UtcNow >= resumeAt.Value)
				TogglePause();
		};
		updateTimer.Tick += delegate
		{
			updateTimer.Interval = 6 * 60 * 60 * 1000;
			if (preferences.AutoUpdate)
				CheckUpdates(false);
		};
		updateTimer.Start();
		sessionRegistered = Native.WTSRegisterSessionNotification(base.Handle, 0);
		if (!Native.RegisterHotKey(base.Handle, 2, 16390u, 81u))
		{
			exitItem.Text = "Выход";
			tray.ShowBalloonTip(5000, "Тихий снег", "Ctrl+Shift+Q уже занято. Для выхода используйте меню значка в трее.", ToolTipIcon.Info);
		}
		locationCallback = delegate(IntPtr hook, uint evt, IntPtr window, int obj, int child, uint thread, uint time)
		{
			if (!closing && !Suspended && !paused && obj == 0 && child == 0 && lastNativeRects.ContainsKey(window))
			{
				WindowTracking.Mark(window);
				if (!locationPending)
				{
					locationPending = true;
					try
					{
						BeginInvoke((Action)delegate
						{
							locationPending = false;
							if (!closing && !base.IsDisposed)
							{
								LocationRefreshes++;
								WindowTracking.MoveRefresh(this);
							}
						});
					}
					catch (InvalidOperationException)
					{
						locationPending = false;
					}
				}
			}
		};
		locationHook = Native.SetWinEventHook(32779u, 32779u, IntPtr.Zero, locationCallback, 0u, 0u, 2u);
		RefreshWindows();
		Render();
		Native.HonorTimerResolution();
		clockPeriod = Native.timeBeginPeriod(1u) == 0;
		last = clock.Elapsed.TotalSeconds;
		frameTimer = new System.Threading.Timer(delegate
		{
			if (closing || Interlocked.Exchange(ref framePending, 1) != 0)
			{
				return;
			}
			try
			{
				BeginInvoke((Action)delegate
				{
					try
					{
						if (!closing)
						{
							Frame();
						}
					}
					finally
					{
						Interlocked.Exchange(ref framePending, 0);
					}
				});
			}
			catch (InvalidOperationException)
			{
				Interlocked.Exchange(ref framePending, 0);
			}
		}, null, 0, 16);
	}

	private void SetupScreens()
	{
		Rectangle virtualScreen = SystemInformation.VirtualScreen;
		string text = virtualScreen.ToString();
		Screen[] allScreens = Screen.AllScreens;
		foreach (Screen screen in allScreens)
		{
			object obj = text;
			text = string.Concat(obj, "|", screen.DeviceName, screen.Bounds, screen.WorkingArea);
		}
		if (!(text == screenLayout) || canvas == null)
		{
			LayerCanvas layerCanvas = new LayerCanvas(virtualScreen.Width, virtualScreen.Height);
			desktop = virtualScreen;
			base.Bounds = desktop;
			if (canvas != null)
			{
				canvas.Dispose();
			}
			canvas = layerCanvas;
			if (screenLayout != null)
			{
				world.Clear();
				world.Surfaces.Clear();
				world.Release();
				base.Capture = false;
				frameInsets.Clear();
				lastNativeRects.Clear();
			}
			screenLayout = text;
			List<ScreenArea> list = new List<ScreenArea>();
			Screen[] allScreens2 = Screen.AllScreens;
			foreach (Screen screen2 in allScreens2)
			{
				Rectangle bounds = screen2.Bounds;
				Rectangle workingArea = screen2.WorkingArea;
				bounds.Offset(-desktop.X, -desktop.Y);
				workingArea.Offset(-desktop.X, -desktop.Y);
				list.Add(new ScreenArea(screen2.DeviceName, bounds, workingArea));
			}
			world.SetScreens(list);
		}
	}

	protected override void WndProc(ref Message m)
	{
		if (m.Msg == 786 && m.WParam.ToInt32() == 2)
		{
			Close();
			return;
		}
		if (taskbarCreated != 0 && m.Msg == taskbarCreated && !closing)
		{
			tray.Visible = false;
			tray.Visible = true;
		}
		if (m.Msg == 689)
		{
			if (m.WParam.ToInt32() == 7)
			{
				sessionLocked = true;
			}
			if (m.WParam.ToInt32() == 8)
			{
				sessionLocked = false;
			}
			last = clock.Elapsed.TotalSeconds;
			world.Release();
			base.Capture = false;
		}
		if (m.Msg == 536)
		{
			if (m.WParam.ToInt32() == 4)
			{
				sleeping = true;
				world.Release();
				base.Capture = false;
			}
			if (m.WParam.ToInt32() == 7 || m.WParam.ToInt32() == 18)
			{
				sleeping = false;
			}
			last = clock.Elapsed.TotalSeconds;
		}
		if (m.Msg == 33)
		{
			m.Result = new IntPtr(3);
			return;
		}
		if ((m.Msg == 126 || m.Msg == 736 || m.Msg == 26) && base.IsHandleCreated && !base.IsDisposed && !closing)
		{
			BeginInvoke((Action)delegate
			{
				if (!base.IsDisposed && !closing)
				{
					SetupScreens();
					RefreshWindows();
					Render();
				}
			});
		}
		base.WndProc(ref m);
	}

	private void UpdateMouseAccess()
	{
		RoadLane.KeepCapture(world, base.Capture);
		Point position = Cursor.Position;
		bool overOptions = options != null && !options.IsDisposed && options.Visible && options.Bounds.Contains(position);
		position.Offset(-desktop.Left, -desktop.Top);
		if (base.Capture)
		{
			foreach (Rectangle fullScreenCover in world.FullScreenCovers)
			{
				if (fullScreenCover.Contains(position))
				{
					world.Release();
					base.Capture = false;
					break;
				}
			}
		}
		world.Pointer = position;
		world.PointerPresent = !overOptions && !paused && !Suspended && preferences.Interactive && world.InSnowArea(position);
		bool flag = overOptions || paused || Suspended || !preferences.Interactive || (!base.Capture && !world.HitTest(position));
		if (flag != mousePassThrough)
		{
			int windowLong = Native.GetWindowLong(base.Handle, -20);
			Native.SetWindowLong(base.Handle, -20, flag ? (windowLong | 0x20) : (windowLong & -33));
			mousePassThrough = (Native.GetWindowLong(base.Handle, -20) & 0x20) != 0;
			Native.SetWindowPos(base.Handle, IntPtr.Zero, 0, 0, 0, 0, 55u);
			Cursor = (flag ? Cursors.Default : Cursors.Hand);
		}
	}

	internal static bool ValidFrameInsets(Rectangle insets)
	{
		if (insets.X >= 0 && insets.Y >= 0 && insets.Width >= 0 && insets.Height >= 0 && insets.X <= 32 && insets.Y <= 32 && insets.Width <= 32)
		{
			return insets.Height <= 32;
		}
		return false;
	}

	public static Rectangle FollowNativeFrame(Rectangle raw, Rectangle insets)
	{
		return Rectangle.FromLTRB(raw.Left + insets.Left, raw.Top + insets.Top, raw.Right - insets.Width, raw.Bottom - insets.Height);
	}

	internal static bool IsTransparentSnapHost(string className, int exStyle)
	{
		if ((exStyle & 0x800A0) == 524448)
		{
			return true;
		}
		if (className == "CEF-OSC-WIDGET" && (exStyle & 0x8080080) == 134742144)
		{
			return true;
		}
		if (className == "XamlExplorerHostIslandWindow")
		{
			return (exStyle & 0x800A0) == 524448;
		}
		return false;
	}

	internal static bool CanDecorateWindow(string className, int style, int exStyle, Rectangle bounds)
	{
		if (bounds.Width < 100 || bounds.Height < 60)
		{
			return false;
		}
		if ((exStyle & 0x8000080) != 0)
		{
			return false;
		}
		switch (className)
		{
		case "#32768":
		case "tooltips_class32":
		case "XamlExplorerHostIslandWindow":
		case "Microsoft.UI.Content.PopupWindowSiteBridge":
		case "Windows.UI.Input.InputSite.WindowClass":
		case "SysShadow":
		case "MozillaDropShadowWindowClass":
			return false;
		default:
			if ((style & int.MinValue) != 0 && (style & 0xC40000) == 0 && (exStyle & 0x40000) == 0)
			{
				return false;
			}
			return true;
		}
	}

	internal static bool IsInputBackdrop(string cls, string processName, int exStyle)
	{
		if (cls == "Windows.UI.Core.CoreWindow" && string.Equals(processName, "TextInputHost", StringComparison.OrdinalIgnoreCase))
		{
			return (exStyle & 0x200000) != 0;
		}
		return false;
	}

	public void RefreshWindows()
	{
		IntPtr foreground = Native.GetForegroundWindow();
		List<WindowInfo> candidates = new List<WindowInfo>();
		HashSet<IntPtr> live = new HashSet<IntPtr>();
		List<Rectangle> taskbars = new List<Rectangle>();
		Native.EnumWindows(delegate(IntPtr h, IntPtr p)
		{
			Native.GetWindowThreadProcessId(h, out var process);
			if ((process == processId && h == base.Handle) || !Native.IsWindowVisible(h) || Native.IsIconic(h))
			{
				return true;
			}
			if (Native.DwmGetWindowAttribute(h, 14, out int value, 4) == 0 && value != 0)
			{
				return true;
			}
			StringBuilder stringBuilder = new StringBuilder(128);
			Native.GetClassName(h, stringBuilder, 128);
			string text = stringBuilder.ToString();
			if (text == "Progman" || text == "WorkerW")
			{
				return true;
			}
			int windowLong = Native.GetWindowLong(h, -20);
			if (IsTransparentSnapHost(text, windowLong))
			{
				return true;
			}
			if (text == "Windows.UI.Core.CoreWindow")
			{
				if (!inputProcesses.TryGetValue(process, out var value2))
				{
					try
					{
						using Process process2 = Process.GetProcessById((int)process);
						value2 = process2.ProcessName;
					}
					catch (ArgumentException)
					{
						value2 = "";
					}
					catch (Win32Exception)
					{
						value2 = "";
					}
					inputProcesses[process] = value2;
				}
				if (IsInputBackdrop(text, value2, windowLong))
				{
					return true;
				}
			}
			if (text == "Shell_TrayWnd" || text == "Shell_SecondaryTrayWnd")
			{
				if (Native.GetWindowRect(h, out var r))
				{
					taskbars.Add(new Rectangle(r.Left - desktop.Left, r.Top - desktop.Top, r.Right - r.Left, r.Bottom - r.Top));
				}
				return true;
			}
			if (!Native.GetWindowRect(h, out var r2))
			{
				return true;
			}
			Rectangle rectangle = Rectangle.FromLTRB(r2.Left, r2.Top, r2.Right, r2.Bottom);
			Rectangle rectangle2 = rectangle;
			if (Native.DwmGetWindowAttribute(h, 9, out Native.RECT r3, 16) == 0)
			{
				rectangle2 = Rectangle.FromLTRB(r3.Left, r3.Top, r3.Right, r3.Bottom);
			}
			Rectangle value3;
			bool flag = lastNativeRects.TryGetValue(h, out value3) && value3 == rectangle;
			Rectangle value4;
			bool flag2 = frameInsets.TryGetValue(h, out value4);
			Rectangle rectangle3 = new Rectangle(rectangle2.Left - rectangle.Left, rectangle2.Top - rectangle.Top, rectangle.Right - rectangle2.Right, rectangle.Bottom - rectangle2.Bottom);
			if ((flag || !flag2) && ValidFrameInsets(rectangle3))
			{
				value4 = rectangle3;
				frameInsets[h] = value4;
			}
			rectangle2 = FollowNativeFrame(rectangle, value4);
			live.Add(h);
			lastNativeRects[h] = rectangle;
			Rectangle rectangle4 = rectangle2;
			rectangle4.Offset(-desktop.Left, -desktop.Top);
			if (rectangle4.Width <= 0 || rectangle4.Height <= 0 || !rectangle4.IntersectsWith(new Rectangle(Point.Empty, desktop.Size)))
			{
				return true;
			}
			bool shelf = (options == null || !options.IsHandleCreated || h != options.Handle) &&
				CanDecorateWindow(text, Native.GetWindowLong(h, -16), windowLong, rectangle4);
			candidates.Add(new WindowInfo(h.ToInt64().ToString(), rectangle4, shelf, Native.IsZoomed(h))
			{
				SuppressScreen = (h == foreground)
			});
			return true;
		}, IntPtr.Zero);
		foreach (IntPtr item in new List<IntPtr>(lastNativeRects.Keys))
		{
			if (!live.Contains(item))
			{
				lastNativeRects.Remove(item);
				frameInsets.Remove(item);
			}
		}
		world.SetTaskbars(taskbars);
		world.SetWindows(candidates);
	}

	private void Frame()
	{
		double totalSeconds = clock.Elapsed.TotalSeconds;
		double num = Math.Min(1.0 / 30.0, totalSeconds - last);
		last = totalSeconds;
		bool onBattery = SystemInformation.PowerStatus.PowerLineStatus == PowerLineStatus.Offline;
		int num2 = FramePolicy.Interval(preferences.Performance, onBattery, preferences.AutoEconomy, Suspended, AllCovered, paused);
		if (frameInterval != num2)
		{
			frameInterval = num2;
			if (frameTimer != null)
			{
				frameTimer.Change(num2, num2);
			}
			if (num2 >= 33 && clockPeriod)
			{
				Native.timeEndPeriod(1u);
				clockPeriod = false;
			}
			else if (num2 < 33 && !clockPeriod)
			{
				clockPeriod = Native.timeBeginPeriod(1u) == 0;
			}
		}
		world.MotionEffectsEnabled = !paused && !Suspended;
		if (Suspended)
		{
			UpdateMouseAccess();
			return;
		}
		WindowTracking.FrameRefresh(this);
		UpdateMouseAccess();
		if (!paused && !AllCovered && num > 0.0)
		{
			int num3 = Math.Max(1, (int)Math.Ceiling(num * 120.0));
			float dt = (float)(num / (double)num3);
			for (int i = 0; i < num3; i++)
			{
				world.Step(dt);
			}
		}
		bool flag = paused || AllCovered;
		if (!flag || !lastInactive || lastRenderedLayout != world.LayoutVersion)
		{
			Render();
		}
		lastInactive = flag;
	}

	public void Render()
	{
		if (!closing && canvas != null && base.IsHandleCreated)
		{
			long timestamp = Stopwatch.GetTimestamp();
			Painter.Draw(canvas.Graphics, world);
			canvas.Present(base.Handle, desktop, (byte)(preferences.Opacity * 255 / 100));
			lastPresent = clock.Elapsed.TotalSeconds;
			lastRenderedLayout = world.LayoutVersion;
			PresentedFrames++;
			RenderMilliseconds += (double)(Stopwatch.GetTimestamp() - timestamp) * 1000.0 / (double)Stopwatch.Frequency;
		}
	}

	private void Press(object sender, MouseEventArgs e)
	{
		if (!paused && !Suspended && preferences.Interactive && e.Button == MouseButtons.Left && world.HitTest(e.Location))
		{
			if (VehicleOptions.TryPress(world, e.Location))
			{
				RoadLane.ButtonPressed(world);
				base.Capture = true;
				return;
			}
			world.Pick(e.Location);
			previous = e.Location;
			base.Capture = true;
			Render();
		}
	}

	private void Drag(object sender, MouseEventArgs e)
	{
		if (world.Held != null)
		{
			float num = (float)e.X - previous.X;
			float num2 = (float)e.Y - previous.Y;
			float num3 = (float)Math.Sqrt(num * num + num2 * num2);
			int num4 = Math.Max(1, (int)Math.Ceiling(num3 / 4f));
			for (int i = 1; i <= num4; i++)
			{
				world.Drag(new PointF(previous.X + num * (float)i / (float)num4, previous.Y + num2 * (float)i / (float)num4), num3 / (float)num4);
			}
			previous = e.Location;
			Render();
		}
	}

	private void Release(object sender, MouseEventArgs e)
	{
		RoadLane.ButtonReleased(world);
		world.Release();
		base.Capture = false;
		Render();
	}

	protected override void OnPaintBackground(PaintEventArgs e)
	{
	}

	protected override void OnPaint(PaintEventArgs e)
	{
	}

	protected override void OnFormClosed(FormClosedEventArgs e)
	{
		closing = true;
		updateTimer.Dispose();
		pauseTimer.Dispose();
		if (options != null)
		{
			options.Close();
		}
		if (sessionRegistered)
		{
			Native.WTSUnRegisterSessionNotification(base.Handle);
		}
		if (locationHook != IntPtr.Zero)
		{
			Native.UnhookWinEvent(locationHook);
		}
		if (frameTimer != null)
		{
			frameTimer.Dispose();
		}
		Native.UnregisterHotKey(base.Handle, 2);
		if (clockPeriod)
		{
			Native.timeEndPeriod(1u);
		}
		tray.Visible = false;
		if (tray.ContextMenuStrip != null)
		{
			tray.ContextMenuStrip.Dispose();
		}
		tray.Dispose();
		if (appIcon != null)
		{
			appIcon.Dispose();
		}
		if (canvas != null)
		{
			canvas.Dispose();
		}
		base.OnFormClosed(e);
	}

	private async void CheckUpdates(bool manual)
	{
		if (updateBusy)
		{
			if (manual)
				tray.ShowBalloonTip(3000, "Тихий снег", "Проверка обновлений уже идёт.", ToolTipIcon.Info);
			return;
		}
		updateBusy = true;
		try
		{
			GitHubUpdates.Release release = await GitHubUpdates.Find();
			if (closing)
				return;
			if (release == null)
			{
				if (manual)
					MessageBox.Show("Новых версий нет.", "Тихий снег");
				return;
			}
			if (manual && MessageBox.Show("Доступна версия " + release.Tag + ". Скачать и перезапустить приложение?",
				"Тихий снег", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
				return;

			byte[] data = await GitHubUpdates.Download(release);
			if (closing || (!manual && !preferences.AutoUpdate))
				return;
			GitHubUpdates.StartInstaller(release, data);
			Close();
		}
		catch (Exception error)
		{
			if (manual && !closing)
				MessageBox.Show("Не удалось обновить приложение.\n" + error.GetBaseException().Message, "Тихий снег");
		}
		finally
		{
			updateBusy = false;
		}
	}
}

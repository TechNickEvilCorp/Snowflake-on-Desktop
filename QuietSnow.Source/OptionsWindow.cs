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

internal sealed class OptionsWindow : Form
{
	private readonly Preferences draft;

	private readonly Func<Preferences, bool, bool> commit;

	private readonly CheckBox startup = new CheckBox();

	internal OptionsWindow(Preferences current, Func<Preferences, bool, bool> save)
	{
		draft = current.Copy();
		commit = save;
		Text = "Тихий снег · Настройки";
		Font = new Font("Segoe UI", 10f);
		base.AutoScaleMode = AutoScaleMode.Dpi;
		base.ClientSize = new Size(570, 600);
		MinimumSize = new Size(570, 600);
		base.StartPosition = FormStartPosition.CenterScreen;
		TabControl tabControl = new TabControl
		{
			Dock = DockStyle.Fill
		};
		base.Controls.Add(tabControl);
		FlowLayoutPanel p = Page(tabControl, "Снег");
		FlowLayoutPanel p2 = Page(tabControl, "Гирлянда");
		FlowLayoutPanel flowLayoutPanel = Page(tabControl, "Работа");
		VehicleOptions.Build(Page(tabControl, "Машины"), draft);
		DisplayTools.Settings(Page(tabControl, "Экраны"), draft);
		int intensity = draft.Intensity;
		Action<int> set = delegate(int v)
		{
			draft.Intensity = v;
		};
		Slider(p, "Интенсивность снегопада", 0, 200, intensity, set);
		Slider(p, "Видимость всего эффекта", 10, 100, draft.Opacity, delegate(int v)
		{
			draft.Opacity = v;
		});
		Toggle(p, "Накапливать снег на окнах", draft.Windows, delegate(bool b)
		{
			draft.Windows = b;
		});
		Toggle(p, "Накапливать снег внизу экрана", draft.Ground, delegate(bool b)
		{
			draft.Ground = b;
		});
		Toggle(p, "Реагировать на мышь", draft.Interactive, delegate(bool b)
		{
			draft.Interactive = b;
		});
		Toggle(p, "Мягкое оседание крутых сугробов", draft.Settle, delegate(bool b)
		{
			draft.Settle = b;
		});
		Toggle(p, "Постепенное таяние сугробов", draft.Melt, delegate(bool b)
		{
			draft.Melt = b;
		});
		Note(p, "Отключение накопления убирает сугробы с выбранных поверхностей. Снеговики остаются. При интенсивности 0 новые снежинки не появляются.");
		Control garlandPreview = DisplayTools.GarlandPreview(draft);
		p2.Controls.Add(garlandPreview);
		Slider(p2, "Отступ от края окна", 0, 35, draft.GarlandOffset, v => { draft.GarlandOffset = v; garlandPreview.Invalidate(); });
		Slider(p2, "Провисание", 25, 175, draft.GarlandDrop, v => { draft.GarlandDrop = v; garlandPreview.Invalidate(); });
		Toggle(p2, "Показывать гирлянду", draft.Garland, delegate(bool b)
		{
			draft.Garland = b;
			garlandPreview.Invalidate();
		});
		Choice(p2, "Цветовая тема", new string[3] { "Разноцветная", "Тёплый белый", "Ледяная" }, draft.Theme, delegate(int v)
		{
			draft.Theme = v;
			garlandPreview.Invalidate();
		});
		Slider(p2, "Размер лампочек", 60, 150, draft.LampSize, delegate(int v)
		{
			draft.LampSize = v;
			garlandPreview.Invalidate();
		});
		Slider(p2, "Яркость", 10, 100, draft.Brightness, delegate(int v)
		{
			draft.Brightness = v;
			garlandPreview.Invalidate();
		});
		Slider(p2, "Скорость мерцания · 0 — постоянный свет", 0, 200, draft.Twinkle, delegate(int v)
		{
			draft.Twinkle = v;
		});
		Slider(p2, "Сила раскачивания", 0, 200, draft.Sway, delegate(int v)
		{
			draft.Sway = v;
		});
		Choice(flowLayoutPanel, "Плавность и нагрузка", new string[3] { "Сбалансированный · до 60 кадров/с", "Экономичный · до 30 кадров/с", "Плавный · до 120 кадров/с" }, draft.Performance, delegate(int v)
		{
			draft.Performance = v;
		});
		Toggle(flowLayoutPanel, "Экономить заряд при работе от батареи", draft.AutoEconomy, delegate(bool b)
		{
			draft.AutoEconomy = b;
		});
		startup.Text = "Запускать при входе в Windows";
		Toggle(flowLayoutPanel, "Автоматически устанавливать обновления с GitHub", draft.AutoUpdate, b => draft.AutoUpdate = b);
		startup.AutoSize = true;
		startup.Checked = RunAtLogin.Enabled;
		flowLayoutPanel.Controls.Add(startup);
		Note(flowLayoutPanel, "Автозапуск использует файл из текущей папки. Если переместите приложение, выключите и снова включите эту настройку.\n\nВо время сна и блокировки анимация приостанавливается. Полноэкранные приложения скрывают эффект на своём мониторе. Реальная частота кадров зависит от нагрузки.");
		FlowLayoutPanel flowLayoutPanel2 = new FlowLayoutPanel
		{
			Dock = DockStyle.Bottom,
			Height = 55,
			FlowDirection = FlowDirection.RightToLeft,
			Padding = new Padding(8)
		};
		Button button = new Button
		{
			Text = "Применить",
			AutoSize = true
		};
		Button button2 = new Button
		{
			Text = "Отмена",
			AutoSize = true
		};
		button.Click += delegate
		{
			if (commit(draft, startup.Checked))
			{
				Close();
			}
		};
		button2.Click += delegate
		{
			Close();
		};
		flowLayoutPanel2.Controls.Add(button);
		flowLayoutPanel2.Controls.Add(button2);
		base.Controls.Add(flowLayoutPanel2);
		tabControl.BringToFront();
		base.AcceptButton = button;
		base.CancelButton = button2;
	}

	private static FlowLayoutPanel Page(TabControl tabs, string name)
	{
		TabPage tabPage = new TabPage(name);
		FlowLayoutPanel flowLayoutPanel = new FlowLayoutPanel();
		flowLayoutPanel.Dock = DockStyle.Fill;
		flowLayoutPanel.AutoScroll = true;
		flowLayoutPanel.FlowDirection = FlowDirection.TopDown;
		flowLayoutPanel.WrapContents = false;
		flowLayoutPanel.Padding = new Padding(16);
		FlowLayoutPanel flowLayoutPanel2 = flowLayoutPanel;
		tabPage.Controls.Add(flowLayoutPanel2);
		tabs.TabPages.Add(tabPage);
		return flowLayoutPanel2;
	}

	private static void Note(FlowLayoutPanel p, string text)
	{
		p.Controls.Add(new Label
		{
			Text = text,
			AutoSize = true,
			MaximumSize = new Size(490, 0),
			Margin = new Padding(0, 12, 0, 10)
		});
	}

	private static void Toggle(FlowLayoutPanel p, string text, bool value, Action<bool> set)
	{
		CheckBox c = new CheckBox
		{
			Text = text,
			Checked = value,
			AutoSize = true,
			Margin = new Padding(0, 6, 0, 6)
		};
		c.CheckedChanged += delegate
		{
			set(c.Checked);
		};
		p.Controls.Add(c);
	}

	private static void Choice(FlowLayoutPanel p, string title, string[] items, int value, Action<int> set)
	{
		Note(p, title);
		ComboBox c = new ComboBox
		{
			Width = 470,
			DropDownStyle = ComboBoxStyle.DropDownList
		};
		c.Items.AddRange(items);
		c.SelectedIndex = value;
		c.SelectedIndexChanged += delegate
		{
			set(c.SelectedIndex);
		};
		p.Controls.Add(c);
	}

	private static void Slider(FlowLayoutPanel p, string title, int min, int max, int value, Action<int> set)
	{
		Label label = new Label
		{
			AutoSize = true,
			Text = title + ": " + value + "%",
			Margin = new Padding(0, 8, 0, 0)
		};
		p.Controls.Add(label);
		TrackBar slider = new TrackBar
		{
			Minimum = min,
			Maximum = max,
			Value = Math.Max(min, Math.Min(max, value)),
			Width = 480,
			Height = 38,
			TickStyle = TickStyle.None,
			SmallChange = 1,
			LargeChange = 10
		};
		slider.ValueChanged += delegate
		{
			label.Text = title + ": " + slider.Value + "%";
			set(slider.Value);
		};
		p.Controls.Add(slider);
	}
}

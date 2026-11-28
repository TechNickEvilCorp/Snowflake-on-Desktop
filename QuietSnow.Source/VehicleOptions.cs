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

internal static class VehicleOptions
{
	private const int All = default(int);

	private static World paintingWorld;

	private static bool drawingRescue;

	private static bool? beetleAvailable;

	internal static void Build(FlowLayoutPanel page, Preferences prefs)
	{
		page.Tag = prefs;
		CheckBox checkBox = Check(page, "Показывать транспорт", 1, prefs.VehicleMask);
		checkBox.Font = new Font(checkBox.Font, FontStyle.Bold);
		FlowLayoutPanel flowLayoutPanel = new FlowLayoutPanel();
		flowLayoutPanel.Name = "VehicleSettings";
		flowLayoutPanel.Tag = prefs;
		flowLayoutPanel.AutoSize = true;
		flowLayoutPanel.AutoSizeMode = AutoSizeMode.GrowAndShrink;
		flowLayoutPanel.FlowDirection = FlowDirection.TopDown;
		flowLayoutPanel.WrapContents = false;
		flowLayoutPanel.Enabled = checkBox.Checked;
		FlowLayoutPanel flowLayoutPanel2 = flowLayoutPanel;
		page.Controls.Add(flowLayoutPanel2);
		FlowLayoutPanel flowLayoutPanel3 = new FlowLayoutPanel();
		flowLayoutPanel3.AutoSize = true;
		flowLayoutPanel3.FlowDirection = FlowDirection.LeftToRight;
		flowLayoutPanel3.WrapContents = false;
		FlowLayoutPanel flowLayoutPanel4 = flowLayoutPanel3;
		flowLayoutPanel4.Controls.Add(new Label
		{
			Text = "Темп проездов",
			AutoSize = true,
			Margin = new Padding(0, 8, 12, 0)
		});
		ComboBox comboBox = new ComboBox();
		comboBox.Name = "VehiclePace";
		comboBox.Tag = prefs;
		comboBox.Width = 195;
		comboBox.DropDownStyle = ComboBoxStyle.DropDownList;
		ComboBox comboBox2 = comboBox;
		comboBox2.Items.Add("Медленный · 75%");
		comboBox2.Items.Add("Обычный · 100%");
		comboBox2.Items.Add("Быстрый · 125%");
		comboBox2.SelectedIndex = ((prefs.VehiclePace != 75) ? ((prefs.VehiclePace != 125) ? 1 : 2) : 0);
		comboBox2.SelectedIndexChanged += ChangePace;
		flowLayoutPanel4.Controls.Add(comboBox2);
		flowLayoutPanel2.Controls.Add(flowLayoutPanel4);
		FlowLayoutPanel parent = MakeGroup(flowLayoutPanel2, "Транспорт", prefs, 268);
		Check(parent, "Subaru Impreza", 2, prefs.VehicleMask);
		Check(parent, "Снегоуборочная техника", 4, prefs.VehicleMask);
		Check(parent, "Range Rover и Touareg", 8, prefs.VehicleMask);
		Check(parent, "Группа Жигулей", 16, prefs.VehicleMask);
		Check(parent, "Дрифт-группа RDS", 32, prefs.VehicleMask);
		Check(parent, "Li Auto L9", 64, prefs.VehicleMask);
		Check(parent, "Volkswagen Golf III", 128, prefs.VehicleMask);
		Check(parent, "Volvo 240 универсал", 256, prefs.VehicleMask);
		Check(parent, "Московские такси", 16384, prefs.VehicleMask);
		if (HasBeetle())
		{
			Check(parent, "Volkswagen «Жук» SIG RAY", 32768, prefs.VehicleMask);
		}
		Check(parent, "Эвакуатор на маршруте", 65536, prefs.VehicleMask);
		ExtraTraffic.AddVehicleChoices(parent, prefs);
		FlowLayoutPanel parent2 = MakeGroup(flowLayoutPanel2, "Поведение", prefs, 122);
		Check(parent2, "Дрифт вокруг снеговиков", 512, prefs.VehicleMask);
		Check(parent2, "Щётка и снегопогрузчик", 2048, prefs.VehicleMask);
		Check(parent2, "Пробуксовка Range Rover", 4096, prefs.VehicleMask);
		Check(parent2, "Автоматическая буксировка", 1024, prefs.VehicleMask);
		Check(parent2, "Щелчок и движение мышью", 8192, prefs.VehicleMask);
		Check(parent2, "Звук сирены скорой", 8388608, prefs.VehicleMask);
		WinterMotion.BuildFrequencies(flowLayoutPanel2, prefs);
		flowLayoutPanel2.Controls.Add(new Label
		{
			AutoSize = true,
			MaximumSize = new Size(460, 0),
			Margin = new Padding(3, 9, 0, 0),
			Text = "Щёлкните по легковой машине или быстро поводите над ней мышью, чтобы вызвать помощь."
		});
	}

	internal static FlowLayoutPanel MakeGroup(FlowLayoutPanel parent, string title, Preferences prefs, int height)
	{
		GroupBox groupBox = new GroupBox();
		groupBox.Text = title;
		groupBox.Width = 478;
		groupBox.Height = height;
		groupBox.Margin = new Padding(0, 7, 0, 0);
		GroupBox groupBox2 = groupBox;
		FlowLayoutPanel flowLayoutPanel = new FlowLayoutPanel();
		flowLayoutPanel.Tag = prefs;
		flowLayoutPanel.Dock = DockStyle.Fill;
		flowLayoutPanel.FlowDirection = FlowDirection.LeftToRight;
		flowLayoutPanel.Padding = new Padding(9, 4, 0, 0);
		flowLayoutPanel.WrapContents = true;
		FlowLayoutPanel flowLayoutPanel2 = flowLayoutPanel;
		groupBox2.Controls.Add(flowLayoutPanel2);
		parent.Controls.Add(groupBox2);
		return flowLayoutPanel2;
	}

	internal static CheckBox Check(FlowLayoutPanel parent, string label, int flag, int mask)
	{
		CheckBox checkBox = new CheckBox();
		checkBox.Name = "VehicleFlag" + flag;
		checkBox.Text = label;
		checkBox.Tag = flag;
		checkBox.Width = 219;
		checkBox.Height = 26;
		checkBox.Checked = (mask & flag) != 0;
		checkBox.Margin = new Padding(0, 0, 7, 0);
		checkBox.UseVisualStyleBackColor = true;
		CheckBox checkBox2 = checkBox;
		parent.Controls.Add(checkBox2);
		checkBox2.CheckedChanged += ChangeFlag;
		return checkBox2;
	}

	private static void ChangeFlag(object sender, EventArgs args)
	{
		CheckBox checkBox = (CheckBox)sender;
		Preferences preferences = (Preferences)checkBox.Parent.Tag;
		int num = (int)checkBox.Tag;
		preferences.VehicleMask = (checkBox.Checked ? (preferences.VehicleMask | num) : (preferences.VehicleMask & ~num));
		if (num != 1)
		{
			return;
		}
		foreach (Control control in checkBox.Parent.Controls)
		{
			if (control.Name == "VehicleSettings")
			{
				control.Enabled = checkBox.Checked;
			}
		}
	}

	private static void ChangePace(object sender, EventArgs args)
	{
		ComboBox comboBox = (ComboBox)sender;
		((Preferences)comboBox.Tag).VehiclePace = ((comboBox.SelectedIndex == 0) ? 75 : ((comboBox.SelectedIndex == 2) ? 125 : 100));
	}

	internal static void Read(Preferences prefs, string line)
	{
		ExtraTraffic.Read(prefs, line);
	}

	internal static string Save(Preferences prefs)
	{
		return ExtraTraffic.Save(prefs);
	}

	internal static void Apply(World world, Preferences prefs)
	{
		WinterMotion.ApplyFrequency(world, prefs);
		int vehicleMask = world.VehicleMask;
		world.VehicleMask = prefs.VehicleMask & 0xFFFFFF;
		world.VehiclePace = prefs.VehiclePace;
		world.VehicleInteractive = prefs.Interactive;
		if (!Use(world, 4))
		{
			ClearPlows(world);
		}
		if (!Use(world, 8192) || !world.VehicleInteractive || (vehicleMask != world.VehicleMask && world.ManualCar >= 0))
		{
			world.ManualCar = -1;
		}
		ExtraTraffic.Configure(world);
		ExtraScenes.Apply(world);
	}

	internal static bool Use(World world, int flags)
	{
		if ((world.VehicleMask & 1) != 0)
		{
			return (world.VehicleMask & flags) != 0;
		}
		return false;
	}

	internal static double RouteClock(World world)
	{
		return world.VehicleTime;
	}

	internal static bool IsCruise(World world, int id)
	{
		return Use(world, id switch
		{
			12 => 128, 
			2 => 64, 
			_ => 256, 
		});
	}

	internal static int GroupRun(World world, int run)
	{
		if (Use(world, 32))
		{
			if (Use(world, 16))
			{
				return WinterMotion.DriftRun(world, run);
			}
			return 2;
		}
		return 0;
	}

	internal static int GolfRun(World world, int run)
	{
		if (!Use(world, 1024) || !Use(world, 128) || !Use(world, 256))
		{
			return 0;
		}
		return WinterMotion.GolfRun(world, run);
	}

	internal static void ClearPlows(World world)
	{
		IList plows = world.Plows;
		for (int i = 0; i < plows.Count; i++)
		{
			((Snowplow)plows[i]).Active = false;
		}
		((IList)world.Spray).Clear();
	}

	internal static bool ShowSubaru(World w)
	{
		if (Use(w, 2))
		{
			return !ExtraScenes.Reserved(w, 7);
		}
		return false;
	}

	internal static bool ShowSUVs(World w)
	{
		if (Use(w, 8) && w.ManualCar != 0)
		{
			return w.ManualCar != 1;
		}
		return false;
	}

	internal static bool ShowGolf(World w)
	{
		return Use(w, 384);
	}

	internal static void BeginPaint(World world)
	{
		RoadLane.BeginFrame(world);
		TowRecovery.ClearTarget(world);
		foreach (SceneState scene in world.ConcurrentScenes)
		{
			scene.RecoveryTarget = RectangleF.Empty;
			scene.DispatchClickable = false;
		}
		world.RoadPaintPass = 0;
		world.GolfTrafficTow = null;
		world.RoverTrafficTow = null;
		Array.Clear(world.RepeatableVehicleScenes, 0, world.RepeatableVehicleScenes.Length);
		paintingWorld = world;
		drawingRescue = false;
		if (world.VehicleHits == null)
		{
			world.VehicleHits = new RectangleF[33];
			world.VehicleCenters = new float[33];
			world.VehicleFeet = new float[33];
			world.VehicleFaces = new float[33];
		}
		else
		{
			Array.Clear(world.VehicleHits, 0, world.VehicleHits.Length);
		}
	}

	internal static bool TrackVehicle(Graphics g, int id, float width, float x, bool repeatable = false)
	{
		World world = paintingWorld;
		if (world == null || (drawingRescue && !repeatable) || id < 0 || id >= 32)
		{
			return true;
		}
		if (id >= 7 && id <= 11)
		{
			id = 7;
		}
		if (!repeatable && ExtraScenes.Reserved(world, id))
		{
			return false;
		}
		if (!repeatable)
			RoadLane.Adjust(g, world, id, width, x);
		RectangleF rect = new RectangleF(x - width * 0.5f, -42f, width, 44f);
		if (!g.IsVisible(rect))
		{
			return true;
		}
		PointF[] array = new PointF[5]
		{
			new PointF(x, 0f),
			new PointF(rect.Left, rect.Top),
			new PointF(rect.Right, rect.Top),
			new PointF(rect.Right, rect.Bottom),
			new PointF(rect.Left, rect.Bottom)
		};
		float num;
		using (Matrix matrix = g.Transform)
		{
			matrix.TransformPoints(array);
			num = ((!(matrix.Elements[0] < 0f)) ? 1 : (-1));
		}
		if (!repeatable && !world.ScriptedVehiclePose &&
			!RoadTraffic.InRoadPass(world, num, RoadLane.LaneChange(world, id)))
			return false;
		if (world.ScriptedVehiclePose && (id == 0 || id == 1 || id == 12 || id == 13))
			RoadLane.TrackObstacle(g, world, id, width);
		float num2 = float.MaxValue;
		float num3 = float.MaxValue;
		float num4 = float.MinValue;
		float num5 = float.MinValue;
		for (int i = 1; i < array.Length; i++)
		{
			num2 = Math.Min(num2, array[i].X);
			num4 = Math.Max(num4, array[i].X);
			num3 = Math.Min(num3, array[i].Y);
			num5 = Math.Max(num5, array[i].Y);
		}
		RectangleF a = world.VehicleHits[id];
		RectangleF rectangleF = RectangleF.FromLTRB(num2, num3, num4, num5);
		if (!a.IsEmpty && Math.Abs(a.X - num2) < 100f)
		{
			rectangleF = RectangleF.Union(a, rectangleF);
		}
		world.VehicleHits[id] = rectangleF;
		world.VehicleCenters[id] = array[0].X;
		world.VehicleFeet[id] = array[0].Y;
		world.VehicleFaces[id] = num;
		if (repeatable)
			world.RepeatableVehicleScenes[id] = world.ActiveScene;
		return WinterMotion.ShowBaseVehicle(world, id);
	}

	internal static bool Blocked(IList covers, PointF point)
	{
		for (int i = 0; i < covers.Count; i++)
		{
			Rectangle rectangle = (Rectangle)covers[i];
			if (point.X >= (float)rectangle.Left && point.X < (float)rectangle.Right && point.Y >= (float)rectangle.Top && point.Y < (float)rectangle.Bottom)
			{
				return true;
			}
		}
		return false;
	}

	internal static int Hit(World world, PointF point)
	{
		return ExtraTraffic.Hit(world, point);
	}

	internal static bool Hoverable(World w, PointF point)
	{
		if (ExtraScenes.HoverTruck(w, point))
		{
			return true;
		}
		return WinterMotion.BrakePreviewHit(w, point) || Hit(w, point) >= 0;
	}

	internal static bool TryPress(World w, PointF point)
	{
		if (ExtraScenes.HoldTruck(w, point))
		{
			return true;
		}
		return RoadTraffic.BeginVehicleHold(w, point);
	}

	internal static void StartRescue(World world, int id)
	{
		if (world.RepeatableVehicleScenes[id] is SceneState scene
			&& ExtraScenes.Restart(world, scene, id, world.VehicleCenters[id],
				RoadTraffic.FromLaneY(world.VehicleFeet[id], world.VehicleFaces[id]), world.VehicleFaces[id]))
			return;
		StartRescueAt(world, id, world.VehicleCenters[id], RoadTraffic.FromLaneY(world.VehicleFeet[id], world.VehicleFaces[id]), world.VehicleFaces[id]);
	}

	internal static void StartRescueAt(World world, int id, float x, float y, float direction,
		float? plowModel = null, float? plowSnowLoad = null, TrafficTowPair? trafficTow = null)
	{
		trafficTow = trafficTow ?? TrafficTowPair.Find(world, id);
		if (ExtraScenes.Start(world, id, x, y, direction, plowModel, plowSnowLoad, trafficTow))
		{
			return;
		}
		ExtraTraffic.MarkBeetle(world, id);
		if (id == 32)
		{
			world.ActiveScene.PlowModel = plowModel ?? world.VisiblePlowModel;
			world.ActiveScene.PlowSnowLoad = plowSnowLoad ?? world.VisiblePlowSnowLoad;
		}
		IList plows = world.Plows;
		float num = float.MaxValue;
		float num2 = float.MinValue;
		for (int i = 0; i < plows.Count; i++)
		{
			Rectangle bounds = ((Snowplow)plows[i]).Ground.Bounds;
			num = Math.Min(num, bounds.Left);
			num2 = Math.Max(num2, bounds.Right);
		}
		if (!(num >= num2))
		{
			int num3 = ((id != 1 || !Use(world, 8)) ? ((id == 12 && Use(world, 256)) ? 13 : 21) : 0);
			world.ManualAssistFound = world.VehicleHits != null && !world.VehicleHits[num3].IsEmpty && Math.Abs(world.VehicleCenters[num3] - x) < 650f && Math.Abs(world.VehicleFeet[num3] - y) < 95f;
			if (world.ManualAssistFound)
			{
				world.ManualAssistX = world.VehicleCenters[num3];
				world.ManualAssistDirection = world.VehicleFaces[num3];
			}
			world.ManualCar = id;
			world.ManualX = x;
			world.ManualY = y;
			world.ManualDirection = ((!(direction < 0f)) ? 1 : (-1));
			world.ManualEdge = ((world.ManualDirection > 0f) ? num2 : num);
			world.ManualSince = world.AnimationTime;
			if (trafficTow is TrafficTowPair pair)
				TrafficTowPair.StartRecovery(world, pair, id, x);
			world.HoverCar = -1;
		}
	}

	internal static void Advance(World world, float dt)
	{
		if (!Use(world, 1))
		{
			return;
		}
		world.VehicleTime += (double)dt * ((double)world.VehiclePace * 0.01);
		WinterMotion.RandomIncident(world);
		double animationTime = world.AnimationTime;
		TowRecovery.Update(world);
		ExtraScenes.Step(world);
		if (world.ManualCar >= 0 && RecoveryExpired(world, animationTime))
		{
			world.ManualCar = -1;
				world.PrimaryIncidentKind = 0;
		}
		if (RoadTraffic.PollVehicleHold(world))
		{
			return;
		}
		int num = (world.PointerPresent ? Hit(world, world.Pointer) : (-1));
		if (num != world.HoverCar || animationTime - world.HoverMotion > 0.31)
		{
			world.HoverCar = num;
			world.HoverLastX = world.Pointer.X;
			world.HoverDirection = 0f;
			world.HoverDistance = 0f;
			world.HoverReversals = 0;
			world.HoverMotion = animationTime;
		}
		else
		{
			if (num < 0)
			{
				return;
			}
			float num2 = world.Pointer.X - world.HoverLastX;
			if (!(Math.Abs(num2) < 5f))
			{
				float num3 = ((num2 > 0f) ? 1 : (-1));
				if (world.HoverDirection != 0f && world.HoverDirection != num3)
				{
					world.HoverReversals++;
				}
				world.HoverDirection = num3;
				world.HoverDistance += Math.Abs(num2);
				world.HoverLastX = world.Pointer.X;
				world.HoverMotion = animationTime;
				if (world.HoverReversals >= 2 && world.HoverDistance >= 27f)
				{
					world.IncidentKind = 2;
					StartRescue(world, num);
				}
			}
		}
	}

	internal static void DrawGolfTraffic(Graphics g, Surface surface, World world, float direction, float cruise, int run, float start, float end)
	{
		RoadTraffic.DrawGolfTraffic(g, surface, world, direction, cruise, run, start, end);
	}

	internal static void PaintRoadTraffic(Graphics g, World world)
	{
		try
		{
			ExtraTraffic.Draw(g, world);
			if (Use(world, 16384))
			{
				DrawTaxis(g, world);
			}
			if (Use(world, 32768) && HasBeetle())
			{
				DrawBeetle(g, world);
			}
			if (Use(world, 65536))
			{
				DrawPatrolTruck(g, world);
			}
			if (world.ManualCar >= 0 && Use(world, 1))
			{
				drawingRescue = true;
				IList plows = world.Plows;
				for (int i = 0; i < plows.Count; i++)
				{
					DrawRescue(g, world, ((Snowplow)plows[i]).Ground);
				}
			}
			drawingRescue = true;
			ExtraScenes.Paint(g, world);
			world.SnowDrive.Draw(g, world);
			WinterMotion.PaintBrake(g, world);
		}
		finally
		{
			drawingRescue = false;
		}
	}

	internal static void EndPaint(World world)
	{
		world.RoadPaintPass = 0;
		paintingWorld = null;
	}

	private static void DrawTaxis(Graphics g, World world)
	{
		double num = world.VehicleTime - 89.0;
		if (num < 0.0)
		{
			return;
		}
		IList plows = world.Plows;
		float num2 = float.MaxValue;
		float num3 = float.MinValue;
		for (int i = 0; i < plows.Count; i++)
		{
			Surface ground = ((Snowplow)plows[i]).Ground;
			num2 = Math.Min(num2, ground.Bounds.Left);
			num3 = Math.Max(num3, ground.Bounds.Right);
		}
		if (num2 >= num3)
		{
			return;
		}
		float num4 = num3 - num2 + 270f;
		double num5 = num4 / 153f + 53f;
		int num6 = (int)(num / num5);
		float num7 = (float)(num % num5);
		float num8 = ((num6 % 2 == 0) ? 1 : (-1));
		float num9 = ((num8 > 0f) ? (num2 - 135f) : (num3 + 135f));
		int num10 = 18 + num6 / 3 % 2;
		for (int j = 0; j < 2; j++)
		{
			int num11 = 18 + j;
			if (world.ManualCar == num11)
			{
				continue;
			}
			float num12 = (num7 - (float)j * 2.5f) * 153f;
			float num13 = num9 + num8 * num12;
			for (int k = 0; k < plows.Count; k++)
			{
				Surface ground2 = ((Snowplow)plows[k]).Ground;
				Rectangle bounds = ground2.Bounds;
				if (num13 < (float)(bounds.Left - 62) || num13 > (float)(bounds.Right + 62))
				{
					continue;
				}
				float y = FloorAt(world, ground2, num13);
				if (num6 % 3 == 2 && num11 == num10 && world.ManualCar < 0 && world.LastTaxiRescue != num6 && Use(world, 1024) && num12 >= num4 * 0.52f && num12 < num4 * 0.78f && num13 >= (float)bounds.Left && num13 < (float)bounds.Right)
				{
					world.LastTaxiRescue = num6;
					StartRescueAt(world, num11, num13, y, num8);
					continue;
				}
				GraphicsState gstate = g.Save();
				try
				{
					g.SetClip(new Rectangle(bounds.Left, bounds.Top - 100, bounds.Width, 100), CombineMode.Intersect);
					RoadTraffic.ShiftLane(g, num8);
					DrawUnit(g, num11, num13, y, num8, 0f, 1f);
				}
				finally
				{
					g.Restore(gstate);
				}
			}
		}
	}

	private static bool HasBeetle()
	{
		if (!beetleAvailable.HasValue)
		{
			beetleAvailable = typeof(VehicleOptions).Assembly.GetManifestResourceInfo("QuietSnow.Vehicle.20.png") != null;
		}
		return beetleAvailable.Value;
	}

	private static void DrawPatrolTruck(Graphics g, World world)
	{
		double num = world.VehicleTime - 136.0;
		if (num < 0.0)
		{
			return;
		}
		IList plows = world.Plows;
		float num2 = float.MaxValue;
		float num3 = float.MinValue;
		for (int i = 0; i < plows.Count; i++)
		{
			Rectangle bounds = ((Snowplow)plows[i]).Ground.Bounds;
			num2 = Math.Min(num2, bounds.Left);
			num3 = Math.Max(num3, bounds.Right);
		}
		if (num2 >= num3)
		{
			return;
		}
		double num4 = Math.Max(238f, (num3 - num2 + 300f) / 77f + 90f);
		int num5 = (int)(num / num4);
		float num6 = ((num5 % 2 != 0) ? 1 : (-1));
		float num7 = ((num6 > 0f) ? (num2 - 150f) : (num3 + 150f)) + num6 * (float)(num % num4) * 77f;
		for (int j = 0; j < plows.Count; j++)
		{
			Surface ground = ((Snowplow)plows[j]).Ground;
			Rectangle bounds2 = ground.Bounds;
			if (!(num7 < (float)(bounds2.Left - 70)) && !(num7 > (float)(bounds2.Right + 70)))
			{
				GraphicsState gstate = g.Save();
				try
				{
					g.SetClip(new Rectangle(bounds2.Left, bounds2.Top - 100, bounds2.Width, 100), CombineMode.Intersect);
					RoadTraffic.ShiftLane(g, num6);
					DrawUnit(g, -1, num7, FloorAt(world, ground, num7), num6, 0f, 1f);
				}
				finally
				{
					g.Restore(gstate);
				}
			}
		}
	}

	private static void DrawBeetle(Graphics g, World world)
	{
		ExtraTraffic.DrawBeetle(g, world);
	}

	private static void TaxiMark(Graphics g, float sign)
	{
		GraphicsState gstate = g.Save();
		try
		{
			if (sign < 0f)
			{
				g.ScaleTransform(-1f, 1f);
			}
			for (int i = 0; i < 6; i++)
			{
				g.FillRectangle((i % 2 == 0) ? Brushes.Black : Brushes.WhiteSmoke, -10 + i * 3, -21, 3, 2);
				g.FillRectangle((i % 2 == 0) ? Brushes.WhiteSmoke : Brushes.Black, -10 + i * 3, -19, 3, 2);
			}
			using (Font font = new Font("Segoe UI", 6.5f, FontStyle.Bold, GraphicsUnit.Pixel))
			{
				g.DrawString("МОСКВА", font, Brushes.Black, -15f, -17f);
			}
			g.FillEllipse(Brushes.Gold, -5, -42, 10, 3);
		}
		finally
		{
			g.Restore(gstate);
		}
	}

	internal static float FloorAt(World world, Surface surface, float x)
	{
		IList plows = world.Plows;
		for (int i = 0; i < plows.Count; i++)
		{
			Surface ground = ((Snowplow)plows[i]).Ground;
			Rectangle bounds = ground.Bounds;
			if (x >= (float)bounds.Left && x < (float)bounds.Right && bounds.Top == surface.Bounds.Top)
			{
				return (float)(bounds.Top - 1) - RoadTraffic.SmoothHeight(ground, x);
			}
		}
		return (float)(surface.Bounds.Top - 1) - RoadTraffic.SmoothHeight(surface, x);
	}

	internal static float CarWidth(int id)
	{
		if (id >= 22)
		{
			return ExtraTraffic.Width(id);
		}
		if (id == 0)
		{
			return 108f;
		}
		if (id == 1)
		{
			return 116f;
		}
		if (id == 2)
		{
			return 118f;
		}
		if (id == 7)
		{
			return 102f;
		}
		if (id == 12)
		{
			return 86f;
		}
		if (id == 13)
		{
			return 98f;
		}
		if (id == 18)
		{
			return 105f;
		}
		if (id == 19)
		{
			return 92f;
		}
		if (id == 20)
		{
			return 82f;
		}
		return (id >= 14) ? 94 : 83;
	}

	private static float Ease(float x)
	{
		x = Math.Max(0f, Math.Min(1f, x));
		return x * x * (3f - 2f * x);
	}

	internal static void DrawRescue(Graphics g, World w, Surface ground)
	{
		if (w.RecoveryStage != 4 && !RoadTraffic.InRoadPass(w, w.ManualDirection))
			return;
		if (SubaruRecovery.Applies(w))
		{
			SubaruRecovery.Draw(g, w, ground);
			return;
		}
		DrawRescueScene(g, w, ground);
		if (w.RecoveryStage == 4)
			return;
		WinterMotion.DrawBreakdownSmoke(g, w, ground);
		WinterMotion.DrawStuckSpray(g, w, ground);
	}

	private static void DrawRescueScene(Graphics g, World w, Surface ground)
	{
		if (ExtraTraffic.DriftGroupStart(w.ManualCar) >= 0)
		{
			ExtraTraffic.DrawLadaHelp(g, w, ground);
			return;
		}
		RoadLane.PhoneCall(g, w, ground);
		if (TowRecovery.Draw(g, w, ground))
		{
			return;
		}
		if (w.ManualCar == 1)
		{
			RoadTraffic.ManualRover(g, w, ground);
			return;
		}
		if (w.ManualCar == 20)
		{
			ExtraTraffic.DrawBeetleSelf(g, w, ground);
			return;
		}
		int manualCar = w.ManualCar;
		float num = (float)(w.AnimationTime - w.ManualSince);
		float manualDirection = w.ManualDirection;
		int num2 = ((manualCar != 1 || !Use(w, 8)) ? ((manualCar == 12 && Use(w, 256)) ? 13 : (-1)) : 0);
		float num3 = Math.Max(0f, num - 9.3f);
		float num4 = 127f * ((num3 < 1.1f) ? (num3 * num3 / 2.2f) : (num3 - 0.55f));
		float num5 = w.ManualX + manualDirection * (num4 + (float)Math.Sin(num * 16f) * 5f * (1f - Ease(num / 2.6f)));
		float num6 = ((num2 < 0) ? 138 : 125);
		float num7 = num6 - 580f * (1f - Ease((num - 3.35f) / 3.4500003f));
		float num8 = w.ManualX + manualDirection * (num4 + num7);
		float num9 = num6 - num7;
		float sign = manualDirection;
		float num10 = 0f;
		bool manualAssistFound = w.ManualAssistFound;
		if (manualAssistFound && num < 6.8f)
		{
			float num11 = Math.Max(0f, (num - 3.35f) / 3.4500003f);
			float num12 = w.ManualX + manualDirection * num6;
			float num13 = (((w.ManualAssistX - w.ManualX) * manualDirection < 0f) ? (22f * Ease(num / 0.65f)) : (76f * Ease(num / 1.6f)));
			float num14 = w.ManualAssistX + w.ManualAssistDirection * num13;
			num8 = num14 + (num12 - num14) * Ease(num11);
			num10 = (float)Math.Sin(Math.PI * (double)num11);
			float num15 = ((num12 >= num14) ? 1 : (-1));
			sign = ((num11 < 0.14f) ? w.ManualAssistDirection : ((num11 < 0.78f) ? num15 : manualDirection));
			num9 = 0f;
		}
		Rectangle bounds = ground.Bounds;
		if ((num5 < (float)(bounds.Left - 155) && num8 < (float)(bounds.Left - 155)) || (num5 > (float)(bounds.Right + 155) && num8 > (float)(bounds.Right + 155)))
		{
			return;
		}
		float num16 = FloorAt(w, ground, num5);
		if (num < 0.32f)
		{
			num16 += (w.ManualY - num16) * (1f - Ease(num / 0.32f));
		}
		float assistWidth = num2 < 0 ? 126f : CarWidth(num2);
		float lane = num < 6.8f ? RoadTraffic.LaneTransition(manualDirection, -manualDirection,
			RoadTraffic.PassingOffset(num8, num5, manualDirection)) - RoadTraffic.LaneY(0f, manualDirection) : 0f;
		float num17 = RoadLane.AxleFloor(w, ground, num8, assistWidth, out float assistPitch) + lane;
		float num18 = ((num2 < 0) ? Ease((num - 7.8f) / 1.35f) : 0f);
		GraphicsState gstate = g.Save();
		try
		{
			g.SetClip(new Rectangle(bounds.Left, bounds.Top - 140, bounds.Width, 140), CombineMode.Intersect);
			RoadTraffic.ShiftLane(g, manualDirection);
			g.SmoothingMode = SmoothingMode.AntiAlias;
			if (num2 >= 0 && num >= 7.8f)
			{
				float num19 = num5 + manualDirection * (CarWidth(manualCar) * 0.46f);
				float num20 = num8 - manualDirection * CarWidth(num2) * 0.48f;
				using Pen pen = new Pen(Color.FromArgb(225, 220, 168, 78), 2f);
				g.DrawBezier(pen, num19, num16 - 7f, num19 + (num20 - num19) * 0.34f, num16 - 4f, num20 - (num20 - num19) * 0.34f, num17 - 4f, num20, num17 - 7f);
			}
			if ((manualAssistFound || num >= 3.35f) && num9 < 530f)
			{
				DrawUnit(g, num2, num8, num17, sign, assistPitch, 1f - 0.36f * num10);
				WinterMotion.RegisterAssist(w, ground, num2, num8,
					RoadTraffic.FromLaneY(RoadTraffic.LaneY(num17, manualDirection), sign), sign, num5);
			}
			DrawUnit(g, manualCar, num5, num16 - 5f * num18, manualDirection, -9f * num18, hazards: num >= 9.3f,
				repeatable: !manualAssistFound && num < 3.35f);
			if (num2 < 0 && num >= 6.8f)
			{
				float num21 = Ease((num - 6.8f) / 1f);
				float num22 = num8 - manualDirection * 57f;
				float num23 = num5 + manualDirection * CarWidth(manualCar) * 0.3f;
				float num24 = num16 - 2f - 10f * num18;
				float num25 = num22 + (num23 - num22) * num21;
				using Pen pen2 = new Pen(Color.FromArgb(145, 158, 162), 3f);
				g.DrawLine(pen2, num22, num17 - 13f, num22 - manualDirection * 15f, num17 - 7f);
				g.DrawLine(pen2, num22 - manualDirection * 15f, num17 - 7f, num25, num17 - 5f + (num24 - num17 + 5f) * num21);
				if (num21 > 0.97f)
				{
					g.DrawLine(pen2, num25 - 5f, num24, num25 + 5f, num24);
				}
			}
			if (num < 2.8f)
			{
				using SolidBrush solidBrush = new SolidBrush(Color.White);
				for (int i = 0; i < 16; i++)
				{
					float num26 = (num * 2.5f + (float)i * 0.17f) % 1f;
					float num27 = 1.5f + 4f * num26;
					solidBrush.Color = Color.FromArgb((int)(170f * (1f - num26) * (1f - Ease(num / 2.8f))), 232, 245, 255);
					g.FillEllipse(solidBrush, num5 - manualDirection * (25f + 65f * num26), num16 - 2f - 42f * num26 + 18f * num26 * num26, num27, num27);
				}
			}
			if (num < 9.3f && (int)(num * 3.5f) % 2 == 0)
			{
				using SolidBrush brush = new SolidBrush(Color.FromArgb(212, 255, 181, 74));
				float num28 = CarWidth(manualCar) * 0.43f;
				g.FillEllipse(brush, num5 - num28, num16 - 18f, 4f, 3f);
				g.FillEllipse(brush, num5 + num28 - 4f, num16 - 18f, 4f, 3f);
			}
			if (num >= 1.05f && num < 9f)
			{
				float num29 = Ease((num - 1.05f) / 1.25f) * (1f - Ease((num - 9.3f + 2.2f) / 1.85f));
				float x = num5 + manualDirection * (9f + 36f * num29);
				RallyCar.DrawGolfDriver(g, x, FloorAt(w, ground, x), manualDirection, num >= 2.05f && num < 3.35f, (float)Math.Sin(w.AnimationTime * 13.0) * ((num29 > 0.02f && num29 < 0.97f) ? 2.1f : 0f));
			}
		}
		finally
		{
			g.Restore(gstate);
		}
	}

	internal static bool RecoveryExpired(World w, double now)
	{
		if (w.HoldingVehicle && w.BrakeRescueScene == w.ActiveScene)
			return false;
		if (w.RecoveryStage == 4)
			return now - w.RecoveryStageTime > WinterMotion.PairDuration(w);
		double duration = SubaruRecovery.Applies(w)
			? SubaruRecovery.Duration(w)
			: ExtraTraffic.RecoveryAllowance(w) + RoadLane.RecoveryDistance(w) / 51f;
		return now - w.ManualSince > duration;
	}

	internal static void DrawUnit(Graphics g, int id, float x, float y, float sign, float angle, float aspect = 1f,
		float? wheelPhase = null, bool hazards = false, bool brakeLights = false, bool repeatable = false,
		float? frontWheelPhase = null)
	{
		if (id == 32)
		{
			var scene = paintingWorld?.ActiveScene;
			RoadLane.DrawIncidentPlow(g, x, y, sign, angle, aspect,
				scene?.PlowModel ?? 1f, scene?.PlowSnowLoad ?? 0f);
			if (paintingWorld != null && g.IsVisible(new RectangleF(x - 76f, y - 48f, 152f, 48f)))
				RoadLane.TrackObstacle(paintingWorld, 32, x, sign, scene?.PlowModel >= 2.5f ? 252f : 152f);
			if (paintingWorld != null && hazards)
				WinterMotion.Hazards(g, paintingWorld, x, y, sign, id);
			return;
		}
		GraphicsState gstate = g.Save();
		try
		{
			g.TranslateTransform(x, y);
			g.ScaleTransform(sign * aspect, 1f);
			g.RotateTransform(angle);
			if (id >= 0)
			{
				float width = CarWidth(id);
				if (repeatable && !TrackVehicle(g, id, width, 0f, repeatable: true))
					return;
				if (!RallyCar.PaintVehicle(g, id, width, 0f, 1f, wheelPhase, frontWheelPhase))
					return;
				if (id == 18 || id == 19)
				{
					ExtraTraffic.TaxiMark(g, sign, id);
				}
				if (id == 28 && paintingWorld != null)
					ExtraTraffic.AmbulanceLights(g, width, paintingWorld.AnimationTime);
			}
			else
			{
				if (!TrackVehicle(g, 21, 126f, 0f))
					return;
				DrawTruck(g);
			}
			if (paintingWorld != null)
			{
				int lightId = id < 0 ? 21 : id;
				if (drawingRescue || paintingWorld.ScriptedVehiclePose)
					RoadLane.TrackObstacle(g, paintingWorld, lightId, id < 0 ? 126f : CarWidth(id));
				if (hazards)
					WinterMotion.Hazards(g, paintingWorld, 0, 0, 1, lightId);
				if (brakeLights)
					WinterMotion.DrawBrakeLights(g, paintingWorld, 0, 0, 1, lightId);
			}
		}
		finally
		{
			g.Restore(gstate);
		}
	}

	private static void DrawTruck(Graphics g)
	{
		using LinearGradientBrush brush = new LinearGradientBrush(new Rectangle(-60, -39, 123, 39), Color.FromArgb(87, 187, 114), Color.FromArgb(21, 93, 65), LinearGradientMode.Vertical);
		using SolidBrush brush2 = new SolidBrush(Color.FromArgb(37, 51, 64));
		using SolidBrush brush3 = new SolidBrush(Color.FromArgb(39, 75, 94));
		using Pen pen = new Pen(Color.FromArgb(164, 190, 203), 2f);
		g.FillRectangle(brush2, -61, -12, 122, 6);
		g.FillPolygon(brush, new PointF[5]
		{
			new PointF(24f, -40f),
			new PointF(47f, -40f),
			new PointF(60f, -27f),
			new PointF(60f, -10f),
			new PointF(23f, -10f)
		});
		g.FillPolygon(brush3, new PointF[4]
		{
			new PointF(28f, -37f),
			new PointF(45f, -37f),
			new PointF(56f, -27f),
			new PointF(28f, -27f)
		});
		g.FillRectangle(Brushes.Orange, 30, -45, 11, 4);
		g.FillRectangle(Brushes.WhiteSmoke, 27, -23, 28, 4);
		g.FillRectangle(Brushes.WhiteSmoke, -58, -18, 78, 3);
		g.FillRectangle(Brushes.LemonChiffon, 55, -22, 6, 4);
		g.FillRectangle(brush, -61, -20, 83, 6);
		g.DrawLine(pen, -61, -20, 23, -20);
		g.DrawLine(pen, -49, -20, -20, -42);
		g.DrawLine(pen, -20, -42, 13, -26);
		g.DrawLine(pen, -20, -40, -20, -21);
		for (int i = 0; i < 3; i++)
		{
			float num = i switch
			{
				1 => -23, 
				0 => -43, 
				_ => 41, 
			};
			g.FillEllipse(Brushes.Black, num - 8f, -16f, 16f, 16f);
			g.FillEllipse(Brushes.SlateGray, num - 4f, -12f, 8f, 8f);
		}
	}
}

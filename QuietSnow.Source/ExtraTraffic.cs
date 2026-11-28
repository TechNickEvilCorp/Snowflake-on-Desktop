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

internal static class ExtraTraffic
{
	internal const int All = default(int);

	private const int OldAll = default(int);

	private const int Schema = default(int);

	private static SoundPlayer siren;

	internal static void Build(FlowLayoutPanel panel, Preferences prefs)
	{
		WinterMotion.BuildFrequencies(panel, prefs);
		FlowLayoutPanel parent = VehicleOptions.MakeGroup(panel, "Другие машины", prefs, 149);
		VehicleOptions.Check(parent, "BMW 1 Series · хэтчбек", 131072, prefs.VehicleMask);
		VehicleOptions.Check(parent, "Mercedes E-Class", 262144, prefs.VehicleMask);
		VehicleOptions.Check(parent, "TANK 300 · белый и серый", 524288, prefs.VehicleMask);
		VehicleOptions.Check(parent, "HAVAL H3", 1048576, prefs.VehicleMask);
		VehicleOptions.Check(parent, "LADA Iskra SW", 2097152, prefs.VehicleMask);
		VehicleOptions.Check(parent, "Московская скорая", 4194304, prefs.VehicleMask);
		VehicleOptions.Check(parent, "Звук сирены скорой", 8388608, prefs.VehicleMask);
	}

	internal static void Read(Preferences prefs, string line)
	{
		if (!WinterMotion.ReadFrequency(prefs, line))
		{
			if (line.StartsWith("vehicleMask=", StringComparison.OrdinalIgnoreCase) && int.TryParse(line.Substring(12), NumberStyles.Integer, CultureInfo.InvariantCulture, out var result) && result >= 0)
			{
				prefs.VehicleMask = (((result & 0x10000000) == 0) ? ((result & 0x1FFFF) | 0x7E0000) : (result & 0xFFFFFF));
			}
			else if (line.StartsWith("vehiclePace=", StringComparison.OrdinalIgnoreCase) && int.TryParse(line.Substring(12), NumberStyles.Integer, CultureInfo.InvariantCulture, out result) && (result == 75 || result == 100 || result == 125))
			{
				prefs.VehiclePace = result;
			}
		}
	}

	internal static string Save(Preferences prefs)
	{
		return WinterMotion.SaveFrequency("\nvehicleMask=" + (prefs.VehicleMask | 0x30000000).ToString(CultureInfo.InvariantCulture) + "\nvehiclePace=" + prefs.VehiclePace.ToString(CultureInfo.InvariantCulture), prefs);
	}

	internal static int Hit(World world, PointF p)
	{
		if (!world.VehicleInteractive || !VehicleOptions.Use(world, 8192) || world.VehicleHits == null || VehicleOptions.Blocked(world.WindowCovers, p) || VehicleOptions.Blocked(world.FullScreenCovers, p))
		{
			return -1;
		}
		int result = -1;
		float num = float.MaxValue;
		for (int i = 0; i < world.VehicleHits.Length; i++)
		{
			if (world.VehicleHits[i].Contains(p))
			{
				float num2 = Math.Abs(p.X - world.VehicleCenters[i]) + Math.Abs(p.Y - world.VehicleFeet[i]) * 0.25f;
				if (num2 < num)
				{
					result = i;
					num = num2;
				}
			}
		}
		return result;
	}

	internal static float Width(int id)
	{
		switch (id)
		{
		case 31:
			return 107f;
		case 30:
			return 92f;
		case 29:
			return 104f;
		case 22:
			return 88f;
		case 23:
			return 107f;
		case 24:
		case 25:
			return 109f;
		case 26:
			return 104f;
		case 27:
			return 97f;
		default:
			return 130f;
		}
	}

	private static int Flag(int id)
	{
		switch (id)
		{
		case 22:
			return 131072;
		case 23:
			return 262144;
		case 24:
		case 25:
			return 524288;
		case 26:
			return 1048576;
		default:
			return 2097152;
		}
	}

	private static bool Bounds(World world, out float left, out float right)
	{
		left = float.MaxValue;
		right = float.MinValue;
		IList plows = world.Plows;
		for (int i = 0; i < plows.Count; i++)
		{
			Rectangle bounds = ((Snowplow)plows[i]).Ground.Bounds;
			left = Math.Min(left, bounds.Left);
			right = Math.Max(right, bounds.Right);
		}
		return left < right;
	}

	internal static void Draw(Graphics graphics, World world)
	{
		if (!VehicleOptions.Use(world, 16646144) || !Bounds(world, out var left, out var right))
		{
			return;
		}
		double num = world.VehicleTime - 29.0;
		if (num >= 0.0)
		{
			double num2 = (right - left + 282f) / 173f + 42f;
			int num3 = (int)(num / num2);
			int num4 = RoadTraffic.StreetModel(num3);
			float num5 = ((num3 % 2 == 0) ? 1 : (-1));
			float wanted = ((num5 > 0f) ? (left - 141f) : (right + 141f)) + num5 * (float)(num % num2) * 173f;
			if (world.ManualCar != num4 && VehicleOptions.Use(world, Flag(num4)))
			{
				DrawPass(graphics, world, num4, RallyCar.TerrainPosition(world, wanted), num5, emergency: false);
			}
		}
		if (!VehicleOptions.Use(world, 4194304))
		{
			return;
		}
		double num6 = world.VehicleTime - 126.0;
		if (!(num6 < 0.0))
		{
			double num7 = Math.Max(214f, (right - left + 308f) / 374f + 117f);
			int num8 = (int)(num6 / num7);
			float num9 = ((num8 % 2 != 0) ? 1 : (-1));
			float x = ((num9 > 0f) ? (left - 154f) : (right + 154f)) + num9 * (float)(num6 % num7) * 374f;
			if (DrawPass(graphics, world, 28, x, num9, emergency: true) && world.MotionEffectsEnabled && VehicleOptions.Use(world, 8388608) && world.LastAmbulanceSiren != num8)
			{
				world.LastAmbulanceSiren = num8;
				SoundSiren();
			}
		}
	}

	private static bool DrawPass(Graphics graphics, World world, int id, float x, float direction, bool emergency)
	{
		if (world.ManualCar == id)
		{
			return false;
		}
		bool result = false;
		float visibleX = RoadLane.VisibilityX(world, id, x, direction);
		IList plows = world.Plows;
		for (int i = 0; i < plows.Count; i++)
		{
			Surface ground = ((Snowplow)plows[i]).Ground;
			Rectangle bounds = ground.Bounds;
			if (Math.Max(x, visibleX) < bounds.Left - 82 || Math.Min(x, visibleX) > bounds.Right + 82)
			{
				continue;
			}
			float num = VehicleOptions.FloorAt(world, ground, x);
			GraphicsState gstate = graphics.Save();
			try
			{
				graphics.SetClip(new Rectangle(bounds.Left, bounds.Top - 122, bounds.Width, 122), CombineMode.Intersect);
				RoadTraffic.ShiftLane(graphics, direction);
				float left = Math.Min(x, visibleX) - Width(id) * 0.5f;
				float span = Width(id) + Math.Abs(visibleX - x);
				if (graphics.IsVisible(new RectangleF(left, num - 74f, span, 77f)))
				{
					result = true;
					VehicleOptions.DrawUnit(graphics, id, x, num, direction, 0f, 1f);
				}
			}
			finally
			{
				graphics.Restore(gstate);
			}
		}
		return result;
	}

	internal static void AmbulanceLights(Graphics g, float width, double time)
	{
		// The source sprite is 360×178, with the blue bar at x=179–214, y=4–9.
		float scale = width / 360f;
		float centerX = 17f * scale;
		float centerY = -171.5f * scale;
		int pulse = (int)(time * 7.4) % 4;
		if (pulse != 0 && pulse != 2)
			return;
		float lampX = centerX + (pulse == 0 ? -8f : 8f) * scale;
		using SolidBrush glow = new SolidBrush(Color.FromArgb(60, 53, 134, 255));
		using SolidBrush lens = new SolidBrush(Color.FromArgb(236, 107, 195, 255));
		g.FillEllipse(glow, lampX - 24f * scale, centerY - 15f * scale, 48f * scale, 30f * scale);
		g.FillRectangle(lens, lampX - 7f * scale, centerY - 2f * scale, 14f * scale, 4f * scale);
	}

	internal static byte[] SirenWave()
	{
		using MemoryStream memoryStream = new MemoryStream();
		using BinaryWriter binaryWriter = new BinaryWriter(memoryStream, Encoding.ASCII);
		binaryWriter.Write(Encoding.ASCII.GetBytes("RIFF"));
		binaryWriter.Write(88236);
		binaryWriter.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
		binaryWriter.Write(16);
		binaryWriter.Write((short)1);
		binaryWriter.Write((short)1);
		binaryWriter.Write(22050);
		binaryWriter.Write(44100);
		binaryWriter.Write((short)2);
		binaryWriter.Write((short)16);
		binaryWriter.Write(Encoding.ASCII.GetBytes("data"));
		binaryWriter.Write(88200);
		double num = 0.0;
		for (int i = 0; i < 44100; i++)
		{
			double num2 = (double)i / 22050.0;
			double num3 = 0.5 - 0.5 * Math.Cos(Math.PI * 2.0 * num2 * 1.28);
			double num4 = (620.0 + 380.0 * num3) * ((num2 < 0.95) ? 1.015 : 0.955);
			num += Math.PI * 2.0 * num4 / 22050.0;
			double num5 = Math.Min(1.0, num2 / 0.19) * Math.Min(1.0, (2.0 - num2) / 0.45);
			short value = (short)(2850.0 * num5 * (Math.Sin(num) + 0.18 * Math.Sin(2.0 * num)));
			binaryWriter.Write(value);
		}
		binaryWriter.Flush();
		return memoryStream.ToArray();
	}

	private static void SoundSiren()
	{
		try
		{
			if (siren == null)
			{
				siren = new SoundPlayer(new MemoryStream(SirenWave()));
				siren.Load();
			}
			siren.Play();
		}
		catch (InvalidOperationException)
		{
		}
		catch (TimeoutException)
		{
		}
	}

	internal static void Configure(World w)
	{
		if (siren != null && (!VehicleOptions.Use(w, 4194304) || !VehicleOptions.Use(w, 8388608)))
		{
			siren.Stop();
		}
	}

	internal static void MarkBeetle(World w, int id)
	{
		if (id == 20)
		{
			w.BeetleIncidents++;
		}
		int group = DriftGroupStart(id);
		if (group < 0)
		{
			return;
		}
		w.LadaIncidents++;
		if (w.LadaStops == null)
		{
			w.LadaStops = new float[4];
			w.LadaSigns = new float[4];
			w.LadaOnScreen = new bool[4];
		}
		for (int i = 0; i < 4; i++)
		{
			w.LadaOnScreen[i] = w.VehicleHits != null && !w.VehicleHits[group + i].IsEmpty;
			if (w.LadaOnScreen[i])
			{
				w.LadaStops[i] = w.VehicleCenters[group + i];
				w.LadaSigns[i] = w.VehicleFaces[group + i];
			}
		}
	}

	internal static float RecoveryAllowance(World w)
	{
		return TowRecovery.Allowance(w);
	}

	internal static int DriftGroupStart(int id) =>
		id >= 3 && id <= 6 ? 3 : id >= 14 && id <= 17 ? 14 : -1;

	internal static void TaxiMark(Graphics g, float sign, int id)
	{
		GraphicsState gstate = g.Save();
		try
		{
			if (sign < 0f)
			{
				g.ScaleTransform(-1f, 1f);
			}
			string s = ((id == 18) ? "417" : "582");
			if (id == 18)
			{
				g.FillRectangle(Brushes.Goldenrod, -30, -19, 58, 3);
				g.FillRectangle(Brushes.DimGray, -30, -15, 58, 1);
			}
			for (int i = 0; i < 7; i++)
			{
				g.FillRectangle((i % 2 == 0) ? Brushes.Black : Brushes.WhiteSmoke, -12 + i * 2, -24, 2, 2);
				g.FillRectangle((i % 2 == 0) ? Brushes.WhiteSmoke : Brushes.Black, -12 + i * 2, -22, 2, 2);
			}
			using (Font font = new Font("Segoe UI", 8.25f, FontStyle.Bold, GraphicsUnit.Pixel))
			{
				g.DrawString(s, font, Brushes.Black, 0f, -22f);
			}
			g.FillEllipse(Brushes.DarkOrange, -5, (id == 18) ? (-38) : (-36), 10, 3);
		}
		finally
		{
			g.Restore(gstate);
		}
	}

	internal static void DrawBeetle(Graphics g, World world)
	{
		double num = world.VehicleTime - 101.0;
		if (num < 0.0 || world.ManualCar == 20 || !Bounds(world, out var left, out var right))
		{
			return;
		}
		float num2 = right - left + 270f;
		double num3 = Math.Max(198f, num2 / 137f + 65f);
		int num4 = (int)(num / num3);
		float num5 = (float)(num % num3);
		float num6 = ((num4 % 2 == 0) ? 1 : (-1));
		float num7 = ((num6 > 0f) ? (left - 135f) : (right + 135f)) + num6 * num5 * 137f;
		if (num4 % 3 == 2 && world.LastBeetleTrip != num4 && world.ManualCar < 0 && VehicleOptions.Use(world, 1024) && num5 * 137f > num2 * 0.49f && num5 * 137f < num2 * 0.65f)
		{
			IList plows = world.Plows;
			for (int i = 0; i < plows.Count; i++)
			{
				Surface ground = ((Snowplow)plows[i]).Ground;
				Rectangle bounds = ground.Bounds;
				if (!(num7 < (float)bounds.Left) && !(num7 >= (float)bounds.Right))
				{
					world.LastBeetleTrip = num4;
					VehicleOptions.StartRescueAt(world, 20, num7, VehicleOptions.FloorAt(world, ground, num7), num6);
					return;
				}
			}
		}
		IList plows2 = world.Plows;
		for (int j = 0; j < plows2.Count; j++)
		{
			Surface ground2 = ((Snowplow)plows2[j]).Ground;
			Rectangle bounds2 = ground2.Bounds;
			if (!(num7 < (float)(bounds2.Left - 56)) && !(num7 > (float)(bounds2.Right + 56)))
			{
				GraphicsState gstate = g.Save();
				try
				{
					g.SetClip(new Rectangle(bounds2.Left, bounds2.Top - 107, bounds2.Width, 107), CombineMode.Intersect);
					RoadTraffic.ShiftLane(g, num6);
					VehicleOptions.DrawUnit(g, 20, num7, VehicleOptions.FloorAt(world, ground2, num7), num6, 0f, 1f);
				}
				finally
				{
					g.Restore(gstate);
				}
			}
		}
	}

	private static float Smooth(float p)
	{
		p = Math.Max(0f, Math.Min(1f, p));
		return p * p * (3f - 2f * p);
	}

	internal static void DrawBeetleSelf(Graphics g, World world, Surface ground)
	{
		Rectangle bounds = ground.Bounds;
		float num = (float)(world.AnimationTime - world.ManualSince);
		bool flag = world.BeetleIncidents % 2 == 0;
		float manualDirection = world.ManualDirection;
		float manualX = world.ManualX;
		float num2 = (flag ? 12.4f : 6.1f);
		float num3 = Math.Max(0f, num - num2);
		float num4 = 127f * ((num3 < 1.1f) ? (num3 * num3 / 2.2f) : (num3 - 0.55f));
		float num5 = (flag ? 0f : (5f * (1f - Smooth(num / 1.1f)) * (float)Math.Sin(num * 16f)));
		float num6 = manualX + manualDirection * (num4 + num5);
		if (num6 < (float)(bounds.Left - 100) || num6 > (float)(bounds.Right + 100))
		{
			return;
		}
		float num7 = VehicleOptions.FloorAt(world, ground, num6);
		float num8 = ((!flag) ? (3f * (float)Math.Sin(Math.PI * (double)Math.Min(1f, num4 / 26f))) : 0f);
		GraphicsState gstate = g.Save();
		try
		{
			g.SetClip(new Rectangle(bounds.Left, bounds.Top - 134, bounds.Width, 134), CombineMode.Intersect);
			RoadTraffic.ShiftLane(g, manualDirection);
			g.SmoothingMode = SmoothingMode.AntiAlias;
			if (!flag && num >= 3f && num4 < 123f)
			{
				float num9 = manualX - manualDirection * (20f + 22f * (1f - Smooth((num - 3f) / 0.55f)));
				float num10 = VehicleOptions.FloorAt(world, ground, num9) - 1f;
				float num11 = 1f - Smooth((num4 - 80f) / 43f);
				using SolidBrush brush = new SolidBrush(Color.FromArgb((int)(225f * num11), 177, 113, 61));
				using Pen pen = new Pen(Color.FromArgb((int)(210f * num11), 104, 66, 38), 1f);
				g.FillRectangle(brush, num9 - 16f, num10 - 3f, 32f, 4f);
				g.DrawLine(pen, num9 - 14f, num10 - 1f, num9 + 14f, num10 - 1f);
			}
			VehicleOptions.DrawUnit(g, 20, num6, num7 - num8, manualDirection, 0f - num8, 1f);
			if (flag)
			{
				if (num > 1.8f && num < 11.4f)
				{
					float num12 = Smooth((num - 1.8f) / 0.7f) * (1f - Smooth((num - 10.8f) / 0.6f));
					using Pen pen2 = new Pen(Color.FromArgb(240, 207, 140, 37), 4f);
					g.DrawLine(pen2, manualX - manualDirection * 31f, num7 - 17f, manualX - manualDirection * (37f + 6f * num12), num7 - 19f - 14f * num12);
				}
				if (num >= 2.7f && num <= 10.55f)
				{
					float num13 = Smooth((num - 2.7f) / 1.7f) * (1f - Smooth((num - 8.6f) / 1.95f));
					float num14 = manualX - manualDirection * (34f - 34f * num13);
					float num15 = num7 - 19f - 7f * num13;
					using (SolidBrush brush2 = new SolidBrush(Color.FromArgb(48, 64, 76)))
					{
						using Pen pen3 = new Pen(Color.FromArgb(176, 192, 200), 1f);
						g.FillRectangle(brush2, num14 - 6f, num15 - 5f, 12f, 10f);
						for (int i = 0; i < 3; i++)
						{
							g.DrawLine(pen3, num14 - 4f + (float)(i * 3), num15 - 4f, num14 - 4f + (float)(i * 3), num15 + 3f);
						}
						g.DrawRectangle(pen3, num14 - 6f, num15 - 5f, 12f, 10f);
					}
					if (num > 4.55f && num < 8.6f)
					{
						using (SolidBrush brush3 = new SolidBrush(Color.FromArgb(77, 255, 207, 110)))
						{
							g.FillEllipse(brush3, manualX - 13f, num7 - 35f, 25f, 17f);
						}
						using Pen pen4 = new Pen(Color.FromArgb(218, 239, 212, 151), 1.2f);
						float num16 = num * 3.6f % 1f;
						for (int j = 0; j < 5; j++)
						{
							g.DrawLine(pen4, manualX, num7 - 27f, manualX + (float)(j - 2) * num16 * 6f, num7 - 28f - num16 * (float)(5 + j % 3 * 3));
						}
					}
				}
			}
			else if (num < 1.1f)
			{
				using SolidBrush solidBrush = new SolidBrush(Color.White);
				for (int k = 0; k < 12; k++)
				{
					float num17 = (num * 2.4f + (float)k * 0.109f) % 1f;
					solidBrush.Color = Color.FromArgb((int)(166f * (1f - num17) * (1f - Smooth(num / 1.1f))), 232, 245, 255);
					g.FillEllipse(solidBrush, manualX - manualDirection * (24f + 49f * num17), num7 - 3f - 21f * num17, 2f + 3f * num17, 2f + 3f * num17);
				}
			}
			float num18 = (flag ? 0.9f : 1.13f);
			float num19 = (flag ? 11.85f : 5.8f);
			if (!(num >= num18) || !(num < num19))
			{
				return;
			}
			float num20 = Smooth((num - num18) / 1.65f) * (1f - Smooth((num - num19 + 1.5f) / 1.5f));
			float x = manualX - manualDirection * (5f + 31f * num20);
			if (flag && num > 4.55f && num < 8.6f)
			{
				GraphicsState gstate2 = g.Save();
				try
				{
					g.SetClip(new RectangleF(manualX - 18f, num7 - 42f, 35f, 17f), CombineMode.Intersect);
					RallyCar.DrawGolfDriver(g, manualX - manualDirection * 4f, num7 - 15f, 0f - manualDirection, calling: false, 0f);
					return;
				}
				finally
				{
					g.Restore(gstate2);
				}
			}
			RallyCar.DrawGolfDriver(g, x, VehicleOptions.FloorAt(world, ground, x), 0f - manualDirection, calling: false, (float)Math.Sin(num * 12f) * ((num20 > 0.05f && num20 < 0.96f) ? 2.6f : 0f));
		}
		finally
		{
			g.Restore(gstate);
		}
	}

	internal static void DrawLadaHelp(Graphics g, World w, Surface ground)
	{
		int group = DriftGroupStart(w.ManualCar);
		int num = w.ManualCar - group;
		int num2 = ((num == 0) ? 1 : 0);
		bool flag = w.IncidentKind == 2;
		float num3 = (float)(w.AnimationTime - w.ManualSince);
		float manualDirection = w.ManualDirection;
		float manualX = w.ManualX;
		float num4 = (flag ? 0f : (41f * Smooth((num3 - 7.8f) / 2.4f)));
		float num5 = Math.Max(0f, num3 - 10.25f);
		float num6 = 132f * ((num5 < 1.2f) ? (num5 * num5 / 2.4f) : (num5 - 0.6f));
		Rectangle bounds = ground.Bounds;
		GraphicsState gstate = g.Save();
		try
		{
			g.SetClip(new Rectangle(bounds.Left, bounds.Top - 122, bounds.Width, 122), CombineMode.Intersect);
			RoadTraffic.ShiftLane(g, manualDirection);
			g.SmoothingMode = SmoothingMode.AntiAlias;
			float num7 = manualX + manualDirection * (num4 + num6);
			float num8 = num7 + manualDirection * 119f;
			if (!flag && num3 >= 6.85f && num3 <= 11.65f)
			{
				float num9 = VehicleOptions.FloorAt(w, ground, num7);
				float num10 = VehicleOptions.FloorAt(w, ground, num8);
				using Pen pen = new Pen(Color.FromArgb(223, 210, 153, 74), 1.9f);
				float num11 = num7 + manualDirection * 40f;
				float num12 = num8 - manualDirection * 38f;
				g.DrawBezier(pen, num11, num9 - 7f, num11 + (num12 - num11) * 0.3f, num9 - 3f, num12 - (num12 - num11) * 0.3f, num10 - 3f, num12, num10 - 7f);
			}
			int num13 = 0;
			for (int i = 0; i < 4; i++)
			{
				float sign = manualDirection;
				float num14 = 0f;
				float num15;
				if (i == num)
				{
					num15 = num7 + manualDirection * (float)Math.Sin(num3 * 17f) * 4f * (1f - Smooth(num3 / 1.05f));
				}
				else
				{
					float num16 = ((i == num2) ? (manualX + manualDirection * 119f) : (manualX - manualDirection * (float)(105 + num13++ * 98)));
					bool flag2 = w.LadaOnScreen != null && w.LadaOnScreen[i];
					float num17 = (flag2 ? w.LadaStops[i] : (num16 - manualDirection * (float)(320 + 45 * i)));
					float num18 = (flag2 ? w.LadaSigns[i] : manualDirection);
					float num19 = Math.Max(0f, Math.Min(1f, (num3 - 1.1f - (float)i * 0.18f) / (2.85f + (float)i * 0.15f)));
					float num20 = num18 * 22f * Smooth(num3 / 0.78f);
					num15 = num17 + num20 + (num16 - num17 - num20) * Smooth(num19) + manualDirection * (num4 + num6);
					num14 = 19f * (float)Math.Sin(Math.PI * (double)num19);
					sign = ((num19 < 0.12f) ? num18 : ((num19 < 0.77f) ? ((float)((num16 >= num17) ? 1 : (-1))) : manualDirection));
				}
				if (!(num15 < (float)(bounds.Left - 80)) && !(num15 > (float)(bounds.Right + 80)))
				{
					float y = VehicleOptions.FloorAt(w, ground, num15) - num14;
					VehicleOptions.DrawUnit(g, group + i, num15, y, sign, 0f,
						hazards: !flag && i == num && num3 >= 7.8f, brakeLights: num3 < 1f);
					if (i != num && num3 > 4.25f && num3 < 10f)
					{
						float num21 = Smooth((num3 - 4.25f) / 1.65f) * (1f - Smooth((num3 - 8.45f) / 1.55f));
						float num22 = manualX + manualDirection * (float)((i == num2) ? 48 : (-35 - i * 8));
						float x = num15 + (num22 - num15) * num21;
						float y2 = VehicleOptions.FloorAt(w, ground, x);
						RallyCar.DrawGolfDriver(g, x, y2, 0f - manualDirection, calling: false, (float)Math.Sin(w.AnimationTime * 12.0 + (double)i) * (float)((num21 > 0.02f && num21 < 0.98f) ? 2 : 0));
					}
				}
			}
			if (flag && num3 > 5.5f && num3 < 8.35f)
			{
				float num23 = manualX + manualDirection * 31f;
				float num24 = VehicleOptions.FloorAt(w, ground, manualX);
				using Pen pen2 = new Pen(Color.FromArgb(225, 190, 204, 220), 1.6f);
				g.DrawLine(pen2, num23 - 2f, num24 - 17f, num23 + 5f, num24 - 23f + (float)Math.Sin(num3 * 13f) * 3f);
				return;
			}
		}
		finally
		{
			g.Restore(gstate);
		}
	}
}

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

internal static class RallyCar
{
	private static Bitmap[] sprites;

	private static Brush faintShadow;

	private static bool Route(World world, bool plow, out float x, out bool reverse, out int variant)
	{
		x = 0f;
		reverse = false;
		variant = 0;
		IList plows = world.Plows;
		int num = int.MaxValue;
		int num2 = int.MinValue;
		for (int i = 0; i < plows.Count; i++)
		{
			Surface ground = ((Snowplow)plows[i]).Ground;
			if (ground.Accumulates)
			{
				num = Math.Min(num, ground.Bounds.Left);
				num2 = Math.Max(num2, ground.Bounds.Right);
			}
		}
		if (num2 <= num || VehicleOptions.RouteClock(world) < 32.0)
		{
			return false;
		}
		float num3 = num - 110;
		float num4 = num2 + 110;
		double num5 = num4 - num3;
		double num6 = num5 / 150.0;
		double num7 = (num5 + 260.0) / 105.0;
		double num8 = (num5 + 260.0) / 70.0;
		double num9 = num6 * 2.0 + 12.0 + 18.0;
		double num10 = num9 + num7 + num8 + 12.0 + 52.0;
		int num11 = (int)((VehicleOptions.RouteClock(world) - 32.0) / num10);
		double num12 = (VehicleOptions.RouteClock(world) - 32.0) % num10;
		if (plow)
		{
			num12 -= num9;
			num3 -= 130f;
			num4 += 130f;
		}
		double num13 = (plow ? num7 : num6);
		double num14 = (plow ? num8 : num6);
		float num15 = (plow ? 105f : 150f);
		if (num12 < 0.0 || num12 >= num13 + num14 + 12.0)
		{
			return false;
		}
		if (num12 < num13)
		{
			x = num3 + (float)num12 * num15;
			if (plow && num11 % 2 == 0)
			{
				variant = 1 & (0 - (VehicleOptions.Use(world, 2048) ? 1 : 0));
			}
			return true;
		}
		if (num12 < num13 + 12.0)
		{
			return false;
		}
		reverse = true;
		x = num4 - (float)(num12 - num13 - 12.0) * (plow ? 70f : num15);
		if (plow && num11 % 2 == 0)
		{
			variant = 2 & (0 - (VehicleOptions.Use(world, 2048) ? 1 : 0));
		}
		return true;
	}

	internal static void UpdatePlow(World world)
	{
		if (RoadLane.PausePlow(world))
		{
			return;
		}
		if (!VehicleOptions.Use(world, 4))
		{
			VehicleOptions.ClearPlows(world);
			return;
		}
		float x;
		bool reverse;
		int variant;
		bool flag = Route(world, plow: true, out x, out reverse, out variant);
		float num = ((!reverse) ? 1 : (-1));
		world.RouteFeed = ((variant == 2) ? (world.RouteFeed * 0.985f) : 0f);
		if (variant != 2)
		{
			world.RouteLoad = 0f;
		}
		IList plows = world.Plows;
		IList spray = world.Spray;
		for (int i = 0; i < plows.Count; i++)
		{
			Snowplow snowplow = (Snowplow)plows[i];
			Surface ground = snowplow.Ground;
			Rectangle bounds = ground.Bounds;
			bool active = snowplow.Active;
			float x2 = snowplow.X;
			int num2 = ((variant == 2) ? 192 : 78);
			snowplow.Active = flag && ground.Accumulates && x >= (float)(bounds.Left - num2) && x <= (float)(bounds.Right + num2);
			if (!snowplow.Active)
			{
				continue;
			}
			snowplow.X = x;
			snowplow.Travel = num * (float)(1 + variant);
			float num3 = ((variant == 1) ? 39 : 48);
			float num4 = x + num * num3;
			float val = (active ? (x2 + num * num3) : num4);
			float[] snow = ground.Snow;
			if (bounds.Width <= 0 || snow.Length < 2)
			{
				continue;
			}
			float num5 = Math.Min(num4, val) - 12f;
			float num6 = Math.Max(num4, val) + 12f;
			if (num6 < (float)bounds.Left || num5 >= (float)bounds.Right)
			{
				continue;
			}
			float num7 = ((float)snow.Length - 1f) / (float)bounds.Width;
			int num8 = Math.Max(0, (int)((num5 - (float)bounds.Left) * num7));
			int num9 = Math.Min(snow.Length - 1, (int)((num6 - (float)bounds.Left) * num7));
			float num10 = 0f;
			for (int j = num8; j <= num9; j++)
			{
				num10 += RoadTraffic.TakeSnow(snow, j);
			}
			if (variant == 2)
			{
				world.RouteLoad += num10;
				world.RouteFeed = Math.Max(world.RouteFeed, Math.Min(1f, num10 / 3f));
			}
			else if (!(num10 <= 0.1f) && spray.Count <= 150)
			{
				int num11 = Math.Min(3, 1 + (int)(num10 / 5f));
				for (int k = 0; k < num11; k++)
				{
					spray.Add(new PlowSpray
					{
						Screen = snowplow.Screen,
						X = num4,
						Y = bounds.Top - 4,
						VX = num * (float)(45 + k * 13),
						VY = -65 - k * 16,
						Radius = 1.4f + (float)k * 0.4f,
						Life = 0.48f
					});
				}
			}
		}
	}

	internal static bool DrawEquipment(Graphics g, float travel, double animationTime, float snowLoad, float feed)
	{
		float num = Math.Abs(travel);
		if (num < 1.5f)
		{
			return false;
		}
		if (travel < 0f)
		{
			g.ScaleTransform(-1f, 1f);
		}
		g.SmoothingMode = SmoothingMode.AntiAlias;
		using LinearGradientBrush brush = new LinearGradientBrush(new Rectangle(-60, -49, 117, 50), Color.FromArgb(255, 179, 53), Color.FromArgb(184, 73, 17), LinearGradientMode.Vertical);
		using SolidBrush brush2 = new SolidBrush(Color.FromArgb(34, 69, 93));
		using Pen pen = new Pen(Color.FromArgb(250, 180, 77), 2f);
		using Pen pen2 = new Pen(Color.FromArgb(79, 104, 122), 3f);
		using SolidBrush solidBrush = new SolidBrush(Color.FromArgb(225, 238, 248, 255));
		if (num < 2.5f)
		{
			g.FillRectangle(Brushes.DarkSlateGray, -48, -16, 94, 9);
			g.FillRectangle(brush, -48, -32, 55, 15);
			g.FillPolygon(brush, new PointF[5]
			{
				new PointF(5f, -42f),
				new PointF(35f, -42f),
				new PointF(46f, -30f),
				new PointF(46f, -13f),
				new PointF(5f, -13f)
			});
			g.FillPolygon(brush2, new PointF[4]
			{
				new PointF(10f, -39f),
				new PointF(33f, -39f),
				new PointF(42f, -29f),
				new PointF(10f, -29f)
			});
			g.FillRectangle(Brushes.OrangeRed, 19, -47, 9, 4);
			g.FillRectangle(Brushes.LemonChiffon, 42, -25, 5, 3);
			g.DrawLine(pen, 13, -16, 39, -9);
			g.FillRectangle(Brushes.DimGray, 31, -13, 23, 5);
			g.FillEllipse(Brushes.SaddleBrown, 35, -15, 22, 15);
			for (int i = 0; i < 12; i++)
			{
				double num2 = animationTime * 20.0 + (double)i * Math.PI / 6.0;
				float x = 45f + 11f * (float)Math.Cos(num2);
				float val = -7f + 7f * (float)Math.Sin(num2);
				g.DrawLine(pen, 45f, -7f, x, Math.Min(0f, val));
			}
			EquipmentWheel(g, -30f, 8f, animationTime);
			EquipmentWheel(g, 18f, 8f, animationTime);
			return true;
		}
		g.FillRectangle(Brushes.DarkSlateGray, -167, -14, 108, 7);
		g.FillPolygon(brush, new PointF[5]
		{
			new PointF(-83f, -37f),
			new PointF(-65f, -37f),
			new PointF(-57f, -28f),
			new PointF(-57f, -10f),
			new PointF(-84f, -10f)
		});
		g.FillPolygon(brush2, new PointF[4]
		{
			new PointF(-79f, -34f),
			new PointF(-67f, -34f),
			new PointF(-60f, -27f),
			new PointF(-79f, -27f)
		});
		g.FillPolygon(Brushes.SteelBlue, new PointF[4]
		{
			new PointF(-169f, -32f),
			new PointF(-87f, -32f),
			new PointF(-91f, -13f),
			new PointF(-162f, -13f)
		});
		g.DrawLine(pen2, -169, -31, -87, -31);
		float num3 = Math.Min(1f, (float)Math.Log(1f + snowLoad) * 0.15f);
		if (num3 > 0.02f)
		{
			g.FillPolygon(solidBrush, new PointF[8]
			{
				new PointF(-163f, -22f),
				new PointF(-154f, -22f - 9f * num3),
				new PointF(-142f, -22f - 16f * num3),
				new PointF(-123f, -22f - 21f * num3),
				new PointF(-106f, -22f - 14f * num3),
				new PointF(-93f, -22f),
				new PointF(-93f, -16f),
				new PointF(-163f, -16f)
			});
		}
		for (int j = 0; j < 4; j++)
		{
			g.DrawLine(pen2, -158 + j * 17, -29, -155 + j * 17, -16);
		}
		EquipmentWheel(g, -154f, 8f, animationTime);
		EquipmentWheel(g, -137f, 8f, animationTime);
		EquipmentWheel(g, -73f, 8f, animationTime);
		g.FillRectangle(Brushes.DarkSlateGray, -48, -16, 96, 7);
		g.FillPolygon(brush, new PointF[5]
		{
			new PointF(-11f, -48f),
			new PointF(21f, -47f),
			new PointF(29f, -35f),
			new PointF(29f, -11f),
			new PointF(-11f, -11f)
		});
		g.FillPolygon(brush2, new PointF[4]
		{
			new PointF(-7f, -44f),
			new PointF(19f, -44f),
			new PointF(25f, -34f),
			new PointF(-7f, -34f)
		});
		g.FillRectangle(brush, -49, -27, 37, 14);
		g.FillRectangle(Brushes.OrangeRed, 4, -53, 10, 4);
		g.FillPolygon(brush, new PointF[4]
		{
			new PointF(33f, -15f),
			new PointF(58f, -17f),
			new PointF(62f, -3f),
			new PointF(33f, -3f)
		});
		g.DrawLine(pen2, 33, -3, 62, -3);
		g.DrawLine(pen2, 41, -15, -104, -55);
		g.DrawLine(pen, 42, -18, -104, -59);
		g.DrawLine(pen, -104, -59, -105, -50);
		for (int k = 0; k < 10; k++)
		{
			float num4 = (float)((animationTime * 0.9 + (double)k * 0.1) % 1.0);
			float num5 = 41f - 145f * num4;
			float num6 = -17f - 40f * num4;
			g.DrawLine(pen2, num5 - 2f, num6 - 2f, num5 + 1f, num6 + 1f);
		}
		if (feed > 0.025f)
		{
			for (int l = 0; l < 22; l++)
			{
				float num7 = (float)((animationTime * (0.9 + (double)(l % 3) * 0.07) + (double)l * 0.071) % 1.0);
				float x2;
				float num9;
				if (num7 < 0.73f)
				{
					float num8 = num7 / 0.73f;
					x2 = 48f - 152f * num8;
					num9 = -8f - 49f * num8;
				}
				else
				{
					float num10 = (num7 - 0.73f) / 0.27f;
					x2 = -104f - 20f * num10;
					num9 = -57f + 29f * num10 * num10;
				}
				float num11 = 2.1f + (float)(l % 4) * 0.6f;
				solidBrush.Color = Color.FromArgb((int)(95f + 147f * feed), 230, 244, 255);
				g.FillEllipse(solidBrush, x2, num9 + (float)(l % 3) * 1.4f, num11, num11);
			}
		}
		EquipmentWheel(g, -36f, 9f, animationTime);
		EquipmentWheel(g, 19f, 10f, animationTime);
		EquipmentWheel(g, 43f, 8f, animationTime);
		return true;
	}

	private static void EquipmentWheel(Graphics g, float x, float radius, double time)
	{
		g.FillEllipse(Brushes.Black, x - radius, (0f - radius) * 2f, radius * 2f, radius * 2f);
		g.FillEllipse(Brushes.SlateGray, x - radius * 0.52f, (0f - radius) * 1.52f, radius * 1.04f, radius * 1.04f);
		for (int i = 0; i < 4; i++)
		{
			double num = time * 8.0 + (double)i * Math.PI * 0.5;
			g.DrawLine(Pens.LightSteelBlue, x, 0f - radius, x + radius * 0.38f * (float)Math.Cos(num), 0f - radius + radius * 0.38f * (float)Math.Sin(num));
		}
	}

	internal static float SnowAt(World world, Surface surface, float x)
	{
		Rectangle bounds = surface.Bounds;
		if (x >= (float)bounds.Left && x < (float)bounds.Right)
		{
			return surface.HeightAt(x);
		}
		IList plows = world.Plows;
		for (int i = 0; i < plows.Count; i++)
		{
			Surface ground = ((Snowplow)plows[i]).Ground;
			Rectangle bounds2 = ground.Bounds;
			if (bounds2.Top == bounds.Top && x >= (float)bounds2.Left && x < (float)bounds2.Right)
			{
				return ground.HeightAt(x);
			}
		}
		return surface.HeightAt(x);
	}

	internal static float TerrainPosition(World world, float wanted)
	{
		IList plows = world.Plows;
		float num = float.MaxValue;
		float num2 = float.MinValue;
		for (int i = 0; i < plows.Count; i++)
		{
			Rectangle bounds = ((Snowplow)plows[i]).Ground.Bounds;
			num = Math.Min(num, bounds.Left);
			num2 = Math.Max(num2, bounds.Right);
		}
		if (wanted <= num || wanted >= num2)
		{
			return wanted;
		}
		float num3 = num2 - num;
		int num4 = (int)Math.Ceiling(num3 / 72f);
		float num5 = 0f;
		for (int j = 0; j < num4; j++)
		{
			float num6 = num + (float)(j * 72);
			float num7 = Math.Min(72f, num2 - num6);
			num5 += num7 * SnowResistance(plows, num6 + num7 * 0.5f);
		}
		float num8 = num5 * ((wanted - num) / num3);
		for (int k = 0; k < num4; k++)
		{
			float num9 = num + (float)(k * 72);
			float num10 = Math.Min(72f, num2 - num9);
			float num11 = SnowResistance(plows, num9 + num10 * 0.5f);
			if (num8 <= num10 * num11)
			{
				return num9 + num8 / num11;
			}
			num8 -= num10 * num11;
		}
		return wanted;
	}

	private static float SnowResistance(IList vehicles, float x)
	{
		for (int i = 0; i < vehicles.Count; i++)
		{
			Surface ground = ((Snowplow)vehicles[i]).Ground;
			Rectangle bounds = ground.Bounds;
			if (!(x < (float)bounds.Left) && !(x >= (float)bounds.Right))
			{
				float num = (ground.HeightAt(x - 18f) + 2f * ground.HeightAt(x) + ground.HeightAt(x + 18f)) * 0.25f;
				return 1f + Math.Min(0.23f, Math.Max(0f, num - 2f) * 0.014f);
			}
		}
		return 1f;
	}

	internal static void Draw(Graphics g, Surface surface, World world)
	{
		DrawPass(g, surface, world, foreground: false);
		DrawTraffic(g, surface, world, foreground: false);
	}

	internal static void DrawFront(Graphics g, World world)
	{
		IList plows = world.Plows;
		for (int i = 0; i < plows.Count; i++)
		{
			Surface ground = ((Snowplow)plows[i]).Ground;
			DrawPass(g, ground, world, foreground: true);
			DrawTraffic(g, ground, world, foreground: true);
		}
	}

	private static void DrawExhaust(Graphics g, Surface surface, World world, float x, float y, float side, float direction, double time, Ball pivot, float radius, double angle)
	{
		using SolidBrush solidBrush = new SolidBrush(Color.White);
		for (int num = 13; num >= 0; num--)
		{
			float num2 = (float)((time * 1.58 + (double)num * 0.073) % 1.0);
			float num3 = x - 48f * side;
			float num6;
			float num7;
			if (pivot != null && radius > 0f)
			{
				double num4 = angle - (double)(direction * num2) * 1.02;
				float num5 = (0f - (float)Math.Sin(num4)) * direction;
				num6 = pivot.X + (float)Math.Cos(num4) * radius - 48f * num5;
				num7 = (float)(surface.Bounds.Top - 1) - SnowAt(world, surface, num6) - 27f + 22f * (float)Math.Sin(num4);
			}
			else
			{
				num6 = num3 - direction * num2 * 111f;
				float num8 = (float)(surface.Bounds.Top - 1) - SnowAt(world, surface, num6);
				num7 = y + (num8 - y) * Math.Min(1f, num2 * 6f);
			}
			float num9 = (float)Math.Sin((double)num * 2.15 + time * 2.8);
			float num10 = 2.2f + num2 * 10f;
			solidBrush.Color = Color.FromArgb((int)(92f * (1f - num2) * (1f - num2)), 191, 208, 219);
			g.FillEllipse(solidBrush, num6 + num9 * num2 * 6f - num10 * 0.5f, num7 - 7f - 11f * num2 - num10 * 0.5f, num10, num10 * 0.67f);
		}
	}

	private static void DrawTraffic(Graphics g, Surface surface, World world, bool foreground)
	{
		if (!VehicleOptions.Use(world, 504) || !surface.Accumulates || RoadTraffic.CityClock(world) < 55.0)
		{
			return;
		}
		IList plows = world.Plows;
		int num = int.MaxValue;
		int num2 = int.MinValue;
		for (int i = 0; i < plows.Count; i++)
		{
			Surface ground = ((Snowplow)plows[i]).Ground;
			if (ground.Accumulates)
			{
				num = Math.Min(num, ground.Bounds.Left);
				num2 = Math.Max(num2, ground.Bounds.Right);
			}
		}
		if (num2 <= num)
		{
			return;
		}
		float num3 = num - 135;
		float num4 = num2 + 135;
		float num5 = num4 - num3;
		double num6 = Math.Max(num5 / 154f + 28f, num5 / 148f + 32f);
		double num7 = RoadTraffic.CityClock(world) - 55.0;
		double num8 = num5 / 205f + 8f;
		double num9 = num5 / 174f + 13f;
		double num10 = GolfSlot(num5);
		double num11 = 2.0 * num6 + num8 + num9 + num10;
		int num12 = (int)(num7 / num11);
		num7 %= num11;
		if (num7 >= 2.0 * num6)
		{
			num7 -= 2.0 * num6;
			if (num7 < num8)
			{
				float num13 = ((num12 % 2 == 0) ? 1 : (-1));
				float x = ((num13 > 0f) ? num3 : num4) + num13 * (float)(num7 - 2.0) * 205f;
				DrawCruise(g, surface, world, x, num13, 2, 118f);
			}
			else if (num7 < num8 + num9)
			{
				DrawLadas(g, surface, world, (float)(num7 - num8), (num12 % 2 == 0) ? 1 : (-1), num3, num4, foreground, num12);
			}
			else
			{
				float num14 = ((num12 % 2 != 0) ? 1 : (-1));
				float num15 = ((num14 > 0f) ? num3 : num4);
				float cruise = (float)(num7 - num8 - num9 - 2.0) * 137f;
				DrawGolfScene(g, surface, world, num14, cruise, num12, num3, num4);
			}
		}
		else
		{
			if (!VehicleOptions.ShowSUVs(world))
			{
				return;
			}
			int num16 = 2 * num12 + (int)(num7 / num6);
			num7 %= num6;
			float num17 = ((num16 % 4 == 0 || num16 % 4 == 3) ? 1 : (-1));
			if (num17 < 0f)
			{
				num3 = num4;
			}
			bool flag = (num16 % 2 == 0) & VehicleOptions.Use(world, 4096);
			bool flag2 = flag && WinterMotion.RangeIncident(world, num16) && VehicleOptions.Use(world, 1024)
				&& !ExtraScenes.Reserved(world, 0) && !ExtraScenes.Reserved(world, 1);
			if (flag2 && !RoadTraffic.InRoadPass(world, num17))
				return;
			float num18 = num5 * 0.57f;
			double num19 = num7 - (double)(num18 / 154f);
			double num20 = (flag2 ? 20 : 8);
			float num21 = (float)num7 * 154f;
			float num22 = 0f;
			float num23 = 0f;
			if (flag && num19 >= 0.0 && num19 < num20)
			{
				double num24 = (flag2 ? Math.Max(0.0, Math.Min(1.0, (num19 - 12.0) / 4.0)) : 0.0);
				num22 = (float)(num24 * num24 * (3.0 - 2.0 * num24)) * 78f;
				float num25 = (float)Math.Sin(num19 * 5.2) * (float)(flag2 ? 6 : 8);
				if (flag2)
				{
					num25 *= (float)Math.Max(0.0, 1.0 - Math.Max(0.0, num19 - 8.0) / 4.0);
				}
				float num26 = (float)Math.Min(1.0, Math.Min(num19 * 2.0, (num20 - num19) * 2.0));
				num21 = num18 + num22 + num25 * num26;
				num23 = (flag2 ? ((float)Math.Max(0.0, 1.0 - Math.Max(0.0, num19 - 7.0) / 4.0)) : num26);
			}
			else if (flag && num19 >= num20)
			{
				num21 = num18 + (float)(flag2 ? 78 : 0) + (float)(num19 - num20) * 154f;
			}
			float num27 = (float)(num7 - 13.0) * 148f;
			if (flag2)
			{
				double num28 = (double)(num18 / 154f) + 5.5;
				num27 = ((num7 < num28) ? (num18 + 129f + (float)(num7 - num28) * 166f) : ((!(num19 < 20.0)) ? (num18 + 129f + 78f + (float)(num19 - 20.0) * 148f) : (num18 + 129f + num22)));
			}
			float num29 = num3 + num21 * num17;
			float num30 = num3 + num27 * num17;
			float num31 = TerrainPosition(world, num29);
			num30 = ((flag2 && num19 >= 5.5 && num19 < 20.0) ? (num30 + (num31 - num29)) : TerrainPosition(world, num30));
			num29 = num31;
			if (flag2 && num19 >= 8.4 && num19 <= 16.0)
				world.RoverTrafficTow = new TrafficTowPair(1, 0, num29, num30, num17, 1);
			if (world.BrakeEnabled && world.BrakeTrafficTow is TrafficTowPair brake && brake.Cargo == 1)
				return;
			Rectangle bounds = surface.Bounds;
			if ((num29 < (float)(bounds.Left - 220) || num29 > (float)(bounds.Right + 220)) && (num30 < (float)(bounds.Left - 220) || num30 > (float)(bounds.Right + 220)))
			{
				return;
			}
			GraphicsState gstate = g.Save();
			try
			{
				g.SetClip(new Rectangle(bounds.Left, bounds.Top - 120, bounds.Width, 120), CombineMode.Intersect);
				RoadTraffic.ShiftLane(g, num17);
				g.SmoothingMode = SmoothingMode.AntiAlias;
				float num32 = VehicleOptions.FloorAt(world, surface, num29);
				float num33 = VehicleOptions.FloorAt(world, surface, num30);
				if (flag2)
				{
					num32 = RoadLane.AxleFloor(world, surface, num29, 116f, out _);
					num33 = RoadLane.AxleFloor(world, surface, num30, 108f, out _);
				}
				RoadTraffic.AutomaticRoverUnhook(g, num29, num32, num30, num33, num17, num19, flag2);
				if (flag2 && num19 >= 8.4 && num19 <= 16.0)
				{
					float x2 = num29 + num17 * 49f;
					float x3 = num30 - num17 * 48f;
					using Pen pen = new Pen(Color.FromArgb(246, 181, 54), 2.4f);
					using Pen pen2 = new Pen(Color.FromArgb(145, 29, 26, 28), 4f);
					g.DrawLine(pen2, x2, num32 - 8f, x3, num33 - 8f);
					g.DrawLine(pen, x2, num32 - 8f, x3, num33 - 8f);
				}
				if (num29 >= (float)(bounds.Left - 160) && num29 <= (float)(bounds.Right + 160))
				{
					float x4 = num29;
					float spin = num23;
					double animationTime = world.AnimationTime;
					world.ScriptedVehiclePose = flag2;
					DrawSUV(g, x4, num32, num17, rover: true, frontDoor: false, rearDoor: false, spin, animationTime);
					world.ScriptedVehiclePose = false;
				}
				if (num30 >= (float)(bounds.Left - 160) && num30 <= (float)(bounds.Right + 160))
				{
					float x5 = num30;
					bool frontDoor = flag2 && ((num19 >= 5.5 && num19 < 7.6) || (num19 > 10.6 && num19 < 11.8));
					bool rearDoor = flag2 && ((num19 >= 5.6 && num19 < 7.6) || (num19 > 17.95 && num19 < 20.0));
					double animationTime2 = world.AnimationTime;
					world.ScriptedVehiclePose = flag2;
					DrawSUV(g, x5, num33, num17, rover: false, frontDoor, rearDoor, 0f, animationTime2);
					world.ScriptedVehiclePose = false;
				}
				if (flag2 && num19 >= 5.6 && num19 < 19.7)
				{
					float num34 = (float)Math.Min(1.0, Math.Min((num19 - 5.6) / 2.5, (19.7 - num19) / 2.0));
					float val = (float)Math.Min(1.0, Math.Min((num19 - 5.6) / 2.8, (11.8 - num19) / 2.6));
					float x6 = num30 + num17 * (20f - 107f * Math.Max(0f, val));
					float x7 = num30 - num17 * (19f + 34f * num34);
					float x8 = num30 + num17 * (11f + 31f * num34);
					float num35 = (float)Math.Sin(world.AnimationTime * 13.0) * ((num34 < 0.995f) ? 2.5f : 0.35f);
					if (num19 < 11.8)
					{
						DrawCrew(g, x6, (float)(bounds.Top - 1) - SnowAt(world, surface, x6), (num19 < 9.2) ? (0f - num17) : num17, 0, num35);
					}
					DrawCrew(g, x7, (float)(bounds.Top - 1) - SnowAt(world, surface, x7), 0f - num17, 1, 0f - num35);
					DrawCrew(g, x8, (float)(bounds.Top - 19) - SnowAt(world, surface, x8), 0f - num17, 2, num35);
				}
			}
			finally
			{
				g.Restore(gstate);
			}
		}
	}

	private static void DrawSUV(Graphics g, float x, float y, float direction, bool rover, bool frontDoor, bool rearDoor, float spin, double time)
	{
		GraphicsState gstate = g.Save();
		try
		{
			g.TranslateTransform(x, y);
			g.ScaleTransform(direction, 1f);
			Color color = (rover ? Color.FromArgb(232, 63, 70) : Color.FromArgb(253, 253, 249));
			Color color2 = (rover ? Color.FromArgb(115, 18, 36) : Color.FromArgb(166, 185, 199));
			using LinearGradientBrush paint = new LinearGradientBrush(new Rectangle(-55, -43, 110, 43), color, color2, LinearGradientMode.Vertical);
			using SolidBrush glass = new SolidBrush(Color.FromArgb(31, 47, 63));
			using (new SolidBrush(Color.FromArgb(22, 25, 31)))
			{
				using SolidBrush solidBrush = new SolidBrush(Color.FromArgb(155, 230, 244, 255));
				if (spin > 0.05f)
				{
					for (int i = 0; i < 14; i++)
					{
						float num = (float)((time * 3.2 + (double)i * 0.113) % 1.0);
						solidBrush.Color = Color.FromArgb((int)(190f * spin * (1f - num)), 231, 244, 255);
						g.FillEllipse(solidBrush, -30f - 62f * num, -2f - 36f * num + 15f * num * num + (float)(i % 4), 2f + 6f * num, 2f + 4f * num);
					}
				}
				int id = rover ? 1 : 0;
				float width = rover ? 116f : 108f;
				if (!PaintVehicle(g, id, width, 0f, 1f))
					return;
				g.FillEllipse(FaintShadow(), -49, -3, 100, 5);
				if (frontDoor)
				{
					DrawDoor(g, paint, glass, 23f);
				}
				if (rearDoor)
				{
					DrawDoor(g, paint, glass, -3f);
				}
			}
		}
		finally
		{
			g.Restore(gstate);
		}
	}

	private static void DrawDoor(Graphics g, Brush paint, Brush glass, float hinge)
	{
		g.FillPolygon(glass, new PointF[4]
		{
			new PointF(hinge - 12f, -29f),
			new PointF(hinge, -31f),
			new PointF(hinge, -10f),
			new PointF(hinge - 12f, -13f)
		});
		g.FillPolygon(paint, new PointF[4]
		{
			new PointF(hinge - 9f, -23f),
			new PointF(hinge - 21f, -20f),
			new PointF(hinge - 21f, -7f),
			new PointF(hinge - 9f, -13f)
		});
		g.DrawLine(Pens.SlateGray, hinge - 9f, -23f, hinge - 21f, -20f);
	}

	internal static void DrawCrew(Graphics g, float x, float y, float direction, int role, float step)
	{
		GraphicsState gstate = g.Save();
		try
		{
			g.TranslateTransform(x, y);
			g.ScaleTransform(direction, 1f);
			using SolidBrush brush = new SolidBrush(role switch
			{
				1 => Color.FromArgb(78, 133, 183), 
				0 => Color.FromArgb(225, 158, 56), 
				_ => Color.FromArgb(102, 143, 101), 
			});
			using Pen pen = new Pen(Color.FromArgb(41, 51, 69), 3f);
			g.DrawLine(pen, -2f, -8f, -3f + step, 0f);
			g.DrawLine(pen, 2f, -8f, 3f - step, 0f);
			g.FillEllipse(brush, -4, -17, 8, 11);
			g.FillEllipse(Brushes.Bisque, -3, -23, 6, 7);
			g.FillRectangle(Brushes.DarkSlateGray, -4, -24, 8, 3);
			if (role != 0)
			{
				g.DrawLine(pen, 0, -14, 5, -16);
				g.FillRectangle(Brushes.Black, 3, -19, 7, 5);
				g.FillEllipse(Brushes.DimGray, 8, -18, 4, 3);
				g.FillRectangle(Brushes.LightSkyBlue, 10, -17, 1, 1);
			}
			else
			{
				g.DrawLine(pen, 0, -14, 5, -10);
			}
		}
		finally
		{
			g.Restore(gstate);
		}
	}

	internal static void ClipWindows(Graphics g, World world)
	{
		IList windowCovers = world.WindowCovers;
		for (int i = 0; i < windowCovers.Count; i++)
		{
			g.ExcludeClip((Rectangle)windowCovers[i]);
		}
	}

	internal static bool PaintVehicle(Graphics g, int id, float width, float x, float opacity, float? wheelPhase = null,
		float? frontWheelPhase = null)
	{
		width = RoadLane.RealWidth(id, width);
		if (!VehicleOptions.TrackVehicle(g, id, width, x))
		{
			return false;
		}
		if (sprites == null)
		{
			sprites = new Bitmap[32];
		}
		Bitmap bitmap = sprites[id];
		if (bitmap == null)
		{
			using Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("QuietSnow.Vehicle." + id + ".png");
			using Bitmap original = new Bitmap(stream);
			bitmap = (sprites[id] = new Bitmap(original));
		}
		float num = width * (float)bitmap.Height / (float)bitmap.Width;
		RectangleF rectangleF = new RectangleF(x - width * 0.5f, 0f - num, width, num);
		g.InterpolationMode = InterpolationMode.HighQualityBicubic;
		if (opacity >= 0.999f)
		{
			g.DrawImage(bitmap, rectangleF);
		}
		else
		{
			using ImageAttributes imageAttributes = new ImageAttributes();
			ColorMatrix colorMatrix = new ColorMatrix();
			colorMatrix.Matrix33 = opacity;
			imageAttributes.SetColorMatrix(colorMatrix);
			g.DrawImage(bitmap, Rectangle.Round(rectangleF), 0, 0, bitmap.Width, bitmap.Height, GraphicsUnit.Pixel, imageAttributes);
		}
		RoadTraffic.WheelSpokes(g, id, width, x, wheelPhase, frontWheelPhase);
		return true;
	}

	private static void DrawRally(Graphics g, float side, bool front, double time, float snowHeight, bool drift)
	{
		GraphicsState gstate = g.Save();
		try
		{
			g.TranslateTransform(49f, 0f);
			if (side < 0f)
			{
				g.ScaleTransform(-1f, 1f);
			}
			float num = Math.Abs(side);
			int id = (front ? 8 : 10);
			int id2 = (front ? 9 : 11);
			using SolidBrush solidBrush = new SolidBrush(Color.White);
			int num2 = (drift ? 24 : 13);
			for (int i = 0; i < num2; i++)
			{
				float num3 = (float)((time * 2.4 + (double)i * 0.161) % 1.0);
				float num4 = 1f + Math.Min(1.6f, snowHeight * 0.08f) + (drift ? 0.8f : 0f);
				float x = (float)((i % 3 == 0) ? 30 : (-30)) - (float)(22 + i % 7 * 7) * num3 * num4;
				float num5 = 1.5f + (float)(i % 4) * 0.55f + num3 * num4 * 1.8f;
				solidBrush.Color = Color.FromArgb((int)(205f * (1f - num3 * 0.91f)), 237, 248, 255);
				g.FillEllipse(solidBrush, x, -2f - (num3 - 0.5f * num3 * num3) * (float)(17 + i % 6 * 6) * num4, num5, num5 * 0.85f);
			}
			if (num >= 0.85f)
			{
				PaintVehicle(g, 7, 102f, 0f, 1f);
			}
			else if (num >= 0.72f)
			{
				float opacity = (num - 0.72f) / 0.13f;
				PaintVehicle(g, id, 90f, 0f, 1f);
				PaintVehicle(g, 7, 102f, 0f, opacity);
			}
			else if (num >= 0.38f)
			{
				PaintVehicle(g, id, 90f, 0f, 1f);
			}
			else if (num >= 0.25f)
			{
				float opacity2 = (num - 0.25f) / 0.13f;
				PaintVehicle(g, id2, 50f, 0f, 1f);
				PaintVehicle(g, id, 90f, 0f, opacity2);
			}
			else
			{
				PaintVehicle(g, id2, 50f, 0f, 1f);
			}
			if (drift && !front && num < 0.61f)
			{
				float num6 = 1f - num;
				for (int j = 0; j < 24; j++)
				{
					float num7 = (float)((time * 2.45 + (double)j * 0.137) % 1.0);
					float num8 = 1f + 13f * num7 * num7 * num6;
					float num9 = (float)Math.Sin((double)j * 2.39) * (8f + 78f * num7 * num7) * num6;
					solidBrush.Color = Color.FromArgb((int)(190f * num6 * (1f - num7)), 232, 245, 255);
					g.FillEllipse(solidBrush, num9 - num8 * 0.5f, -7f - 78f * num7 + 18f * num7 * num7 + (float)(j % 3 * 3), num8, num8);
				}
			}
		}
		finally
		{
			g.Restore(gstate);
		}
	}

	internal static void DrawCruise(Graphics g, Surface surface, World world, float x, float direction, int id, float width)
	{
		if (!VehicleOptions.IsCruise(world, id))
		{
			return;
		}
		x = TerrainPosition(world, x);
		Rectangle bounds = surface.Bounds;
		if (x < (float)(bounds.Left - 85) || x > (float)(bounds.Right + 85))
		{
			return;
		}
		GraphicsState gstate = g.Save();
		try
		{
			g.SetClip(new Rectangle(bounds.Left, bounds.Top - 93, bounds.Width, 93), CombineMode.Intersect);
			g.TranslateTransform(x, RoadTraffic.LaneY(VehicleOptions.FloorAt(world, surface, x), direction));
			g.ScaleTransform(direction, 1f);
			PaintVehicle(g, id, width, 0f, 1f);
		}
		finally
		{
			g.Restore(gstate);
		}
	}

	internal static Brush FaintShadow()
	{
		if (faintShadow == null)
		{
			faintShadow = new SolidBrush(Color.FromArgb(23, 13, 23, 33));
		}
		return faintShadow;
	}

	private static float Ease(float value)
	{
		float num = Math.Max(0f, Math.Min(1f, value));
		return num * num * (3f - 2f * num);
	}

	private static int GroupSprite(int run, int car)
	{
		return ((run % 3 == 2) ? 14 : 3) + car;
	}

	private static void DriftPose(float nominal, float direction, Ball pivot, out float x, out float lift, out float facing, out float depth, out float sliding, float orbitSpan)
	{
		x = nominal;
		lift = 0f;
		facing = direction;
		depth = 0f;
		sliding = 0f;
		if (pivot != null)
		{
			float num = (direction * (nominal - pivot.X) + orbitSpan) / (orbitSpan * 2f);
			if (!(num <= 0f) && !(num >= 1f))
			{
				float num2 = Math.Max(0f, Math.Min(1f, (num - 0.2f) / 0.6f));
				double num3 = ((direction > 0f) ? Math.PI : 0.0) + (double)(direction * 3f) * Math.PI * (double)num2;
				float num4 = (float)Math.Sin(num3);
				float num5 = 146f - Math.Min(32f, pivot.R);
				float num6 = Ease(Math.Min(num / 0.2f, (1f - num) / 0.2f));
				float num7 = pivot.X + (float)Math.Cos(num3) * num5;
				x = nominal + (num7 - nominal) * num6;
				lift = (9f - 8f * num4) * num6;
				depth = num4 * num6;
				facing = direction * (1f - num6) - num4 * direction * num6;
				sliding = num6;
			}
		}
	}

	internal static double GolfSlot(float length)
	{
		double num = 0.43 * (double)length;
		double num2 = 5.8 + (num + 126.0) / 155.0 + 0.2;
		return Math.Max((double)length / 137.0 + 13.0, 2.0 + (num + 60.0) / 137.0 + num2 + 3.6 + ((double)length - num + 130.0) / 111.0 + 2.0);
	}

	private static void DrawGolfScene(Graphics g, Surface surface, World world, float direction, float cruise, int run, float start, float end)
	{
		VehicleOptions.DrawGolfTraffic(g, surface, world, direction, cruise, run, start, end);
	}

	internal static void DrawGolfDriver(Graphics g, float x, float y, float direction, bool calling, float step)
	{
		GraphicsState gstate = g.Save();
		try
		{
			g.TranslateTransform(x, y);
			g.ScaleTransform(direction, 1f);
			using Pen pen = new Pen(Color.FromArgb(36, 54, 73), 3f);
			using SolidBrush brush = new SolidBrush(Color.FromArgb(151, 116, 201));
			using Pen pen2 = new Pen(Color.FromArgb(220, 123, 213, 249), 1.3f);
			g.DrawLine(pen, -2f, -8f, -3f + step, 0f);
			g.DrawLine(pen, 2f, -8f, 3f - step, 0f);
			g.FillEllipse(brush, -4, -17, 8, 11);
			g.FillEllipse(Brushes.Bisque, -3, -23, 6, 7);
			g.FillRectangle(Brushes.MidnightBlue, -4, -24, 8, 3);
			if (calling)
			{
				g.DrawLine(pen, 0, -14, 5, -18);
				g.FillRectangle(Brushes.DarkSlateGray, 3, -24, 3, 6);
				g.DrawArc(pen2, 3, -31, 12, 12, -70, 105);
				g.DrawArc(pen2, 3, -34, 18, 18, -63, 94);
			}
			else
			{
				g.DrawLine(pen, 0, -14, 6, -9);
			}
		}
		finally
		{
			g.Restore(gstate);
		}
	}

	private static void DrawPass(Graphics g, Surface surface, World world, bool foreground)
	{
		if (!VehicleOptions.ShowSubaru(world))
		{
			return;
		}
		Rectangle bounds = surface.Bounds;
		if (!Route(world, plow: false, out var x, out var reverse, out var _))
		{
			return;
		}
		x = TerrainPosition(world, x);
		float num = x - 49f;
		if (num > (float)(bounds.Right + 220) || num + 220f < (float)bounds.Left)
		{
			return;
		}
		double animationTime = world.AnimationTime;
		WinterMotion.RallySuspension(world, surface, num + 49f, out var height, out var pitch);
		float snowHeight = height;
		float num2 = ((!reverse) ? 1 : (-1));
		float span;
		Ball ball = WinterMotion.Orbit(world, surface, x, num2, group: false, out span);
		float num3 = 0f;
		float side = num2;
		float num4 = 0f;
		float radius = 0f;
		double angle = 0.0;
		bool front = false;
		if (ball != null)
		{
			float num5 = span;
			float num6 = (num2 * (x - ball.X) + num5) / (2f * num5);
			float num7 = Math.Min(142f, 151f - ball.R * 1.2f);
			if (num6 < 0.29f)
			{
				float num8 = num6 / 0.29f;
				float num9 = Ease(num8);
				float num10 = 2f * num5 * 0.29f / (num5 - num7);
				float num11 = num9 + num10 * num8 * (1f - num8) * (1f - num8);
				num = ball.X - num2 * (num5 + (num7 - num5) * num11) - 49f;
				num3 = 25f * num9;
				side = num2 * (1f - Ease((num8 - 0.08f) / 0.92f));
			}
			else if (num6 <= 0.71000004f)
			{
				float num12 = (num6 - 0.29f) / 0.42000002f;
				double num13 = (reverse ? (Math.PI * -3.0 * (double)num12) : (Math.PI + Math.PI * 3.0 * (double)num12));
				radius = num7;
				angle = num13;
				num4 = (float)Math.Sin(num13);
				num = ball.X + (float)Math.Cos(num13) * num7 - 49f;
				num3 = 25f - 22f * num4;
				side = (0f - num4) * num2;
				front = Math.Cos(num13) * (double)num2 > 0.0;
				pitch *= 0.22f;
			}
			else
			{
				float num14 = (num6 - 0.71000004f) / 0.29f;
				float num15 = Math.Max(0f, (num14 - 0.22f) / 0.78f);
				float num16 = 2f * num5 * 0.29f * 0.78f / (num5 - num7);
				float num17 = Ease(num15) + num16 * num15 * num15 * (num15 - 1f);
				num = ball.X + num2 * (num7 + (num5 - num7) * num17) - 49f;
				num3 = 25f * (1f - Ease(num14));
				side = num2 * Ease(num14 / 0.43f);
				front = true;
			}
		}
		if ((ball != null && (num4 > 0f) != foreground) || num > (float)(bounds.Right + 110) || num + 110f < (float)bounds.Left)
		{
			return;
		}
		if (ball != null)
		{
			float num18 = SnowAt(world, surface, num + 19f);
			float num19 = SnowAt(world, surface, num + 80f);
			height = Math.Max(SnowAt(world, surface, num + 49f), (num18 + num19) * 0.5f);
		}
		GraphicsState gstate = g.Save();
		try
		{
			g.SetClip(new Rectangle(bounds.Left, bounds.Top - 170, bounds.Width, 170), CombineMode.Intersect);
			RoadTraffic.SubaruLane(g, num2, num3);
			RoadTraffic.MarkDrift(world, ball, num3 / 24f);
			float num20 = (float)(bounds.Top - 1) - height - num3;
			ExtraScenes.AttachSubaru(g, world, num + 49f, num2, ball != null);
			if (ball == null && !RoadTraffic.InRoadPass(world, num2, RoadLane.LaneChange(world, 7)))
			{
				world.ScriptedVehiclePose = false;
				return;
			}
			DrawExhaust(g, surface, world, num + 49f, num20, side, num2, animationTime, ball, radius, angle);
			g.TranslateTransform(num, num20);
			g.RotateTransform(pitch);
			TowRecovery.DriftPerspective(g, num4);
			g.SmoothingMode = SmoothingMode.AntiAlias;
			DrawRally(g, side, front, animationTime, snowHeight, ball != null);
		}
		finally
		{
			world.ScriptedVehiclePose = false;
			g.Restore(gstate);
		}
	}

	private static Ball SelectStablePivot(World world, Surface surface, float nominal, float direction, bool convoy)
	{
		if (!VehicleOptions.Use(world, 512))
		{
			return null;
		}
		IList balls = world.Balls;
		if (balls.Count < 2)
		{
			return null;
		}
		IList plows = world.Plows;
		float num = float.MaxValue;
		float num2 = float.MinValue;
		for (int i = 0; i < plows.Count; i++)
		{
			Rectangle bounds = ((Snowplow)plows[i]).Ground.Bounds;
			float val = (float)bounds.Left * direction;
			float val2 = (float)bounds.Right * direction;
			num = Math.Min(num, Math.Min(val, val2));
			num2 = Math.Max(num2, Math.Max(val, val2));
		}
		num -= (float)(convoy ? 135 : 110);
		num2 += (float)(convoy ? 2000 : 110);
		float num3 = nominal * direction;
		float num4 = float.MinValue;
		float num5 = num;
		for (int j = 0; j < balls.Count; j++)
		{
			Ball ball = null;
			float num6 = float.MaxValue;
			for (int k = 0; k < balls.Count; k++)
			{
				Ball parent = ((Ball)balls[k]).Parent;
				if (parent == null || parent.Parent != null)
				{
					continue;
				}
				float num7 = parent.X * direction;
				if (!(num7 <= num4) && !(num7 >= num6))
				{
					float num8 = (float)surface.Bounds.Top - SnowAt(world, surface, parent.X);
					if (!(Math.Abs(parent.Y + parent.R - num8) > 22f))
					{
						ball = parent;
						num6 = num7;
					}
				}
			}
			if (ball == null)
			{
				return null;
			}
			num4 = num6;
			float num9 = (convoy ? 700f : (595f + ball.R));
			float num10 = num6 - num9;
			float num11 = num6 + num9 + (float)(convoy ? 420 : 0);
			if (!(num10 < num5) && !(num11 > num2))
			{
				if (num3 < num10)
				{
					return null;
				}
				if (num3 <= num11)
				{
					return ball;
				}
				num5 = num11 + 105f;
			}
		}
		return null;
	}

	private static void DrawLadas(Graphics g, Surface surface, World world, float elapsed, float direction, float start, float end, bool foreground, int run)
	{
		if (!VehicleOptions.Use(world, 48))
		{
			return;
		}
		run = VehicleOptions.GroupRun(world, run);
		if (ExtraScenes.Reserved(world, GroupSprite(run, 0)))
			return;
		Rectangle bounds = surface.Bounds;
		float num = TerrainPosition(world, ((direction > 0f) ? start : end) + direction * (elapsed - 2f) * 174f);
		if (num < (float)(bounds.Left - 1200) || num > (float)(bounds.Right + 1200))
		{
			return;
		}
		GraphicsState gstate = g.Save();
		try
		{
			g.SetClip(new Rectangle(bounds.Left, bounds.Top - 140, bounds.Width, 140), CombineMode.Intersect);
			g.SmoothingMode = SmoothingMode.AntiAlias;
			using SolidBrush solidBrush = new SolidBrush(Color.White);
			for (int num2 = 3; num2 >= 0; num2--)
			{
				float num3 = num - direction * 140f * (float)num2;
				float span;
				Ball pivot = WinterMotion.Orbit(world, surface, num3, direction, group: true, out span);
				DriftPose(num3, direction, pivot, out var x, out var lift, out var facing, out var depth, out var sliding, span);
				bool orbiting = sliding > 0.02f;
				if ((!orbiting || (depth > 0f) == foreground) && !(x < (float)(bounds.Left - 120)) && !(x > (float)(bounds.Right + 120)))
				{
					float y = VehicleOptions.FloorAt(world, surface, x) - lift;
					if (sliding > 0.02f)
					{
						for (int i = 0; i < 23; i++)
						{
							float num4 = (float)((world.AnimationTime * 1.84 + (double)i * 0.109 + (double)num2 * 0.17) % 1.0);
							float num5 = num3 - direction * 174f * num4 * 0.44f;
							pivot = WinterMotion.Orbit(world, surface, num5, direction, group: true, out span);
							DriftPose(num5, direction, pivot, out var x2, out var lift2, out var facing2, out var _, out var _, span);
							float num6 = ((!(facing2 < 0f)) ? 1 : (-1));
							float num7 = ((i % 3 == 0) ? 25 : (-29));
							float x3 = x2 + num6 * num7 - num6 * num4 * (float)(5 + i % 7 * 4);
							float y2 = (float)(bounds.Top - 1) - SnowAt(world, surface, x2) - lift2 - (num4 - 0.45f * num4 * num4) * (float)(14 + i % 6 * 6);
							float num8 = 1.4f + (float)(i % 4) * 0.52f + num4 * 3f * sliding;
							solidBrush.Color = Color.FromArgb((int)(208f * sliding * (1f - num4 * 0.93f)), 235, 248, 255);
							g.FillEllipse(solidBrush, x3, y2, num8, num8 * 0.82f);
						}
					}
					GraphicsState gstate2 = g.Save();
					try
					{
						float dx = x;
						RoadTraffic.MarkDrift(world, pivot, sliding);
						g.TranslateTransform(dx, RoadTraffic.DriftLane(y, direction, sliding));
						g.RotateTransform((0f - depth) * 5f + (float)Math.Sin(world.AnimationTime * 4.0 + (double)num2) * 2f * sliding);
						g.ScaleTransform((!(facing < 0f)) ? 1 : (-1), 1f);
						float num9 = (float)((run % 3 == 2) ? 94 : 83) * (0.76f + 0.24f * Math.Abs(facing));
						world.ScriptedVehiclePose = orbiting;
						try
						{
							if (PaintVehicle(g, GroupSprite(run, num2), num9, 0f, 1f))
								g.FillEllipse(FaintShadow(), -num9 * 0.46f, -3f, num9 * 0.92f, 4f);
						}
						finally { world.ScriptedVehiclePose = false; }
					}
					finally
					{
						g.Restore(gstate2);
					}
				}
			}
		}
		finally
		{
			g.Restore(gstate);
		}
	}
}

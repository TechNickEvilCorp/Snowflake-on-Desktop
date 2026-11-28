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

internal static class RoadTraffic
{
	private const float LaneOffset = default(float);

	private static Ball Root(Ball ball)
	{
		while (ball.Parent != null)
		{
			ball = ball.Parent;
		}
		return ball;
	}

	private static bool IsSnowman(IList balls, Ball root)
	{
		for (int i = 0; i < balls.Count; i++)
		{
			if (((Ball)balls[i]).Parent == root)
			{
				return true;
			}
		}
		return false;
	}

	private static Surface GroundAt(World w, float x, float y)
	{
		IList plows = w.Plows;
		for (int i = 0; i < plows.Count; i++)
		{
			Surface ground = ((Snowplow)plows[i]).Ground;
			Rectangle bounds = ground.Bounds;
			if (x >= (float)bounds.Left && x < (float)bounds.Right && y <= (float)(bounds.Top + 45) && y >= (float)(bounds.Top - 2000))
			{
				return ground;
			}
		}
		return null;
	}

	private static void Crumble(World w, Ball root, Surface ground)
	{
		TowRecovery.Crumble(w, root, ground);
	}

	internal static bool SnowmanClick(World w, PointF point)
	{
		IList balls = w.Balls;
		for (int num = balls.Count - 1; num >= 0; num--)
		{
			Ball ball = (Ball)balls[num];
			float num2 = point.X - ball.X;
			float num3 = point.Y - ball.Y;
			if (!(num2 * num2 + num3 * num3 > (ball.R + 3f) * (ball.R + 3f)))
			{
				Ball ball2 = Root(ball);
				if (!IsSnowman(balls, ball2))
				{
					return false;
				}
				double animationTime = w.AnimationTime;
				w.SnowmanClicks = ((ball2 != w.LastSnowmanClick || !(animationTime - w.SnowmanClickTime < 0.45)) ? 1 : (w.SnowmanClicks + 1));
				w.LastSnowmanClick = ball2;
				w.SnowmanClickTime = animationTime;
				if (w.SnowmanClicks < 3)
				{
					return false;
				}
				Crumble(w, ball2, ball2.Support ?? GroundAt(w, ball2.X, ball2.Y));
				return true;
			}
		}
		return false;
	}

	internal static void WatchDrop(World w)
	{
		Ball held = w.Held;
		if (held != null && IsSnowman(w.Balls, held))
		{
			Surface surface = GroundAt(w, held.X, held.Y);
			if (surface != null && (float)surface.Bounds.Top - surface.HeightAt(held.X) - held.Y - held.R > 160f)
			{
				w.DroppedSnowman = held;
			}
		}
	}

	internal static void ShapeTracks(World w, float dt)
	{
		TowRecovery.MeltAll(w, dt);
		Ball droppedSnowman = w.DroppedSnowman;
		if (droppedSnowman != null && droppedSnowman != w.Held)
		{
			Surface surface = droppedSnowman.Support ?? GroundAt(w, droppedSnowman.X, droppedSnowman.Y);
			if (surface != null && (droppedSnowman.Support != null || droppedSnowman.Y + droppedSnowman.R >= (float)surface.Bounds.Top - surface.HeightAt(droppedSnowman.X) - 3f))
			{
				Crumble(w, droppedSnowman, surface);
			}
		}
		if (w.VehicleHits == null || w.VehicleCenters == null)
		{
			return;
		}
		for (int i = 0; i < w.VehicleHits.Length; i++)
		{
			RectangleF rectangleF = w.VehicleHits[i];
			if (rectangleF.IsEmpty)
			{
				continue;
			}
			float num = w.VehicleCenters[i];
			Surface surface2 = GroundAt(w, num, rectangleF.Bottom);
			if (surface2 != null && surface2.Accumulates && surface2.Snow != null && !(rectangleF.Bottom < (float)(surface2.Bounds.Top - 100)))
			{
				float[] snow = surface2.Snow;
				Rectangle bounds = surface2.Bounds;
				float num2 = ((float)snow.Length - 1f) / (float)bounds.Width;
				int num3 = Math.Max(1, (int)((num - rectangleF.Width * 0.3f - (float)bounds.Left) * num2));
				int num4 = Math.Min(snow.Length - 2, (int)((num + rectangleF.Width * 0.3f - (float)bounds.Left) * num2));
				for (int j = num3; j <= num4; j++)
				{
					float num5 = (snow[j - 1] + snow[j + 1]) * 0.5f;
					snow[j] += Math.Max((0f - dt) * 0.53f, Math.Min(dt * 0.53f, (num5 - snow[j]) * dt * 0.8f));
				}
			}
		}
	}

	internal static float SmoothHeight(Surface surface, float x)
	{
		return surface.HeightAt(x) * 0.42f + (surface.HeightAt(x - 10f) + surface.HeightAt(x + 10f)) * 0.19f + (surface.HeightAt(x - 19f) + surface.HeightAt(x + 19f)) * 0.1f;
	}

	internal static void WheelSpokes(Graphics g, int id, float width, float x, float? wheelPhase = null,
		float? frontWheelPhase = null)
	{
		WinterMotion.DriverInCabin(g, id, width, x);
		if (id == 9 || id == 10 || id == 11 || id == 14 || id == 15 || id == 16 || id == 17)
		{
			return;
		}
		using Matrix matrix = g.Transform;
		float[] elements = matrix.Elements;
		double num = wheelPhase ?? (Math.Abs(elements[0]) > 0.7f ? elements[4] + x : x) / 5.2f;
		for (int i = 0; i < 2; i++)
		{
			float num2 = x + width * (id == 7 ? (i == 0 ? -0.286f : 0.29f) : (i == 0 ? -0.31f : 0.3f));
			float num3 = -width * (id == 7 ? 0.079f : 0.064f);
			float num4 = width * 0.025f;
			for (int j = 0; j < 3; j++)
			{
				double num5 = (i == 1 && frontWheelPhase.HasValue ? frontWheelPhase.Value : num) + (double)j * Math.PI * 2.0 / 3.0;
				g.DrawLine(Pens.DimGray, num2, num3, num2 + num4 * (float)Math.Cos(num5), num3 + num4 * (float)Math.Sin(num5));
			}
		}
	}

	internal static int StreetModel(int pass)
	{
		int num = pass % 8;
		if (num >= 6)
		{
			return 29 + num - 6;
		}
		return 22 + num;
	}

	internal static bool BeginVehicleHold(World w, PointF point)
	{
		return WinterMotion.BeginBrake(w, point);
	}

	internal static bool PollVehicleHold(World w)
	{
		return WinterMotion.PollBrake(w);
	}

	private static float Ease(float p)
	{
		p = Math.Max(0f, Math.Min(1f, p));
		return p * p * (3f - 2f * p);
	}

	internal const float LaneSpacing = 5f;

	internal static float LaneTransition(float from, float to, float amount) =>
		LaneY(0f, from) + (LaneY(0f, to) - LaneY(0f, from)) * Ease(amount);

	internal static float PassingOffset(float x, float obstacle, float direction)
	{
		float distance = (x - obstacle) * direction;
		return Ease((distance + 185f) / 65f) * (1f - Ease((distance - 62f) / 61f));
	}

	internal static bool InRoadPass(World world, float direction, float passing = 0f)
	{
		return world.RoadPaintPass == 0 || world.RoadPaintPass == ((direction > 0f) != (passing >= 0.5f) ? 1 : -1);
	}

	internal static float LaneY(float y, float direction)
	{
		if (!(direction < 0f))
		{
			return y;
		}
		return y - LaneSpacing;
	}

	internal static float FromLaneY(float y, float direction)
	{
		if (!(direction < 0f))
		{
			return y;
		}
		return y + LaneSpacing;
	}

	internal static void ShiftLane(Graphics g, float direction)
	{
		if (direction < 0f)
		{
			g.TranslateTransform(0f, -LaneSpacing);
		}
	}

	internal static void ShiftPlow(Graphics g, Snowplow unused, float direction)
	{
		if (direction < 0f)
		{
			g.TranslateTransform(0f, -LaneSpacing);
		}
	}

	internal static float DriftLane(float y, float direction, float amount)
	{
		if (!(direction < 0f))
		{
			return y;
		}
		return y - LaneSpacing * (1f - Ease(amount));
	}

	internal static void SubaruLane(Graphics g, float direction, float lift)
	{
		if (direction < 0f)
		{
			g.TranslateTransform(0f, -LaneSpacing * (1f - Ease(lift / 24f)));
		}
	}

	internal static double CityClock(World w)
	{
		double vehicleTime = w.VehicleTime;
		if (vehicleTime < 55.0)
		{
			return -1.0;
		}
		IList plows = w.Plows;
		float num = float.MaxValue;
		float num2 = float.MinValue;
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
			return -1.0;
		}
		float num3 = num2 - num + 270f;
		double num4 = Math.Max(num3 / 154f + 28f, num3 / 148f + 32f);
		double num5 = num3 / 205f + 8f;
		double num6 = num3 / 174f + 13f;
		double num7 = RallyCar.GolfSlot(num3);
		double num8 = 2.0 * num4 + num5 + num6 + num7;
		double num9 = vehicleTime - 55.0;
		double num10 = num8 + 75.0;
		int num11 = (int)(num9 / num10);
		double num12 = num9 % num10;
		double num13 = 55.0 + (double)num11 * num8;
		for (int j = 0; j < 5; j++)
		{
			double num14 = ((j < 2) ? num4 : (j switch
			{
				3 => num6, 
				2 => num5, 
				_ => num7, 
			}));
			if (num12 < num14)
			{
				return num13 + num12;
			}
			num12 -= num14;
			if (num12 < 15.0)
			{
				return -1.0;
			}
			num12 -= 15.0;
			num13 += num14;
		}
		return -1.0;
	}

	internal static void MarkDrift(World world, Ball pivot, float amount)
	{
		if (pivot != null && !(amount < 0.43f))
		{
			world.DriftX = pivot.X;
			world.DriftUntil = world.AnimationTime + 0.19;
		}
	}

	internal static void SnowAtSnowmen(World w, float dt)
	{
		IList balls = w.Balls;
		if (balls.Count < 2)
		{
			return;
		}
		IList plows = w.Plows;
		for (int i = 0; i < balls.Count; i++)
		{
			Ball parent = ((Ball)balls[i]).Parent;
			if (parent == null || parent.Parent != null)
			{
				continue;
			}
			bool flag = true;
			for (int j = 0; j < i; j++)
			{
				if (((Ball)balls[j]).Parent == parent)
				{
					flag = false;
					break;
				}
			}
			if (!flag)
			{
				continue;
			}
			for (int k = 0; k < plows.Count; k++)
			{
				Surface ground = ((Snowplow)plows[k]).Ground;
				Rectangle bounds = ground.Bounds;
				if (!ground.Accumulates || bounds.Width <= 0 || parent.X < (float)bounds.Left || parent.X >= (float)bounds.Right || Math.Abs(parent.Y + parent.R - ((float)bounds.Top - ground.HeightAt(parent.X))) > 23f)
				{
					continue;
				}
				float[] snow = ground.Snow;
				if (snow != null && snow.Length >= 2)
				{
					float num = ((float)snow.Length - 1f) / (float)bounds.Width;
					float num2 = Math.Min(76f, 33f + parent.R);
					int num3 = Math.Max(0, (int)((parent.X - num2 - (float)bounds.Left) * num));
					int num4 = Math.Min(snow.Length - 1, (int)((parent.X + num2 - (float)bounds.Left) * num) + 1);
					bool flag2 = w.AnimationTime <= w.DriftUntil && Math.Abs(w.DriftX - parent.X) < 120f;
					for (int l = num3; l <= num4; l++)
					{
						float num5 = (float)bounds.Left + (float)l / num;
						float num6 = Math.Max(0f, 1f - Math.Abs(num5 - parent.X) / num2);
						float val = 1.4f * num6 * num6;
						float num7 = ((w.Intensity > 0) ? (dt * (0.044f + (float)w.Intensity * 0.00018f) * num6) : 0f);
						float num8 = (flag2 ? (dt * 0.82f * num6) : 0f);
						snow[l] = Math.Max(val, snow[l] + ((snow[l] < 24f) ? num7 : 0f) - num8);
					}
					break;
				}
			}
		}
	}

	internal static float TakeSnow(float[] snow, int i)
	{
		return RoadLane.CollectSnow(snow, i);
	}

	internal static void AutomaticRoverUnhook(Graphics g, float a, float ay, float b, float by, float sign, double stopped, bool rescue)
	{
		if (rescue && !(stopped < 16.0) && !(stopped >= 17.76))
		{
			Release(g, a, ay, b, by, sign, (float)(stopped - 16.0));
		}
	}

	private static void Release(Graphics g, float a, float ay, float b, float by, float sign, float elapsed)
	{
		float num = Ease(elapsed / 1.16f);
		float num2 = a + sign * 48f;
		float num3 = b - sign * 47f;
		if (elapsed < 1.28f)
		{
			using Pen pen = new Pen(Color.FromArgb((int)(235f * (1f - Ease((elapsed - 0.78f) / 0.5f))), 222, 167, 84), 1.9f);
			g.DrawBezier(pen, num2 + (num3 - num2) * 0.17f * num, ay - 7f + 4f * num, num2 + (num3 - num2) * 0.36f, ay - 1f, num3 - (num3 - num2) * 0.22f, by - 2f, num3, by - 8f + 7f * num);
		}
		float x = num3 + sign * (11f - 17f * Ease(elapsed / 0.48f) + 20f * Ease((elapsed - 1.02f) / 0.7f));
		RallyCar.DrawCrew(g, x, by, (elapsed < 1.05f) ? (0f - sign) : sign, 0, (float)Math.Sin(elapsed * 12f) * 2f);
	}

	internal static float RecoverySeconds(World world)
	{
		if (world.ManualCar == 1 && VehicleOptions.Use(world, 8))
		{
			return 19f;
		}
		if (world.ManualCar == 20 || (world.ManualCar >= 3 && world.ManualCar <= 6))
		{
			return 15f;
		}
		return 15f;
	}

	internal static bool SpecialRecovery(Graphics g, World w, Surface surface)
	{
		int manualCar = w.ManualCar;
		if (manualCar == 28)
		{
			AmbulanceRecovery(g, w, surface);
			return true;
		}
		bool flag = w.IncidentKind == 2 && (manualCar == 0 || manualCar == 1);
		bool flag2 = w.IncidentKind == 2 && manualCar == 2;
		bool flag3 = manualCar >= 0 && manualCar != 20 && manualCar != 21 && manualCar != 28 && manualCar != 12 && (manualCar < 3 || manualCar > 6) && (manualCar != 1 || !VehicleOptions.Use(w, 8));
		if (!flag && !flag2 && !flag3)
		{
			return false;
		}
		float t = (float)(w.AnimationTime - w.ManualSince);
		t = WinterMotion.SpecialistClock(w, t);
		float manualDirection = w.ManualDirection;
		float num = Math.Max(0f, t - 13f);
		float num2 = 105f * ((num < 1.1f) ? (num * num / 2.2f) : (num - 0.55f));
		float num3 = ((flag3 && !flag && !flag2) ? Ease((t - 8.3f) / 3.6f) : 0f);
		float num4 = ((flag || flag2) ? 126 : 137);
		float num5 = w.ManualX + manualDirection * (num4 + num2 - WinterMotion.EnterFromBehind(w, w.ManualX + manualDirection * num4, manualDirection) * (1f - Ease((t - 3.4f) / 3.6f)));
		float num6 = w.ManualX + manualDirection * (num2 + (num4 - 26f) * num3);
		Rectangle bounds = surface.Bounds;
		if ((num6 < (float)(bounds.Left - 170) || num6 > (float)(bounds.Right + 170)) && (num5 < (float)(bounds.Left - 170) || num5 > (float)(bounds.Right + 170)))
		{
			return true;
		}
		GraphicsState gstate = g.Save();
		try
		{
			g.SetClip(new Rectangle(bounds.Left, bounds.Top - 170, bounds.Width, 170), CombineMode.Intersect);
			ShiftLane(g, manualDirection);
			float num7 = VehicleOptions.FloorAt(w, surface, num6);
			float num8 = VehicleOptions.FloorAt(w, surface, num5);
			if (t >= 3.4f)
			{
				VehicleOptions.DrawUnit(g, flag ? 31 : (flag2 ? 1 : (-1)), num5, num8, manualDirection, 0f, 1f);
				if (flag || flag2)
				{
					WinterMotion.RegisterAssist(w, surface, 1 + (flag ? 1 : 0) * 30, num5, num8, manualDirection, num6);
				}
			}
			if (t >= 7f && t < 12.2f && !flag && !flag2)
			{
				using (Pen pen = new Pen(Color.SlateGray, 5f))
				{
					g.DrawLine(pen, num5 - manualDirection * 52f, num8 - 18f, num5 - manualDirection * 102f, num8 - 1f);
				}
				g.DrawLine(Pens.DarkGoldenrod, num6 + manualDirection * 38f, num7 - 6f - 18f * num3, num5 - manualDirection * 8f, num8 - 19f);
			}
			if (flag && t >= 8.4f)
			{
				g.DrawLine(Pens.DarkGoldenrod, num6 + manualDirection * 45f, num7 - 7f, num5 - manualDirection * 51f, num8 - 8f);
			}
			if (t >= 7.3f && t < 12.7f && (flag2 || flag))
			{
				float num9 = Ease((t - 7.3f) / 1.15f) * (1f - Ease((t - 11.5f) / 1.2f));
				float num10 = num5 - manualDirection * (22f + 51f * num9);
				float num11 = VehicleOptions.FloorAt(w, surface, num10);
				WinterMotion.RoverCrew(g, num10, num11, 0f - manualDirection, 0, (float)Math.Sin(t * 10f) * (1f - num9), w);
				if (flag2 && num9 > 0.9f)
				{
					g.FillRectangle(Brushes.RoyalBlue, num10 - 5f, num11 - 19f, 10f, 7f);
					g.DrawLine(Pens.LightCyan, num10 - 3f, num11 - 15f, num10 + 3f, num11 - 17f);
				}
			}
			float angle = manualDirection * -11f * (float)Math.Sin((double)num3 * Math.PI);
			VehicleOptions.DrawUnit(g, manualCar, num6, num7 + (num8 - num7) * num3 - 18f * num3,
				manualDirection, angle, hazards: flag && t >= 13f,
				repeatable: t < 3.4f || (flag2 && t >= 13f));
		}
		finally
		{
			g.Restore(gstate);
		}
		return true;
	}

	private static void AmbulanceRecovery(Graphics g, World w, Surface surface)
	{
		float num = (float)(w.AnimationTime - w.ManualSince);
		float manualDirection = w.ManualDirection;
		float num2 = 26f * Ease((num - 5f) / 3f);
		float num3 = Math.Max(0f, num - 12f);
		float num4 = w.ManualX + manualDirection * (num2 + 230f * ((num3 < 1f) ? (num3 * num3 * 0.5f) : (num3 - 0.5f)));
		Rectangle bounds = surface.Bounds;
		if (num4 < (float)(bounds.Left - 210) || num4 > (float)(bounds.Right + 210))
		{
			return;
		}
		GraphicsState gstate = g.Save();
		try
		{
			g.SetClip(new Rectangle(bounds.Left, bounds.Top - 155, bounds.Width, 155), CombineMode.Intersect);
			ShiftLane(g, manualDirection);
			float num5 = VehicleOptions.FloorAt(w, surface, num4);
			VehicleOptions.DrawUnit(g, 28, num4, num5, manualDirection, 0f, 1f,
				repeatable: num < 1.3f || num >= 12f);
			if (num < 1.3f || num >= 11.9f)
			{
				return;
			}
			float num6 = Ease((num - 1.3f) / 2.5f) * (1f - Ease((num - 10.1f) / 1.8f));
			float num7 = num4 - manualDirection * (51f + 38f * num6);
			float step = (float)Math.Sin(num * 13f) * (float)((num >= 5f && num < 8f) ? 2 : 0);
			RallyCar.DrawCrew(g, num7 - manualDirection * 13f, num5, manualDirection, 0, step);
			RallyCar.DrawCrew(g, num7 + manualDirection * 16f, num5 - 2f, manualDirection, 2, step);
			float num8 = num5 - 9f;
			if (num < 4.7f || num >= 9.1f)
			{
				g.DrawLine(Pens.DarkSlateGray, num7 - 15f, num8, num7 + 15f, num8);
				g.FillEllipse(Brushes.DarkSlateBlue, num7 - 11f, num8 - 6f, 22f, 6f);
				g.FillEllipse(Brushes.PeachPuff, num7 + manualDirection * 10f - 3f, num8 - 7f, 6f, 6f);
				return;
			}
			if (num < 8.1f)
			{
				RallyCar.DrawCrew(g, num7, num5 - 4f, manualDirection, 1, step);
				return;
			}
			float num9 = Ease((num - 8.1f) / 0.7f);
			g.DrawLine(Pens.DarkSlateBlue, num7, num5 - 2f, num7 - manualDirection * 12f * num9, num5 - 13f + 9f * num9);
			g.FillEllipse(Brushes.PeachPuff, num7 - manualDirection * 13f * num9 - 3f, num5 - 19f + 12f * num9, 6f, 6f);
			if (num9 < 0.4f)
			{
				g.DrawLine(Pens.Gold, num7 - 4f, num5 - 26f, num7 + 4f, num5 - 21f);
				g.DrawLine(Pens.Gold, num7 + 4f, num5 - 26f, num7 - 4f, num5 - 21f);
			}
		}
		finally
		{
			g.Restore(gstate);
		}
	}

	internal static void ManualRover(Graphics g, World w, Surface surface)
	{
		Rectangle bounds = surface.Bounds;
		float t = (float)(w.AnimationTime - w.ManualSince);
		t = WinterMotion.ApproachClock(w, t);
		float manualDirection = w.ManualDirection;
		float num = Math.Max(0f, t - 17.9f);
		float num2 = 113f * ((num < 1.1f) ? (num * num / 2.2f) : (num - 0.55f));
		float num3 = 72f * Ease((t - 10f) / 3.8000002f);
		float num4 = w.ManualX + manualDirection * (num3 + num2 + (float)Math.Sin(t * 15f) * 3f * (1f - Ease(t / 2f)));
		float x = w.ManualX + manualDirection * (num3 + num2 + 126f);
		float facing = manualDirection;
		float turn = 0f;
		float laneOffset = 0f;
		if (t < 6.9f)
		{
			float num5 = Ease((t - 3.35f) / 3.5500002f);
			if (w.ManualAssistFound)
			{
				bool flag = (w.ManualAssistX - w.ManualX) * manualDirection < 0f;
				float num6 = w.ManualAssistX + w.ManualAssistDirection * (float)(flag ? 22 : 76) * Ease(t / (flag ? 0.66f : 1.6f));
				float num7 = x;
				x = num6 + (num7 - num6) * num5;
				facing = ((num5 < 0.1f) ? w.ManualAssistDirection : ((num5 < 0.74f) ? ((float)((num7 >= num6) ? 1 : (-1))) : manualDirection));
				turn = (float)Math.Sin(Math.PI * (double)num5);
				laneOffset = LaneTransition(w.ManualAssistDirection, manualDirection, num5) - LaneY(0f, manualDirection);
			}
			else
			{
				WinterMotion.EnterTouareg(w, num5, manualDirection, ref x, ref facing, ref turn, ref laneOffset);
			}
		}
		if ((num4 < (float)(bounds.Left - 150) || num4 > (float)(bounds.Right + 150)) && (x < (float)(bounds.Left - 150) || x > (float)(bounds.Right + 150)))
		{
			return;
		}
		GraphicsState gstate = g.Save();
		try
		{
			g.SetClip(new Rectangle(bounds.Left, bounds.Top - 150, bounds.Width, 150), CombineMode.Intersect);
			ShiftLane(g, manualDirection);
			float num8 = VehicleOptions.FloorAt(w, surface, num4);
			float num9 = RoadLane.AxleFloor(w, surface, x, VehicleOptions.CarWidth(0), out float helperPitch) + laneOffset;
			if (t >= 8.75f && t < 13.8f)
			{
				float num10 = num4 + manualDirection * 48f;
				float num11 = x - manualDirection * 50f;
				using Pen pen = new Pen(Color.FromArgb(224, 222, 167, 84), 2f);
				g.DrawBezier(pen, num10, num8 - 8f, num10 + (num11 - num10) * 0.3f, num8 - 5f, num11 - (num11 - num10) * 0.3f, num9 - 5f, num11, num9 - 8f);
			}
			if (w.ManualAssistFound || t >= 3.35f)
			{
				VehicleOptions.DrawUnit(g, 0, x, num9, facing, helperPitch, 1f - 0.35f * turn);
				WinterMotion.RegisterAssist(w, surface, 0, x, FromLaneY(LaneY(num9, manualDirection), facing), facing, num4);
			}
			VehicleOptions.DrawUnit(g, 1, num4, num8, manualDirection, 0f, 1f,
				repeatable: (!w.ManualAssistFound && t < 3.35f) || t >= 17.9f);
			WinterMotion.TowSpray(g, w, num4, num8, x, num9, manualDirection, t);
			if (t >= 13.8f && t < 15.56f)
			{
				Release(g, num4, num8, x, num9, manualDirection, t - 13.8f);
			}
			if (t >= 7f && t < 17.82f)
			{
				float num12 = Ease((t - 6.9f - 0.1f) / 1.7f) * (1f - Ease((t - 13.8f - 1.65f) / 2.28f));
				float x2 = x - manualDirection * (12f + 45f * num12);
				float x3 = x + manualDirection * (10f + 31f * num12);
				float step = (float)Math.Sin(t * 12f) * ((num12 > 0.02f && num12 < 0.97f) ? 2.4f : 0f);
				RallyCar.DrawCrew(g, x2, VehicleOptions.FloorAt(w, surface, x2) - 2f, 0f - manualDirection, 1, step);
				RallyCar.DrawCrew(g, x3, VehicleOptions.FloorAt(w, surface, x3) - 13f, 0f - manualDirection, 2, step);
			}
			if (t >= 7f && t < 9.85f)
			{
				float num13 = Ease((t - 7f) / 0.8f) * (1f - Ease((t - 8.75f) / 1.08f));
				float x4 = x + manualDirection * (13f - 75f * num13);
				RallyCar.DrawCrew(g, x4, VehicleOptions.FloorAt(w, surface, x4), (num13 < 0.5f) ? manualDirection : (0f - manualDirection), 0, 1.7f);
			}
		}
		finally
		{
			g.Restore(gstate);
		}
	}

	internal static void DrawGolfTraffic(Graphics g, Surface surface, World world, float direction, float cruise, int run, float start, float end)
	{
		if (!VehicleOptions.ShowGolf(world))
		{
			return;
		}
		run = VehicleOptions.GolfRun(world, run);
		float num = ((direction > 0f) ? start : end);
		if (run % 3 != 2)
		{
			RallyCar.DrawCruise(g, surface, world, num + direction * cruise, direction, 12, 86f);
			float num2 = ((direction > 0f) ? end : start);
			RallyCar.DrawCruise(g, surface, world, num2 - direction * ((cruise - 245f) * 0.94f), 0f - direction, 13, 98f);
			return;
		}
		if (ExtraScenes.Reserved(world, 12) || ExtraScenes.Reserved(world, 13))
			return;
		float num3 = end - start;
		float num4 = num3 * 0.43f;
		float num5 = cruise / 137f;
		float num6 = (num4 - 60f) / 137f;
		float num7 = 0.8759124f;
		float num8 = num5 - num6 - num7;
		float num9 = num4 + 126f;
		bool flag = run % 6 == 2;
		float num10 = (flag ? 8.3f : (5.8f + num9 / 155f + 0.2f));
		float num11 = num10 + 3.6f;
		float num12 = Math.Max(0f, num8 - num11);
		float num13 = 111f * ((num12 < 1.4f) ? (num12 * num12 / 2.8f) : (num12 - 0.7f));
		float num14;
		if (num5 < num6)
		{
			num14 = num5 * 137f;
		}
		else if (num8 < 0f)
		{
			float num15 = (num5 - num6) / num7;
			num14 = num4 - 60f + 60f * (2f * num15 - num15 * num15);
		}
		else
		{
			num14 = num4 + num13;
		}
		float num16 = num + direction * num14;
		float num17 = RallyCar.TerrainPosition(world, num16);
		bool flag2 = flag || num8 >= 5.8f;
		float num18 = num9;
		float num19 = direction;
		float num20 = 0f;
		if (flag && num8 < 5.8f)
		{
			num18 = num4 + 225f + (5.8f - num8) * 132f;
			num19 = 0f - direction;
		}
		else if (flag && num8 < 7.65f)
		{
			float num21 = (num8 - 5.8f) / 1.85f;
			num20 = (float)Math.Sin(Math.PI * (double)num21);
			num18 = num4 + 225f - 73f * num20 - 99f * Ease(num21);
			num19 = ((num21 < 0.5f) ? (0f - direction) : direction);
		}
		else if (!flag && num8 < num10)
		{
			float num22 = (num8 - 5.8f) * 155f;
			float num23 = num9 - 44f;
			if (num22 < num23)
			{
				num18 = num22;
			}
			else
			{
				float num24 = Math.Min(1f, (num22 - num23) / 88f);
				num18 = num23 + 44f * (2f * num24 - num24 * num24);
			}
		}
		else if (num8 >= num10)
		{
			num18 += num13;
		}
		float num25 = num + direction * num18;
		float num26 = ((num8 >= num10) ? (num25 + (num17 - num16)) : RallyCar.TerrainPosition(world, num25));
		bool coupled = flag2 && num8 >= num10 + 1.4f;
		bool golfLayer = InRoadPass(world, direction);
		float passing = !flag && num8 < num10 ? PassingOffset(num26, num17, direction) : 0f;
		bool volvoLayer = flag2 && InRoadPass(world, num19, passing);
		if (!golfLayer && !volvoLayer)
			return;
		if (coupled)
			world.GolfTrafficTow = new TrafficTowPair(12, 13, num17, num26, direction, 2);
		if (world.BrakeEnabled && world.BrakeTrafficTow is TrafficTowPair brake && brake.Cargo == 12)
			return;
		Rectangle bounds = surface.Bounds;
		if ((num17 < (float)(bounds.Left - 150) || num17 > (float)(bounds.Right + 150)) && (!flag2 || num26 < (float)(bounds.Left - 150) || num26 > (float)(bounds.Right + 150)))
		{
			return;
		}
		float num28 = LaneY(RoadLane.AxleFloor(world, surface, num17, 86f, out float golfPitch), direction);
		float volvoFloor = RoadLane.AxleFloor(world, surface, num26, 98f, out float volvoPitch);
		float num29 = volvoFloor + LaneTransition(num19, -num19, passing);
		if (num20 > 0f)
		{
			float num30 = Ease((num8 - 5.8f) / 1.85f);
			num29 = volvoFloor + LaneTransition(-direction, direction, num30);
		}
		bool flag3 = num8 >= 0f && num8 < num11;
		GraphicsState gstate = g.Save();
		try
		{
			g.SetClip(new Rectangle(bounds.Left, bounds.Top - 120, bounds.Width, 120), CombineMode.Intersect);
			g.SmoothingMode = SmoothingMode.AntiAlias;
			if (coupled && golfLayer)
			{
				float num33 = num17 + direction * 42f;
				float num34 = num26 - direction * 47f;
				using Pen pen = new Pen(Color.FromArgb(214, 220, 163, 68), 1.9f);
				g.DrawBezier(pen, num33, num28 - 7f, num33 + (num34 - num33) * 0.32f, num28 - 2f, num34 - (num34 - num33) * 0.32f, num29 - 2f, num34, num29 - 7f);
			}
			if (volvoLayer)
			{
				GraphicsState gstate2 = g.Save();
				try
				{
					g.TranslateTransform(num26, num29);
				g.RotateTransform(volvoPitch);
					g.ScaleTransform(num19 * (1f - 0.34f * num20), 1f);
					g.FillEllipse(RallyCar.FaintShadow(), -47, -3, 94, 4);
					world.ScriptedVehiclePose = true;
					RallyCar.PaintVehicle(g, 13, 98f, 0f, 1f);
					world.ScriptedVehiclePose = false;
				}
				finally
				{
					g.Restore(gstate2);
				}
			}
			if (!golfLayer)
				return;
			GraphicsState gstate3 = g.Save();
			try
			{
				g.TranslateTransform(num17, num28);
			g.RotateTransform(golfPitch);
				g.ScaleTransform(direction, 1f);
				g.FillEllipse(RallyCar.FaintShadow(), -41, -3, 82, 4);
				world.ScriptedVehiclePose = true;
				bool golfDrawn = RallyCar.PaintVehicle(g, 12, 86f, 0f, 1f);
				world.ScriptedVehiclePose = false;
				if (golfDrawn)
					WinterMotion.TowedHazards(g, world, 0f, 0f, 1f, num8, num11, 12);
				if (golfDrawn && flag3 && num8 > 1f && num8 < num11 - 0.9f)
				{
					using SolidBrush brush = new SolidBrush(Color.FromArgb(86, 22, 38));
					float num35 = Ease((num8 - 1f) / 0.45f) * (1f - Ease((num8 - num11 + 1.6f) / 0.65f));
					g.FillPolygon(brush, new PointF[4]
					{
						new PointF(20f, -23f),
						new PointF(40f, -21f - 13f * num35),
						new PointF(41f, -19f - 13f * num35),
						new PointF(20f, -21f)
					});
				}
				if (golfDrawn && flag3)
				{
					float num36 = (1f - Ease((num8 - 5f) / 6f)) * Ease(num8 / 0.7f);
					using (SolidBrush solidBrush = new SolidBrush(Color.Gray))
					{
						for (int i = 0; i < 9; i++)
						{
							float num37 = (float)((world.AnimationTime * 0.91 + (double)i * 0.123) % 1.0);
							float num38 = 2f + 9f * num37;
							solidBrush.Color = Color.FromArgb((int)(82f * num36 * (1f - num37)), 174, 186, 200);
							g.FillEllipse(solidBrush, 27f + 13f * num37 + (float)Math.Sin((double)i + world.AnimationTime) * num37 * 3f, -22f - 24f * num37, num38, num38 * 0.72f);
						}
					}
					if ((int)(num8 * 3f) % 2 == 0)
					{
						using SolidBrush brush2 = new SolidBrush(Color.FromArgb(195, 255, 166, 57));
						g.FillEllipse(brush2, 37, -19, 5, 3);
						g.FillEllipse(brush2, -42, -19, 5, 3);
					}
				}
			}
			finally
			{
				g.Restore(gstate3);
			}
			if (num8 >= 0.6f && num8 < num11 - 0.35f)
			{
				bool calling = num8 >= 3.1f && num8 < 5.8f;
				float num39 = Ease((num8 - 0.6f) / 1.75f) * (1f - Ease((num8 - num11 + 2.5f) / 2.1f));
				float x = num17 + direction * (9f + 40f * num39);
				float y = LaneY(VehicleOptions.FloorAt(world, surface, x), direction);
				float step = (float)Math.Sin(world.AnimationTime * 13.0) * ((num39 > 0.02f && num39 < 0.98f) ? 2.2f : 0f);
				RallyCar.DrawGolfDriver(g, x, y, direction, calling, step);
			}
		}
		finally
		{
			g.Restore(gstate);
		}
	}
}

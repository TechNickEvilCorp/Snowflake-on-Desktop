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

internal static class TowRecovery
{
	private static Icon regularIcon;

	private static Icon pauseIcon;

	internal static void PauseIcon(NotifyIcon tray, bool paused)
	{
		if (regularIcon == null)
		{
			regularIcon = tray.Icon;
		}
		if (paused && pauseIcon == null)
		{
			using Stream stream = typeof(TowRecovery).Assembly.GetManifestResourceStream("QuietSnow.TrayPaused.ico");
			if (stream != null)
			{
				pauseIcon = new Icon(stream);
			}
		}
		tray.Icon = (paused ? (pauseIcon ?? regularIcon) : regularIcon);
	}

	private static float Smooth(float x)
	{
		x = Math.Max(0f, Math.Min(1f, x));
		return x * x * (3f - 2f * x);
	}

	internal static void DriftPerspective(Graphics g, float depth)
	{
		float num = 1f + 0.15f * Math.Max(0f, depth) - 0.07f * Math.Max(0f, 0f - depth);
		g.ScaleTransform(num, num);
	}

	private static float Glide(float t, float speed)
	{
		if (t <= 0f)
		{
			return 0f;
		}
		return speed * ((t < 1.35f) ? (t * t / 2.7f) : (t - 0.675f));
	}

	internal static void Reset(World w, int id)
	{
		WinterMotion.ResetExtra(w);
		w.RecoveryStage = 0;
		w.RecoveryHeld = false;
		w.RecoveryGestureTurns = 0;
		if (id == 20)
		{
			w.BeetleIncidents = (w.BeetleIncidents & -2) + ((w.IncidentKind == 2) ? 1 : 0);
		}
	}

	internal static void ClearTarget(World w)
	{
		WinterMotion.ClearAssist(w);
		w.RecoveryTarget = RectangleF.Empty;
	}

	private static bool OnTruck(World w, PointF p)
	{
		if (w.ManualCar >= 0 && w.VehicleInteractive && VehicleOptions.Use(w, 8192) && w.RecoveryTarget.Contains(p) && !VehicleOptions.Blocked(w.WindowCovers, p))
		{
			return !VehicleOptions.Blocked(w.FullScreenCovers, p);
		}
		return false;
	}

	internal static bool HoverTruck(World w, PointF p)
	{
		return OnTruck(w, p);
	}

	internal static bool HoldTruck(World w, PointF p)
	{
		if (WinterMotion.DoubleTruck(w, p))
		{
			return true;
		}
		if (!OnTruck(w, p))
		{
			return false;
		}
		w.RecoveryDown = w.AnimationTime;
		w.RecoveryHeld = true;
		return true;
	}

	internal static void Interrupt(World w, bool broken)
	{
		RoadLane.SetAssistDamage(w, broken);
		if (!WinterMotion.StopAssist(w) && w.RecoveryStage < 2)
		{
			w.RecoveryStoppedX = w.RecoveryTargetX;
			if (w.RecoveryStage == 0 && w.ManualCar != 21 && w.ManualCar != 32)
			{
				w.RecoveryStage = 1;
				w.RecoveryCargoWasLoaded = w.RecoveryTargetLoaded;
			}
			else
			{
				w.RecoveryStage = (broken ? 3 : 2);
				w.RecoverySmallStoppedX = w.RecoverySmallX;
			}
			w.RecoveryStageTime = w.AnimationTime;
			w.RecoveryHeld = false;
			w.RecoveryGestureTurns = 0;
			w.RecoveryGestureDir = 0f;
		}
	}

	internal static void Update(World w)
	{
		if (w.ManualCar < 0 || w.RecoveryStage >= 2)
		{
			return;
		}
		double animationTime = w.AnimationTime;
		if (w.RecoveryHeld)
		{
			if (RoadLane.IsPressed(w))
			{
				if (animationTime - w.RecoveryDown >= 0.47)
				{
					Interrupt(w, broken: false);
				}
				return;
			}
			w.RecoveryHeld = false;
		}
		if (!w.PointerPresent || !OnTruck(w, w.Pointer))
		{
			if (animationTime - w.RecoveryLastMove > 0.28)
			{
				w.RecoveryGestureDir = 0f;
			}
			return;
		}
		float x = w.Pointer.X;
		if (animationTime - w.RecoveryLastMove > 0.28 || w.RecoveryGestureTarget != w.RecoveryStage)
		{
			w.RecoveryGestureTarget = w.RecoveryStage;
			w.RecoveryGestureX = x;
			w.RecoveryGestureDir = 0f;
			w.RecoveryGestureTurns = 0;
			w.RecoveryLastMove = animationTime;
			return;
		}
		float value = x - w.RecoveryGestureX;
		if (!(Math.Abs(value) < 5f))
		{
			float num = Math.Sign(value);
			if (w.RecoveryGestureDir != 0f && w.RecoveryGestureDir != num)
			{
				w.RecoveryGestureTurns++;
			}
			w.RecoveryGestureX = x;
			w.RecoveryGestureDir = num;
			w.RecoveryLastMove = animationTime;
			if (w.RecoveryGestureTurns >= 2)
			{
				Interrupt(w, broken: true);
			}
		}
	}

	internal static float Allowance(World w)
	{
		if (KeepsCargoOnRoad(w))
		{
			float sign = w.ManualDirection;
			var route = RecoveryChain(w, sign);
			return Math.Max(24f, (float)(w.RecoveryStageTime - w.ManualSince) + route.Departure);
		}
		if (w.RecoveryStage > 0)
		{
			return Math.Max(24f, (float)(w.RecoveryStageTime - w.ManualSince) + (float)((w.RecoveryStage == 3) ? 17 : 12));
		}
		return Math.Max(16f, RoadTraffic.RecoverySeconds(w)) + WinterMotion.SceneAllowance(w) + RoadLane.TowDelay(w);
	}

	internal static bool Draw(Graphics g, World w, Surface s)
	{
		if (WinterMotion.DoubleRecovery(g, w, s))
		{
			return true;
		}
		if (WinterMotion.RepairVolvo(g, w, s))
		{
			return true;
		}
		int manualCar = w.ManualCar;
		if (manualCar < 0)
		{
			return false;
		}
		switch (manualCar)
		{
		default:
			if ((manualCar != 12 || !VehicleOptions.Use(w, 256)) && (manualCar != 1 || (w.IncidentKind != 2 && !VehicleOptions.Use(w, 8))) && (manualCar != 0 || w.IncidentKind != 2) && (manualCar != 2 || w.IncidentKind != 2))
			{
				break;
			}
			goto case 3;
		case 3:
		case 4:
		case 5:
		case 6:
		case 20:
		case 28:
			return RoadTraffic.SpecialRecovery(g, w, s);
		}
		Rectangle bounds = s.Bounds;
		GraphicsState gstate = g.Save();
		try
		{
			g.SetClip(new Rectangle(bounds.Left, bounds.Top - 175, bounds.Width, 175), CombineMode.Intersect);
			float num = ((!(w.ManualDirection < 0f)) ? 1 : (-1));
			RoadTraffic.ShiftLane(g, num);
				if (manualCar == 32)
				{
					DrawPlowRecovery(g, w, s, num);
				}
				else if (w.RecoveryStage != 0 || manualCar == 21)
			{
				DrawHeavy(g, w, s, num);
			}
			else
			{
				DrawFlatbed(g, w, s, num);
			}
		}
		finally
		{
			g.Restore(gstate);
		}
		return true;
	}

	private static void DrawPlowRecovery(Graphics g, World w, Surface surface, float sign)
	{
		bool interrupted = w.RecoveryStage >= 2;
		float t = (float)(w.AnimationTime - (interrupted ? w.RecoveryStageTime : w.ManualSince));
		float start = interrupted ? w.RecoveryCargoX : w.ManualX;
		const float spacing = 165f;
		float hitch = start + sign * spacing;
		float distance = WinterMotion.EnterFromBehind(w, hitch, sign);
		float arrival = Math.Max(6f, distance / 145f);
		float pullAt = arrival + 4.5f;
		float truck;
		if (interrupted)
		{
			float resume = w.RecoveryStage == 3 ? 12.2f : 10.8f;
			float approach = Math.Max(2f, Math.Abs(hitch - w.RecoveryStoppedX) / 145f);
			pullAt = resume + approach + 0.5f;
			truck = w.RecoveryStoppedX + (hitch - w.RecoveryStoppedX) * Smooth((t - resume) / approach);
			if (t >= 1.2f && t < resume && Visible(surface, w.RecoveryStoppedX))
			{
				float fireX = WinterMotion.CampX(w, w.RecoveryStoppedX, sign);
				WinterMotion.HeavyCamp(g, fireX, VehicleOptions.FloorAt(w, surface, fireX),
					sign, t, w.RecoveryStage);
			}
		}
		else
		{
			truck = hitch - sign * distance * (1 - Smooth((t - 2.6f) / arrival));
		}

		float movement = sign * Glide(t - pullAt, 57f);
		truck += movement;
		float plow = start + movement;
		float y = VehicleOptions.FloorAt(w, surface, plow);
		float truckY = VehicleOptions.FloorAt(w, surface, truck);

		if ((interrupted || t >= 2.6f) && Visible(surface, truck))
		{
			HeavyTruck(g, truck, truckY, sign);
			if (!interrupted && truck >= surface.Bounds.Left && truck < surface.Bounds.Right)
			{
				Target(w, surface, truck, truckY, sign, 190, loaded: false);
				w.RecoveryCargoX = plow;
			}
		}
		if (t >= pullAt - 0.4f && Visible(surface, truck))
			g.DrawLine(Pens.DarkGoldenrod, plow + sign * 66, y - 8, truck - sign * 94, truckY - 10);
		if (Visible(surface, plow))
		{
			VehicleOptions.DrawUnit(g, 32, plow, y, sign, 0,
				hazards: t >= pullAt && (w.IncidentKind == 2 || t > pullAt + 1.35f));
		}
	}

	private static bool Visible(Surface s, float x)
	{
		if (x > (float)(s.Bounds.Left - 225))
		{
			return x < (float)(s.Bounds.Right + 225);
		}
		return false;
	}

	private static void Target(World w, Surface s, float x, float y, float sign, int width, bool loaded)
	{
		if (!(x < (float)s.Bounds.Left) && !(x >= (float)s.Bounds.Right))
		{
			w.RecoveryTargetX = x;
			w.RecoveryTargetLoaded = loaded;
			w.RecoveryTarget = new RectangleF(x - (float)width * 0.5f, y - (float)((sign < 0f) ? 7 : 0) - 43f, width, 47f);
		}
	}

	private static void DrawFlatbed(Graphics g, World w, Surface s, float sign)
	{
		if (RoadLane.TowStuck(g, w, s, sign))
		{
			return;
		}
		float t = (float)(w.AnimationTime - w.ManualSince);
		t = WinterMotion.FlatbedClock(w, t);
		float manualX = w.ManualX;
		float num = Smooth((t - 7.1f) / 4.2f);
		float num2 = manualX + sign * (132f - WinterMotion.EnterFromBehind(w, manualX + sign * 132f, sign) * (1f - Smooth((t - 1.8f) / 4.9f)) + Glide(t - 12.2f, 68f));
		float num3 = manualX + (num2 - sign * 28f - manualX) * num;
		float num4 = VehicleOptions.FloorAt(w, s, num2);
		float num5 = VehicleOptions.FloorAt(w, s, num3);
		float num6 = 22f * Smooth((num - 0.17f) / 0.83f);
		float num7 = ((num >= 1f) ? (num4 - 22f) : (num5 + (num4 - num5) * num - num6));
		if (t < 1.8f || !Visible(s, num2))
		{
			if (Visible(s, num3))
			{
				VehicleOptions.DrawUnit(g, w.ManualCar, num3, num7, sign, 0f, 1f, repeatable: t < 1.8f);
			}
			return;
		}
		Target(w, s, num2, num4, sign, 126, num >= 0.999f);
		w.RecoveryCargoX = num3;
		w.RecoveryCargoLift = num4 - num7;
		VehicleOptions.DrawUnit(g, -1, num2, num4, sign, 0f, brakeLights: t >= 6.55f && t < 12.2f);
		if (t >= 6.7f && t < 11.65f)
		{
			float num8 = Smooth((t - 6.7f) / 0.55f) * (1f - Smooth((t - 11.3f) / 0.35f));
			using (Pen pen = new Pen(Color.SlateGray, 4f))
			{
				g.DrawLine(pen, num2 - sign * 55f, num4 - 22f, num2 - sign * (55f + 37f * num8), num4 - 22f + 22f * num8);
			}
			if (t >= 7.1f && num < 0.999f)
			{
				g.DrawLine(Pens.DarkGoldenrod, num3 + sign * 40f, num7 - 8f, num2 - sign * 2f, num4 - 22f);
			}
		}
		float angle = (0f - sign) * 12f * (float)Math.Sin(Math.PI * (double)num);
		VehicleOptions.DrawUnit(g, w.ManualCar, num3, num7, sign, angle, hazards: t >= 12.2f);
	}

	internal static void Smoke(Graphics g, float x, float y, float t)
	{
		for (int i = 0; i < 4; i++)
		{
			float num = (t * 0.68f + (float)i * 0.25f) % 1f;
			using SolidBrush brush = new SolidBrush(Color.FromArgb((int)(132f * (1f - num)), 126, 133, 142));
			g.FillEllipse(brush, x - 3f - num * 13f, y - num * 19f, 4f + num * 9f, 3f + num * 6f);
		}
	}

	private static void HeavyTruck(Graphics g, float x, float y, float sign)
	{
		GraphicsState gstate = g.Save();
		try
		{
			g.TranslateTransform(x, y);
			g.ScaleTransform(sign, 1f);
			g.FillRectangle(Brushes.DarkSlateGray, -95, -16, 189, 12);
			g.FillRectangle(Brushes.SlateGray, -92, -23, 147, 8);
			g.FillRectangle(Brushes.DarkOrange, 32, -36, 59, 20);
			g.FillRectangle(Brushes.Chocolate, 51, -56, 37, 23);
			g.FillRectangle(Brushes.LightSlateGray, 65, -52, 19, 13);
			g.FillRectangle(Brushes.Gold, 44, -59, 9, 4);
			g.FillRectangle(Brushes.LightGoldenrodYellow, 85, -27, 7, 4);
			g.DrawLine(Pens.Goldenrod, 43, -35, 10, -22);
			for (int i = 0; i < 4; i++)
			{
				int num = ((i == 3) ? 72 : (-74 + i * 20));
				g.FillEllipse(Brushes.Black, num - 7, -15, 15, 15);
				g.FillEllipse(Brushes.Silver, num - 3, -11, 7, 7);
				g.DrawLine(Pens.DimGray, num, -8f, (float)num + 3f * (float)Math.Sin(x / 7f), -8f + 3f * (float)Math.Cos(x / 7f));
			}
		}
		finally
		{
			g.Restore(gstate);
		}
	}

	private static void DrawHeavy(Graphics g, World w, Surface s, float sign)
	{
		if (KeepsCargoOnRoad(w))
		{
			DrawRecoveryChain(g, w, s, sign);
			return;
		}
		bool flag = w.ManualCar == 21 && w.RecoveryStage == 0;
		int num = (flag ? 1 : w.RecoveryStage);
		float t = (float)(w.AnimationTime - (flag ? w.ManualSince : w.RecoveryStageTime));
		float num2 = (flag ? w.ManualX : w.RecoveryStoppedX);
		t = WinterMotion.HeavyClock(w, t, num, num2, sign);
		float num3 = (flag ? num2 : w.RecoveryCargoX);
		float val = (flag ? 0f : w.RecoveryCargoLift);
		float num4 = ((num == 1) ? (num2 + sign * (166f - WinterMotion.EnterFromBehind(w, num2 + sign * 166f, sign) * (1f - Smooth((t - 2.2f) / 4.8f)))) : num2);
		float num5 = ((num == 1) ? num2 : w.RecoverySmallStoppedX);
		float num6 = num switch
		{
			2 => 10.8f, 
			3 => 12.2f, 
			_ => 8.7f, 
		};
		float num7 = sign * Glide(t - num6, 55f);
		if (num >= 2)
		{
			float num8 = Smooth((t - num6 + 2f) / 2f);
			num4 += (num5 + sign * 166f - num4) * num8;
		}
		num4 += num7;
		num5 += num7;
		if (num == 2 && t < num6)
		{
			num4 += sign * (float)Math.Sin(t * 9f) * 3f * (1f - Smooth(t / num6));
		}
		float num9 = VehicleOptions.FloorAt(w, s, num4);
		float num10 = VehicleOptions.FloorAt(w, s, num5);
		if (Visible(s, num4) && (num != 1 || t >= 2.2f))
		{
			HeavyTruck(g, num4, num9, sign);
		}
		if (Visible(s, num5))
		{
			VehicleOptions.DrawUnit(g, -1, num5, num10, sign, 0f, 1f);
		}
		if (!flag && w.ManualCar != 21)
		{
			float num11 = ((w.RecoveryCargoWasLoaded || num >= 2) ? 1f : Smooth((t - 4.2f) / 3.8f));
			float num12 = num5 - sign * 28f;
			float x = ((num == 1) ? (num3 + num7 + (num12 - num3 - num7) * num11) : num12);
			float y = (VehicleOptions.FloorAt(w, s, x) - Math.Max(0f, val)) * (1f - num11) + (num10 - 22f) * num11;
			WinterMotion.BlendHeavyCargo(w, num, t, num6, ref x, ref y);
			if (w.IncidentKind == 1)
			{
				RoadLane.HeavyStuck(g, w, s, sign, num5, num10, t, num6, ref x, ref y);
			}
			else if (num == 1 && t >= 4.2f && num11 < 1f)
			{
				g.DrawLine(Pens.SlateGray, num5 - sign * 55f, num10 - 22f, num5 - sign * 93f, num10 - 1f);
				g.DrawLine(Pens.DarkGoldenrod, x + sign * 35f, y - 7f, num5 - sign * 19f, num10 - 20f);
			}
			if (Visible(s, x))
			{
				VehicleOptions.DrawUnit(g, w.ManualCar, x, y, sign, 0f, hazards: t >= num6);
			}
		}
		if (num == 1 && t >= 2.2f)
		{
			Target(w, s, num4, num9, sign, 190, loaded: true);
			if (num4 >= (float)s.Bounds.Left && num4 < (float)s.Bounds.Right)
			{
				w.RecoverySmallX = num5;
			}
		}
		if (num == 1 && t > 1.2f && t < 8.6f && Visible(s, num5))
		{
			float num13 = num5 + sign * (28f + 26f * Smooth((t - 1.2f) / 1.1f));
			RallyCar.DrawCrew(g, num13, num10, 0f - sign, 0, (float)Math.Sin(t * 10f));
			if (t < 3f)
			{
				g.FillRectangle(Brushes.SlateGray, num13 + sign * 3f, num10 - 19f, 3f, 5f);
			}
		}
		if ((num == 1 && t >= 7f) || (num >= 2 && t >= num6 - 0.6f))
		{
			g.DrawLine(Pens.DarkGoldenrod, num5 + sign * 55f, num10 - 8f, num4 - sign * 84f, num9 - 11f);
		}
		if (num >= 2 && t >= 1.2f && t < 12.1f && Visible(s, num4))
		{
			float x2 = WinterMotion.CampX(w, num4, sign);
			float y2 = VehicleOptions.FloorAt(w, s, x2);
			WinterMotion.HeavyCamp(g, x2, y2, sign, t, num);
		}
	}

	internal static void Camp(Graphics g, float x, float y, float sign, float t)
	{
		float num = Smooth((t - 1.2f) / 1.1f) * (1f - Smooth((t - 10.4f) / 1.3f));
		for (int i = 0; i < 3; i++)
		{
			float num2 = x + sign * ((float)((i - 1) * 25) + (1f - num) * 44f);
			RallyCar.DrawCrew(g, num2, y - (float)((i == 1) ? 6 : 0), (num2 < x) ? 1 : (-1), i, (float)Math.Sin(t * 6f + (float)i));
		}
		if (!(t < 2.4f))
		{
			if (t < 8.9f)
			{
				float num3 = 9f + 3f * (float)Math.Sin(t * 19f);
				g.FillEllipse(Brushes.DarkOrange, x - 8f, y - num3, 16f, num3);
				g.FillEllipse(Brushes.Gold, x - 4f, y - num3 * 0.77f, 8f, num3 * 0.77f);
				Smoke(g, x, y - 12f, t);
				g.DrawString("♪  У костра теплее  ♫", SystemFonts.DefaultFont, Brushes.PeachPuff, x - 51f, y - 53f);
			}
			else
			{
				g.FillRectangle(Brushes.SteelBlue, x + sign * 30f, y - 10f, 9f, 7f);
				g.DrawLine(Pens.Silver, x + sign * 36f, y - 11f, x + sign * 44f, y - 21f);
			}
		}
	}

	internal static void Melt(World w, Surface s, float dt)
	{
		if (w.RecoveryStage < 2 || w.AnimationTime - w.RecoveryStageTime < 2.4 || w.AnimationTime - w.RecoveryStageTime > 9.0 || s.Snow == null || s.Snow.Length < 3)
		{
			return;
		}
		Rectangle bounds = s.Bounds;
		float num = WinterMotion.CampX(w, w.RecoveryStoppedX, w.ManualDirection);
		if (!(num < (float)(bounds.Left - 85)) && !(num > (float)(bounds.Right + 85)))
		{
			float num2 = ((float)s.Snow.Length - 1f) / (float)bounds.Width;
			int num3 = Math.Max(0, (int)((num - 85f - (float)bounds.Left) * num2));
			int num4 = Math.Min(s.Snow.Length - 1, (int)((num + 85f - (float)bounds.Left) * num2));
			for (int i = num3; i <= num4; i++)
			{
				float num5 = Math.Max(0f, 1f - Math.Abs((float)bounds.Left + (float)i / num2 - num) / 85f);
				s.Snow[i] = Math.Max(0f, s.Snow[i] - dt * 5.5f * num5);
			}
		}
	}

	internal static void MeltAll(World w, float dt)
	{
		if (w.ManualCar >= 0 && w.RecoveryStage >= 2)
		{
			IList plows = w.Plows;
			for (int i = 0; i < plows.Count; i++)
			{
				Melt(w, ((Snowplow)plows[i]).Ground, dt);
			}
		}
	}

	private static Ball Root(Ball b)
	{
		while (b.Parent != null)
		{
			b = b.Parent;
		}
		return b;
	}

	internal static void Crumble(World w, Ball root, Surface ground)
	{
		IList balls = w.Balls;
		IList loose = w.Loose;
		for (int num = balls.Count - 1; num >= 0; num--)
		{
			Ball ball = (Ball)balls[num];
			if (Root(ball) == root)
			{
				for (int i = 0; i < 10; i++)
				{
					if (loose.Count >= 460)
					{
						break;
					}
					double num2 = (double)i * Math.PI * 2.0 / 10.0 + (double)num * 0.83;
					float num3 = ball.R * (0.38f + (float)(i % 3) * 0.14f);
					LooseSnow looseSnow = new LooseSnow();
					looseSnow.X = ball.X + (float)Math.Cos(num2) * num3;
					looseSnow.Y = ball.Y + (float)Math.Sin(num2) * num3;
					looseSnow.VX = (float)Math.Cos(num2) * (29f + ball.R * 2f);
					looseSnow.VY = -24f + (float)Math.Sin(num2) * (26f + ball.R * 0.9f);
					looseSnow.Radius = Math.Max(1.5f, ball.R * (0.13f + (float)(i % 4) * 0.045f));
					looseSnow.Mass = ball.R * 0.18f;
					looseSnow.Chunk = true;
					looseSnow.FrontWindows = ground?.FrontWindows;
					loose.Add(looseSnow);
					if (i == 0)
					{
						w.Burst(looseSnow);
					}
				}
				if (w.Held == ball)
				{
					w.Held = null;
				}
				balls.RemoveAt(num);
			}
		}
		w.LastSnowmanClick = null;
		w.DroppedSnowman = null;
	}

	private static bool KeepsCargoOnRoad(World w) =>
		w.RecoveryStage >= 1 && w.RecoveryStage <= 3 &&
		w.ManualCar >= 0 && w.ManualCar != 21 && w.ManualCar != 32 && !w.RecoveryCargoWasLoaded;

	internal static (float Heavy, float Flatbed, float Car, float Coupled, float Departure) RecoveryChain(World w, float sign)
	{
		float t = (float)(w.AnimationTime - w.RecoveryStageTime);
		bool interrupted = w.RecoveryStage >= 2;
		float flatbedStart = interrupted ? w.RecoverySmallStoppedX : w.RecoveryStoppedX;
		float carStart = interrupted && w.HeavyHasCargo ? w.HeavyCargoX : w.RecoveryCargoX;
		const float heavyGap = 166f;
		const float carGap = 126f;
		float heavyHitch = flatbedStart + sign * heavyGap;
		float flatbedHitch = carStart + sign * carGap;
		float heavyStart = interrupted
			? w.RecoveryStoppedX
			: heavyHitch - sign * WinterMotion.EnterFromBehind(w, heavyHitch, sign);
		float approachAt = interrupted ? (w.RecoveryStage == 3 ? 12.2f : 10.8f) : 2.2f;
		float approachTime = Math.Max(interrupted ? 1.8f : 4.8f, Math.Abs(heavyHitch - heavyStart) / 145f);
		float coupled = approachAt + approachTime + 0.55f;
		float alignmentTime = Math.Max(0.7f, Math.Abs(flatbedHitch - flatbedStart) / 78f);
		float departure = coupled + alignmentTime + 1.05f;
		float alignment = (flatbedHitch - flatbedStart) * Smooth((t - coupled) / alignmentTime);
		float movement = sign * Glide(t - departure, 55f);
		float heavy = heavyStart + (heavyHitch - heavyStart) * Smooth((t - approachAt) / approachTime);
		return (heavy + alignment + movement, flatbedStart + alignment + movement, carStart + movement, coupled, departure);
	}

	private static void DrawRecoveryChain(Graphics g, World w, Surface s, float sign)
	{
		float t = (float)(w.AnimationTime - w.RecoveryStageTime);
		var route = RecoveryChain(w, sign);
		float heavyY = VehicleOptions.FloorAt(w, s, route.Heavy);
		float flatbedY = VehicleOptions.FloorAt(w, s, route.Flatbed);
		float carY = VehicleOptions.FloorAt(w, s, route.Car);
		if (t >= route.Coupled)
			g.DrawLine(Pens.DarkGoldenrod, route.Flatbed + sign * 57, flatbedY - 9,
				route.Heavy - sign * 91, heavyY - 10);
		if (t >= route.Departure - 0.5f)
			g.DrawLine(Pens.DarkGoldenrod, route.Car + sign * 46, carY - 8,
				route.Flatbed - sign * 57, flatbedY - 9);
		if (Visible(s, route.Flatbed))
		{
			VehicleOptions.DrawUnit(g, -1, route.Flatbed, flatbedY, sign, 0,
				hazards: t >= route.Departure, brakeLights: t < route.Departure);
		}
		if (Visible(s, route.Car))
		{
			VehicleOptions.DrawUnit(g, w.ManualCar, route.Car, carY, sign, 0, hazards: t >= route.Departure);
		}
		if (w.RecoveryStage == 1 && t < 2.2f)
			return;
		if (Visible(s, route.Heavy))
		{
			HeavyTruck(g, route.Heavy, heavyY, sign);
			if (t >= route.Coupled && t < route.Departure)
				WinterMotion.DrawBrakeLights(g, w, route.Heavy, heavyY, sign, -2);
			else if (t >= route.Departure)
				WinterMotion.Hazards(g, w, route.Heavy, heavyY, sign, -2);
			if (w.RecoveryStage >= 2 && t >= 1.2f && t < 12.1f)
			{
				float fireX = WinterMotion.CampX(w, w.RecoveryStoppedX, sign);
				WinterMotion.HeavyCamp(g, fireX, VehicleOptions.FloorAt(w, s, fireX), sign, t, w.RecoveryStage);
			}
		}
		if (w.RecoveryStage == 1 && route.Heavy >= s.Bounds.Left && route.Heavy < s.Bounds.Right)
		{
			Target(w, s, route.Heavy, heavyY, sign, 190, loaded: false);
			w.RecoverySmallX = route.Flatbed;
			w.HeavyCargoX = route.Car;
			w.HeavyHasCargo = true;
		}
	}
}

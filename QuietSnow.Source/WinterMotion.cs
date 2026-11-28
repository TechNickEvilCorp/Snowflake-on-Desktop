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

internal static class WinterMotion
{
	private static readonly Brush TireMist = new SolidBrush(Color.FromArgb(112, 228, 240, 252));

	private static readonly Brush TireSnow = new SolidBrush(Color.FromArgb(205, 242, 249, 255));

	private static float Smooth(float v)
	{
		v = Math.Max(0f, Math.Min(1f, v));
		return v * v * (3f - 2f * v);
	}

	private static float Mix(float a, float b, float p)
	{
		return a + (b - a) * p;
	}

	private static void SceneEdges(World w, out float left, out float right)
	{
		IList plows = w.Plows;
		left = w.ManualX;
		right = w.ManualX;
		for (int i = 0; i < plows.Count; i++)
		{
			Rectangle bounds = ((Snowplow)plows[i]).Ground.Bounds;
			left = Math.Min(left, bounds.Left);
			right = Math.Max(right, bounds.Right);
		}
	}

	internal static float OuterEntry(World w)
	{
		SceneEdges(w, out var left, out var right);
		if (!(w.ManualX - left <= right - w.ManualX))
		{
			return right + 88f;
		}
		return left - 88f;
	}

	internal static float EnterFromBehind(World w, float stop, float sign)
	{
		SceneEdges(w, out var left, out var right);
		if (!(sign > 0f))
		{
			return right - stop + 96f;
		}
		return stop - left + 96f;
	}

	internal static float AssistanceDelay(World w, float stop, float sign, float span)
	{
		return RoadLane.SlowApproach(EnterFromBehind(w, stop, sign), span);
	}

	internal static float PauseApproach(float t, float start, float span, float delay)
	{
		if (t <= start || delay <= 0f)
		{
			return t;
		}
		if (!(t < start + span + delay))
		{
			return t - delay;
		}
		return start + (t - start) * span / (span + delay);
	}

	internal static float SceneAllowance(World w)
	{
		if (w.RecoveryStage == 4)
		{
			return 12f + Math.Max(10f, Math.Abs(w.DispatchX - w.ManualX) / 180f);
		}
		if (w.RecoveryStage != 0 || w.ManualCar == 21)
		{
			return 5f;
		}
		return ApproachDelay(w) + AssistanceDelay(w, w.ManualX + w.ManualDirection * 132f, w.ManualDirection, 4.9f);
	}

	internal static float FlatbedClock(World w, float t)
	{
		float manualDirection = w.ManualDirection;
		return PauseApproach(t, 1.8f, 4.9f, AssistanceDelay(w, w.ManualX + manualDirection * 132f, manualDirection, 4.9f));
	}

	internal static float HeavyClock(World w, float t, int stage, float origin, float sign)
	{
		if (stage != 1)
		{
			return t;
		}
		return PauseApproach(t, 2.2f, 4.8f, AssistanceDelay(w, origin + sign * 166f, sign, 4.8f));
	}

	internal static float SpecialistClock(World w, float t)
	{
		float manualDirection = w.ManualDirection;
		return PauseApproach(t, 3.4f, 3.6f, AssistanceDelay(w, w.ManualX + 126f * manualDirection, manualDirection, 3.6f));
	}

	internal static bool RangeIncident(World w, int run)
	{
		int incidentFrequency = w.IncidentFrequency;
		if (incidentFrequency != 0)
		{
			return (run / 2 + 1) % incidentFrequency switch
			{
				1 => 5, 
				3 => 2, 
				_ => 3, 
			} == 0;
		}
		return false;
	}

	internal static float ApproachDelay(World w)
	{
		if (w.ManualCar != 1 || w.IncidentKind == 2 || w.ManualAssistFound)
		{
			return 0f;
		}
		float num = w.ManualX + w.ManualDirection * 126f;
		return Math.Max(0f, Math.Abs(num - OuterEntry(w)) / 300f - 3.05f);
	}

	internal static float ApproachClock(World w, float t)
	{
		float num = ApproachDelay(w);
		if (t <= 3.35f || num <= 0f)
		{
			return t;
		}
		if (!(t < 6.9f + num))
		{
			return t - num;
		}
		return 3.35f + (t - 3.35f) * 3.55f / (3.55f + num);
	}

	internal static void EnterTouareg(World w, float progress, float sign, ref float x, ref float facing, ref float turn, ref float laneOffset)
	{
		float num = OuterEntry(w);
		float num2 = ((num < x) ? 1 : (-1));
		x = Mix(num, x, progress);
		if (num2 == sign)
		{
			facing = sign;
			turn = 0f;
			laneOffset = 0f;
		}
		else
		{
			float num3 = Smooth((progress - 0.76f) / 0.24f);
			turn = (float)Math.Sin(Math.PI * (double)num3);
			facing = ((num3 < 0.5f) ? num2 : sign);
			laneOffset = RoadTraffic.LaneTransition(num2, sign, num3) - RoadTraffic.LaneY(0f, sign);
		}
	}

	internal static void RallySuspension(World w, Surface s, float x, out float height, out float pitch)
	{
		float num = (RallyCar.SnowAt(w, s, x - 46f) + 2f * RallyCar.SnowAt(w, s, x - 29f) + RallyCar.SnowAt(w, s, x - 12f)) * 0.25f;
		float num2 = (RallyCar.SnowAt(w, s, x + 12f) + 2f * RallyCar.SnowAt(w, s, x + 29f) + RallyCar.SnowAt(w, s, x + 46f)) * 0.25f;
		float num3 = (RallyCar.SnowAt(w, s, x - 14f) + 2f * RallyCar.SnowAt(w, s, x) + RallyCar.SnowAt(w, s, x + 14f)) * 0.25f;
		float num4 = (num2 + num) * 0.5f;
		height = num4 + Math.Max(0f, num3 - num4) * 0.42f;
		pitch = (float)(Math.Atan2(num - num2, 62.0) * 180.0 / Math.PI);
		pitch = Math.Max(-10f, Math.Min(10f, pitch));
	}

	private static bool OnRoad(World w, Ball root)
	{
		IList plows = w.Plows;
		for (int i = 0; i < plows.Count; i++)
		{
			Surface ground = ((Snowplow)plows[i]).Ground;
			Rectangle bounds = ground.Bounds;
			if (root.X >= (float)bounds.Left && root.X < (float)bounds.Right && Math.Abs(root.Y + root.R - (float)bounds.Top + RallyCar.SnowAt(w, ground, root.X)) <= 25f)
			{
				return true;
			}
		}
		return false;
	}

	private static Ball NextOrbit(World w, float sign, float threshold)
	{
		IList balls = w.Balls;
		Ball result = null;
		float num = float.PositiveInfinity;
		for (int i = 0; i < balls.Count; i++)
		{
			Ball parent = ((Ball)balls[i]).Parent;
			if (parent != null && parent.Parent == null)
			{
				float num2 = parent.X * sign;
				if (!(num2 < threshold) && !(num2 >= num) && OnRoad(w, parent))
				{
					result = parent;
					num = num2;
				}
			}
		}
		return result;
	}

	internal static Ball Orbit(World w, Surface s, float x, float sign, bool group, out float span)
	{
		span = (group ? 700 : 620);
		if (!VehicleOptions.Use(w, 512))
		{
			return null;
		}
		float num = x * sign;
		float num2 = float.NegativeInfinity;
		Ball ball = NextOrbit(w, sign, num2);
		while (ball != null)
		{
			float num3 = ball.X * sign;
			Ball ball2 = NextOrbit(w, sign, num3 + 420f);
			float val = ((ball2 == null) ? float.PositiveInfinity : (ball2.X * sign - num3));
			span = Math.Min(group ? 700f : (595f + ball.R), 0.5f * Math.Min(num3 - num2, val));
			if (num < num3 - span)
			{
				return null;
			}
			if (num < num3 + span)
			{
				return ball;
			}
			num2 = num3;
			ball = ball2;
		}
		return null;
	}

	internal static bool RepairVolvo(Graphics g, World w, Surface surface)
	{
		if (w.ManualCar != 13 || w.IncidentKind != 2)
		{
			return false;
		}
		Rectangle bounds = surface.Bounds;
		float num = (float)(w.AnimationTime - w.ManualSince);
		float manualDirection = w.ManualDirection;
		float num2 = Math.Max(0f, num - 8.2f);
		float num3 = 117f * ((num2 < 1.2f) ? (num2 * num2 / 2.4f) : (num2 - 0.6f));
		float num4 = w.ManualX + manualDirection * num3;
		if (num4 < (float)(bounds.Left - 115) || num4 > (float)(bounds.Right + 115))
		{
			return true;
		}
		GraphicsState gstate = g.Save();
		try
		{
			g.SetClip(new Rectangle(bounds.Left, bounds.Top - 130, bounds.Width, 130), CombineMode.Intersect);
			RoadTraffic.ShiftLane(g, manualDirection);
			float num5 = VehicleOptions.FloorAt(w, surface, num4);
			VehicleOptions.DrawUnit(g, 13, num4, num5, manualDirection, 0f, 1f,
				repeatable: num < 0.45f || num >= 8.2f);
			if (num < 0.45f || num > 8.05f)
			{
				return true;
			}
			float num6 = Smooth((num - 0.95f) / 0.45f) * (1f - Smooth((num - 6.85f) / 0.47f));
			float num7 = Smooth((num - 3.25f) / 0.42f) * (1f - Smooth((num - 4.62f) / 0.39f));
			g.DrawLine(Pens.Firebrick, num4 + manualDirection * 23f, num5 - 26f, num4 + manualDirection * 45f, num5 - 26f - 14f * num6);
			if (num7 > 0.02f)
			{
				g.DrawLine(Pens.IndianRed, num4 - manualDirection * 29f, num5 - 35f, num4 - manualDirection * (44f + 8f * num7), num5 - 32f - 15f * num7);
			}
			float a = Mix(9f, 54f, Smooth((num - 0.45f) / 0.7f));
			a = Mix(a, -54f, Smooth((num - 2.32f) / 1.05f));
			a = Mix(a, 54f, Smooth((num - 4.65f) / 1.1f));
			a = Mix(a, 9f, Smooth((num - 7.2f) / 0.85f));
			float num8 = num4 + manualDirection * a;
			float step = (((num > 2.32f && num < 3.37f) || (num > 4.65f && num < 5.75f)) ? (2.6f * (float)Math.Sin(num * 22f)) : (num6 * (float)Math.Sin(num * 11f) * 0.65f));
			RallyCar.DrawCrew(g, num8, VehicleOptions.FloorAt(w, surface, num8), (a < 0f) ? manualDirection : (0f - manualDirection), 0, step);
			if (num >= 4.1f && num <= 5.75f)
			{
				g.FillRectangle(Brushes.SlateGray, num8 + manualDirection * 5f - 3f, num5 - 19f, 8f, 5f);
			}
			if ((num > 1.35f && num < 2.25f) || (num > 5.85f && num < 6.85f))
			{
				string s = ((num < 3f) ? "Да чтоб тебя…" : "Ну, заводись!");
				g.DrawString(s, SystemFonts.DefaultFont, Brushes.WhiteSmoke, num8 - 48f, num5 - 53f);
			}
		}
		finally
		{
			g.Restore(gstate);
		}
		return true;
	}

	internal static void TowSpray(Graphics g, World w, float x1, float y1, float x2, float y2, float dir, float time)
	{
		if (time < 10f || time >= 13.8f)
		{
			return;
		}
		float num = Smooth((time - 10f) / 0.4f) * (1f - Smooth((time - 13.4f) / 0.4f));
		if (num <= 0f)
		{
			return;
		}
		for (int i = 0; i < 4; i++)
		{
			float num2 = ((i % 2 == 0) ? (-0.3f) : 0.29f) * (float)((i < 2) ? 111 : 110);
			float num3 = ((i < 2) ? x1 : x2) + dir * num2;
			float num4 = ((i < 2) ? y1 : y2);
			for (int j = 0; j < 2; j++)
			{
				for (int k = 0; k < 9; k++)
				{
					float num5 = (time * 3.1f + (float)k / 9f + (float)i * 0.048f) % 1f;
					float x3 = num3 - dir * (3f + num5 * (float)(28 + k % 3 * 7));
					float y3 = num4 - 1f - (float)(j * 4) - num5 * (1f - num5) * (float)(39 + k % 3 * 20);
					float num6 = (1f + 1.4f * (1f - num5)) * num;
					g.FillEllipse((k % 3 == 0) ? TireSnow : TireMist, x3, y3, num6 * 1.4f, num6);
				}
			}
		}
	}

	internal static void Hazards(Graphics g, World w, float x, float y, float facing, int id)
	{
		if ((int)(w.AnimationTime * 3.6) % 2 == 0)
		{
			var lamps = LampOffsets(w, id);
			DrawIndicator(g, x + facing * lamps.Front, y - lamps.FrontHeight);
			DrawIndicator(g, x - facing * lamps.Rear, y - lamps.RearHeight);
		}
	}

	private static float VehicleWidth(int id) =>
		id == 21 || id == 32 ? 126f : RoadLane.RealWidth(id, VehicleOptions.CarWidth(id));

	private static (float Front, float Rear, float FrontHeight, float RearHeight) LampOffsets(World w, int id)
	{
		if (id == -2) return (87, 91, 24, 12);
		if (id == 21) return (58, 59, 21, 13);
		if (id == 32)
		{
			float model = w.BrakeEnabled && w.HeldVehicle == 32 ? w.BrakePlowModel : w.ActiveScene.PlowModel;
			if (model >= 2.5f) return (29, 165, 25, 19);
			if (model >= 1.5f) return (44, 46, 24, 24);
			return (27, 39, 26, 27);
		}
		float width = VehicleWidth(id);
		if (id == 28) return (width * 0.45f, width * 0.46f, width * 0.245f, width * 0.315f);
		if (id == 2) return (width * 0.46f, width * 0.47f, width * 0.195f, width * 0.208f);
		return (width * 0.46f, width * 0.47f, width * 0.215f, width * 0.235f);
	}

	internal static void DrawBrakeLights(Graphics g, World w, float x, float y, float sign, int id)
	{
		var lamps = LampOffsets(w, id);
		float rearX = x - sign * lamps.Rear;
		float rearY = y - lamps.RearHeight;
		g.FillEllipse(Brushes.DarkRed, rearX - 4f, rearY - 2.5f, 8f, 5f);
		g.FillEllipse(Brushes.Red, rearX - 2.5f, rearY - 1.5f, 5f, 3f);
	}

	private static void DrawIndicator(Graphics g, float x, float y)
	{
		g.FillEllipse(Brushes.DarkOrange, x - 3.5f, y - 2f, 7f, 4f);
		g.FillEllipse(Brushes.Gold, x - 2f, y - 1f, 4f, 2f);
	}

	internal static void TowedHazards(Graphics g, World w, float x, float y, float facing, float t, float threshold, int id = -1)
	{
		if (t >= threshold)
		{
			Hazards(g, w, x, y, facing, id < 0 ? w.ManualCar : id);
		}
	}

	internal static void DrawBreakdownSmoke(Graphics g, World w, Surface surface)
	{
		float age = (float)(w.AnimationTime - w.ManualSince);
		if (w.ManualCar < 0 || w.IncidentKind != 2 || age < 0 || age >= 5f)
			return;

		Rectangle bounds = surface.Bounds;
		float width = VehicleWidth(w.ManualCar);
		float x = w.ManualX + w.ManualDirection * width * (w.ManualCar == 20 ? -0.33f : 0.34f);
		if (x < bounds.Left - 35 || x > bounds.Right + 35)
			return;

		var state = g.Save();
		try
		{
			g.SetClip(new Rectangle(bounds.Left, bounds.Top - 150, bounds.Width, 150), CombineMode.Intersect);
			float y = RoadTraffic.LaneY(VehicleOptions.FloorAt(w, surface, w.ManualX), w.ManualDirection) - width * 0.25f;
			float fade = 1f - Smooth((age - 3.4f) / 1.6f);
			for (int i = 0; i < 6; i++)
			{
				float rise = (age * 0.98f + i / 6f) % 1f;
				using var brush = new SolidBrush(Color.FromArgb((int)(190 * fade * (1 - rise)), 145, 151, 162));
				float size = 5 + rise * 14;
				g.FillEllipse(brush, x - w.ManualDirection * rise * 18 - size * 0.5f,
					y - rise * 36, size, size * 0.7f);
			}
		}
		finally { g.Restore(state); }
	}

	private static readonly Brush StuckPowder = new SolidBrush(Color.FromArgb(160, 228, 242, 255));

	internal static void DrawStuckSpray(Graphics g, World w, Surface surface)
	{
		float age = (float)(w.AnimationTime - w.ManualSince);
		if (w.ManualCar < 0 || w.IncidentKind != 1 || age < 0 || age >= 2.25f)
			return;

		Rectangle bounds = surface.Bounds;
		float x = w.ManualX;
		if (x < bounds.Left - 125 || x > bounds.Right + 125)
			return;

		float sign = w.ManualDirection;
		float width = VehicleWidth(w.ManualCar);
		float strength = Smooth(age / 0.18f) * (1 - Smooth((age - 1.65f) / 0.6f));
		float y = RoadTraffic.LaneY(VehicleOptions.FloorAt(w, surface, x), sign);
		var state = g.Save();
		try
		{
			g.SetClip(new Rectangle(bounds.Left, bounds.Top - 110, bounds.Width, 110), CombineMode.Intersect);
			for (int axle = 0; axle < 2; axle++)
			{
				float wheel = x + sign * width * (axle == 0 ? -0.3f : 0.29f);
				for (int i = 0; i < 24; i++)
				{
					float p = (age * (2 + (i % 3) * 0.21f) + i * 0.618034f) % 1f;
					float size = strength * (1.35f + i % 6 * 0.55f) * (1 - p * 0.5f);
					float px = wheel - sign * p * (23 + (i % 8) * 7);
					float py = y - 2 - p * (1 - p) * (49 + (i % 7) * 18);
					g.FillEllipse(i % 5 == 0 ? Brushes.White : StuckPowder, px, py, size * 1.55f, size);
				}
			}
		}
		finally { g.Restore(state); }
	}

	internal static void HeavyCamp(Graphics g, float x, float y, float dir, float t, int stage)
	{
		if (stage == 3)
		{
			TowRecovery.Camp(g, x, y, dir, t);
			return;
		}
		if (t < 8.8f)
		{
			TowRecovery.Camp(g, x, y, dir, t);
			return;
		}
		float num = Smooth((t - 8.8f) / 1.35f);
		if (!(num >= 1f))
		{
			for (int i = 0; i < 3; i++)
			{
				RallyCar.DrawCrew(g, x + dir * ((float)((i - 1) * 25) + 42f * num), y - (float)((i == 1) ? 5 : 0), dir, i, (float)Math.Sin(t * 12f + (float)i));
			}
		}
	}

	internal static float CampX(World w, float truck, float sign)
	{
		SceneEdges(w, out var left, out var right);
		return Math.Max(left + 60f, Math.Min(right - 60f, truck - sign * 108f));
	}

	internal static void BlendHeavyCargo(World w, int stage, float t, float depart, ref float x, ref float y)
	{
		if (stage == 1)
		{
			w.HeavyCargoX = x;
			w.HeavyCargoY = y;
			w.HeavyHasCargo = true;
		}
		else if (w.HeavyHasCargo)
		{
			float p = Smooth((t - depart + 1.45f) / 1.45f);
			x = Mix(w.HeavyCargoX, x, p);
			y = Mix(w.HeavyCargoY, y, p);
		}
	}

	internal static void ClearAssist(World w)
	{
		w.DispatchClickable = false;
	}

	internal static void ResetExtra(World w)
	{
		w.DispatchClickable = false;
		w.HeavyHasCargo = false;
		w.TruckClickTime = 0.0;
	}

	internal static void RegisterAssist(World w, Surface s, int id, float x, float y, float sign, float cargoX)
	{
		if (id >= 0 && w.RecoveryStage == 0 && !(x < (float)s.Bounds.Left) && !(x >= (float)s.Bounds.Right))
		{
			w.DispatchClickable = true;
			w.DispatchVehicle = id;
			w.ActiveScene.DispatchCargoX = cargoX;
			w.DispatchX = x;
			w.DispatchY = y;
			w.DispatchFacing = sign;
			w.RecoveryTargetX = x;
			w.RecoveryTarget = new RectangleF(x - 48f, RoadTraffic.LaneY(y, sign) - 46f, 96f, 50f);
		}
	}

	internal static bool StopAssist(World w)
	{
		if (!w.DispatchClickable || w.RecoveryStage != 0)
		{
			return false;
		}
		w.RecoveryStage = 4;
		w.ManualX = w.ActiveScene.DispatchCargoX;
		w.RecoveryStageTime = w.AnimationTime;
		w.RecoveryHeld = false;
		return true;
	}

	internal static bool DoubleRecovery(Graphics g, World w, Surface s)
	{
		if (w.RecoveryStage != 4 || w.ManualCar < 0)
		{
			return false;
		}
		Rectangle bounds = s.Bounds;
		GraphicsState gstate = g.Save();
		try
		{
			g.SetClip(new Rectangle(bounds.Left, bounds.Top - 155, bounds.Width, 155), CombineMode.Intersect);
			float num = (float)(w.AnimationTime - w.RecoveryStageTime);
			var delays = PairDelays(w);
			if (RoadTraffic.InRoadPass(w, w.ManualDirection))
				RescuePairCar(g, w, s, w.ManualCar, w.ManualX, w.ManualDirection, num - delays.Cargo);
			if (RoadTraffic.InRoadPass(w, w.DispatchFacing))
				RescuePairCar(g, w, s, w.DispatchVehicle, w.DispatchX, w.DispatchFacing, num - delays.Tow);
		}
		finally
		{
			g.Restore(gstate);
		}
		return true;
	}

	private static (float Cargo, float Tow) PairDelays(World w)
	{
		if (w.DispatchFacing != w.ManualDirection || Math.Abs(w.DispatchX - w.ManualX) > 250f)
			return (0f, 1.35f);
		bool towInFront = (w.DispatchX - w.ManualX) * w.ManualDirection > 0f;
		float leadX = towInFront ? w.DispatchX : w.ManualX;
		float delay = PairApproach(w, leadX, w.ManualDirection) + 5.6f;
		return towInFront ? (delay, 0f) : (0f, delay);
	}

	private static float PairApproach(World w, float x, float sign) =>
		Math.Max(4.8f, EnterFromBehind(w, x + sign * 133f, sign) / 145f);

	internal static float PairDuration(World w)
	{
		SceneEdges(w, out float left, out float right);
		var delays = PairDelays(w);
		float Duration(float x, float sign) =>
			PairApproach(w, x, sign) + 8.6f + (Math.Abs((sign > 0f ? right : left) - x) + 260f) / 62f;
		return Math.Max(delays.Cargo + Duration(w.ManualX, w.ManualDirection),
			delays.Tow + Duration(w.DispatchX, w.DispatchFacing));
	}

	internal static void RescuePairCar(Graphics g, World w, Surface s, int id, float start, float sign, float t)
	{
		if (t < 2.6f)
		{
			float y = RoadTraffic.LaneY(VehicleOptions.FloorAt(w, s, start), sign);
			VehicleOptions.DrawUnit(g, id, start, y, sign, 0f);
			if (t >= 0f)
			{
				float walk = Smooth(t / 0.85f) * (1f - Smooth((t - 1.9f) / 0.7f));
				float caller = start - sign * (15f + 48f * walk);
				RallyCar.DrawGolfDriver(g, caller, RoadTraffic.LaneY(VehicleOptions.FloorAt(w, s, caller), sign),
					sign, t >= 0.85f && t < 1.9f, (float)Math.Sin(t * 12f) * 2f);
				bool broken = id == w.ManualCar ? w.IncidentKind == 2 : w.DispatchBroken;
				if (broken)
					TowRecovery.Smoke(g, start + sign * 28f, y - 21f, t);
			}
			return;
		}
		t -= 2.6f;
		if (!RoadLane.PairWithoutLoad(g, w, s, id, start, sign, t))
		{
			float num = start + sign * 133f;
			float num2 = EnterFromBehind(w, num, sign);
			float num3 = Math.Max(4.8f, num2 / 145f);
			float num4 = num - sign * num2 * (1f - Smooth((t - 0.6f) / num3));
			float num5 = Smooth((t - num3 - 1.2f) / 3.3f);
			float num6 = Math.Max(0f, t - num3 - 5.1f);
			num4 += sign * 64f * ((num6 < 1f) ? (num6 * num6 * 0.5f) : (num6 - 0.5f));
			float num7 = Mix(start, num4 - sign * 28f, num5);
			float a = RoadTraffic.LaneY(VehicleOptions.FloorAt(w, s, num7), sign);
			float num8 = RoadTraffic.LaneY(VehicleOptions.FloorAt(w, s, num4), sign);
			float num9 = Mix(a, num8 - 22f, num5);
			if (t >= 0.6f)
				VehicleOptions.DrawUnit(g, -1, num4, num8, sign, 0f, 1f);
			if (t > num3 + 0.6f && num5 < 1f)
			{
				g.DrawLine(Pens.SlateGray, num4 - sign * 54f, num8 - 22f, num4 - sign * 92f, num8 - 1f);
				g.DrawLine(Pens.Goldenrod, num7 + sign * 33f, num9 - 7f, num4 - sign * 18f, num8 - 21f);
			}
			VehicleOptions.DrawUnit(g, id, num7, num9, sign,
				-sign * 12f * (float)Math.Sin(Math.PI * num5), hazards: num6 > 0f);
		}
	}

	internal static void InitPrefs(Preferences prefs)
	{
		prefs.DriftFrequency = 2;
		prefs.IncidentFrequency = 2;
	}

	internal static void BuildFrequencies(FlowLayoutPanel panel, Preferences prefs)
	{
		Label label = new Label();
		label.AutoSize = true;
		label.Text = "Спортивная колонна";
		panel.Controls.Add(label);
		ComboBox comboBox = new ComboBox();
		comboBox.Name = "DriftFrequency";
		comboBox.Width = 250;
		comboBox.DropDownStyle = ComboBoxStyle.DropDownList;
		comboBox.Items.Add("Только Жигули");
		comboBox.Items.Add("Каждый пятый проезд");
		comboBox.Items.Add("Каждый третий проезд");
		comboBox.Items.Add("Через один проезд");
		comboBox.SelectedIndex = prefs.DriftFrequency;
		comboBox.Tag = prefs;
		comboBox.SelectedIndexChanged += ChangeFrequency;
		panel.Controls.Add(comboBox);
		Label label2 = new Label();
		label2.AutoSize = true;
		label2.Text = "Случайные поломки и застревания";
		panel.Controls.Add(label2);
		ComboBox comboBox2 = new ComboBox();
		comboBox2.Name = "IncidentFrequency";
		comboBox2.Width = 250;
		comboBox2.DropDownStyle = ComboBoxStyle.DropDownList;
		comboBox2.Items.Add("Выключены");
		comboBox2.Items.Add("Редко");
		comboBox2.Items.Add("Обычно");
		comboBox2.Items.Add("Часто");
		comboBox2.SelectedIndex = prefs.IncidentFrequency;
		comboBox2.Tag = prefs;
		comboBox2.SelectedIndexChanged += ChangeFrequency;
		panel.Controls.Add(comboBox2);
	}

	private static void ChangeFrequency(object sender, EventArgs args)
	{
		ComboBox comboBox = (ComboBox)sender;
		Preferences preferences = (Preferences)comboBox.Tag;
		if (comboBox.Name == "DriftFrequency")
		{
			preferences.DriftFrequency = comboBox.SelectedIndex;
		}
		else
		{
			preferences.IncidentFrequency = comboBox.SelectedIndex;
		}
	}

	internal static bool ReadFrequency(Preferences prefs, string line)
	{
		int result;
		if (line.StartsWith("vehicleDriftFrequency=", StringComparison.Ordinal))
		{
			if (int.TryParse(line.Substring(22), out result) && result >= 0 && result <= 3)
			{
				prefs.DriftFrequency = result;
			}
			return true;
		}
		if (line.StartsWith("vehicleIncidentFrequency=", StringComparison.Ordinal))
		{
			if (int.TryParse(line.Substring(25), out result) && result >= 0 && result <= 3)
			{
				prefs.IncidentFrequency = result;
			}
			return true;
		}
		return false;
	}

	internal static string SaveFrequency(string previous, Preferences prefs)
	{
		return previous + "\nvehicleDriftFrequency=" + prefs.DriftFrequency + "\nvehicleIncidentFrequency=" + prefs.IncidentFrequency;
	}

	internal static void ApplyFrequency(World w, Preferences prefs)
	{
		if (w.IncidentFrequency != prefs.IncidentFrequency)
		{
			w.NextVehicleIncident = 0.0;
		}
		w.DriftFrequency = prefs.DriftFrequency;
		w.IncidentFrequency = prefs.IncidentFrequency;
	}

	internal static int DriftRun(World w, int run)
	{
		int driftFrequency = w.DriftFrequency;
		int num = driftFrequency switch
		{
			1 => 5, 
			3 => 2, 
			_ => 3, 
		};
		if (driftFrequency == 0 || run % num != num - 1)
		{
			return 0;
		}
		return 2;
	}

	internal static int GolfRun(World w, int run)
	{
		int incidentFrequency = w.IncidentFrequency;
		int num = incidentFrequency switch
		{
			1 => 5, 
			3 => 2, 
			_ => 3, 
		};
		if (incidentFrequency == 0 || run % num != num - 1)
		{
			return 0;
		}
		if (run / num % 2 != 0)
		{
			return 5;
		}
		return 2;
	}

	internal static void RandomIncident(World w)
	{
		int incidentFrequency = w.IncidentFrequency;
		if (incidentFrequency <= 0 || !VehicleOptions.Use(w, 1024) || w.ManualCar >= 0 || w.HoldingVehicle || w.VehicleHits == null)
		{
			return;
		}
		double animationTime = w.AnimationTime;
		float num = incidentFrequency switch
		{
			1 => 260, 
			3 => 70, 
			_ => 145, 
		};
		if (w.NextVehicleIncident <= 0.0)
		{
			w.NextVehicleIncident = animationTime + (double)num;
		}
		else
		{
			if (animationTime < w.NextVehicleIncident)
			{
				return;
			}
			if (w.PointerPresent && VehicleOptions.Hit(w, w.Pointer) >= 0)
			{
				w.NextVehicleIncident = animationTime + 2.0;
				return;
			}
			int num2 = (int)(animationTime * 19.0) % 32;
			for (int i = 0; i < 32; i++)
			{
				int num3 = (num2 + i) % 32;
				if (num3 < 7 || num3 == 21 || num3 == 28 || num3 == 31 || num3 >= w.VehicleHits.Length)
				{
					continue;
				}
				RectangleF rectangleF = w.VehicleHits[num3];
				if (!rectangleF.IsEmpty)
				{
					PointF point = new PointF(w.VehicleCenters[num3], w.VehicleFeet[num3] - 15f);
					if (!VehicleOptions.Blocked(w.WindowCovers, point) && !VehicleOptions.Blocked(w.FullScreenCovers, point))
					{
						w.IncidentKind = (int)(animationTime * 11.0 + (double)num3) % 2 + 1;
						VehicleOptions.StartRescue(w, num3);
						w.NextVehicleIncident = animationTime + (double)num + (double)((int)(animationTime * 31.0) % 43);
						return;
					}
				}
			}
			w.NextVehicleIncident = animationTime + 2.0;
		}
	}

	internal static void RoverCrew(Graphics g, float x, float y, float direction, int role, float step, World w)
	{
		if (w.ManualCar != 2)
		{
			RallyCar.DrawCrew(g, x, y, direction, role, step);
			return;
		}
		float num = Math.Max(-2f, Math.Min(2f, step));
		g.DrawLine(Pens.DarkSlateGray, x - 3f, y - 9f, x - 4f + num, y);
		g.DrawLine(Pens.DarkSlateGray, x + 3f, y - 9f, x + 4f - num, y);
		g.FillRectangle(Brushes.Black, x - 6f, y - 22f, 12f, 14f);
		g.FillEllipse(Brushes.PeachPuff, x - 3.5f, y - 30f, 7f, 8f);
		g.DrawString("ТЕЛЕМАСТЕР", SystemFonts.DefaultFont, Brushes.White, x - 25f, y - 19f);
	}

	internal static void DriverInCabin(Graphics g, int id, float width, float shift)
	{
		if (id == 1)
		{
			float num = shift + width * 0.12f;
			float num2 = (0f - width) * 0.295f;
			g.FillEllipse(Brushes.Black, num - 3f, num2 - 1f, 6f, 6f);
			g.FillEllipse(Brushes.PeachPuff, num - 2f, num2 - 4.5f, 4f, 4.5f);
			g.DrawLine(Pens.White, num - 2f, num2 + 2f, num + 2f, num2 + 2f);
		}
	}

	internal static bool BeginBrake(World w, PointF p)
	{
		bool hitPreview = BrakePreviewHit(w, p);
		int num = VehicleOptions.Hit(w, p);
		double animationTime = w.AnimationTime;
		bool flag = w.VehicleClickTime > 0.0 && animationTime - w.VehicleClickTime <= 0.39 && animationTime >= w.VehicleClickTime;
		if (hitPreview && flag)
		{
			num = w.ClickedVehicle;
		}
		if (num >= 0 && flag && w.ClickedVehicle == num)
		{
			float previewX = hitPreview ? BrakePreviewX(w) : 0f;
			w.HoldingVehicle = false;
			w.BrakeEnabled = false;
			w.VehicleClickTime = 0.0;
			w.IncidentKind = 2;
			if (hitPreview)
				StartFromBrakePose(w, num, previewX);
			else
				VehicleOptions.StartRescue(w, num);
			return true;
		}
		w.HoldingVehicle = num >= 0;
		w.BrakeEnabled = num >= 0;
		if (num < 0)
		{
			return false;
		}
		w.HeldVehicle = num;
		w.BrakeTrafficTow = TrafficTowPair.Find(w, num);
		w.BrakeRescueScene = w.RepeatableVehicleScenes[num];
		w.ClickedVehicle = num;
		w.VehicleClickTime = animationTime;
		w.VehicleHeldSince = w.AnimationTime;
		w.BrakeRelease = 0.0;
		w.BrakeStartX = w.VehicleCenters[num];
		w.BrakeStartY = w.VehicleFeet[num];
		w.BrakeDirection = ((!(w.VehicleFaces[num] < 0f)) ? 1 : (-1));
		w.BrakeSpeed = ((num == 28) ? 230 : 129);
		if (num == 32)
		{
			w.BrakePlowModel = w.VisiblePlowModel;
			w.BrakePlowSnowLoad = w.VisiblePlowSnowLoad;
		}
		return true;
	}

	internal static bool DoubleTruck(World w, PointF p)
	{
		if (!TowRecovery.HoverTruck(w, p))
		{
			return false;
		}
		double animationTime = w.AnimationTime;
		if (w.TruckClickTime > 0.0 && animationTime - w.TruckClickTime <= 0.34 && w.ClickedTruckStage == w.RecoveryStage)
		{
			w.TruckClickTime = 0.0;
			TowRecovery.Interrupt(w, broken: true);
			return true;
		}
		w.TruckClickTime = animationTime;
		w.ClickedTruckStage = w.RecoveryStage;
		return false;
	}

	private static float BrakingX(World w, double time)
	{
		float num = Math.Max(0f, Math.Min(1f, (float)(time - w.VehicleHeldSince) / 0.47f));
		return w.BrakeStartX + w.BrakeDirection * w.BrakeSpeed * 0.47f * (num - num * num * 0.5f);
	}

	private static float BrakePreviewX(World w)
	{
		if (w.HoldingVehicle)
			return BrakingX(w, w.AnimationTime);
		float blend = Smooth((float)(w.AnimationTime - w.BrakeRelease) / 0.26f);
		float destination = TrafficTowPair.Find(w, w.HeldVehicle)?.Position(w.HeldVehicle)
			?? w.VehicleCenters[w.HeldVehicle];
		return Mix(w.BrakeReleaseX, destination, blend);
	}

	internal static bool BrakePreviewHit(World w, PointF p)
	{
		if (!w.BrakeEnabled || !w.VehicleInteractive || !VehicleOptions.Use(w, 8192) ||
			w.VehicleCenters == null || w.HeldVehicle < 0 || w.HeldVehicle >= w.VehicleCenters.Length ||
			(!w.HoldingVehicle && w.AnimationTime - w.BrakeRelease >= 0.26))
			return false;

		float offset = (p.X - BrakePreviewX(w)) * w.BrakeDirection;
		bool collector = w.HeldVehicle == 32 && w.BrakePlowModel >= 2.5f;
		float halfWidth = VehicleWidth(w.HeldVehicle) * 0.5f;
		return offset >= (collector ? -171f : -halfWidth) && offset <= (collector ? 77f : halfWidth) &&
			p.Y >= w.BrakeStartY - 58f && p.Y <= w.BrakeStartY + 4f &&
			!VehicleOptions.Blocked(w.WindowCovers, p) && !VehicleOptions.Blocked(w.FullScreenCovers, p);
	}

	internal static bool PollBrake(World w)
	{
		if (!w.HoldingVehicle)
		{
			return false;
		}
		double animationTime = w.AnimationTime;
		if (!RoadLane.IsPressed(w))
		{
			w.HoldingVehicle = false;
			w.BrakeReleaseX = BrakingX(w, animationTime);
			w.BrakeRelease = animationTime;
			return false;
		}
		if (animationTime - w.VehicleHeldSince >= 0.47)
		{
			w.HoldingVehicle = false;
			w.BrakeEnabled = false;
			w.IncidentKind = 1;
			int heldVehicle = w.HeldVehicle;
			StartFromBrakePose(w, heldVehicle, BrakingX(w, animationTime));
		}
		return true;
	}

	internal static bool ShowBaseVehicle(World w, int id)
	{
		if (!w.BrakeEnabled || (w.HeldVehicle != id && !(w.BrakeTrafficTow?.Contains(id) ?? false)))
		{
			return true;
		}
		if (!w.HoldingVehicle && w.AnimationTime - w.BrakeRelease >= 0.26)
		{
			w.BrakeEnabled = false;
			return true;
		}
		return false;
	}

	internal static void PaintBrake(Graphics g, World w)
	{
		if (!w.BrakeEnabled || w.VehicleHits == null)
		{
			return;
		}
		int heldVehicle = w.HeldVehicle;
		if (!RoadTraffic.InRoadPass(w, w.BrakeDirection))
			return;
		if (!w.HoldingVehicle && w.AnimationTime - w.BrakeRelease >= 0.26)
		{
			w.BrakeEnabled = false;
			return;
		}
		float num = BrakePreviewX(w);
		float brakeDirection = w.BrakeDirection;
		IList plows = w.Plows;
		for (int i = 0; i < plows.Count; i++)
		{
			Surface ground = ((Snowplow)plows[i]).Ground;
			Rectangle bounds = ground.Bounds;
			float margin = w.BrakeTrafficTow.HasValue ? 220f : heldVehicle == 32 && w.BrakePlowModel >= 2.5f ? 175f : 90f;
			if (num < bounds.Left - margin || num > bounds.Right + margin || Math.Abs(bounds.Top - w.BrakeStartY) > 220f)
			{
				continue;
			}
			GraphicsState gstate = g.Save();
			try
			{
				g.SetClip(new Rectangle(bounds.Left, bounds.Top - 155, bounds.Width, 155), CombineMode.Intersect);
				Exclude(g, w.WindowCovers);
				Exclude(g, w.FullScreenCovers);
				float num2 = RoadTraffic.LaneY(VehicleOptions.FloorAt(w, ground, num), brakeDirection);
				if (w.BrakeTrafficTow is TrafficTowPair pair)
				{
					float shift = num - pair.Position(heldVehicle);
					float cargoX = pair.CargoX + shift;
					float towX = pair.TowX + shift;
					float cargoY = RoadTraffic.LaneY(VehicleOptions.FloorAt(w, ground, cargoX), pair.Direction);
					float towY = RoadTraffic.LaneY(VehicleOptions.FloorAt(w, ground, towX), pair.Direction);
					g.DrawLine(Pens.Goldenrod, cargoX + pair.Direction * VehicleOptions.CarWidth(pair.Cargo) * 0.46f,
						cargoY - 7f, towX - pair.Direction * VehicleOptions.CarWidth(pair.Tow) * 0.48f, towY - 7f);
					VehicleOptions.DrawUnit(g, pair.Cargo, cargoX, cargoY, pair.Direction, 0f, hazards: true);
					VehicleOptions.DrawUnit(g, pair.Tow, towX, towY, pair.Direction, 0f, brakeLights: w.HoldingVehicle);
				}
				else if (heldVehicle == 32)
					RoadLane.DrawIncidentPlow(g, num, RoadTraffic.LaneY(bounds.Top - 1f, brakeDirection), brakeDirection, 0f, 1f,
						w.BrakePlowModel, w.BrakePlowSnowLoad);
				else
					VehicleOptions.DrawUnit(g, heldVehicle == 21 ? -1 : heldVehicle, num, num2, brakeDirection,
						0f, brakeLights: w.HoldingVehicle);
				if (w.HoldingVehicle && heldVehicle == 32)
					DrawBrakeLights(g, w, num, RoadTraffic.LaneY(bounds.Top - 1f, brakeDirection), brakeDirection, heldVehicle);
			}
			finally
			{
				g.Restore(gstate);
			}
		}
	}

	private static void StartFromBrakePose(World w, int id, float x)
	{
		SceneState repeat = w.BrakeRescueScene;
		w.BrakeRescueScene = null;
		float y = RoadTraffic.FromLaneY(w.BrakeStartY, w.BrakeDirection);
		if (repeat != null && ExtraScenes.Restart(w, repeat, id, x, y, w.BrakeDirection))
			return;
		VehicleOptions.StartRescueAt(w, id, x, y,
			w.BrakeDirection, id == 32 ? w.BrakePlowModel : null, id == 32 ? w.BrakePlowSnowLoad : null,
			w.BrakeTrafficTow);
		w.BrakeTrafficTow = null;
	}

	private static void Exclude(Graphics g, IList covers)
	{
		for (int i = 0; i < covers.Count; i++)
		{
			g.ExcludeClip((Rectangle)covers[i]);
		}
	}
}

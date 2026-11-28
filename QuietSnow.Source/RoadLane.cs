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

internal static class RoadLane
{
	internal struct Obstacle
	{
		internal int Id;
		internal float X, Direction, Half, Speed;
	}

	internal static void TrackObstacle(Graphics g, World w, int id, float width)
	{
		if (!g.IsVisible(new RectangleF(-width / 2, -45f, width, 46f)))
			return;
		float[] pose;
		using (Matrix matrix = g.Transform)
			pose = matrix.Elements;
		TrackObstacle(w, id, pose[4], pose[0] < 0f ? -1f : 1f, width);
	}

	internal static void TrackObstacle(World w, int id, float x, float direction, float width)
	{
		float speed = 0;
		float closest = 70f;
		if (w.RoadObstacleFrameStep > 0.001f && w.RoadObstacleFrameStep < 0.5f)
		{
			foreach (Obstacle previous in w.PreviousRoadObstacles)
			{
				float distance = Math.Abs(x - previous.X);
				if (previous.Id != id || previous.Direction != direction || distance >= closest)
					continue;
				closest = distance;
				speed = Math.Max(0f, Math.Min(240f, (x - previous.X) * direction / w.RoadObstacleFrameStep));
			}
		}
		w.RoadObstacles.Add(new Obstacle { Id = id, X = x, Direction = direction, Half = width / 2, Speed = speed });
	}
	private const int Count = default(int);

	internal static void ButtonPressed(World w)
	{
		ExtraScenes.Pressed(w);
	}

	internal static void ButtonReleased(World w)
	{
		w.VehicleButtonDown = false;
	}

	internal static void KeepCapture(World w, bool capture)
	{
		if (!capture)
		{
			w.VehicleButtonDown = false;
		}
	}

	internal static bool IsPressed(World w)
	{
		if (!w.VehicleButtonDown)
		{
			return (Control.MouseButtons & MouseButtons.Left) != 0;
		}
		return true;
	}

	internal static float RealWidth(int id, float width)
	{
		return id switch
		{
			0 => 103f, 
			1 => 109f, 
			12 => 86f, 
			13 => 104f, 
			_ => width, 
		};
	}

	internal static float CollectSnow(float[] snow, int index)
	{
		float num = snow[index];
		return num - (snow[index] = Math.Max(Math.Min(num, 0.48f), num * 0.13f - 0.08f));
	}

	internal static void BeginFrame(World w)
	{
		var expired = w.PreviousRoadObstacles;
		w.PreviousRoadObstacles = w.RoadObstacles;
		w.RoadObstacles = expired;
		expired.Clear();
		w.RoadObstacleFrameStep = (float)(w.AnimationTime - w.RoadObstacleFrame);
		w.RoadObstacleFrame = w.AnimationTime;
		if (w.TrafficSeen == null)
		{
			w.TrafficSeen = new bool[32];
			w.TrafficPrevious = new bool[32];
			w.TrafficPassing = new bool[32];
			w.TrafficX = new float[32];
			w.TrafficBeforeX = new float[32];
			w.TrafficRaw = new float[32];
			w.TrafficSpeed = new float[32];
			w.TrafficBeforeSpeed = new float[32];
			w.TrafficFace = new float[32];
			w.TrafficBeforeFace = new float[32];
			w.TrafficHalf = new float[32];
			w.TrafficBeforeHalf = new float[32];
			w.TrafficTail = new float[32];
			w.TrafficBeforeTail = new float[32];
			w.TrafficLane = new float[32];
			w.TrafficDelta = new float[32];
			w.TrafficTime = new double[32];
		}
		Array.Copy(w.TrafficSeen, w.TrafficPrevious, 32);
		Array.Copy(w.TrafficX, w.TrafficBeforeX, 32);
		Array.Copy(w.TrafficSpeed, w.TrafficBeforeSpeed, 32);
		Array.Copy(w.TrafficFace, w.TrafficBeforeFace, 32);
		Array.Copy(w.TrafficHalf, w.TrafficBeforeHalf, 32);
		Array.Copy(w.TrafficTail, w.TrafficBeforeTail, 32);
		Array.Clear(w.TrafficSeen, 0, 32);
	}

	private static int GroupBase(int id)
	{
		if (id >= 3 && id <= 6)
		{
			return 3;
		}
		if (id >= 14 && id <= 17)
		{
			return 14;
		}
		return id;
	}

	private static float Nominal(int id)
	{
		switch (id)
		{
		case 21:
			return 77f;
		case 28:
			return 374f;
		case 2:
			return 205f;
		case 12:
			return 137f;
		case 13:
			return 129f;
		case 1:
			return 154f;
		case 0:
			return 148f;
		case 3:
		case 14:
			return 174f;
		case 20:
			return 137f;
		default:
			return 173f;
		}
	}

	private static float Move(float start, float aim, float reach)
	{
		return start + Math.Max(0f - reach, Math.Min(reach, aim - start));
	}

	private static float Dist(float x, float sign, float other)
	{
		return (other - x) * sign;
	}

	internal static bool CanOvertake(float faster, float slower, bool clear)
	{
		if (clear)
		{
			return faster >= Math.Max(5f, slower * 1.02f);
		}
		return false;
	}

	private static void CheckVehicle(float x, float sign, float other, float face, float speed, float tail, float half, ref float gap, ref float frontSpeed, ref float frontLimit, ref bool clear, float safeRange, float myFront)
	{
		float num = Dist(x, sign, other);
		if (face != sign)
		{
			if (num >= 0f - myFront - half && num - half <= safeRange)
			{
				clear = false;
			}
		}
		else if (!(num <= 0f))
		{
			float num2 = num - tail - myFront;
			if (!(num2 >= gap))
			{
				gap = num2;
				frontSpeed = speed;
				frontLimit = other - sign * (tail + myFront + 14f);
			}
		}
	}

	internal static void Plan(World w, int id, float raw, float dir, float width, bool drift)
	{
		if (w.TrafficSeen[id])
		{
			return;
		}
		double animationTime = w.AnimationTime;
		float num = width * 0.5f;
		bool flag = id == 3 || id == 14;
		float num2 = num + (float)(flag ? 420 : 0);
		float num3 = Nominal(id);
		float num4 = (float)(animationTime - w.TrafficTime[id]);
		float x = w.TrafficRaw[id];
		float num5 = w.TrafficX[id];
		if (w.TrafficPrevious[id] && num4 >= 0f && num4 < 0.001f && w.TrafficFace[id] == dir)
		{
			w.TrafficSeen[id] = true;
			return;
		}
		float num6 = Dist(x, dir, raw);
		bool flag2 = !w.TrafficPrevious[id] || num4 < 0.001f || num4 > 0.65f || w.TrafficFace[id] != dir || Math.Abs(num6) > Math.Max(80f, num3 * num4 * 3f);
		w.TrafficTime[id] = animationTime;
		w.TrafficSeen[id] = true;
		w.TrafficRaw[id] = raw;
		w.TrafficFace[id] = dir;
		w.TrafficHalf[id] = num;
		w.TrafficTail[id] = num2;
		if (flag2 || drift)
		{
			w.TrafficX[id] = raw;
			w.TrafficDelta[id] = 0f;
			w.TrafficLane[id] = 0f;
			w.TrafficSpeed[id] = (drift ? Math.Min(num3, Math.Max(0f, (num4 > 0.001f) ? (num6 / num4) : 0f)) : num3);
			w.TrafficPassing[id] = false;
			return;
		}
		float num7 = Math.Max(0f, Math.Min(num3 * 1.6f, num6 / num4));
		float num8 = Math.Min(num3 * 1.28f, num7);
		if (num7 < num3 * 0.2f)
		{
			float settled = Move(num5, raw, num4 * 37f);
			w.TrafficX[id] = settled;
			w.TrafficDelta[id] = settled - raw;
			w.TrafficLane[id] = Move(w.TrafficLane[id], 0f, num4 * 2.6f);
			w.TrafficSpeed[id] = num7;
			w.TrafficPassing[id] = false;
			return;
		}
		float gap = float.PositiveInfinity;
		float frontSpeed = num3;
		float frontLimit = raw;
		bool clear = true;
		float safeRange = 4f * width + (float)(flag ? 420 : 0);
		for (int i = 0; i < 32; i++)
		{
			if (i != id && w.TrafficPrevious[i])
			{
				CheckVehicle(num5, dir, w.TrafficBeforeX[i], w.TrafficBeforeFace[i], w.TrafficBeforeSpeed[i], w.TrafficBeforeTail[i], w.TrafficBeforeHalf[i], ref gap, ref frontSpeed, ref frontLimit, ref clear, safeRange, num);
			}
		}
		IList plows = w.Plows;
		for (int j = 0; j < plows.Count; j++)
		{
			Snowplow snowplow = (Snowplow)plows[j];
			if (snowplow.Active)
			{
				float num9 = ((Math.Abs(snowplow.Travel) > 2f) ? 148 : 65);
				CheckVehicle(num5, dir, snowplow.X, (!(snowplow.Travel < 0f)) ? 1 : (-1), (Math.Abs(snowplow.Travel) > 2f) ? 73 : 87, num9, num9, ref gap, ref frontSpeed, ref frontLimit, ref clear, safeRange, num);
			}
		}
		foreach (Obstacle active in w.PreviousRoadObstacles)
		{
			if (active.Id != id && GroupBase(active.Id) != id)
				CheckVehicle(num5, dir, active.X, active.Direction, active.Speed, active.Half, active.Half,
					ref gap, ref frontSpeed, ref frontLimit, ref clear, safeRange, num);
		}
		bool flag3 = w.TrafficPassing[id];
		if (!flag3 && gap >= -10f && gap < 74f && CanOvertake(num8, frontSpeed, clear))
		{
			flag3 = true;
		}
		if (flag3 && float.IsPositiveInfinity(gap))
		{
			bool flag4 = true;
			for (int k = 0; k < 32; k++)
			{
				if (k != id && w.TrafficPrevious[k] && w.TrafficBeforeFace[k] == dir)
				{
					float num10 = Dist(num5, dir, w.TrafficBeforeX[k]);
					if (num10 <= 0f && num10 > 0f - (num2 + w.TrafficBeforeHalf[k] + 27f))
					{
						flag4 = false;
						break;
					}
				}
			}
			if (flag4)
			{
				for (int l = 0; l < plows.Count; l++)
				{
					Snowplow snowplow2 = (Snowplow)plows[l];
					if (snowplow2.Active && (float)((!(snowplow2.Travel < 0f)) ? 1 : (-1)) == dir)
					{
						float num11 = Dist(num5, dir, snowplow2.X);
						if (num11 <= 0f && num11 > 0f - (num2 + (float)((Math.Abs(snowplow2.Travel) > 2f) ? 148 : 65) + 27f))
						{
							flag4 = false;
							break;
						}
					}
				}
			}
			if (flag4)
			{
					foreach (Obstacle active in w.PreviousRoadObstacles)
					{
						float distance = Dist(num5, dir, active.X);
						if (active.Direction == dir && distance <= 0f && distance > -(num2 + active.Half + 27f))
						{
							flag4 = false;
							break;
						}
					}
				}
				if (flag4)
				{
				flag3 = false;
			}
		}
		if (flag3 && !clear && w.TrafficLane[id] < 0.36f && gap > 5f)
		{
			flag3 = false;
		}
		float num12 = Move(w.TrafficLane[id], flag3 ? 1 : 0, num4 * 2.3f);
		float num13 = num8;
		if (flag3 && num12 > 0.42f)
		{
			num13 = Math.Min(num8 * 1.14f, num8 + 19f);
		}
		else if (gap < 114f)
		{
			num13 = Math.Max(0f, Math.Min(num8, frontSpeed + (gap - 22f) * 2.1f));
		}
		float num14 = Dist(num5, dir, raw);
		if (!flag3 && gap >= 114f)
		{
			num13 += Math.Max((0f - num8) * 0.28f, Math.Min(num8 * 0.13f, num14 * 0.72f));
		}
		num13 = Move(w.TrafficSpeed[id], num13, num4 * (float)((num13 < w.TrafficSpeed[id]) ? 355 : 145));
		float num15 = num5 + dir * num13 * num4;
		if (!flag3 && gap >= 0f && gap < 114f && Dist(num5, dir, frontLimit) >= 0f && Dist(num15, dir, frontLimit) < 0f)
		{
			num15 = frontLimit;
		}
		w.TrafficX[id] = num15;
		w.TrafficDelta[id] = num15 - raw;
		w.TrafficSpeed[id] = Math.Max(0f, Dist(num5, dir, num15) / num4);
		w.TrafficLane[id] = num12;
		w.TrafficPassing[id] = flag3;
	}

	private static Surface FindGround(World w, float x, float y)
	{
		IList plows = w.Plows;
		Surface result = null;
		float num = 160f;
		for (int i = 0; i < plows.Count; i++)
		{
			Surface ground = ((Snowplow)plows[i]).Ground;
			Rectangle bounds = ground.Bounds;
			if (!(x < (float)(bounds.Left - 72)) && !(x > (float)(bounds.Right + 72)))
			{
				float num2 = Math.Abs(y - (float)bounds.Top);
				if (!(num2 >= num))
				{
					result = ground;
					num = num2;
				}
			}
		}
		return result;
	}

	internal static float VisibilityX(World w, int id, float x, float direction)
	{
		if (w.TrafficPrevious == null || id < 0 || id >= w.TrafficPrevious.Length ||
			!w.TrafficPrevious[id] || w.TrafficFace[id] != direction ||
			Math.Abs(x - w.TrafficRaw[id]) > 90f)
			return x;
		return x + w.TrafficDelta[id];
	}

	internal static void Adjust(Graphics g, World w, int id, float width, float spriteX)
	{
		if (w.ScriptedVehiclePose || w.TrafficSeen == null || id < 0 || id >= 32)
		{
			return;
		}
		float[] elements;
		using (Matrix matrix = g.Transform)
		{
			elements = matrix.Elements;
		}
		float num = ((!(elements[0] < 0f)) ? 1 : (-1));
		float num2 = elements[4] + spriteX * elements[0];
		float num3 = elements[5] + spriteX * elements[1];
		Surface surface = FindGround(w, num2, num3);
		if (surface == null)
		{
			return;
		}
		int num4 = GroupBase(id);
		bool flag = num4 == 3 || num4 == 14;
		bool flag2 = (num4 == 7 || flag) && w.AnimationTime <= w.DriftUntil + 0.12 && Math.Abs(w.DriftX - num2) < 230f;
		float num5 = num2 + (flag ? ((float)((id - num4) * 140) * num) : 0f);
		if ((flag2 && w.TrafficSeen[num4]) || (w.TrafficSeen[num4] && Math.Abs(w.TrafficDelta[num4]) > 2f && Math.Abs(num5 - w.TrafficX[num4]) < 1.5f))
		{
			return;
		}
		Plan(w, num4, num5, num, width, flag2);
		if (!flag2)
		{
			float num6 = w.TrafficDelta[num4];
			float num7 = w.TrafficLane[num4] * (num > 0f ? -RoadTraffic.LaneSpacing : RoadTraffic.LaneSpacing);
			float x = num2 + num6;
			num7 += AxleFloor(w, surface, x, width, out float pitch) - VehicleOptions.FloorAt(w, surface, num2);
			if (Math.Abs(num6) > 0.015f || Math.Abs(num7) > 0.015f)
			{
				g.TranslateTransform(num6, num7, MatrixOrder.Append);
			}
			if (Math.Abs(pitch) > 0.025f && Math.Abs(spriteX) < 0.01f)
				g.RotateTransform(pitch * num);
		}
	}

	internal static float LaneChange(World w, int id) => w.TrafficLane?[GroupBase(id)] ?? 0f;

	internal static float AxleFloor(World w, Surface ground, float x, float width, out float pitch)
	{
		float axle = width * 0.3f;
		float left = VehicleOptions.FloorAt(w, ground, x - axle);
		float right = VehicleOptions.FloorAt(w, ground, x + axle);
		pitch = (float)(Math.Atan2(right - left, 2f * axle) * 180.0 / Math.PI);
		pitch = Math.Max(-14f, Math.Min(14f, pitch));
		return (left + right) * 0.5f;
	}

	private static float Ease(float x)
	{
		x = Math.Max(0f, Math.Min(1f, x));
		return x * x * (3f - 2f * x);
	}

	private static float Roll(float dt, float speed)
	{
		if (dt <= 0f)
		{
			return 0f;
		}
		return speed * ((dt < 1.5f) ? (dt * dt / 3f) : (dt - 0.75f));
	}

	internal static float SlowApproach(float distance, float span)
	{
		return Math.Max(0f, distance / 145f - span);
	}

	internal static float TowDelay(World w)
	{
		if (w.ManualCar < 0)
		{
			return 0f;
		}
		float manualDirection = w.ManualDirection;
		if (w.RecoveryStage == 1)
		{
			return SlowApproach(WinterMotion.EnterFromBehind(w, w.RecoveryStoppedX + manualDirection * 166f, manualDirection), 4.8f);
		}
		if (w.RecoveryStage == 0)
		{
			return SlowApproach(WinterMotion.EnterFromBehind(w, w.ManualX + manualDirection * 132f, manualDirection), 4.9f);
		}
		return 0f;
	}

	internal static float RecoveryDistance(World w)
	{
		float num = w.ManualX;
		float num2 = ((!(w.ManualDirection < 0f)) ? 1 : (-1));
		IList plows = w.Plows;
		for (int i = 0; i < plows.Count; i++)
		{
			Rectangle bounds = ((Snowplow)plows[i]).Ground.Bounds;
			num = ((num2 > 0f) ? Math.Max(num, bounds.Right) : Math.Min(num, bounds.Left));
		}
		return Math.Abs(num - w.ManualX) + 310f;
	}

	internal static bool TrackPlow(World w, Snowplow plow)
	{
		if (ExtraScenes.Reserved(w, 32))
		{
			return false;
		}
		Rectangle bounds = plow.Ground.Bounds;
		float x = plow.X;
		float num = ((!(plow.Travel < 0f)) ? 1 : (-1));
		if (w.VehicleHits == null || w.VehicleHits.Length <= 32 || x < (float)bounds.Left || x >= (float)bounds.Right)
		{
			return true;
		}
		bool collector = Math.Abs(plow.Travel) >= 2.5f;
		float left = collector ? (num > 0f ? -171f : -77f) : -65f;
		float width = collector ? 248f : 130f;
		w.VehicleHits[32] = new RectangleF(x + left, bounds.Top - 61, width, 64f);
		w.VehicleCenters[32] = x;
		w.VehicleFeet[32] = bounds.Top - 1;
		w.VehicleFaces[32] = num;
		w.VisiblePlowModel = Math.Abs(plow.Travel);
		w.VisiblePlowSnowLoad = w.RouteLoad;
		return WinterMotion.ShowBaseVehicle(w, 32);
	}

	internal static bool PausePlow(World w)
	{
		if (!ExtraScenes.Reserved(w, 32))
		{
			return false;
		}
		IList plows = w.Plows;
		for (int i = 0; i < plows.Count; i++)
		{
			((Snowplow)plows[i]).Active = false;
		}
		return true;
	}

	internal static void DrawIncidentPlow(Graphics g, float x, float y, float sign, float angle,
		float scale, float model, float snowLoad)
	{
		GraphicsState gstate = g.Save();
		try
		{
			g.TranslateTransform(x, y);
			g.ScaleTransform(scale, 1f);
			g.RotateTransform(angle);
			Painter.DrawPlowModel(g, Math.Max(1f, model) * sign, 0, snowLoad, 0);
		}
		finally
		{
			g.Restore(gstate);
		}
	}

	internal static bool TowStuck(Graphics g, World w, Surface s, float dir)
	{
		if (w.IncidentKind != 1)
		{
			return false;
		}
		float t = (float)(w.AnimationTime - w.ManualSince);
		float num = w.ManualX + dir * 130f;
		float num2 = WinterMotion.EnterFromBehind(w, num, dir);
		float num3 = WinterMotion.PauseApproach(t, 2.1f, 5.25f, SlowApproach(num2, 5.25f));
		float num4 = 76f * Ease((num3 - 8.1f) / 3.6f);
		float num5 = Roll(num3 - 12.5f, 68f);
		float num6 = num - dir * num2 * (1f - Ease((num3 - 2.1f) / 5.25f)) + dir * (num4 + num5);
		float num7 = w.ManualX + dir * (num4 + num5 + (float)Math.Sin(num3 * 15f) * 2.5f * (1f - Ease(num3 / 2.4f)));
		float num8 = VehicleOptions.FloorAt(w, s, num7);
		float num9 = VehicleOptions.FloorAt(w, s, num6);
		if (num3 >= 2.1f && num6 > (float)(s.Bounds.Left - 130) && num6 < (float)(s.Bounds.Right + 130))
		{
			VehicleOptions.DrawUnit(g, -1, num6, num9, dir, 0f, 1f);
			if (num6 >= (float)s.Bounds.Left && num6 < (float)s.Bounds.Right)
			{
				w.RecoveryTargetX = num6;
				w.RecoveryTargetLoaded = false;
				w.RecoveryTarget = new RectangleF(num6 - 65f, RoadTraffic.LaneY(num9, dir) - 46f, 130f, 48f);
				w.RecoveryCargoX = num7;
				w.RecoveryCargoLift = 0f;
			}
		}
		if (num3 >= 8f && num6 > (float)(s.Bounds.Left - 180) && num6 < (float)(s.Bounds.Right + 180))
		{
			g.DrawLine(Pens.Goldenrod, num7 + dir * 45f, num8 - 6f, num6 - dir * 58f, num9 - 9f);
		}
		VehicleOptions.DrawUnit(g, w.ManualCar, num7, num8, dir, 0f, hazards: num3 > 12.5f,
			repeatable: num3 < 2.1f);
		return true;
	}

	internal static void HeavyStuck(Graphics g, World w, Surface s, float dir, float small, float smallY, float t, float departure, ref float x, ref float y)
	{
		if (w.IncidentKind == 1)
		{
			float recoveryCargoX = w.RecoveryCargoX;
			float num = Ease((t - departure + 2.2f) / 2.2f);
			x = recoveryCargoX + (small - dir * 130f - recoveryCargoX) * num;
			y = VehicleOptions.FloorAt(w, s, x);
			if (t >= departure - 1.6f)
			{
				g.DrawLine(Pens.Goldenrod, x + dir * 44f, y - 7f, small - dir * 60f, smallY - 8f);
			}
		}
	}

	internal static void SetAssistDamage(World w, bool broken)
	{
		if (w.DispatchClickable && w.RecoveryStage == 0)
		{
			w.DispatchBroken = broken;
		}
	}

	internal static bool PairWithoutLoad(Graphics g, World w, Surface s, int id, float start, float sign, float t)
	{
		if ((id == w.ManualCar) ? (w.IncidentKind != 1) : w.DispatchBroken)
		{
			return false;
		}
		float num = start + sign * 132f;
		float num2 = WinterMotion.EnterFromBehind(w, num, sign);
		float num3 = Math.Max(4.8f, num2 / 145f);
		float num4 = num3 + 3.8f;
		float num5 = 43f * Ease((t - num3 - 1.2f) / 2.3f) + Roll(t - num4, 62f);
		float num6 = num - sign * num2 * (1f - Ease((t - 0.6f) / num3)) + sign * num5;
		float num7 = start + sign * num5;
		float num8 = RoadTraffic.LaneY(VehicleOptions.FloorAt(w, s, num7), sign);
		float num9 = RoadTraffic.LaneY(VehicleOptions.FloorAt(w, s, num6), sign);
		if (t >= 0.6f)
		{
			VehicleOptions.DrawUnit(g, -1, num6, num9, sign, 0f, 1f);
		}
		if (t >= num3 + 1f)
		{
			g.DrawLine(Pens.Goldenrod, num7 + sign * 44f, num8 - 7f, num6 - sign * 57f, num9 - 9f);
		}
		VehicleOptions.DrawUnit(g, id, num7, num8, sign, 0f, hazards: t > num4);
		return true;
	}

	internal static void PhoneCall(Graphics g, World w, Surface s)
	{
		int manualCar = w.ManualCar;
		if (manualCar < 0)
		{
			return;
		}
		switch (manualCar)
		{
		case 13:
			if (w.IncidentKind == 2)
			{
				break;
			}
			goto default;
		default:
		{
			if ((manualCar >= 3 && manualCar <= 6) || (w.RecoveryStage != 0 && w.RecoveryStage != 4))
			{
				break;
			}
			float num = (float)(w.AnimationTime - ((w.RecoveryStage == 4) ? w.RecoveryStageTime : w.ManualSince));
			if (num < 0.35f || num >= 3.42f)
			{
				break;
			}
			float num2 = ((w.RecoveryStage == 4) ? w.DispatchFacing : w.ManualDirection);
			float num3 = ((w.RecoveryStage == 4) ? w.DispatchX : w.ManualX);
				int callerVehicle = w.RecoveryStage == 4 ? w.DispatchVehicle : manualCar;
				float width = callerVehicle == 21 || callerVehicle == 32
					? 130f : RealWidth(callerVehicle, VehicleOptions.CarWidth(callerVehicle));
				float walkingProgress = Ease((num - 0.35f) / 0.92f) * (1f - Ease((num - 2.45f) / 0.92f));
				float num4 = num3 - num2 * (21f + (width * 0.5f + 33f - 21f) * walkingProgress);
			Rectangle bounds = s.Bounds;
			if (num4 < (float)(bounds.Left - 45) || num4 > (float)(bounds.Right + 45))
			{
				break;
			}
			GraphicsState gstate = g.Save();
			try
			{
				g.SetClip(new Rectangle(bounds.Left, bounds.Top - 115, bounds.Width, 115), CombineMode.Intersect);
				float y = RoadTraffic.LaneY(VehicleOptions.FloorAt(w, s, num4), num2);
					bool calling = num >= 1.27f && num < 2.45f;
					RallyCar.DrawGolfDriver(g, num4, y, num < 1.27f ? -num2 : num2,
						calling, calling ? 0f : 2f * (float)Math.Sin(num * 13f));
				break;
			}
			finally
			{
				g.Restore(gstate);
			}
		}
		case 20:
		case 28:
			break;
		}
	}
}

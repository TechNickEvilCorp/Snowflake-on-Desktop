using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace WinterDesktop;

internal static class SubaruRecovery
{
	private const float SpinEnd = 1.65f;
	private const float RockLeg = 1.08f;
	private const float EscapeStart = SpinEnd + 6 * RockLeg;
	private static readonly float[] RockStops = { 0, -20, 8, -31, 13, -30, 0 };
	private const float ExitSpeed = 145f;
	private static readonly Brush powder = new SolidBrush(Color.FromArgb(124, 223, 241, 255));
	private static readonly Brush snow = new SolidBrush(Color.FromArgb(226, 246, 251, 255));

	internal static bool Applies(World w) => w.ManualCar == 7 && w.IncidentKind == 1;

	internal static double Duration(World w) => EscapeStart + 1 + RoadLane.RecoveryDistance(w) / ExitSpeed;

	private static float Ease(float t)
	{
		t = Math.Max(0, Math.Min(1, t));
		return t * t * (3 - 2 * t);
	}

	internal static float Distance(float age)
	{
		if (age < SpinEnd)
			return 1.2f * Ease(age / 0.3f) * (1 - Ease((age - 1.2f) / 0.45f)) * (float)Math.Sin(age * 13);
		if (age < EscapeStart)
		{
			float leg = (age - SpinEnd) / RockLeg;
			int i = Math.Min(RockStops.Length - 2, (int)leg);
			return RockStops[i] + (RockStops[i + 1] - RockStops[i]) * Ease(leg - i);
		}

		float exitTime = age - EscapeStart;
		const float ramp = 1.45f;
		return ExitSpeed * (exitTime < ramp ? exitTime * exitTime / (2 * ramp) : exitTime - ramp / 2);
	}

	internal static float SnowDirection(float emitted, float facing)
	{
		if (emitted < SpinEnd || emitted >= EscapeStart)
			return -facing;
		int leg = Math.Min(RockStops.Length - 2, (int)((emitted - SpinEnd) / RockLeg));
		return RockStops[leg + 1] < RockStops[leg] ? facing : -facing;
	}

	internal static void Draw(Graphics g, World w, Surface surface)
	{
		float age = Math.Max(0, (float)(w.AnimationTime - w.ManualSince));
		float sign = w.ManualDirection < 0 ? -1 : 1;
		float x = w.ManualX + sign * Distance(age);
		Rectangle bounds = surface.Bounds;
		if (x < bounds.Left - 175 || x > bounds.Right + 175)
			return;

		var state = g.Save();
		try
		{
			g.SetClip(new Rectangle(bounds.Left, bounds.Top - 155, bounds.Width, 155), CombineMode.Intersect);
			float y = RoadTraffic.LaneY(VehicleOptions.FloorAt(w, surface, x), sign);
			float traction = 1 - Ease((age - EscapeStart - 0.5f) / 1.25f);
			float kick = Distance(age + 0.06f) - Distance(Math.Max(0, age - 0.06f));
			float pitch = -sign * Math.Max(-5, Math.Min(5, kick * 0.55f)) * traction;
			float phase = Math.Min(age, EscapeStart + 0.65f) * 37f + Distance(age) / 6f;
			VehicleOptions.DrawUnit(g, 7, x, y, sign, pitch, 1f, phase, repeatable: true);
			DrawSnow(g, w, surface, age, sign, traction);
		}
		finally { g.Restore(state); }
	}

	private static void DrawSnow(Graphics g, World w, Surface surface, float age, float sign, float traction)
	{
		if (traction <= 0f)
			return;

		for (int axle = 0; axle < 2; axle++)
		{
			float wheelOffset = (axle == 0 ? -29f : 29f) * sign;
			for (int i = 0; i < 38; i++)
			{
				float lifetime = 0.40f + (i % 5) * 0.048f;
				float flight = (age / lifetime + i * 0.618034f + axle * 0.17f) % 1f;
				float emitted = age - flight * lifetime;
				if (emitted < 0)
					continue;

				float source = w.ManualX + sign * Distance(emitted) + wheelOffset;
				float throwDirection = SnowDirection(emitted, sign);
				float x = source + throwDirection * flight * (25 + (i % 8) * 9);
				float ground = RoadTraffic.LaneY(VehicleOptions.FloorAt(w, surface, source), sign);
				float y = ground - 2 - (i % 3) * 2 - flight * (1 - flight) * (85 + (i % 7) * 24);
				float size = (1.1f + (i % 6) * 0.63f) * traction * (1 - flight * 0.55f);
				g.FillEllipse(i % 4 == 0 ? snow : powder, x, y, size * 1.6f, size);
			}
		}
	}
}

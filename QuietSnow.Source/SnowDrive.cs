using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace WinterDesktop;

internal sealed class SnowDrive
{
	private enum Phase { Driving, Spinning, Calling, Approach, Towing }
	private const int Car = 20;
	private const float Axle = 26f;
	private Surface ground;
	private float x, limit, entrance, clearedUntil, age, wheel, frontWheel, pitch, lift, helperX;
	private double nextAutomatic = 120;
	private Phase phase;
	private bool pickup;
	private int drives;

	internal void Clear(double time)
	{
		ground = null;
		nextAutomatic = time + 120;
	}

	internal bool Start(World world, bool demo, Point cursor)
	{
		if (ground != null)
			return false;
		float best = 0;
		foreach (Snowplow plow in world.Plows)
		{
			if (!world.DisplayAllows(plow.Screen, 1))
				continue;
			Surface candidate = plow.Ground;
			Rectangle bounds = candidate.Bounds;
			var lanes = new List<Rectangle> { new Rectangle(bounds.Left, bounds.Top - 108, bounds.Width, 108) };
			foreach (Rectangle cover in world.WindowCovers)
				Subtract(lanes, cover);
			foreach (Rectangle cover in world.FullScreenCovers)
				Subtract(lanes, cover);
			foreach (Rectangle lane in lanes)
			{
				if (lane.Width < 620 || (!demo && (!candidate.Accumulates || !HasDrift(candidate, lane))))
					continue;
				float score = lane.Width + (demo && cursor.X >= lane.Left && cursor.X < lane.Right &&
					Math.Abs(cursor.Y - bounds.Top) < 1600 ? 5000 : 0);
				if (score <= best)
					continue;
				best = score;
				ground = candidate;
				entrance = lane.Left;
				limit = lane.Right;
			}
		}
		if (ground == null)
			return false;
		x = entrance + 44;
		phase = Phase.Driving;
		pickup = drives++ % 2 != 0;
		age = pitch = lift = wheel = frontWheel = 0;
		clearedUntil = entrance;
		nextAutomatic = world.AnimationTime + 120;
		if (demo && ground.Accumulates)
		{
			float span = limit - entrance;
			AddDrift(entrance + span * 0.32f, 39f, 8f);
			AddDrift(entrance + span * 0.51f, 46f, 19f);
			AddDrift(entrance + span * 0.72f, 60f, 34f);
		}
		return true;
	}

	private static bool HasDrift(Surface surface, Rectangle lane)
	{
		for (float x = lane.Left + 100; x < lane.Right - 100; x += 42)
			if (surface.HeightAt(x) >= 7f)
				return true;
		return false;
	}

	private static void Subtract(List<Rectangle> lanes, Rectangle cover)
	{
		for (int i = lanes.Count - 1; i >= 0; i--)
		{
			Rectangle lane = lanes[i];
			if (!lane.IntersectsWith(cover))
				continue;
			lanes.RemoveAt(i);
			if (cover.Left > lane.Left)
				lanes.Add(Rectangle.FromLTRB(lane.Left, lane.Top, cover.Left, lane.Bottom));
			if (cover.Right < lane.Right)
				lanes.Add(Rectangle.FromLTRB(cover.Right, lane.Top, lane.Right, lane.Bottom));
		}
	}

	private void AddDrift(float center, float radius, float height)
	{
		float[] snow = ground.Snow;
		for (int i = 0; i < snow.Length; i++)
		{
			float distance = Math.Abs(ground.Bounds.Left + i * ground.Bounds.Width / (float)(snow.Length - 1) - center);
			if (distance < radius)
				snow[i] = Math.Max(snow[i], height * (0.5f + 0.5f * (float)Math.Cos(distance / radius * Math.PI)));
		}
	}

	internal static (float Rear, float Front, float Ahead) Sample(Surface surface, float position) =>
		(surface.HeightAt(position - Axle), surface.HeightAt(position + Axle), surface.HeightAt(position + Axle + 15));

	internal void Step(World world, float dt)
	{
		if (ground != null && !world.Surfaces.Contains(ground))
			ground = null;
		if (ground == null)
		{
			if (world.AnimationTime >= nextAutomatic && VehicleOptions.Use(world, 1024))
			{
				nextAutomatic = world.AnimationTime + 12;
				Start(world, false, Point.Empty);
			}
			return;
		}
		age += dt;
		var snow = Sample(ground, x);
		float depth = Math.Max(snow.Rear, Math.Max(snow.Front, snow.Ahead));
		float target = (float)(Math.Atan2(snow.Rear - snow.Front, 2 * Axle) * 180 / Math.PI);
		float blend = Math.Min(1f, dt * 8);
		pitch += (Math.Max(-18f, Math.Min(18f, target)) - pitch) * blend;
		lift += ((snow.Front + snow.Rear) * 0.5f - lift) * blend;

		float speed = 0;
		switch (phase)
		{
		case Phase.Driving:
			if (x >= clearedUntil && depth >= 14f)
				Enter(depth >= 26f ? Phase.Calling : Phase.Spinning);
			else
				speed = 116f - Math.Min(13f, depth) * 5.5f;
			break;
		case Phase.Spinning:
			wheel += dt * 41f;
			Compress(x - Axle, dt * 2.6f);
			if (age >= 1.6f)
			{
				clearedUntil = x + 96f;
				Enter(Phase.Driving);
			}
			break;
		case Phase.Calling:
			if (age >= 3.1f)
			{
				helperX = entrance - 68f;
				Enter(Phase.Approach);
			}
			break;
		case Phase.Approach:
			helperX = Math.Min(x + 116f, helperX + dt * 160f);
			if (helperX >= x + 116f && age >= 1.25f)
				Enter(Phase.Towing);
			break;
		case Phase.Towing:
			speed = Math.Min(82f, age * 70f);
			helperX = x + 116f;
			Compress(helperX - 28f, dt * 4);
			Compress(helperX + 23f, dt * 4);
			break;
		}
		x += speed * dt;
		wheel += speed * dt / 5f;
		frontWheel += speed * dt / 5f;
		if (speed > 0)
		{
			Compress(x - Axle, dt * 4);
			Compress(x + Axle, dt * 4);
		}
		if (x >= limit + 56f)
			ground = null;
	}

	private void Enter(Phase next)
	{
		phase = next;
		age = 0;
	}

	private void Compress(float position, float amount)
	{
		if (!ground.Accumulates)
			return;
		float scale = (ground.Snow.Length - 1f) / ground.Bounds.Width;
		int first = Math.Max(0, (int)Math.Ceiling((position - 7f - ground.Bounds.Left) * scale));
		int last = Math.Min(ground.Snow.Length - 1, (int)((position + 7f - ground.Bounds.Left) * scale));
		for (int i = first; i <= last; i++)
			ground.Snow[i] = Math.Max(0f, ground.Snow[i] - amount);
	}

	internal void Draw(Graphics g, World world)
	{
		if (ground == null)
			return;
		GraphicsState saved = g.Save();
		try
		{
			g.SetClip(RectangleF.FromLTRB(entrance, ground.Bounds.Top - 135, limit, ground.Bounds.Top), CombineMode.Intersect);
			RallyCar.ClipWindows(g, world);
			var contact = Sample(ground, x);
			float axleHeight = (contact.Rear + contact.Front) * 0.5f;
			float y = ground.Bounds.Top - 1 -
				Math.Max(axleHeight - 2f, Math.Min(axleHeight + 2f, lift));
			bool carLayer = RoadTraffic.InRoadPass(world, 1f);
			if (phase == Phase.Approach || phase == Phase.Towing)
			{
				float helperY = ground.Bounds.Top - 2 -
					(ground.HeightAt(helperX - 26f) + ground.HeightAt(helperX + 26f)) * 0.5f;
				if (phase == Phase.Towing && carLayer)
					g.DrawLine(Pens.Goldenrod, x + 40, y - 8, helperX - 34, helperY - 8);
				float offset = phase == Phase.Approach
					? Clamp01((helperX - x + 185) / 70f) * Clamp01((x + 116 - helperX) / 36f)
					: 0f;
				if (RoadTraffic.InRoadPass(world, 1f, offset))
				{
					helperY -= RoadTraffic.LaneSpacing * offset;
					if (g.IsVisible(new RectangleF(helperX - 47f, helperY - 52f, 94f, 52f)))
						RoadLane.TrackObstacle(world, -2, helperX, 1f, 94f);
					if (pickup)
						DrawPickup(g, helperX, helperY);
					else
						DrawTractor(g, helperX, helperY, world.AnimationTime);
				}
			}
			if (!carLayer)
				return;
			if (phase == Phase.Spinning)
			{
				using var brush = new SolidBrush(Color.White);
				for (int i = 0; i < 15; i++)
				{
					float part = (age * 2.7f + i * 0.137f) % 1f;
					brush.Color = Color.FromArgb((int)(205f * (1 - part)), 235, 245, 255);
					float size = 2f + 4f * part;
					g.FillEllipse(brush, x - Axle - part * (22f + i % 5 * 8f),
						y - 4f - 87f * part * (1 - part), size, size);
				}
			}
			if (phase == Phase.Calling)
			{
				float walk = Math.Min(1f, Math.Min(age, 3.1f - age) / 0.7f);
				float driverX = x - 20f - walk * 43f;
				RallyCar.DrawGolfDriver(g, driverX, VehicleOptions.FloorAt(world, ground, driverX),
					1f, age >= 0.7f && age <= 2.4f, (float)Math.Sin(age * 12) * 2f);
			}
			VehicleOptions.DrawUnit(g, Car, x, y, 1f, pitch, wheelPhase: wheel, frontWheelPhase: frontWheel,
				hazards: phase == Phase.Calling || phase == Phase.Approach);
		}
		finally { g.Restore(saved); }
	}

	private static float Clamp01(float value) => Math.Max(0f, Math.Min(1f, value));

	private static void DrawTractor(Graphics g, float x, float y, double time)
	{
		using var body = new SolidBrush(Color.FromArgb(211, 137, 37));
		using var glass = new SolidBrush(Color.FromArgb(111, 160, 170));
		g.FillRectangle(body, x - 36, y - 28, 75, 16);
		g.FillRectangle(body, x - 31, y - 52, 29, 32);
		g.FillRectangle(glass, x - 26, y - 48, 18, 19);
		g.FillRectangle(Brushes.DarkSlateGray, x + 16, y - 42, 4, 16);
		g.FillRectangle(Brushes.Gold, x - 15, y - 56, 7, 4);
		foreach (var tire in new[] { (X: x - 22, R: 16f), (X: x + 24, R: 11f) })
		{
			g.FillEllipse(Brushes.Black, tire.X - tire.R, y - 2 * tire.R, 2 * tire.R, 2 * tire.R);
			g.FillEllipse(Brushes.DimGray, tire.X - tire.R * 0.59f, y - tire.R * 1.59f, tire.R * 1.18f, tire.R * 1.18f);
			float spoke = (float)(time * 8);
			g.DrawLine(Pens.LightGray, tire.X, y - tire.R, tire.X + (float)Math.Cos(spoke) * tire.R * 0.52f,
				y - tire.R + (float)Math.Sin(spoke) * tire.R * 0.52f);
		}
	}

	private static void DrawPickup(Graphics g, float x, float y)
	{
		using var red = new SolidBrush(Color.FromArgb(172, 38, 40));
		using var glass = new SolidBrush(Color.FromArgb(139, 168, 182));
		g.FillPolygon(red, new[] { new PointF(x - 46, y - 26), new PointF(x - 9, y - 26),
			new PointF(x - 4, y - 44), new PointF(x + 21, y - 44), new PointF(x + 33, y - 27),
			new PointF(x + 47, y - 24), new PointF(x + 47, y - 9), new PointF(x - 46, y - 9) });
		g.FillPolygon(glass, new[] { new PointF(x - 2, y - 40), new PointF(x + 19, y - 40),
			new PointF(x + 28, y - 28), new PointF(x - 5, y - 28) });
		g.FillRectangle(Brushes.MistyRose, x + 41, y - 22, 6, 3);
		foreach (float axle in new[] { x - 28, x + 27 })
		{
			g.FillEllipse(Brushes.Black, axle - 10, y - 20, 20, 20);
			g.FillEllipse(Brushes.SlateGray, axle - 5, y - 15, 10, 10);
		}
	}
}

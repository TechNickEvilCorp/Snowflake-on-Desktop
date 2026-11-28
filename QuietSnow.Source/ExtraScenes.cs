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

internal static class ExtraScenes
{
	private static bool SameVehicle(int a, int b)
	{
		int group = ExtraTraffic.DriftGroupStart(a);
		return a == b || (group >= 0 && group == ExtraTraffic.DriftGroupStart(b));
	}

	private static bool SceneUsesPatrolSlot(SceneState scene) =>
		scene.ManualCar >= 0 && scene.ManualCar != 32 && scene.RecoveryStage >= 1 && scene.RecoveryStage <= 3;

	internal static bool Reserved(World w, int id)
	{
		if (id == 21 && (SceneUsesPatrolSlot(w.ActiveScene) || w.ConcurrentScenes.Exists(SceneUsesPatrolSlot)))
			return true;
		if (SceneHasVehicle(w.ActiveScene, id))
		{
			return true;
		}
		var concurrentScenes = w.ConcurrentScenes;
		if (concurrentScenes == null)
		{
			return false;
		}
		for (int i = 0; i < concurrentScenes.Count; i++)
		{
			SceneState sceneState = concurrentScenes[i];
			if (SceneHasVehicle(sceneState, id))
			{
				return true;
			}
		}
		return false;
	}

	private static bool SceneHasVehicle(SceneState scene, int id) =>
		scene.ManualCar >= 0 && (SameVehicle(scene.ManualCar, id)
			|| (scene.RecoveryStage == 4 && scene.DispatchVehicle == id));

	internal static bool Start(World w, int id, float x, float y, float sign, float? plowModel, float? plowSnowLoad,
		TrafficTowPair? trafficTow)
	{
		if (w.SceneStarting)
		{
			return false;
		}
		int incidentKind = w.IncidentKind;
		int partner = trafficTow is TrafficTowPair pair ? (id == pair.Cargo ? pair.Tow : pair.Cargo) : -1;
		if (w.ManualCar < 0)
		{
			if (Reserved(w, id) || (partner >= 0 && Reserved(w, partner)))
			{
				return true;
			}
			w.PrimaryIncidentKind = incidentKind;
			TowRecovery.Reset(w, id);
			return false;
		}
		if (w.PrimaryIncidentKind != 0)
		{
			w.IncidentKind = w.PrimaryIncidentKind;
		}
		if (Reserved(w, id) || (partner >= 0 && Reserved(w, partner)))
		{
			return true;
		}
		SceneState source = w.ActiveScene;
		SceneState sceneState = new SceneState();
		sceneState.ManualCar = -1;
		sceneState.IncidentKind = incidentKind;
		sceneState.BeetleIncidents = w.BeetleIncidents;
		sceneState.LadaIncidents = w.LadaIncidents;
		w.SceneStarting = true;
		w.ActiveScene = sceneState;
		try
		{
			TowRecovery.Reset(w, id);
			VehicleOptions.StartRescueAt(w, id, x, y, sign, plowModel, plowSnowLoad, trafficTow);
		}
		finally
		{
			w.ActiveScene = source;
			w.SceneStarting = false;
		}
		if (sceneState.ManualCar >= 0)
		{
			w.ConcurrentScenes.Add(sceneState);
		}
		return true;
	}

	internal static void Step(World w)
	{
		var concurrentScenes = w.ConcurrentScenes;
		if (concurrentScenes == null || concurrentScenes.Count == 0)
		{
			return;
		}
		SceneState source = w.ActiveScene;
		try
		{
			for (int num = concurrentScenes.Count - 1; num >= 0; num--)
			{
				SceneState sceneState = concurrentScenes[num];
				w.ActiveScene = sceneState;
				TowRecovery.Update(w);
				if (VehicleOptions.RecoveryExpired(w, w.AnimationTime))
				{
					concurrentScenes.RemoveAt(num);
				}
			}
		}
		finally
		{
			w.ActiveScene = source;
		}
	}

	internal static bool Restart(World w, SceneState scene, int id, float x, float y, float sign)
	{
		SceneState primary = w.ActiveScene;
		int index = w.ConcurrentScenes.IndexOf(scene);
		if ((scene != primary && index < 0) || scene.ManualCar < 0 || !SameVehicle(scene.ManualCar, id))
			return false;

		var replacement = new SceneState
		{
			ManualCar = -1,
			IncidentKind = primary.IncidentKind,
			BeetleIncidents = scene.BeetleIncidents,
			LadaIncidents = scene.LadaIncidents
		};
		w.ActiveScene = replacement;
		w.SceneStarting = true;
		try
		{
			TowRecovery.Reset(w, id);
			VehicleOptions.StartRescueAt(w, id, x, y, sign);
		}
		finally
		{
			w.SceneStarting = false;
			w.ActiveScene = primary;
		}
		if (replacement.ManualCar < 0)
			return false;
		if (scene == primary)
		{
			w.ActiveScene = replacement;
			w.PrimaryIncidentKind = replacement.IncidentKind;
		}
		else
		{
			primary.IncidentKind = w.PrimaryIncidentKind;
			w.ConcurrentScenes[index] = replacement;
		}
		return true;
	}

	internal static void Paint(Graphics g, World w)
	{
		var concurrentScenes = w.ConcurrentScenes;
		if (concurrentScenes == null || concurrentScenes.Count == 0)
		{
			return;
		}
		SceneState source = w.ActiveScene;
		IList plows = w.Plows;
		try
		{
			for (int i = 0; i < concurrentScenes.Count; i++)
			{
				SceneState sceneState = concurrentScenes[i];
				w.ActiveScene = sceneState;
				for (int j = 0; j < plows.Count; j++)
				{
					VehicleOptions.DrawRescue(g, w, ((Snowplow)plows[j]).Ground);
				}
			}
		}
		finally
		{
			w.ActiveScene = source;
		}
	}

	internal static bool HoldTruck(World w, PointF p)
	{
		return Truck(w, p, press: true);
	}

	internal static bool HoverTruck(World w, PointF p)
	{
		return Truck(w, p, press: false);
	}

	private static bool Truck(World w, PointF p, bool press)
	{
		var concurrentScenes = w.ConcurrentScenes;
		SceneState sceneState = null;
		try
		{
			for (int num = concurrentScenes.Count - 1; num >= 0; num--)
			{
				SceneState sceneState2 = concurrentScenes[num];
				if (sceneState2.RecoveryTarget.Contains(p))
				{
					if (sceneState == null)
					{
						sceneState = w.ActiveScene;
					}
					w.ActiveScene = sceneState2;
					bool flag = (press ? TowRecovery.HoldTruck(w, p) : TowRecovery.HoverTruck(w, p));
					if (flag)
					{
						return true;
					}
				}
			}
		}
		finally
		{
			if (sceneState != null)
			{
				w.ActiveScene = sceneState;
			}
		}
		return press ? TowRecovery.HoldTruck(w, p) : TowRecovery.HoverTruck(w, p);
	}

	internal static void Pressed(World w)
	{
		if (w.HoldingVehicle || w.RecoveryHeld)
		{
			w.VehicleButtonDown = true;
			return;
		}
		var concurrentScenes = w.ConcurrentScenes;
		if (concurrentScenes != null)
		{
			for (int i = 0; i < concurrentScenes.Count; i++)
			{
				if ((concurrentScenes[i]).RecoveryHeld)
				{
					w.VehicleButtonDown = true;
					return;
				}
			}
		}
		w.VehicleButtonDown = false;
	}

	internal static void Apply(World w)
	{
		if (!w.VehicleInteractive || !VehicleOptions.Use(w, 8192))
		{
			w.ConcurrentScenes.Clear();
			CancelInput(w);
		}
	}

	internal static void CancelInput(World w)
	{
		w.HoldingVehicle = false;
		w.RecoveryHeld = false;
		w.BrakeEnabled = false;
		w.BrakeTrafficTow = null;
		w.BrakeRescueScene = null;
		w.VehicleButtonDown = false;
		w.VehicleClickTime = 0;
		w.TruckClickTime = 0;
		foreach (var scene in w.ConcurrentScenes)
		{
			scene.RecoveryHeld = false;
			scene.TruckClickTime = 0;
		}
	}


	internal static void AttachSubaru(Graphics g, World w, float x, float direction, bool orbit)
	{
		w.ScriptedVehiclePose = true;
		if (!orbit && w.TrafficSeen != null)
		{
			RoadLane.Plan(w, 7, x, direction, 100f, drift: false);
			g.TranslateTransform(w.TrafficDelta[7], w.TrafficLane[7] *
				(direction > 0f ? -RoadTraffic.LaneSpacing : RoadTraffic.LaneSpacing), MatrixOrder.Append);
		}
	}
}

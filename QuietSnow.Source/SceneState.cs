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

internal sealed class SceneState
{
	public int ManualCar;
	public float PlowModel;
	public float PlowSnowLoad;

	public float ManualX;

	public float ManualY;

	public float ManualDirection;

	public float ManualEdge;

	public bool ManualAssistFound;

	public float ManualAssistX;

	public float ManualAssistDirection;

	public double ManualSince;

	public int BeetleIncidents;

	public int LadaIncidents;

	public float[] LadaStops;

	public float[] LadaSigns;

	public bool[] LadaOnScreen;

	public int IncidentKind;

	public RectangleF RecoveryTarget;

	public int RecoveryStage;

	public int RecoveryGestureTurns;

	public int RecoveryGestureTarget;

	public float RecoveryTargetX;

	public float RecoveryStoppedX;

	public float RecoveryCargoX;

	public float RecoveryCargoLift;

	public float RecoverySmallX;

	public float RecoverySmallStoppedX;

	public float RecoveryGestureX;

	public float RecoveryGestureDir;

	public double RecoveryStageTime;

	public double RecoveryDown;

	public double RecoveryLastMove;

	public bool RecoveryHeld;

	public bool RecoveryTargetLoaded;

	public bool RecoveryCargoWasLoaded;

	public float DispatchX;

	public float DispatchY;

	public float DispatchFacing;

	public int DispatchVehicle;
	public float DispatchCargoX;

	public bool DispatchClickable;

	public float HeavyCargoX;

	public float HeavyCargoY;


	public double TruckClickTime;

	public int ClickedTruckStage;

	public bool HeavyHasCargo;

	public bool DispatchBroken;
}

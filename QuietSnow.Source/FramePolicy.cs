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

internal static class FramePolicy
{
	internal static int Interval(int mode, bool onBattery, bool autoEconomy, bool suspended, bool covered, bool paused)
	{
		if (suspended || covered)
		{
			return 250;
		}
		if (paused || mode == 1 || (autoEconomy && onBattery))
		{
			return 33;
		}
		if (mode != 2)
		{
			return 16;
		}
		return 8;
	}
}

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

internal sealed class ScreenArea
{
	internal string Id;

	internal Rectangle Bounds;

	internal Rectangle Work;

	internal Rectangle SnowArea;

	internal ScreenArea(string id, Rectangle bounds, Rectangle work)
	{
		Id = id;
		Bounds = bounds;
		Work = work;
		SnowArea = Rectangle.Intersect(bounds, work);
	}
}

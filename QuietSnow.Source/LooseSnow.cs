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

internal sealed class LooseSnow
{
	internal string ShakenFrom;

	internal float X;

	internal float Y;

	internal float VX;

	internal float VY;

	internal float Radius;

	internal float Mass;

	internal float Age;

	internal float FallSpeed;

	internal bool Chunk;

	internal List<string> FrontWindows;

	internal LooseSnow()
	{
	}
}

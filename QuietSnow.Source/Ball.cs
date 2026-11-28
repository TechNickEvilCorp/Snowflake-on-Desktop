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

internal sealed class Ball
{
	internal float X;

	internal float Y;

	internal float R;

	internal float V;

	internal float Offset;

	internal Surface Support;

	internal Ball Parent;

	internal int Level
	{
		get
		{
			if (Parent != null)
			{
				return Parent.Level + 1;
			}
			return 0;
		}
	}

	internal bool Rest
	{
		get
		{
			if (Support == null)
			{
				return Parent != null;
			}
			return true;
		}
	}
}

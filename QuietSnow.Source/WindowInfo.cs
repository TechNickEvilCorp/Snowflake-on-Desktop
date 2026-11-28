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

public sealed class WindowInfo
{
	public string Id;

	public Rectangle Bounds;

	public bool Shelf;

	public bool Maximized;

	public bool SuppressScreen = true;

	public WindowInfo(string id, Rectangle rect, bool shelf, bool maximized = false)
	{
		Id = id;
		Bounds = rect;
		Shelf = shelf;
		Maximized = maximized;
	}
}

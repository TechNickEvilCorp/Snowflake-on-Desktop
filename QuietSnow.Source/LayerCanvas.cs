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

internal sealed class LayerCanvas : IDisposable
{
	private IntPtr dc;

	private IntPtr dib;

	private IntPtr old;

	internal Bitmap Bitmap;

	internal Graphics Graphics;

	internal LayerCanvas(int width, int height)
	{
		dc = Native.CreateCompatibleDC(IntPtr.Zero);
		Native.BITMAPINFO info = new Native.BITMAPINFO
		{
			Size = 40u,
			Width = width,
			Height = -height,
			Planes = 1,
			BitCount = 32
		};
		dib = Native.CreateDIBSection(dc, ref info, 0u, out var bits, IntPtr.Zero, 0u);
		if (dib == IntPtr.Zero)
		{
			Native.DeleteDC(dc);
			dc = IntPtr.Zero;
			throw new Win32Exception();
		}
		old = Native.SelectObject(dc, dib);
		Bitmap = new Bitmap(width, height, width * 4, PixelFormat.Format32bppPArgb, bits);
		Graphics = Graphics.FromImage(Bitmap);
	}

	internal void Present(IntPtr handle, Rectangle bounds, byte alpha = byte.MaxValue)
	{
		Native.POINT pos = new Native.POINT(bounds.X, bounds.Y);
		Native.POINT zero = new Native.POINT(0, 0);
		Native.SIZE size = new Native.SIZE(bounds.Width, bounds.Height);
		Native.BLEND blend = new Native.BLEND
		{
			Alpha = alpha,
			Format = 1
		};
		if (!Native.UpdateLayeredWindow(handle, IntPtr.Zero, ref pos, ref size, dc, ref zero, 0u, ref blend, 2u))
		{
			throw new Win32Exception(Marshal.GetLastWin32Error());
		}
	}

	public void Dispose()
	{
		Graphics.Dispose();
		Bitmap.Dispose();
		Native.SelectObject(dc, old);
		Native.DeleteObject(dib);
		Native.DeleteDC(dc);
	}
}

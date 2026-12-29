using System;
using System.Reflection;
using System.Runtime.InteropServices;
using CalculatorApp;
using CalculatorApp.Common;
using GLib;
using Uno.UI.Runtime.Skia.Gtk;
using Windows.System;

namespace Calculator.Skia.Gtk
{
	class Program
	{
		private static bool _decimalSnooperInstalled;

		[STAThread]
		public static void Main(string[] args)
		{
			if (Environment.OSVersion.Platform == PlatformID.Win32NT)
			{
				NativeLibrary.SetDllImportResolver(typeof(CalculationManager.NativeDispatch).Assembly, ImportResolver);
			}

			ExceptionManager.UnhandledException += delegate (UnhandledExceptionArgs expArgs)
			{
				Console.WriteLine("GLIB UNHANDLED EXCEPTION" + expArgs.ExceptionObject.ToString());
				expArgs.ExitApplication = true;
			};

			var host = new GtkHost(() =>
			{
				InstallDecimalKeySnooper();
				return new App();
			});

			host.Run();
		}

		// Uno.UI.Runtime.Skia.Gtk 5.6 does not map Gdk.Key.period / Gdk.Key.comma
		// (or decimalpoint) to a VirtualKey (it emits VirtualKey.None), which breaks
		// decimal input on Linux (see unoplatform/calculator#645).
		// KP_Decimal and KP_Separator are forwarded by Uno as VirtualKey.Decimal and
		// VirtualKey.Separator and handled directly in the view models.
		private static void InstallDecimalKeySnooper()
		{
			if (_decimalSnooperInstalled || Environment.OSVersion.Platform == PlatformID.Win32NT)
			{
				return;
			}

			_decimalSnooperInstalled = true;
			global::Gtk.Key.SnooperInstall((global::Gtk.Widget grabWidget, global::Gdk.EventKey evt) =>
			{
				if (evt.Type != global::Gdk.EventType.KeyPress || grabWidget is global::Gtk.Entry)
				{
					return 0;
				}

				const global::Gdk.ModifierType ignoredMask =
					global::Gdk.ModifierType.ControlMask |
					global::Gdk.ModifierType.Mod1Mask |
					global::Gdk.ModifierType.SuperMask;
				if ((evt.State & ignoredMask) != 0)
				{
					return 0;
				}

				if (evt.Key == global::Gdk.Key.KP_Decimal || evt.Key == global::Gdk.Key.KP_Separator)
				{
					return 0;
				}

				var unicode = (char)global::Gdk.Keyval.ToUnicode(evt.KeyValue);
				var isDecimalKey = evt.Key == global::Gdk.Key.period
					|| evt.Key == global::Gdk.Key.comma
					|| evt.Key == global::Gdk.Key.decimalpoint
					|| unicode == '.'
					|| unicode == ',';

				if (isDecimalKey && KeyboardShortcutManager.TriggerKey(VirtualKey.Decimal))
				{
					return 1;
				}

				return 0;
			});
		}

		private static IntPtr ImportResolver(string libraryName, Assembly assembly, DllImportSearchPath? searchPath)
		{
			IntPtr libHandle = IntPtr.Zero;

			if (libraryName == "CalcManager")
			{
				NativeLibrary.TryLoad("CalcManager.Win32.dll", assembly, DllImportSearchPath.AssemblyDirectory, out libHandle);
			}

			return libHandle;
		}

	}
}

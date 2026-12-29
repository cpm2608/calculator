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
		private const string DesktopAppId = "uno-calculator";
		private static bool _decimalSnooperInstalled;

		[DllImport("libglib-2.0.so.0", EntryPoint = "g_set_prgname", CallingConvention = CallingConvention.Cdecl)]
		private static extern void g_set_prgname([MarshalAs(UnmanagedType.LPUTF8Str)] string prgname);

		[DllImport("libglib-2.0.so.0", EntryPoint = "g_set_application_name", CallingConvention = CallingConvention.Cdecl)]
		private static extern void g_set_application_name([MarshalAs(UnmanagedType.LPUTF8Str)] string applicationName);

		[DllImport("libgdk-3.so.0", EntryPoint = "gdk_set_program_class", CallingConvention = CallingConvention.Cdecl)]
		private static extern void gdk_set_program_class([MarshalAs(UnmanagedType.LPUTF8Str)] string programClass);

		[STAThread]
		public static void Main(string[] args)
		{
			if (Environment.OSVersion.Platform == PlatformID.Win32NT)
			{
				NativeLibrary.SetDllImportResolver(typeof(CalculationManager.NativeDispatch).Assembly, ImportResolver);
			}
			else
			{
				ApplyLinuxAppIdentity();
			}

			ExceptionManager.UnhandledException += delegate (UnhandledExceptionArgs expArgs)
			{
				Console.WriteLine("GLIB UNHANDLED EXCEPTION" + expArgs.ExceptionObject.ToString());
				expArgs.ExitApplication = true;
			};

			GtkHost host = null;
			host = new GtkHost(() =>
			{
				if (Environment.OSVersion.Platform != PlatformID.Win32NT)
				{
					ApplyLinuxAppIdentity();
					ApplyLinuxDefaultIcon(host);
				}

				InstallDecimalKeySnooper();
				return new App();
			});

			host.Run();
		}

		// On Wayland (KDE Plasma / GNOME), KWin matches the titlebar/taskbar icon
		// strictly by xdg_toplevel.app_id (GLib prgname) against <app_id>.desktop.
		private static void ApplyLinuxAppIdentity()
		{
			try
			{
				g_set_prgname(DesktopAppId);
				g_set_application_name("Uno Calculator");
				gdk_set_program_class(DesktopAppId);
			}
			catch
			{
			}
		}

		private static string FindIconPath()
		{
			var candidates = new[]
			{
				"/usr/share/icons/hicolor/256x256/apps/uno-calculator.png",
				"/usr/share/icons/hicolor/48x48/apps/uno-calculator.png",
				System.IO.Path.Combine(AppContext.BaseDirectory, "Assets", "StoreLogo.png"),
			};

			foreach (var path in candidates)
			{
				if (System.IO.File.Exists(path))
				{
					return path;
				}
			}

			return null;
		}

		private static void ApplyLinuxDefaultIcon(GtkHost host)
		{
			try
			{
				global::Gtk.Window.DefaultIconName = DesktopAppId;

				var iconPath = FindIconPath();
				if (iconPath != null)
				{
					global::Gtk.Window.SetDefaultIconFromFile(iconPath);
				}

				var retries = 0;
				global::GLib.Idle.Add(() =>
				{
					var win = host?.Window;
					if (win == null)
					{
						return ++retries < 50;
					}

					try
					{
						win.IconName = DesktopAppId;
						if (iconPath != null)
						{
							win.SetIconFromFile(iconPath);
						}
					}
					catch
					{
					}

					return false;
				});
			}
			catch
			{
			}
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

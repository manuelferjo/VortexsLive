using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace StreamDelay
{
	internal static class Program
	{
		[DllImport("user32.dll")]
		private static extern bool SetProcessDPIAware();

		// Versión a la que se acaba de actualizar (la pasa el actualizador al reiniciar); vacío si no.
		internal static string UpdatedTo = "";

		// --capturas=carpeta: guarda capturas de la interfaz y se cierra (ver Capture.cs).
		internal static string CaptureDir;

		// --autoprueba: abre el programa, comprueba que arranca sin errores y se cierra (0 = bien). Lo
		// usa GitHub antes de crear el ZIP y el instalador: una versión que no abre no se publica.
		internal static bool SelfTest;

		// --revertido=4.25: esa versión falló al abrir y se ha vuelto a esta (ver Crash.cs).
		internal static string RevertedFrom = "";

		// --fallo-de-prueba: falla nada más abrir (GitHub comprueba así la vuelta a la versión anterior).
		internal static bool FailOnPurpose;

		// Sin red, licencia ni actualizaciones (capturas y autoprueba de GitHub).
		internal static bool Headless
		{
			get { return CaptureDir != null || SelfTest; }
		}

		[DllImport("user32.dll")]
		private static extern bool SetForegroundWindow(IntPtr hWnd);

		[DllImport("user32.dll")]
		private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

		// Se guarda aquí para que no se libere mientras el programa está abierto.
		private static System.Threading.Mutex single;

		private static bool TakeSingleInstance(bool waitOld)
		{
			try
			{
				single = new System.Threading.Mutex(false, "Local\\VortexsLive.UnaCopia");
				try
				{
					return single.WaitOne(waitOld ? 25000 : 0, false);
				}
				catch (System.Threading.AbandonedMutexException)
				{
					return true;
				}
			}
			catch
			{
				return true;
			}
		}

		// Ya hay otra copia abierta: se trae al frente en vez de abrir otra.
		private static void ShowOtherInstance()
		{
			try
			{
				Process me = Process.GetCurrentProcess();
				foreach (Process p in Process.GetProcessesByName(me.ProcessName))
				{
					if (p.Id != me.Id && p.MainWindowHandle != IntPtr.Zero)
					{
						ShowWindow(p.MainWindowHandle, 9);
						SetForegroundWindow(p.MainWindowHandle);
						return;
					}
				}
			}
			catch
			{
			}
			MessageBox.Show(I18n.Tr("Vortexs Live ya está abierto. Búscalo en la barra de tareas o junto al reloj."), "Vortexs Live", MessageBoxButtons.OK, MessageBoxIcon.Information);
		}

		[STAThread]
		private static void Main(string[] args)
		{
			foreach (string a in args)
			{
				// Tras una actualización: esperar a que la versión anterior se cierre del todo
				// (libera el puerto del Mando y el de OBS) antes de arrancar.
				if (a.StartsWith("--esperar="))
				{
					int pid;
					if (int.TryParse(a.Substring(10), out pid))
					{
						try { Process.GetProcessById(pid).WaitForExit(20000); } catch { }
					}
					// Las versiones de antes de la 4.12 pasaban sus puertos a la nueva: se sueltan
					// para que el chat, los overlays y el Mando sigan en el 8935.
					Sockets.CloseInherited();
				}
				else if (a.StartsWith("--capturas="))
				{
					CaptureDir = a.Substring(11);
				}
				else if (a.StartsWith("--actualizado="))
				{
					UpdatedTo = a.Substring(14);
				}
				else if (a == "--fallo-de-prueba")
				{
					FailOnPurpose = true;
				}
				else if (a == "--autoprueba")
				{
					SelfTest = true;
				}
				else if (a.StartsWith("--revertido="))
				{
					RevertedFrom = a.Substring(12);
				}
			}
			try
			{
				if (Environment.OSVersion.Version.Major >= 6)
				{
					SetProcessDPIAware();
				}
			}
			catch
			{
			}
			Crash.Install();
			Application.EnableVisualStyles();
			// Una sola copia abierta. Dos a la vez se pisaban: las dos renovaban la sesión de Twitch o
			// Kick, la renovación de una dejaba sin valor la de la otra y al volver a abrir había que
			// conectar las cuentas otra vez (además de chocar por los puertos de OBS y del chat).
			bool waitOld = false;
			foreach (string a in args)
			{
				if (a.StartsWith("--esperar=") || a.StartsWith("--actualizado=") || a.StartsWith("--revertido="))
				{
					waitOld = true;
				}
			}
			if (!Headless && !TakeSingleInstance(waitOld))
			{
				ShowOtherInstance();
				return;
			}
			// De StreamDelay.exe a VortexsLive.exe (una sola vez).
			if (!Headless && CaptureDir == null && Rename.MigrateIfNeeded(args))
			{
				return;
			}
			Application.SetCompatibleTextRenderingDefault(false);
			Theme.Init();
			Application.Run(new MainForm());
		}
	}
}

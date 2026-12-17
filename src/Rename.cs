// Las instalaciones que vienen de StreamDelay 3.x se siguen llamando StreamDelay.exe (el
// actualizador cambia el programa por dentro pero conserva el nombre). La primera vez que se abre
// así, se copia como VortexsLive.exe en la misma carpeta (con los mismos ajustes y licencia, que
// están al lado), se cambian los accesos directos del Escritorio, del menú Inicio y de la barra de
// tareas para que abran el nuevo, y se abre ese. Después, el StreamDelay.exe viejo se borra.
using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace StreamDelay
{
	internal static class Rename
	{
		private const string OldName = "StreamDelay.exe";
		private const string NewName = "VortexsLive.exe";
		private const string Marker = ".renombrado-a-vortexslive";

		// true = esta copia (StreamDelay.exe) ya ha abierto VortexsLive.exe y debe cerrarse.
		public static bool MigrateIfNeeded(string[] args)
		{
			try
			{
				string exe = Application.ExecutablePath;
				string dir = Path.GetDirectoryName(exe);
				if (!string.Equals(Path.GetFileName(exe), OldName, StringComparison.OrdinalIgnoreCase))
				{
					CleanupOld(exe, dir);
					return false;
				}
				string target = Path.Combine(dir, NewName);
				File.Copy(exe, target, true);
				File.WriteAllText(Path.Combine(dir, Marker), DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
				RetargetShortcuts(exe, target);
				StringBuilder rest = new StringBuilder();
				foreach (string a in args)
				{
					if (a.StartsWith("--esperar="))
					{
						continue;
					}
					rest.Append(" \"").Append(a.Replace("\"", "")).Append('"');
				}
				Process.Start(new ProcessStartInfo(target, "--esperar=" + Process.GetCurrentProcess().Id + rest)
				{
					UseShellExecute = false,
					WorkingDirectory = dir
				});
				return true;
			}
			catch
			{
				// Si no se puede (carpeta sin permiso…), se sigue como StreamDelay.exe: funciona igual.
				return false;
			}
		}

		// Ya como VortexsLive.exe: se borra el StreamDelay.exe viejo de la misma carpeta (solo si lo
		// renombramos nosotros), cuando ya se ha cerrado.
		private static void CleanupOld(string exe, string dir)
		{
			string marker = Path.Combine(dir, Marker);
			string old = Path.Combine(dir, OldName);
			if (!File.Exists(marker) || !File.Exists(old))
			{
				return;
			}
			ThreadPool.QueueUserWorkItem(delegate
			{
				for (int i = 0; i < 10; i++)
				{
					Thread.Sleep(2000);
					try
					{
						File.Delete(old);
						foreach (string extra in new string[2] { old + ".old", old + ".fallida" })
						{
							if (File.Exists(extra))
							{
								File.Delete(extra);
							}
						}
						return;
					}
					catch
					{
					}
				}
			});
		}

		// Accesos directos (.lnk) que apunten al StreamDelay.exe: Escritorio, menú Inicio y barra de tareas.
		private static void RetargetShortcuts(string oldExe, string newExe)
		{
			string[] folders = new string[]
			{
				Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
				Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory),
				Environment.GetFolderPath(Environment.SpecialFolder.StartMenu),
				Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Microsoft", "Internet Explorer", "Quick Launch", "User Pinned", "TaskBar")
			};
			Type shellType = Type.GetTypeFromProgID("WScript.Shell");
			if (shellType == null)
			{
				return;
			}
			object shell = Activator.CreateInstance(shellType);
			foreach (string folder in folders)
			{
				try
				{
					if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder))
					{
						continue;
					}
					foreach (string lnk in Directory.GetFiles(folder, "*.lnk", SearchOption.AllDirectories))
					{
						try
						{
							System.Reflection.BindingFlags f = System.Reflection.BindingFlags.Default;
							object sc = shellType.InvokeMember("CreateShortcut", System.Reflection.BindingFlags.InvokeMethod, null, shell, new object[1] { lnk });
							Type st = sc.GetType();
							string t = (string)st.InvokeMember("TargetPath", System.Reflection.BindingFlags.GetProperty | f, null, sc, null);
							if (!string.Equals(t, oldExe, StringComparison.OrdinalIgnoreCase))
							{
								continue;
							}
							st.InvokeMember("TargetPath", System.Reflection.BindingFlags.SetProperty, null, sc, new object[1] { newExe });
							st.InvokeMember("WorkingDirectory", System.Reflection.BindingFlags.SetProperty, null, sc, new object[1] { Path.GetDirectoryName(newExe) });
							st.InvokeMember("IconLocation", System.Reflection.BindingFlags.SetProperty, null, sc, new object[1] { newExe + ",0" });
							st.InvokeMember("Save", System.Reflection.BindingFlags.InvokeMethod, null, sc, null);
						}
						catch
						{
						}
					}
				}
				catch
				{
				}
			}
		}
	}
}

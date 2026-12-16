// Vigilante de congelaciones: si la ventana deja de responder más de 8 s, se guarda en
// %APPDATA%\VortexsLive\congelado.txt qué estaba haciendo (la pila del hilo de la ventana), para
// poder arreglarlo. No cambia nada del programa; solo escribe ese archivo y una línea en el Registro.
using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace StreamDelay
{
	internal static class Watchdog
	{
		private static Thread uiThread;
		private static long lastPong;
		private static int reported;

		public static string FilePath
		{
			get { return Path.Combine(Path.GetDirectoryName(DelayLog.FilePath), "congelado.txt"); }
		}

		public static void Start(Form form)
		{
			uiThread = Thread.CurrentThread;
			Interlocked.Exchange(ref lastPong, DateTime.UtcNow.Ticks);
			Thread t = new Thread(delegate() { Loop(form); }) { IsBackground = true, Name = "Vigilante" };
			t.Start();
		}

		private static void Loop(Form form)
		{
			while (true)
			{
				Thread.Sleep(2000);
				try
				{
					if (form.IsDisposed)
					{
						return;
					}
					if (form.IsHandleCreated)
					{
						form.BeginInvoke((MethodInvoker)delegate { Interlocked.Exchange(ref lastPong, DateTime.UtcNow.Ticks); });
					}
					long ago = DateTime.UtcNow.Ticks - Interlocked.Read(ref lastPong);
					if (ago > TimeSpan.FromSeconds(8).Ticks)
					{
						if (Interlocked.Exchange(ref reported, 1) == 0)
						{
							Dump(ago);
						}
					}
					else
					{
						Interlocked.Exchange(ref reported, 0);
					}
				}
				catch
				{
				}
			}
		}

#pragma warning disable 618
		private static void Dump(long agoTicks)
		{
			string stack = "(no se pudo leer)";
			try
			{
				uiThread.Suspend();
				try
				{
					stack = new StackTrace(uiThread, false).ToString();
				}
				finally
				{
					uiThread.Resume();
				}
			}
			catch (Exception ex)
			{
				stack = "(no se pudo leer: " + ex.Message + ")";
			}
			try
			{
				Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
				StringBuilder sb = new StringBuilder();
				sb.AppendLine("Vortexs Live: la ventana no responde desde hace " + (int)TimeSpan.FromTicks(agoTicks).TotalSeconds + " s (" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + ")");
				sb.AppendLine("Versión: " + Crash.Version + " · Windows " + Environment.OSVersion.Version);
				sb.AppendLine();
				sb.AppendLine(stack);
				sb.AppendLine("--------------------------------------------------");
				File.AppendAllText(FilePath, sb.ToString(), Encoding.UTF8);
			}
			catch
			{
			}
		}
#pragma warning restore 618
	}
}

// TikTok en vertical: OBS crea una imagen vertical (plugin Aitum Vertical) y la manda a Vortexs Live por
// el puerto siguiente al de siempre (1935 → 1936). Un segundo motor, igual que el principal, le pone el
// mismo delay y la envía solo a TikTok; los demás destinos siguen recibiendo la imagen horizontal.
// Arranca, se para, se corta y cambia de delay a la vez que el principal (atajos, Mando y chat incluidos).
// Se activa en Ajustes → Destinos → TikTok → Editar → "Imagen vertical".
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace StreamDelay
{
	internal partial class MainForm
	{
		// Motor de la imagen vertical (solo TikTok).
		private readonly Engine engineV = new Engine();

		// TikTok recibe la imagen vertical (VortexsLive.ini: tiktok_vertical=1).
		private bool tiktokVertical;

		private bool VerticalOn
		{
			get
			{
				return tiktokVertical && dTikTok.Enabled;
			}
		}

		private int VerticalPort
		{
			get
			{
				return port + 1;
			}
		}

		// Lo que hay que poner en Aitum Vertical como servidor.
		private string VerticalServer
		{
			get
			{
				return "rtmp://" + (tgLan.Checked ? LanIp() : "127.0.0.1") + ":" + VerticalPort + "/app";
			}
		}

		// Destinos de los dos motores (para la franja de Directo, el Mando y los avisos).
		private Sink[] AllSinks()
		{
			List<Sink> all = new List<Sink>();
			try
			{
				all.AddRange(engine.Sinks);
				if (engineV.Running)
				{
					all.AddRange(engineV.Sinks);
				}
			}
			catch
			{
			}
			return all.ToArray();
		}

		// El motor vertical lleva siempre el mismo delay que el principal.
		private void SyncVertical()
		{
			engineV.TargetMs = engine.TargetMs;
			engineV.Enabled = engine.Enabled;
			engineV.ReplayOnIncrease = engine.ReplayOnIncrease;
		}

		// Se llama al iniciar el servicio, con el principal ya en marcha. Lanza la excepción si no puede abrir el puerto.
		private void StartVertical()
		{
			engineV.Log = delegate(string msg)
			{
				lock (pendingLog)
				{
					pendingLog.Enqueue(DateTime.Now.ToString("HH:mm:ss ") + "TikTok vertical: " + msg);
				}
			};
			engineV.UseFfmpeg = engine.UseFfmpeg;
			engineV.FfmpegPath = engine.FfmpegPath;
			engineV.InputPort = VerticalPort;
			engineV.AllowLan = engine.AllowLan;
			engineV.Destinations = new List<Destination> { dTikTok };
			SyncVertical();
			engineV.Start();
			AppendLog("TikTok vertical: esperando a Aitum Vertical en " + VerticalServer + " (con el mismo delay).");
		}

		// ---------- Aitum Vertical con un clic ----------
		// Añade en Aitum Vertical una salida "Vortexs Live (con delay)" hacia el puerto vertical (clave tiktok) y apaga
		// sus otras salidas directas (para que la imagen no salga dos veces, una sin delay). Se pueden volver a
		// encender en Aitum. Copia de seguridad: config.antes-de-vortexs.json. OBS tiene que estar cerrado, porque
		// al cerrarse guarda su configuración y borraría el cambio.
		private static string AitumConfigPath
		{
			get
			{
				return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "obs-studio", "plugin_config", "vertical-canvas", "config.json");
			}
		}

		private string ConfigureAitum(out bool ok)
		{
			ok = false;
			try
			{
				if (Process.GetProcessesByName("obs64").Length > 0 || Process.GetProcessesByName("obs32").Length > 0)
				{
					return I18n.Tr("Cierra OBS y vuelve a pulsar: OBS guarda su configuración al cerrarse y borraría el cambio.");
				}
			}
			catch
			{
			}
			string path = AitumConfigPath;
			if (!File.Exists(path))
			{
				return I18n.Tr("No encuentro Aitum Vertical. Instálalo (aitum.tv), abre OBS una vez para que cree el lienzo vertical, ciérralo y vuelve a pulsar.");
			}
			try
			{
				JavaScriptSerializer js = new JavaScriptSerializer
				{
					MaxJsonLength = int.MaxValue
				};
				Dictionary<string, object> root = js.DeserializeObject(File.ReadAllText(path, Encoding.UTF8)) as Dictionary<string, object>;
				object[] canvases = (root != null && root.ContainsKey("canvas")) ? (root["canvas"] as object[]) : null;
				if (canvases == null || canvases.Length == 0 || !(canvases[0] is Dictionary<string, object>))
				{
					return I18n.Tr("Aitum Vertical aún no tiene lienzo vertical: abre OBS una vez, ciérralo y vuelve a pulsar.");
				}
				Dictionary<string, object> canvas = (Dictionary<string, object>)canvases[0];
				List<Dictionary<string, object>> outs = new List<Dictionary<string, object>>();
				object[] current = canvas.ContainsKey("stream_outputs") ? (canvas["stream_outputs"] as object[]) : null;
				if (current != null)
				{
					foreach (object o in current)
					{
						Dictionary<string, object> od = o as Dictionary<string, object>;
						if (od != null)
						{
							outs.Add(od);
						}
					}
				}
				string server = "rtmp://127.0.0.1:" + VerticalPort + "/app";
				Dictionary<string, object> mine = null;
				foreach (Dictionary<string, object> o in outs)
				{
					object s;
					if (o.TryGetValue("stream_server", out s) && s is string && ((string)s).Contains("127.0.0.1:" + VerticalPort))
					{
						mine = o;
					}
				}
				int off = 0;
				foreach (Dictionary<string, object> o in outs)
				{
					object en;
					if (o != mine && o.TryGetValue("enabled", out en) && true.Equals(en))
					{
						o["enabled"] = false;
						off++;
					}
				}
				if (mine == null)
				{
					// Copia de la primera salida (mismo codificador y calidad) o una nueva con los ajustes del lienzo.
					mine = (outs.Count > 0) ? (js.DeserializeObject(js.Serialize(outs[0])) as Dictionary<string, object>) : new Dictionary<string, object>();
					outs.Insert(0, mine);
				}
				mine["name"] = "Vortexs Live (con delay)";
				mine["stream_server"] = server;
				mine["stream_key"] = "tiktok";
				mine["enabled"] = true;
				canvas["stream_outputs"] = outs.ToArray();
				string backup = Path.Combine(Path.GetDirectoryName(path), "config.antes-de-vortexs.json");
				if (!File.Exists(backup))
				{
					File.Copy(path, backup);
				}
				File.WriteAllText(path, js.Serialize(root), new UTF8Encoding(false));
				ok = true;
				AppendLog("Aitum Vertical configurado: manda la imagen vertical a " + server + ".");
				return I18n.Tr("Listo: Aitum Vertical manda la imagen vertical a Vortexs Live, que le pone el mismo delay y la envía a TikTok.") + ((off > 0) ? (" " + I18n.Tr("He apagado sus otras salidas directas para que no salga dos veces (se pueden volver a encender en Aitum).")) : "") + " " + I18n.Tr("Abre OBS y emite también la parte vertical (botón de Aitum Vertical).");
			}
			catch (Exception ex)
			{
				return I18n.Tr("No he podido cambiar la configuración de Aitum Vertical: ") + ex.Message;
			}
		}

		private void StopVertical()
		{
			if (engineV.Running)
			{
				engineV.Stop();
			}
		}

		private void CutVertical()
		{
			if (engineV.Running)
			{
				engineV.CutNow();
			}
		}
	}
}

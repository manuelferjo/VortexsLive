// Escena vertical con un clic: en la escena de Aitum Vertical pone la cámara arriba (a todo lo ancho, 16:9) y el
// juego debajo hasta la barra inferior de TikTok, dejando libre la zona de los comentarios. Cada elemento se ajusta
// a su recuadro ("ajustar a los bordes exteriores" y recortar lo que sobra), así sirve con cualquier resolución.
// La cámara y el juego se eligen entre las fuentes que ya usas en tus escenas normales (la que más aparece; la
// cámara sale espejada si ahí lo está). OBS tiene que estar cerrado. Copia: <colección>.antes-de-vortexs.json.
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
		private static string ObsDir
		{
			get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "obs-studio"); }
		}

		private static string IniValue(string file, string section, string key)
		{
			if (!File.Exists(file))
			{
				return null;
			}
			bool inSection = false;
			foreach (string raw in File.ReadAllLines(file, Encoding.UTF8))
			{
				string line = raw.Trim();
				if (line.StartsWith("[") && line.EndsWith("]"))
				{
					inSection = string.Equals(line, "[" + section + "]", StringComparison.OrdinalIgnoreCase);
				}
				else if (inSection && line.StartsWith(key + "=", StringComparison.OrdinalIgnoreCase))
				{
					return line.Substring(key.Length + 1).Trim();
				}
			}
			return null;
		}

		private static string JStr(Dictionary<string, object> d, string key)
		{
			object v;
			return (d != null && d.TryGetValue(key, out v) && v != null) ? v.ToString() : "";
		}

		private static double Num(object v, double def)
		{
			try
			{
				return (v == null) ? def : Convert.ToDouble(v, System.Globalization.CultureInfo.InvariantCulture);
			}
			catch
			{
				return def;
			}
		}

		private static Dictionary<string, object> XY(double x, double y)
		{
			return new Dictionary<string, object> { { "x", x }, { "y", y } };
		}

		private string MountVerticalScene(out bool ok)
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
			try
			{
				JavaScriptSerializer js = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
				// Tamaño y escena actual del lienzo vertical (Aitum).
				if (!File.Exists(AitumConfigPath))
				{
					return I18n.Tr("No encuentro Aitum Vertical. Instálalo (aitum.tv), abre OBS una vez para que cree el lienzo vertical, ciérralo y vuelve a pulsar.");
				}
				Dictionary<string, object> aitum = js.DeserializeObject(File.ReadAllText(AitumConfigPath, Encoding.UTF8)) as Dictionary<string, object>;
				object[] canv = (aitum != null && aitum.ContainsKey("canvas")) ? (aitum["canvas"] as object[]) : null;
				Dictionary<string, object> vc = (canv != null && canv.Length > 0) ? (canv[0] as Dictionary<string, object>) : null;
				if (vc == null)
				{
					return I18n.Tr("Aitum Vertical aún no tiene lienzo vertical: abre OBS una vez, ciérralo y vuelve a pulsar.");
				}
				double W = Num(vc.ContainsKey("width") ? vc["width"] : null, 1080.0);
				double H = Num(vc.ContainsKey("height") ? vc["height"] : null, 1920.0);
				string vName = JStr(vc, "current_scene");
				// Colección de escenas que usa OBS.
				string ini = File.Exists(Path.Combine(ObsDir, "user.ini")) ? Path.Combine(ObsDir, "user.ini") : Path.Combine(ObsDir, "global.ini");
				string colFile = IniValue(ini, "Basic", "SceneCollectionFile") ?? IniValue(ini, "Basic", "SceneCollection");
				string path = string.IsNullOrEmpty(colFile) ? null : Path.Combine(ObsDir, "basic", "scenes", colFile + ".json");
				if (path == null || !File.Exists(path))
				{
					return I18n.Tr("No encuentro tus escenas de OBS. Abre OBS una vez, ciérralo y vuelve a pulsar.");
				}
				Dictionary<string, object> root = js.DeserializeObject(File.ReadAllText(path, Encoding.UTF8)) as Dictionary<string, object>;
				object[] sources = root["sources"] as object[];
				// Lienzo de Aitum: el de la escena vertical (o el lienzo que se llame "Aitum Vertical").
				string aitumCanvas = null;
				if (root.ContainsKey("canvases") && root["canvases"] is object[])
				{
					foreach (object o in (object[])root["canvases"])
					{
						Dictionary<string, object> info = (o as Dictionary<string, object>) != null && ((Dictionary<string, object>)o).ContainsKey("info") ? ((Dictionary<string, object>)o)["info"] as Dictionary<string, object> : null;
						if (info != null && JStr(info, "name").IndexOf("Aitum", StringComparison.OrdinalIgnoreCase) >= 0)
						{
							aitumCanvas = JStr(info, "uuid");
						}
					}
				}
				Dictionary<string, object> vScene = null;
				Dictionary<string, Dictionary<string, object>> byName = new Dictionary<string, Dictionary<string, object>>();
				foreach (object o in sources)
				{
					Dictionary<string, object> s = o as Dictionary<string, object>;
					if (s == null)
					{
						continue;
					}
					byName[JStr(s, "name")] = s;
					if (JStr(s, "id") == "scene" && JStr(s, "canvas_uuid").Length > 0 && (JStr(s, "name") == vName || (vScene == null && JStr(s, "canvas_uuid") == aitumCanvas)))
					{
						vScene = s;
					}
				}
				if (vScene == null)
				{
					return I18n.Tr("No encuentro la escena vertical de Aitum. Abre OBS, crea una escena en el panel de Aitum Vertical, cierra OBS y vuelve a pulsar.");
				}
				string vCanvas = JStr(vScene, "canvas_uuid");
				// Cámara y juego: los más usados (y visibles) en tus escenas normales.
				Dictionary<string, int> uses = new Dictionary<string, int>();
				Dictionary<string, bool> mirrored = new Dictionary<string, bool>();
				foreach (Dictionary<string, object> s in byName.Values)
				{
					if (JStr(s, "id") != "scene" || JStr(s, "canvas_uuid") == vCanvas)
					{
						continue;
					}
					Dictionary<string, object> st = s["settings"] as Dictionary<string, object>;
					object[] its = (st != null && st.ContainsKey("items")) ? (st["items"] as object[]) : null;
					if (its == null)
					{
						continue;
					}
					foreach (object io in its)
					{
						Dictionary<string, object> it = io as Dictionary<string, object>;
						if (it == null || !true.Equals(it.ContainsKey("visible") ? it["visible"] : true))
						{
							continue;
						}
						string n = JStr(it, "name");
						int c;
						uses.TryGetValue(n, out c);
						uses[n] = c + 1;
						Dictionary<string, object> sc = it.ContainsKey("scale") ? (it["scale"] as Dictionary<string, object>) : null;
						if (sc != null && Num(sc["x"], 1.0) < 0.0)
						{
							mirrored[n] = true;
						}
					}
				}
				Func<string[], Dictionary<string, object>> pick = delegate(string[] ids)
				{
					Dictionary<string, object> best = null;
					int bestUses = -1;
					foreach (string id in ids)
					{
						foreach (Dictionary<string, object> s in byName.Values)
						{
							if (JStr(s, "id") != id)
							{
								continue;
							}
							int u;
							uses.TryGetValue(JStr(s, "name"), out u);
							if (u > bestUses)
							{
								best = s;
								bestUses = u;
							}
						}
						if (best != null)
						{
							return best;
						}
					}
					return null;
				};
				Dictionary<string, object> cam = pick(new string[] { "dshow_input", "av_capture_input" });
				Dictionary<string, object> game = pick(new string[] { "game_capture", "monitor_capture", "window_capture" });
				if (cam == null && game == null)
				{
					return I18n.Tr("No encuentro ni cámara ni captura de juego en tus escenas de OBS.");
				}
				Dictionary<string, object> vSet = vScene["settings"] as Dictionary<string, object>;
				List<object> items = new List<object>((vSet.ContainsKey("items") && vSet["items"] is object[]) ? (object[])vSet["items"] : new object[0]);
				int nextId = 1;
				foreach (object io in items)
				{
					Dictionary<string, object> it = io as Dictionary<string, object>;
					if (it != null)
					{
						nextId = Math.Max(nextId, (int)Num(it.ContainsKey("id") ? it["id"] : null, 0) + 1);
					}
				}
				double R = H / 2.0;
				double camH = Math.Round(W * 9.0 / 16.0);
				double gameH = Math.Round(H * 1760.0 / 1920.0) - camH;   // hasta la barra inferior de TikTok
				Action<Dictionary<string, object>, double, double, double, bool> place = delegate(Dictionary<string, object> src, double y, double h, double unused, bool flip)
				{
					string name = JStr(src, "name");
					Dictionary<string, object> item = null;
					foreach (object io in items)
					{
						Dictionary<string, object> it = io as Dictionary<string, object>;
						if (it != null && JStr(it, "name") == name)
						{
							item = it;
						}
					}
					if (item == null)
					{
						item = new Dictionary<string, object>
						{
							{ "name", name }, { "source_uuid", JStr(src, "uuid") }, { "visible", true }, { "locked", false },
							{ "id", nextId++ }, { "group_item_backup", false }, { "scale_ref", XY(W, H) }, { "scale_filter", "disable" },
							{ "blend_method", "default" }, { "blend_type", "normal" },
							{ "show_transition", new Dictionary<string, object> { { "duration", 0 } } },
							{ "hide_transition", new Dictionary<string, object> { { "duration", 0 } } },
							{ "private_settings", new Dictionary<string, object>() }
						};
						items.Add(item);
					}
					double sx = flip ? -1.0 : 1.0;
					item["visible"] = true;
					item["rot"] = 0.0;
					item["align"] = 5;
					item["pos"] = XY(0.0, y);
					item["pos_rel"] = XY((0.0 - W / 2.0) / R, (y - H / 2.0) / R);
					item["scale"] = XY(sx, 1.0);
					item["scale_rel"] = XY(sx, 1.0);
					item["bounds_type"] = 2;      // ajustar a los bordes exteriores
					item["bounds_align"] = 0;
					item["bounds_crop"] = true;   // lo que sobra se recorta
					item["bounds"] = XY(W, h);
					item["bounds_rel"] = XY(W / R, h / R);
					item["crop_left"] = 0;
					item["crop_top"] = 0;
					item["crop_right"] = 0;
					item["crop_bottom"] = 0;
				};
				// Otras cámaras de la escena vertical se ocultan (para no tener dos).
				if (cam != null)
				{
					foreach (object io in items)
					{
						Dictionary<string, object> it = io as Dictionary<string, object>;
						Dictionary<string, object> s;
						if (it != null && JStr(it, "name") != JStr(cam, "name") && byName.TryGetValue(JStr(it, "name"), out s) && JStr(s, "id") == JStr(cam, "id"))
						{
							it["visible"] = false;
						}
					}
				}
				if (game != null)
				{
					place(game, camH, gameH, 0.0, false);
				}
				if (cam != null)
				{
					place(cam, 0.0, camH, 0.0, mirrored.ContainsKey(JStr(cam, "name")));
				}
				vSet["items"] = items.ToArray();
				string backup = Path.Combine(Path.GetDirectoryName(path), Path.GetFileNameWithoutExtension(path) + ".antes-de-vortexs.json");
				if (!File.Exists(backup))
				{
					File.Copy(path, backup);
				}
				File.WriteAllText(path, js.Serialize(root), new UTF8Encoding(false));
				ok = true;
				AppendLog("Escena vertical montada en «" + JStr(vScene, "name") + "»: " + (cam != null ? JStr(cam, "name") : "sin cámara") + " arriba, " + (game != null ? JStr(game, "name") : "sin juego") + " debajo.");
				return I18n.Tr("Listo: en la escena vertical tu cámara va arriba y el juego debajo, hasta la barra inferior de TikTok, para que los comentarios no tapen nada.") + " (" + (cam != null ? JStr(cam, "name") : "—") + " / " + (game != null ? JStr(game, "name") : "—") + "). " + I18n.Tr("Abre OBS para verla.");
			}
			catch (Exception ex)
			{
				return I18n.Tr("No he podido montar la escena vertical: ") + ex.Message;
			}
		}
	}
}

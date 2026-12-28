// VALORANT en Twitch: predicción automática "¿Ganamos esta partida?" y marcas en el VOD al empezar
// y acabar cada partida. El estado de la partida se lee del cliente de Riot de este PC (RiotLocal).
// Todo lo que el público puede ver (la marca, el resultado de la predicción) se hace con el retraso
// del delay, para que coincida con lo que se ve en el directo y no destripe el final.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;

namespace StreamDelay
{
	internal partial class MainForm
	{
		private bool valPredict;
		private bool valMarkers;
		private int valPredWindow = 180;
		// Puntos mínimos en CADA opción para que la predicción valga; si no, se cancela y se devuelven.
		private int valPredMin = 100;

		// Road Dúo (vortexs.es): al empezar y acabar cada partida se avisa a esta dirección con la hora
		// exacta y el delay de ese momento, para que los clips de los logros salgan en su sitio del VOD.
		// Vacío = no se manda nada.
		private string valRoadUrl = "";

		private System.Threading.Timer valTimer;
		private int valBusy;
		private string valLoop = "";
		private ValorantState valLast;
		private int valBestAlly;
		private int valBestEnemy;
		private string valMap = "";
		private string valQueue = "";

		// Predicción abierta: { id, opción "sí", opción "no" }.
		private string[] valPred;
		private bool valWarnedOff;

		private void LoadValorantConfig(Dictionary<string, string> raw)
		{
			string v;
			if (raw.TryGetValue("val_pred", out v))
			{
				valPredict = v == "1";
			}
			if (raw.TryGetValue("val_mark", out v))
			{
				valMarkers = v == "1";
			}
			if (raw.TryGetValue("val_road", out v))
			{
				valRoadUrl = (v ?? "").Trim();
			}
			int n;
			if (raw.TryGetValue("val_predwin", out v) && int.TryParse(v, out n))
			{
				valPredWindow = Math.Max(30, Math.Min(1800, n));
			}
			if (raw.TryGetValue("val_predmin", out v) && int.TryParse(v, out n))
			{
				valPredMin = Math.Max(1, Math.Min(1000000, n));
			}
			RestorePredState();
			UpdateValorantWatch();
		}

		private void SaveValorantConfig(List<string> lines)
		{
			lines.Add("val_pred=" + (valPredict ? "1" : "0"));
			lines.Add("val_mark=" + (valMarkers ? "1" : "0"));
			lines.Add("val_predwin=" + valPredWindow);
			lines.Add("val_predmin=" + valPredMin);
			lines.Add("val_road=" + valRoadUrl);
		}

		// Se mira el juego cada 3 s solo si alguna de las dos opciones está encendida.
		private void UpdateValorantWatch()
		{
			if (Program.Headless)
			{
				return;
			}
			bool on = valPredict || valMarkers || valRoadUrl.Length > 0;
			if (on && valTimer == null)
			{
				valTimer = new System.Threading.Timer(delegate { ValorantPoll(); }, null, 2000, 3000);
			}
			else if (!on && valTimer != null)
			{
				valTimer.Dispose();
				valTimer = null;
			}
		}

		// Hilo del temporizador: lee el estado y avisa a la ventana si cambia.
		private void ValorantPoll()
		{
			if (Interlocked.Exchange(ref valBusy, 1) == 1)
			{
				return;
			}
			try
			{
				ValorantState st = null;
				try
				{
					st = RiotLocal.Read();
				}
				catch
				{
				}
				try
				{
					BeginInvoke((Action)delegate { ValorantStep(st); });
				}
				catch
				{
				}
			}
			finally
			{
				Interlocked.Exchange(ref valBusy, 0);
			}
		}

		// Lecturas seguidas fuera de partida (o sin poder leer): un fallo suelto o una reconexión no
		// cuentan como fin de partida.
		private int valOutCount;

		// Ventana: sigue la partida. Solo cuenta cuando la partida EMPIEZA DE VERDAD (INGAME): en
		// selección de agente aún se puede esquivar o cambiar de mapa, así que ahí no se hace nada.
		private void ValorantStep(ValorantState st)
		{
			bool inGame = st != null && st.Loop == "INGAME";
			if (inGame)
			{
				valOutCount = 0;
				if (valLoop != "INGAME")
				{
					valBestAlly = valBestEnemy = 0;
					valMap = RiotLocal.MapName(st.Map);
					valQueue = st.Queue;
					valLoop = "INGAME";
					if (valPredRestored)
					{
						// Vortexs Live se cerró en mitad de la partida: se sigue con la predicción que ya
						// estaba abierta en vez de abrir otra.
						valPredRestored = false;
						AppendLog("VALORANT: predicción recuperada tras reiniciar Vortexs Live; se resolverá al acabar la partida.");
						if (predCardEnds > NowMs())
						{
							ResumePredictionCard();
						}
					}
					else
					{
						ValorantMatchStart();
					}
				}
				if (st.Map.Length > 0)
				{
					valMap = RiotLocal.MapName(st.Map);
				}
				if (st.Queue.Length > 0)
				{
					valQueue = st.Queue;
				}
				// El marcador solo sube: se guarda el más alto visto.
				if (st.Ally + st.Enemy >= valBestAlly + valBestEnemy)
				{
					// Road Dúo: aviso al acabar cada ronda (sirve para que los clips caigan justo en la jugada).
					// Solo si el marcador sube exactamente una ronda; si salta más (p. ej. al reabrir la app a
					// mitad de partida) no se sabe cuándo acabó cada una y no se avisa.
					if (st.Ally + st.Enemy == valBestAlly + valBestEnemy + 1)
					{
						RoadPing("ronda", st.Ally + "-" + st.Enemy);
					}
					valBestAlly = st.Ally;
					valBestEnemy = st.Enemy;
				}
				valLast = st;
				return;
			}
			if (valLoop != "INGAME")
			{
				if (valPredRestored && st != null && st.Loop == "MENUS")
				{
					// La partida acabó con Vortexs Live cerrado: no se sabe el resultado.
					valPredRestored = false;
					valPred = null;
					ClearPredState();
					AppendLog("VALORANT: la partida de la predicción acabó con Vortexs Live cerrado. Resuélvela a mano en Twitch.");
					Toast("Resuelve la predicción a mano en Twitch: la partida acabó con Vortexs Live cerrado.", "warn");
				}
				valLast = st;
				return;
			}
			// En partida y ahora no: se espera a verlo 3 veces seguidas (9 s) si está en el menú, o
			// 20 veces (1 min) si no se puede leer (juego cerrado o reiniciándose).
			valOutCount++;
			bool sure = (st != null && st.Loop == "MENUS") ? (valOutCount >= 3) : (valOutCount >= 20);
			if (sure)
			{
				valLoop = "";
				valOutCount = 0;
				ValorantMatchEnd();
			}
			valLast = st;
		}

		private string MapText
		{
			get { return (valMap.Length > 0) ? valMap : "VALORANT"; }
		}

		private bool ValorantCanUseTwitch()
		{
			if (!engine.OutputActive)
			{
				return false;
			}
			if (!twitch.Connected)
			{
				if (!valWarnedOff)
				{
					valWarnedOff = true;
					AppendLog("VALORANT: para las predicciones y las marcas hay que conectar Twitch en Directo → Título y categoría.");
				}
				return false;
			}
			return true;
		}

		private void ValorantMatchStart()
		{
			AppendLog("VALORANT: empieza partida (" + MapText + ((valQueue.Length > 0) ? (", " + valQueue) : "") + ").");
			RoadPing("inicio", "");
			if (!ValorantCanUseTwitch())
			{
				return;
			}
			if (valMarkers)
			{
				string mark = "Empieza partida · " + MapText;
				SaveMarkToFile(DateTime.Now, mark);
				AfterDelay(delegate { TwitchInBackground("marca", delegate { twitch.CreateMarker(mark); }); });
			}
			if (valPredict && RiotLocal.RoundsToWin(valQueue) > 0)
			{
				string title = "¿Ganamos esta partida en " + MapText + "?";
				if (title.Length > 45)
				{
					title = "¿Ganamos esta partida?";
				}
				int window = valPredWindow;
				TwitchInBackground("predicción", delegate
				{
					string[] p = twitch.CreatePrediction(title, "Sí, ganamos", "No, perdemos", window);
					BeginInvoke((Action)delegate
					{
						valPred = p;
						AppendLog("VALORANT: predicción abierta («" + title + "», " + (window / 60) + " min para votar).");
						PredictionToChat("Predicción abierta: " + title + " ¡Vota con tus puntos!", (window / 60) + " min");
						StartPredictionCard(p[0], title, window);
						SavePredState();
					});
				});
			}
		}

		private void ValorantMatchEnd()
		{
			int a = valBestAlly;
			int e = valBestEnemy;
			int target = RiotLocal.RoundsToWin(valQueue);
			// Ganador claro: alguien llegó a las rondas de victoria y va por delante (en competitivo,
			// con 2 de ventaja si hubo prórroga, para no fiarse de un marcador a medias).
			string result = "";
			int hi = Math.Max(a, e);
			int diff = Math.Abs(a - e);
			if (target > 0 && hi >= target && diff >= 1 && (valQueue != "competitive" || hi == target || diff >= 2))
			{
				result = (a > e) ? "win" : "loss";
			}
			else if (target > 0 && a == e && a + e > 0)
			{
				// Empate: en competitivo la prórroga se puede acabar en empate por votación.
				result = "draw";
			}
			else if (target > 0 && hi < target && a + e <= 3)
			{
				// Se acabó en las primeras rondas sin llegar a ganar nadie: remake (cuenta como empate).
				result = "remake";
			}
			string score = a + "-" + e;
			AppendLog("VALORANT: fin de partida (" + MapText + ", " + score + ").");
			RoadPing("fin", score);
			if (!ValorantCanUseTwitch())
			{
				valPred = null;
				ClearPredState();
				return;
			}
			if (valMarkers)
			{
				string mark = "Fin de partida · " + MapText + " " + score + ((result == "win") ? " ✅" : ((result == "loss") ? " ❌" : ((result == "draw") ? " (empate)" : ((result == "remake") ? " (remake)" : ""))));
				SaveMarkToFile(DateTime.Now, mark);
				AfterDelay(delegate { TwitchInBackground("marca", delegate { twitch.CreateMarker(mark); }); });
			}
			string[] pred = valPred;
			valPred = null;
			ClearPredState();
			if (pred == null)
			{
				return;
			}
			if (result.Length == 0)
			{
				AppendLog("VALORANT: no está claro quién ganó (" + score + ", ¿rendición?). Resuelve la predicción a mano en Twitch.");
				Toast("Resuelve la predicción a mano en Twitch: no está claro quién ganó.", "warn");
				return;
			}
			string res = result;
			// Se decide ya (también si nadie apostó a una opción) y se cuenta en el chat ahora: el
			// overlay del chat va dentro del directo, así que el público lo ve con el delay, justo
			// cuando ve el final. La predicción de Twitch se cierra a la vez (después del delay).
			ThreadPool.QueueUserWorkItem(delegate
			{
				string action = "RESOLVED";
				string why = "";
				if (res == "draw" || res == "remake")
				{
					action = "CANCELED";
					why = (res == "draw") ? "empate" : "remake";
				}
				else
				{
					try
					{
						long[] pts = twitch.PredictionPoints(pred[0]);
						int min = Math.Max(1, valPredMin);
						if (pts[0] >= 0 && pts[1] >= 0 && (pts[0] < min || pts[1] < min))
						{
							action = "CANCELED";
							if (pts[0] == 0 && pts[1] == 0) why = "nadie apostó";
							else if (min <= 1) why = "solo se apostó a una opción";
							else why = "hacían falta " + min.ToString("N0", System.Globalization.CultureInfo.GetCultureInfo("es-ES")) + " puntos en cada opción";
						}
					}
					catch (Exception ex)
					{
						LogLater("VALORANT: no se pudieron leer los puntos de la predicción: " + ex.Message);
					}
				}
				string winner = (res == "win") ? pred[1] : pred[2];
				SendPredictionResult(pred[0], (action == "CANCELED") ? null : winner, why);
				string chat = (action == "CANCELED")
					? ("Predicción cancelada (" + why + "): se devuelven los puntos")
					: ((res == "win") ? "Predicción: ¡Sí, ganamos! " + score + " 🏆" : "Predicción: perdimos " + score + " 💀");
				try
				{
					BeginInvoke((Action)delegate
					{
						PredictionToChat(chat, null);
						AfterDelay(delegate
						{
							TwitchInBackground("predicción", delegate
							{
								twitch.EndPrediction(pred[0], action, (action == "RESOLVED") ? winner : null);
								LogLater("VALORANT: " + ((action == "CANCELED") ? ("predicción cancelada (" + why + "), se devuelven los puntos") : ("predicción resuelta: " + ((res == "win") ? "«Sí, ganamos»" : "«No, perdemos»"))) + " (" + score + ").");
							});
						});
					});
				}
				catch
				{
				}
			});
		}

		// ---------- Tarjeta de la predicción en el chat (y su overlay) ----------
		// Mientras se vota se ve con los puntos de cada opción al momento; al cerrarse la votación se
		// esconde; al acabar la partida vuelve con el resultado: puntos en juego y opción ganadora.

		private System.Threading.Timer predCardTimer;
		private string predCardId;
		private string predCardTitle = "";
		private long predCardEnds;

		private void PredictionCard(Dictionary<string, object> data)
		{
			ChatHub hub = chatHub;
			if (hub == null)
			{
				return;
			}
			try
			{
				hub.Emit(new ChatItem { t = "pred", p = "twitch", data = data });
			}
			catch
			{
			}
		}

		private void StartPredictionCard(string id, string title, int windowSeconds)
		{
			StopPredictionCard();
			predCardId = id;
			predCardTitle = title;
			predCardEnds = NowMs() + windowSeconds * 1000L;
			PredictionCard(new Dictionary<string, object> { { "state", "open" }, { "title", title }, { "ends", predCardEnds }, { "opts", new object[0] } });
			predCardTimer = new System.Threading.Timer(delegate { PredictionCardTick(); }, null, 1500, 4000);
		}

		private void StopPredictionCard()
		{
			System.Threading.Timer t = predCardTimer;
			predCardTimer = null;
			if (t != null)
			{
				t.Dispose();
			}
		}

		private int predCardBusy;

		// Cada 4 s mientras se vota: puntos al momento. Cuando Twitch cierra la votación, se esconde.
		private void PredictionCardTick()
		{
			if (Interlocked.Exchange(ref predCardBusy, 1) == 1)
			{
				return;
			}
			try
			{
				string id = predCardId;
				if (id == null)
				{
					return;
				}
				Dictionary<string, object> info = null;
				try
				{
					info = twitch.PredictionInfo(id);
				}
				catch
				{
				}
				string status = (info != null) ? Http.Str(info, "status") : "";
				if (status == "ACTIVE" && NowMs() < predCardEnds + 5000)
				{
					PredictionCard(new Dictionary<string, object> { { "state", "open" }, { "title", predCardTitle }, { "ends", predCardEnds }, { "opts", info["opts"] } });
				}
				else if (status.Length > 0 || NowMs() > predCardEnds + 20000)
				{
					// Votación cerrada (o la predicción ya no existe): se esconde hasta el resultado.
					PredictionCard(new Dictionary<string, object> { { "state", "hide" } });
					StopPredictionCard();
				}
			}
			finally
			{
				Interlocked.Exchange(ref predCardBusy, 0);
			}
		}

		// Resultado (se llama desde un hilo aparte): puntos en juego y quién ganó, 25 s en pantalla.
		// winnerId null = cancelada (why = el motivo).
		private void SendPredictionResult(string id, string winnerId, string why)
		{
			StopPredictionCard();
			predCardId = null;
			object opts = new object[0];
			long total = 0;
			string winnerTitle = "";
			try
			{
				Dictionary<string, object> info = twitch.PredictionInfo(id);
				if (info != null)
				{
					opts = info["opts"];
					foreach (object o in (List<object>)opts)
					{
						Dictionary<string, object> d = (Dictionary<string, object>)o;
						total += (long)d["p"];
						if (winnerId != null && (string)d["id"] == winnerId)
						{
							winnerTitle = (string)d["t"];
						}
					}
				}
			}
			catch
			{
			}
			Dictionary<string, object> data = new Dictionary<string, object>
			{
				{ "state", "result" },
				{ "title", predCardTitle },
				{ "opts", opts },
				{ "total", total },
				{ "until", NowMs() + 25000 }
			};
			if (winnerId == null)
			{
				data["canceled"] = why;
			}
			else
			{
				data["winner"] = winnerTitle;
			}
			PredictionCard(data);
		}

		// ---------- La predicción sobrevive a un reinicio ----------
		// Mientras está abierta se guarda en %APPDATA%\VortexsLive\prediccion.txt (id, opciones, título,
		// fin de la votación y mapa). Al volver a abrir el programa (actualización, cierre, cuelgue) se
		// recupera si es de las últimas 4 horas.

		private bool valPredRestored;

		private static string PredStateFile
		{
			get { return System.IO.Path.Combine(System.IO.Path.GetDirectoryName(DelayLog.FilePath), "prediccion.txt"); }
		}

		private void SavePredState()
		{
			try
			{
				string[] p = valPred;
				if (p == null)
				{
					return;
				}
				System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(PredStateFile));
				System.IO.File.WriteAllLines(PredStateFile, new string[] { NowMs().ToString(), p[0], p[1], p[2], predCardTitle.Replace("\n", " "), predCardEnds.ToString(), valMap }, System.Text.Encoding.UTF8);
			}
			catch
			{
			}
		}

		private void ClearPredState()
		{
			try
			{
				if (System.IO.File.Exists(PredStateFile))
				{
					System.IO.File.Delete(PredStateFile);
				}
			}
			catch
			{
			}
		}

		private void RestorePredState()
		{
			try
			{
				if (!System.IO.File.Exists(PredStateFile))
				{
					return;
				}
				string[] l = System.IO.File.ReadAllLines(PredStateFile, System.Text.Encoding.UTF8);
				long saved;
				if (l.Length < 7 || !long.TryParse(l[0], out saved) || NowMs() - saved > 4L * 3600 * 1000)
				{
					ClearPredState();
					return;
				}
				valPred = new string[3] { l[1], l[2], l[3] };
				predCardTitle = l[4];
				long.TryParse(l[5], out predCardEnds);
				valMap = l[6];
				valPredRestored = true;
			}
			catch
			{
			}
		}

		// Vuelve a enseñar los puntos al momento si la votación aún no se había cerrado.
		private void ResumePredictionCard()
		{
			StopPredictionCard();
			predCardId = valPred[0];
			predCardTimer = new System.Threading.Timer(delegate { PredictionCardTick(); }, null, 1500, 4000);
		}

		// Aviso de la predicción en el chat conjunto (y en su overlay de OBS), si el chat está encendido.
		private void PredictionToChat(string text, string amount)
		{
			ChatHub hub = chatHub;
			if (hub == null)
			{
				return;
			}
			try
			{
				hub.Emit(new ChatItem { t = "ev", p = "twitch", kind = "prediction", user = "", text = text, amount = amount });
			}
			catch
			{
			}
		}

		// Marca manual (Ctrl+Alt+M, Mando o Stream Deck): una marca en el VOD de Twitch en el momento
		// de la jugada. Como el público va con el delay, se crea cuando ese momento sale en el
		// directo, y unos segundos antes de que pulses (la jugada suele ser justo antes).
		private const int MarkLeadMs = 15000;

		private string MarkMoment(string from)
		{
			if (!engine.OutputActive)
			{
				AppendLog("Marca: solo se puede marcar en directo.");
				return "Solo en directo";
			}
			if (!twitch.Connected)
			{
				AppendLog("Marca: conecta Twitch en Directo → Título y categoría para poder marcar jugadas.");
				Toast("Conecta Twitch (Directo → Título y categoría) para marcar jugadas.", "warn");
				return "Conecta Twitch";
			}
			string what = "Jugada";
			if (valLoop == "INGAME")
			{
				what += " · " + MapText + " " + valBestAlly + "-" + valBestEnemy;
			}
			string desc = what + " (" + DateTime.Now.ToString("HH:mm:ss") + ")";
			int wait = Math.Max(0, engine.CurrentDelayMs - MarkLeadMs);
			System.Action make = delegate
			{
				TwitchInBackground("marca", delegate
				{
					twitch.CreateMarker(desc);
					LogLater("Marca puesta en el VOD de Twitch: " + desc + ".");
				});
			};
			SaveMarkToFile(DateTime.Now.AddMilliseconds(-MarkLeadMs), desc);
			if (wait < 500)
			{
				make();
			}
			else
			{
				System.Windows.Forms.Timer t = new System.Windows.Forms.Timer { Interval = wait };
				t.Tick += delegate { t.Stop(); t.Dispose(); make(); };
				t.Start();
			}
			AppendLog(from + ": jugada marcada (sale en el VOD de Twitch" + ((wait >= 500) ? (" cuando el directo llegue a ese momento, en " + (wait / 1000) + " s") : "") + ").");
			Toast("📍 Jugada marcada", "info");
			return "Jugada marcada";
		}

		// Las marcas también se guardan en %APPDATA%\VortexsLive\marcas.csv (vale para Kick y para
		// Vortexs Clips): "milisegundos_desde_1970;fecha y hora;descripción", con la hora real de la
		// jugada. Con delay_log.csv se sabe en qué segundo del VOD cae.
		public static string MarksFile
		{
			get { return System.IO.Path.Combine(System.IO.Path.GetDirectoryName(DelayLog.FilePath), "marcas.csv"); }
		}

		private void SaveMarkToFile(DateTime when, string desc)
		{
			try
			{
				System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(MarksFile));
				long ms = (long)(when.ToUniversalTime() - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalMilliseconds;
				if (!System.IO.File.Exists(MarksFile))
				{
					System.IO.File.AppendAllText(MarksFile, "ms_1970;fecha_hora;descripcion" + Environment.NewLine, System.Text.Encoding.UTF8);
				}
				System.IO.File.AppendAllText(MarksFile, ms + ";" + when.ToString("yyyy-MM-dd HH:mm:ss") + ";" + desc.Replace(";", ",") + Environment.NewLine, System.Text.Encoding.UTF8);
			}
			catch
			{
			}
		}

		// Espera lo que dura el delay ahora mismo (lo que tarda el público en verlo).
		private void AfterDelay(Action action)
		{
			int ms = engine.CurrentDelayMs;
			if (ms < 500)
			{
				action();
				return;
			}
			System.Windows.Forms.Timer t = new System.Windows.Forms.Timer { Interval = ms };
			t.Tick += delegate
			{
				t.Stop();
				t.Dispose();
				action();
			};
			t.Start();
		}

		// Aviso al Road Dúo: hora real (UTC, en ms) en que el juego pasó a partida, acabó una ronda o volvió al menú, y el
		// delay de ese momento (lo que tarda el público en verlo). Va en segundo plano y no reintenta.
		private void RoadPing(string fase, string marcador)
		{
			string url = valRoadUrl;
			if (url.Length == 0)
			{
				return;
			}
			long t = (long)(DateTime.UtcNow - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalMilliseconds;
			int delay = engine.CurrentDelayMs;
			bool vivo = engine.OutputActive;
			string full = url + ((url.IndexOf('?') >= 0) ? "&" : "?") + "evento=partida&fase=" + fase + "&t=" + t + "&delay=" + delay
				+ "&vivo=" + (vivo ? "1" : "0") + "&mapa=" + Uri.EscapeDataString(valMap) + "&cola=" + Uri.EscapeDataString(valQueue)
				+ "&marcador=" + Uri.EscapeDataString(marcador);
			ThreadPool.QueueUserWorkItem(delegate
			{
				try
				{
					System.Net.HttpWebRequest req = (System.Net.HttpWebRequest)System.Net.WebRequest.Create(full);
					req.Timeout = 8000;
					req.UserAgent = "VortexsLive/" + Version;
					using (System.Net.WebResponse resp = req.GetResponse())
					{
					}
				}
				catch (Exception ex)
				{
					LogLater("VALORANT: no se pudo avisar al Road Dúo: " + ex.Message);
				}
			});
		}

		// Llamada a Twitch sin bloquear la ventana; si falla, se apunta en el Registro.
		private void TwitchInBackground(string what, Action call)
		{
			ThreadPool.QueueUserWorkItem(delegate
			{
				try
				{
					call();
				}
				catch (Exception ex)
				{
					LogLater("VALORANT: no se pudo hacer la " + what + " en Twitch: " + ex.Message);
				}
			});
		}

		// Ventana de opciones (Ajustes → Opciones → VALORANT).
		private void ValorantDialog()
		{
			Form f = DarkForm("VALORANT en Twitch", 460, 614);
			Card card = new Card
			{
				Title = "Predicciones y marcas",
				Subtitle = "Lee la partida de VALORANT de este PC. Necesita Twitch conectado."
			};
			Place(f, card, 20f, 18f, 420f, 424f);
			Toggle tp = new Toggle { Text = "Predicción «¿Ganamos esta partida?» automática", Checked = valPredict };
			Place(card, tp, 18f, 58f, 384f, 28f);
			Label(card, "TIEMPO PARA VOTAR", 20f, 92f, 380f);
			int[] wins = new int[4] { 60, 120, 180, 300 };
			int pick = Array.IndexOf(wins, valPredWindow);
			Choice(card, new string[4] { "1 min", "2 min", "3 min", "5 min" }, (pick < 0) ? 2 : pick, 20f, 110f, 86f, delegate(int i) { valPredWindow = wins[i]; SaveConfig(); });
			Label(card, "MÍNIMO DE PUNTOS EN CADA OPCIÓN (SI NO, SE CANCELA)", 20f, 146f, 380f);
			int[] mins = new int[4] { 1, 100, 500, 1000 };
			int mpick = Array.IndexOf(mins, valPredMin);
			Choice(card, new string[4] { "Alguno", "100", "500", "1.000" }, (mpick < 0) ? 1 : mpick, 20f, 164f, 86f, delegate(int i) { valPredMin = mins[i]; SaveConfig(); });
			Toggle tm = new Toggle { Text = "Marcas en el VOD al empezar y acabar cada partida", Checked = valMarkers };
			Place(card, tm, 18f, 204f, 384f, 28f);
			Box(card, 20f, 238f, 380f, 176f, delegate(Graphics g, Rectangle r)
			{
				Theme.DrawWrapped(g, "La predicción se abre cuando la partida empieza de verdad (no en selección de agente, por si se esquiva o cambia el mapa) y se resuelve sola al acabar, cuando el público ve el final (con el delay). Si hay empate o remake, o alguna opción no llega al mínimo de puntos, se cancela y se devuelven los puntos; si no está claro quién ganó (rendición) te avisa para que la resuelvas tú. Solo en competitivo, sin clasificar, Premier, Swiftplay y Spike Rush. Tus marcas (las automáticas y las de Ctrl+Alt+M) salen en Twitch en el Productor de vídeo, al abrir el VOD, y también se guardan en «Ver mis marcas». Si conectaste Twitch antes de la 4.37, vuelve a conectarlo una vez para dar el permiso de predicciones.", Theme.Body(8f), Theme.Muted, r);
			});
			tp.CheckedChanged += delegate
			{
				valPredict = tp.Checked;
				UpdateValorantWatch();
				SaveConfig();
			};
			tm.CheckedChanged += delegate
			{
				valMarkers = tm.Checked;
				UpdateValorantWatch();
				SaveConfig();
			};
			Label(f, "AVISAR DE CADA PARTIDA A (ROAD DÚO, OPCIONAL)", 22f, 452f, 416f);
			Field road = new Field();
			road.Box.Text = valRoadUrl;
			Place(f, road, 20f, 470f, 420f, 34f);
			road.Box.TextChanged += delegate
			{
				valRoadUrl = road.Box.Text.Trim();
				UpdateValorantWatch();
				SaveConfig();
			};
			VButton marks = new VButton { Kind = ButtonKind.Ghost, Text = "Ver mis marcas", FontSize = 9f };
			Place(f, marks, 20f, 536f, 200f, 36f);
			marks.Click += delegate
			{
				try
				{
					if (System.IO.File.Exists(MarksFile))
					{
						System.Diagnostics.Process.Start("notepad.exe", "\"" + MarksFile + "\"");
					}
					else
					{
						Toast("Aún no hay marcas guardadas.", "info");
					}
				}
				catch
				{
				}
			};
			VButton close = new VButton { Kind = ButtonKind.Primary, Text = "Listo", FontSize = 9f };
			Place(f, close, 300f, 536f, 140f, 36f);
			close.Click += delegate { f.Close(); };
			f.ShowDialog(this);
		}
	}
}

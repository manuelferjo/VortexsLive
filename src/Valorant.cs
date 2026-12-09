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
			int n;
			if (raw.TryGetValue("val_predwin", out v) && int.TryParse(v, out n))
			{
				valPredWindow = Math.Max(30, Math.Min(1800, n));
			}
			UpdateValorantWatch();
		}

		private void SaveValorantConfig(List<string> lines)
		{
			lines.Add("val_pred=" + (valPredict ? "1" : "0"));
			lines.Add("val_mark=" + (valMarkers ? "1" : "0"));
			lines.Add("val_predwin=" + valPredWindow);
		}

		// Se mira el juego cada 3 s solo si alguna de las dos opciones está encendida.
		private void UpdateValorantWatch()
		{
			if (Program.Headless)
			{
				return;
			}
			bool on = valPredict || valMarkers;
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

		// Ventana: sigue la partida (menú → selección → partida → menú).
		private void ValorantStep(ValorantState st)
		{
			string loop = (st == null) ? "" : st.Loop;
			if (st != null && (loop == "PREGAME" || loop == "INGAME"))
			{
				if (valLoop != "PREGAME" && valLoop != "INGAME")
				{
					valBestAlly = valBestEnemy = 0;
					valMap = RiotLocal.MapName(st.Map);
					valQueue = st.Queue;
					ValorantMatchStart();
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
					valBestAlly = st.Ally;
					valBestEnemy = st.Enemy;
				}
			}
			else if (valLoop == "PREGAME" || valLoop == "INGAME")
			{
				// Vuelta al menú (o el juego se cerró): fin de la partida. Si no pasó de la selección
				// de agente, alguien la esquivó.
				ValorantMatchEnd(valLoop == "PREGAME" || st == null && valBestAlly + valBestEnemy == 0);
			}
			valLoop = loop;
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
			if (!ValorantCanUseTwitch())
			{
				return;
			}
			if (valMarkers)
			{
				string mark = "Empieza partida · " + MapText;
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
					});
				});
			}
		}

		private void ValorantMatchEnd(bool dodged)
		{
			int a = valBestAlly;
			int e = valBestEnemy;
			int target = RiotLocal.RoundsToWin(valQueue);
			// Ganador claro: alguien llegó a las rondas de victoria y va por delante (en competitivo,
			// con 2 de ventaja si hubo prórroga, para no fiarse de un marcador a medias).
			string result = "";
			int hi = Math.Max(a, e);
			int diff = Math.Abs(a - e);
			if (!dodged && target > 0 && hi >= target && diff >= 1 && (valQueue != "competitive" || hi == target || diff >= 2))
			{
				result = (a > e) ? "win" : "loss";
			}
			string score = a + "-" + e;
			AppendLog("VALORANT: fin de partida (" + MapText + ", " + (dodged ? "esquivada" : score) + ").");
			if (!ValorantCanUseTwitch())
			{
				valPred = null;
				return;
			}
			if (valMarkers && !dodged)
			{
				string mark = "Fin de partida · " + MapText + " " + score + ((result == "win") ? " ✅" : ((result == "loss") ? " ❌" : ""));
				AfterDelay(delegate { TwitchInBackground("marca", delegate { twitch.CreateMarker(mark); }); });
			}
			string[] pred = valPred;
			valPred = null;
			if (pred == null)
			{
				return;
			}
			if (dodged)
			{
				TwitchInBackground("predicción", delegate { twitch.EndPrediction(pred[0], "CANCELED", null); });
				AppendLog("VALORANT: partida esquivada, predicción cancelada (se devuelven los puntos).");
				return;
			}
			if (result.Length == 0)
			{
				AppendLog("VALORANT: no está claro quién ganó (" + score + ", ¿rendición?). Resuelve la predicción a mano en Twitch.");
				Toast("Resuelve la predicción a mano en Twitch: no está claro quién ganó.", "warn");
				return;
			}
			string winner = (result == "win") ? pred[1] : pred[2];
			// Se resuelve cuando el público ve el final (con el delay), no antes.
			AfterDelay(delegate
			{
				TwitchInBackground("predicción", delegate { twitch.EndPrediction(pred[0], "RESOLVED", winner); });
				AppendLog("VALORANT: predicción resuelta: " + ((result == "win") ? "«Sí, ganamos»" : "«No, perdemos»") + " (" + score + ").");
			});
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
			Form f = DarkForm("VALORANT en Twitch", 460, 420);
			Card card = new Card
			{
				Title = "Predicciones y marcas",
				Subtitle = "Lee la partida de VALORANT de este PC. Necesita Twitch conectado."
			};
			Place(f, card, 20f, 18f, 420f, 310f);
			Toggle tp = new Toggle { Text = "Predicción «¿Ganamos esta partida?» automática", Checked = valPredict };
			Place(card, tp, 18f, 58f, 384f, 28f);
			Label(card, "TIEMPO PARA VOTAR", 20f, 92f, 380f);
			int[] wins = new int[4] { 60, 120, 180, 300 };
			int pick = Array.IndexOf(wins, valPredWindow);
			Choice(card, new string[4] { "1 min", "2 min", "3 min", "5 min" }, (pick < 0) ? 2 : pick, 20f, 110f, 86f, delegate(int i) { valPredWindow = wins[i]; SaveConfig(); });
			Toggle tm = new Toggle { Text = "Marcas en el VOD al empezar y acabar cada partida", Checked = valMarkers };
			Place(card, tm, 18f, 150f, 384f, 28f);
			Box(card, 20f, 184f, 380f, 116f, delegate(Graphics g, Rectangle r)
			{
				Theme.DrawWrapped(g, "La predicción se abre al entrar en selección de agente y se resuelve sola al acabar, cuando el público ve el final (con el delay). Si la partida se esquiva se cancela, y si no está claro quién ganó (rendición) te avisa para que la resuelvas tú. Solo en competitivo, sin clasificar, Premier, Swiftplay y Spike Rush. Si conectaste Twitch antes de la 4.37, vuelve a conectarlo una vez para dar el permiso de predicciones.", Theme.Body(8f), Theme.Muted, r);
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
			VButton close = new VButton { Kind = ButtonKind.Primary, Text = "Listo", FontSize = 9f };
			Place(f, close, 300f, 342f, 140f, 36f);
			close.Click += delegate { f.Close(); };
			f.ShowDialog(this);
		}
	}
}

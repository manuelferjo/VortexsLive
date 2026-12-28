// Novedades: la primera vez que se abre una versión nueva sale una ventana corta con lo que ha
// cambiado para el usuario (nunca en pleno directo ni la primera vez que se instala).
// Al sacar una versión, añade ARRIBA de ReleaseNews su entrada: frases cortas, para el usuario.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Text;
using System.Windows.Forms;

namespace StreamDelay
{
	internal partial class MainForm
	{
		// Versión → cambios (de la más nueva a la más vieja).
		private static readonly string[][] ReleaseNews = new string[20][]
		{
			new string[2] { "4.45", "• Canjes de puntos en el chat: además de tus recompensas de Twitch, salen las de Twitch (resaltar mensaje, desbloquear o modificar un emote...) y los canjes de puntos de Kick, con lo que escribió el espectador.\n• Predicción de VALORANT: se cancela y se devuelven los puntos si alguna opción no llega a 100 puntos (se cambia en Ajustes → Opciones → VALORANT)." },
			new string[2] { "4.44", "• TikTok: se quita la opción de clave de Streamlabs. Al editar el destino de TikTok eliges entre Restream y TikTok LIVE Producer, y te explica dónde está la clave en cada caso." },
			new string[2] { "4.43", "• Kick y Restream se conectan con un clic: ya no hace falta crearse una app de desarrollador (sigue pudiéndose usar la propia).\n• El programa pasa a llamarse VortexsLive.exe también en las instalaciones antiguas (StreamDelay.exe), con los mismos ajustes y accesos directos.\n• La predicción de VALORANT sobrevive a un reinicio o actualización en mitad de la partida.\n• Interfaz más legible: etiquetas más grandes y con más contraste, textos que ya no se cortan, el aviso de «delay apagado» bien visible, cambio de pestaña más rápido y sin animaciones si las tienes quitadas en Windows, y botones e interruptores que el Narrador de Windows lee.\n• Ajustes más sencillos: lo que casi nadie toca está en «Opciones avanzadas». Con Restream conectado ya no se copia el título de TikTok.\n• VALORANT: «Avisar de cada partida a» también avisa al acabar cada ronda, para que los clips automáticos caigan justo en la jugada." },
			new string[2] { "4.42", "• El chat conjunto y su overlay bajan siempre solos al último mensaje, también cuando sale la tarjeta de la predicción, cargan emotes o llegan muchos mensajes seguidos. Solo se para si subes tú (rueda, barra o dedo); al volver abajo, sigue bajando solo." },
			new string[2] { "4.41", "• Si la ventana se queda congelada, Vortexs Live apunta en %APPDATA%\\VortexsLive\\congelado.txt qué estaba haciendo, para poder arreglarlo.\n• Cambiar de pestaña es más seguro: si algo falla al dibujarla, ya no se queda la anterior pintada encima y el Registro dice el motivo." },
			new string[2] { "4.40", "• Predicción en directo en el chat: mientras se vota, una tarjeta encima del chat (y en su overlay de OBS) enseña los puntos y las personas de cada opción al momento y el tiempo que queda. Al cerrarse la votación se esconde y, al acabar la partida, vuelve 25 s con el resultado: quién ganó y cuántos puntos había en juego (o si se canceló y por qué).\n• VALORANT: la predicción, las marcas y los avisos ya ponen «Summit» en vez de «Plummet» (su nombre interno), y salen bien los mapas del Duelo por equipos." },
			new string[2] { "4.39", "• VALORANT: Ajustes → Opciones → VALORANT tiene un campo nuevo para avisar a una web (por ejemplo la del Road Dúo) de cuándo empieza y acaba cada partida, con la hora exacta y el delay de ese momento. Así los clips automáticos de esa web salen justo en la jugada. Si lo dejas vacío no se manda nada." },
			new string[2] { "4.38", "• Predicción de VALORANT en el chat: al abrirse, al resolverse o al cancelarse sale un aviso 🔮 en el chat conjunto y en su overlay de OBS, a la vez que el público ve el momento (con el delay)." },
			new string[2] { "4.37", "• Título de TikTok desde Vortexs Live: si emites a TikTok a través de Restream, conéctalo en Directo → Título y categoría (fila TikTok) y «Actualizar» cambia también el título de TikTok. Sin Restream, se sigue copiando para pegarlo.\n• Follows, subs y regalos de TikTok y Kick: se reconocen más formatos de aviso, así que salen en el chat y en las alertas en más casos. Si TikTok manda un aviso que aún no se entiende, queda apuntado en el Registro.\n• Chat: en los mensajes de TikTok, «👤 Perfil de TikTok» abre su perfil para silenciarle o bloquearle allí (TikTok no deja moderar desde otros programas).\n• Si los follows de Twitch no pueden llegar porque Twitch no está conectado, el botón de la pestaña Chat lo dice en amarillo.\n• Overlays → Alertas → «Probar una alerta» deja elegir la plataforma y el tipo (follow de TikTok, sub de Kick, raid de Twitch…).\n• Marcar jugadas: Ctrl+Alt+M (o el Mando o el Stream Deck) pone una marca en el VOD de Twitch en ese momento, para encontrar la jugada después.\n• VALORANT en Twitch (Ajustes → Opciones): predicción «¿Ganamos esta partida?» que se abre cuando la partida empieza de verdad (no en selección de agente) y se resuelve sola, y marcas en el VOD al empezar y acabar cada partida. Lo que ve el público va con el retraso del delay." },
			new string[2] { "4.36", "• Apagar el PC con Vortexs Live abierto ya no hace perder las cuentas conectadas: los ajustes se guardan sin quedar nunca a medias, y al apagar se guardan antes que nada (sin preguntar)." },
			new string[2] { "4.35", "• Las cuentas conectadas (Twitch, Kick, YouTube) ya no se pierden al cerrar: si Vortexs Live se abría dos veces, o desde una carpeta donde no puede guardar (por ejemplo dentro del ZIP), había que volver a conectarlas cada vez.\n• Si ya está abierto, al abrirlo otra vez se trae la ventana al frente en vez de abrir una segunda copia." },
			new string[2] { "4.34", "• Botón del altavoz arriba (junto a «English» y «?»): silencia todos los sonidos del programa, como el pitido cuando algo falla. Los avisos se siguen viendo.\n• Los botones de tiempo (30 s, 1 min…) ya no encienden el delay solos: eligen el tiempo y lo activas con el interruptor." },
			new string[2] { "4.33", "• Imagen del resumen: tu logo de Twitch sale más grande y con sus colores de verdad (antes, si tenía fondo transparente, se veía lavado)." },
			new string[2] { "4.32", "• Escena vertical con un clic: Ajustes → Destinos → TikTok → «Montar escena vertical». Pone tu cámara arriba y el juego debajo, sin que los comentarios de TikTok tapen nada." },
			new string[2] { "4.31", "• Resumen del directo: media de espectadores, juegos del día, gráfica e imagen para historias con los colores de tu canal (te llega por Telegram).\n• Más ligero: el delay largo se guarda en el disco y no en la memoria, y los clips solo guardan la calidad principal.\n• En directo va con prioridad alta en Windows, y hay un panel de rendimiento en Ajustes → Registro.\n• Los overlays de OBS cambian al momento.\n• TikTok en vertical con un clic: Ajustes → Destinos → TikTok → «Configurar Aitum Vertical por mí».\n• Arreglado: Twitch ya no se desconecta al volver a abrir, y en las lluvias de subs sale a quién le ha tocado." },
			new string[2] { "4.30", "• Al abrir una versión nueva te contamos aquí, en pocas líneas, qué ha cambiado.\n• Anuncio: lee bien el título de tu directo aunque no tengas Twitch conectado.\n• Prueba sin publicar: la captura es solo del primer post (el del título)." },
			new string[2] { "4.29", "• Anuncio: si Twitch no está conectado, lee el título de tu página de Twitch y se queda con la parte buena (sin emojis ni !comandos).\n• Prueba sin publicar: el post del título sale resaltado en la captura." },
			new string[2] { "4.28", "• Anuncio: la captura es solo de tu post, sin cortes ni barra lateral." },
			new string[2] { "4.27", "• Anuncio: arreglado el hilo de X (el +).\n• Los errores de Telegram dicen qué hacer." },
			new string[2] { "4.26", "• Nuevo (plan Completo): Ajustes → Anuncio. Al empezar en Twitch publica en X tu título con el enlace en el hilo y te prepara las historias de TikTok e Instagram." }
		};

		private const string ReleasesUrl = "https://github.com/manuelferjo/VortexsLive/releases";

		// Última versión cuyas novedades ya se vieron ("" = de antes de que existiera esta ventana).
		private string newsSeen = "";

		private bool newsDone;

		// Unos segundos después de abrir, para no pisar el arranque ni otros avisos.
		private DateTime newsAfter = DateTime.UtcNow.AddSeconds(5.0);

		private static int CompareVersion(string a, string b)
		{
			string[] pa = (a ?? "").Split('.');
			string[] pb = (b ?? "").Split('.');
			for (int i = 0; i < Math.Max(pa.Length, pb.Length); i++)
			{
				int x = 0;
				int y = 0;
				if (i < pa.Length)
				{
					int.TryParse(pa[i], out x);
				}
				if (i < pb.Length)
				{
					int.TryParse(pb[i], out y);
				}
				if (x != y)
				{
					return x.CompareTo(y);
				}
			}
			return 0;
		}

		// Texto con las novedades desde la última vista hasta esta (como mucho 4 versiones).
		private static string NewsSince(string seen)
		{
			StringBuilder sb = new StringBuilder();
			int count = 0;
			bool more = false;
			foreach (string[] n in ReleaseNews)
			{
				if (CompareVersion(n[0], Version) > 0)
				{
					continue;
				}
				// Sin versión vista (se actualiza desde una sin esta ventana): solo la actual.
				if (seen.Length == 0 ? (count >= 1) : (CompareVersion(n[0], seen) <= 0))
				{
					break;
				}
				if (count >= 4)
				{
					more = true;
					break;
				}
				if (sb.Length > 0)
				{
					sb.Append("\n\n");
				}
				if (count > 0 || seen.Length > 0 && CompareVersion(ReleaseNews[0][0], seen) > 0)
				{
					sb.Append(n[0]).Append(":\n");
				}
				sb.Append(n[1]);
				count++;
			}
			if (more)
			{
				sb.Append("\n\n… y más en la web.");
			}
			return sb.ToString();
		}

		// Desde el temporizador: enseña las novedades cuando se pueda.
		private void NewsTick()
		{
			if (newsDone || DateTime.UtcNow < newsAfter)
			{
				return;
			}
			if (firstRun)
			{
				newsDone = true;
				newsSeen = Version;
				return;
			}
			if (!wizardDone || licNoticeOpen || engine.OutputActive || !base.Visible || base.OwnedForms.Length > 0)
			{
				return;
			}
			newsDone = true;
			if (newsSeen == Version)
			{
				return;
			}
			string text = NewsSince(newsSeen);
			newsSeen = Version;
			SaveConfig();
			if (text.Length > 0)
			{
				NewsDialog(text);
			}
		}

		private void NewsDialog(string text)
		{
			licNoticeOpen = true;
			try
			{
				Form f = DarkForm("Novedades", 440, 380);
				Box(f, 24f, 20f, 392f, 280f, delegate(Graphics g, Rectangle r)
				{
					Card.Glow(g, new RectangleF(-r.Width * 0.2f, -r.Height * 0.4f, r.Width * 0.9f, r.Height * 0.8f), Color.FromArgb(40, Theme.Yellow));
					Theme.DrawText(g, "VORTEXS LIVE " + Version, Theme.Mono(7.5f), Theme.Violet, new RectangleF(0f, 0f, r.Width, S(18f)), StringAlignment.Near, StringAlignment.Center);
					Theme.DrawText(g, "Novedades de la " + Version, Theme.Display(16f), Theme.Text, new RectangleF(0f, S(20f), r.Width, S(34f)), StringAlignment.Near, StringAlignment.Center);
					Theme.DrawWrapped(g, text, Theme.Body(9f), Theme.Muted, new RectangleF(0f, S(64f), r.Width, r.Height - S(64f)));
				});
				VButton web = new VButton { Kind = ButtonKind.Ghost, Text = "Ver todas en la web", FontSize = 9f };
				VButton ok = new VButton { Kind = ButtonKind.Primary, Text = "¡Entendido!", FontSize = 10f };
				Place(f, web, 24f, 312f, 210f, 44f);
				Place(f, ok, 244f, 312f, 172f, 44f);
				web.Click += delegate
				{
					Http.OpenBrowser(ReleasesUrl);
					f.Close();
				};
				ok.Click += delegate
				{
					f.Close();
				};
				f.ShowDialog(this);
				f.Dispose();
			}
			finally
			{
				licNoticeOpen = false;
			}
		}

		private void LoadNewsConfig(Dictionary<string, string> raw)
		{
			string v;
			newsSeen = raw.TryGetValue("news_seen", out v) ? v.Trim() : "";
		}

		private void SaveNewsConfig(List<string> lines)
		{
			lines.Add("news_seen=" + newsSeen);
		}
	}
}

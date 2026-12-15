// Lee el estado de VALORANT del cliente de Riot de este PC (solo lectura, como los trackers):
// el archivo "lockfile" del cliente dice el puerto y la contraseña de su servidor local
// (https://127.0.0.1:<puerto>), y su "presencia" de chat dice si estás en el menú, en selección
// de agente o en partida, el mapa, la cola y el marcador. No toca el juego ni manda nada a Riot.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Security;
using System.Text;
using System.Web.Script.Serialization;

namespace StreamDelay
{
	internal class ValorantState
	{
		public string Loop = "";      // MENUS, PREGAME (selección de agente) o INGAME
		public string Map = "";       // ruta interna del mapa (/Game/Maps/Ascent/Ascent)
		public string Queue = "";     // competitive, unrated, swiftplay, deathmatch…
		public int Ally;              // rondas de tu equipo
		public int Enemy;             // rondas del rival
	}

	internal static class RiotLocal
	{
		private static bool certHooked;
		private static string myPuuid = "";
		private static string lastPort = "";

		private static string LockfilePath
		{
			get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Riot Games", "Riot Client", "Config", "lockfile"); }
		}

		// El servidor local de Riot usa un certificado propio: se acepta solo para 127.0.0.1.
		private static void HookCert()
		{
			if (certHooked)
			{
				return;
			}
			certHooked = true;
			RemoteCertificateValidationCallback previous = ServicePointManager.ServerCertificateValidationCallback;
			ServicePointManager.ServerCertificateValidationCallback = delegate(object sender, System.Security.Cryptography.X509Certificates.X509Certificate cert, System.Security.Cryptography.X509Certificates.X509Chain chain, SslPolicyErrors errors)
			{
				HttpWebRequest req = sender as HttpWebRequest;
				if (req != null && req.RequestUri.Host == "127.0.0.1")
				{
					return true;
				}
				if (previous != null)
				{
					return previous(sender, cert, chain, errors);
				}
				return errors == SslPolicyErrors.None;
			};
		}

		private static string Get(string port, string password, string path)
		{
			HttpWebRequest req = (HttpWebRequest)WebRequest.Create("https://127.0.0.1:" + port + path);
			req.Timeout = 3000;
			req.ReadWriteTimeout = 3000;
			req.Proxy = null;
			req.Headers["Authorization"] = "Basic " + Convert.ToBase64String(Encoding.UTF8.GetBytes("riot:" + password));
			using (WebResponse resp = req.GetResponse())
			using (StreamReader sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
			{
				return sr.ReadToEnd();
			}
		}

		// null = VALORANT (o el cliente de Riot) no está abierto.
		public static ValorantState Read()
		{
			string lockfile = LockfilePath;
			if (!File.Exists(lockfile))
			{
				return null;
			}
			string text;
			using (FileStream fs = new FileStream(lockfile, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
			using (StreamReader sr = new StreamReader(fs))
			{
				text = sr.ReadToEnd();
			}
			string[] parts = text.Split(':');
			if (parts.Length < 5)
			{
				return null;
			}
			string port = parts[2];
			string password = parts[3];
			HookCert();
			JavaScriptSerializer json = new JavaScriptSerializer { MaxJsonLength = 16 * 1024 * 1024 };
			if (port != lastPort || myPuuid.Length == 0)
			{
				lastPort = port;
				myPuuid = Str(json.DeserializeObject(Get(port, password, "/chat/v1/session")), "puuid");
			}
			object presences = json.DeserializeObject(Get(port, password, "/chat/v4/presences"));
			IEnumerable list = Find(presences, "presences") as IEnumerable;
			if (list == null)
			{
				return null;
			}
			foreach (object p in list)
			{
				if (Str(p, "puuid") != myPuuid || Str(p, "product") != "valorant")
				{
					continue;
				}
				string priv = Str(p, "private");
				if (priv.Length == 0)
				{
					return null;
				}
				object d = json.DeserializeObject(Encoding.UTF8.GetString(Convert.FromBase64String(priv)));
				// Según la versión del juego los datos van sueltos o dentro de matchPresenceData /
				// partyPresenceData: se buscan por nombre en todo el árbol.
				ValorantState st = new ValorantState();
				st.Loop = (Find(d, "sessionLoopState") ?? "").ToString().ToUpperInvariant();
				st.Map = (Find(d, "matchMap") ?? "").ToString();
				st.Queue = (Find(d, "queueId") ?? "").ToString().ToLowerInvariant();
				st.Ally = Int(Find(d, "partyOwnerMatchScoreAllyTeam"));
				st.Enemy = Int(Find(d, "partyOwnerMatchScoreEnemyTeam"));
				return st;
			}
			return null;
		}

		private static string Str(object o, string key)
		{
			IDictionary<string, object> d = o as IDictionary<string, object>;
			object v;
			return (d != null && d.TryGetValue(key, out v) && v != null) ? v.ToString() : "";
		}

		private static int Int(object v)
		{
			int n;
			return (v != null && int.TryParse(v.ToString(), out n)) ? n : 0;
		}

		// Primer valor con esa clave en cualquier nivel.
		private static object Find(object o, string key)
		{
			IDictionary<string, object> d = o as IDictionary<string, object>;
			if (d != null)
			{
				object v;
				if (d.TryGetValue(key, out v))
				{
					return v;
				}
				foreach (KeyValuePair<string, object> kv in d)
				{
					object r = Find(kv.Value, key);
					if (r != null)
					{
						return r;
					}
				}
				return null;
			}
			if (o is IEnumerable && !(o is string))
			{
				foreach (object item in (IEnumerable)o)
				{
					object r = Find(item, key);
					if (r != null)
					{
						return r;
					}
				}
			}
			return null;
		}

		// "/Game/Maps/Ascent/Ascent" → "Ascent". Algunos mapas tienen nombre interno distinto.
		public static string MapName(string path)
		{
			if (string.IsNullOrEmpty(path))
			{
				return "";
			}
			string[] seg = path.Trim('/').Split('/');
			string raw = seg[seg.Length - 1];
			switch (raw.ToLowerInvariant())
			{
				case "triad": return "Haven";
				case "duality": return "Bind";
				case "bonsai": return "Split";
				case "port": return "Icebox";
				case "foxtrot": return "Breeze";
				case "canyon": return "Fracture";
				case "pitt": return "Pearl";
				case "jam": return "Lotus";
				case "juliett": return "Sunset";
				case "infinity": return "Abyss";
				case "rook": return "Corrode";
				case "plummet": return "Summit";
				case "range": return "Campo de tiro";
				// Mapas de Duelo por equipos
				case "hurm_alley": return "District";
				case "hurm_yard": return "Piazza";
				case "hurm_bowl": return "Kasbah";
				case "hurm_helix": return "Drift";
				case "hurm_hightide": return "Glitz";
				default: return raw;
			}
		}

		// Rondas que hacen falta para ganar en esa cola (0 = cola sin ganador claro: DM, personalizada…).
		public static int RoundsToWin(string queue)
		{
			switch (queue)
			{
				case "competitive":
				case "unrated":
				case "premier":
					return 13;
				case "swiftplay":
					return 5;
				case "spikerush":
					return 4;
				default:
					return 0;
			}
		}
	}
}

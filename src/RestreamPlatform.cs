// Restream: para cambiar el título de TikTok (y de los demás canales que tengas en Restream) desde
// Vortexs Live. TikTok no deja que otros programas cambien el título, pero Restream sí lo cambia por
// ti al empezar a emitir. Inicio de sesión OAuth: se abre el navegador y Restream vuelve a
// http://localhost:17563/callback (como Kick). Restream no deja cambiar la categoría por su API.
using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;

namespace StreamDelay
{
	internal class RestreamPlatform : Platform
	{
		public static string ApiBase = "https://api.restream.io";

		private const string Scopes = "profile.read channels.read channels.write";

		public static string RedirectUri
		{
			get { return KickPlatform.RedirectUri; }
		}

		public override string Name
		{
			get { return "Restream"; }
		}

		public override string Key
		{
			get { return "restream"; }
		}

		public override bool NeedsSecret
		{
			get { return true; }
		}

		public override bool SupportsProxy
		{
			get { return true; }
		}

		public override string ConsoleUrl
		{
			get { return "https://developers.restream.io/apps"; }
		}

		private Dictionary<string, string> BasicAuth()
		{
			return new Dictionary<string, string> { { "Authorization", "Basic " + Convert.ToBase64String(Encoding.UTF8.GetBytes(ClientId + ":" + ClientSecret)) } };
		}

		// Restream responde con access_token o accessToken según la versión: se aceptan los dos.
		private static Dictionary<string, object> Normalize(Dictionary<string, object> r)
		{
			if (r == null)
			{
				return new Dictionary<string, object>();
			}
			if (Http.Str(r, "access_token").Length == 0 && Http.Str(r, "accessToken").Length > 0)
			{
				r["access_token"] = r["accessToken"];
			}
			if (Http.Str(r, "refresh_token").Length == 0 && Http.Str(r, "refreshToken").Length > 0)
			{
				r["refresh_token"] = r["refreshToken"];
			}
			if (Http.Str(r, "expires_in").Length == 0 && Http.Str(r, "accessTokenExpiresIn").Length > 0)
			{
				r["expires_in"] = r["accessTokenExpiresIn"];
			}
			return r;
		}

		public override void Login(ILoginUi ui)
		{
			byte[] stateBytes = new byte[16];
			using (RandomNumberGenerator rng = RandomNumberGenerator.Create())
			{
				rng.GetBytes(stateBytes);
			}
			string state = Convert.ToBase64String(stateBytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
			string cid = UsesProxy ? ProxyClientId() : ClientId;
			string url = ApiBase + "/login?" + Http.Form("response_type", "code", "client_id", cid, "redirect_uri", RedirectUri, "scope", Scopes, "state", state);
			string code = KickPlatform.WaitForCode(ui, url, state, "Restream");
			string form = Http.Form("grant_type", "authorization_code", "code", code, "redirect_uri", RedirectUri);
			SetTokens(Normalize(UsesProxy ? ProxyToken(form) : Http.Send("POST", ApiBase + "/oauth/token", null, BasicAuth(), "application/x-www-form-urlencoded", form)));
			FinishLogin();
		}

		protected override void DoRefresh()
		{
			string form = Http.Form("grant_type", "refresh_token", "refresh_token", refresh);
			SetTokens(Normalize(UsesProxy ? ProxyToken(form) : Http.Send("POST", ApiBase + "/oauth/token", null, BasicAuth(), "application/x-www-form-urlencoded", form)));
		}

		protected override void LoadAccount()
		{
			Dictionary<string, object> profile = Api("GET", ApiBase + "/v2/user/profile", null, null);
			Account = Http.Str(profile, "username");
		}

		// Canales de Restream encendidos (los que reciben la emisión).
		private List<Dictionary<string, object>> ActiveChannels()
		{
			List<Dictionary<string, object>> active = new List<Dictionary<string, object>>();
			foreach (Dictionary<string, object> ch in Http.Arr(Api("GET", ApiBase + "/v2/user/channel/all", null, null), "data"))
			{
				if (Http.Str(ch, "active").ToLowerInvariant() == "true")
				{
					active.Add(ch);
				}
			}
			return active;
		}

		// Restream no tiene categorías en su API.
		public override List<Category> Search(string q)
		{
			return new List<Category>();
		}

		public override void ReadCurrent(out string title, out Category cat)
		{
			title = "";
			cat = null;
			List<Dictionary<string, object>> channels = ActiveChannels();
			if (channels.Count > 0)
			{
				title = Http.Str(Api("GET", ApiBase + "/v2/user/channel/" + Http.Str(channels[0], "id") + "/meta", null, null), "title");
			}
		}

		// Cambia el título en todos los canales encendidos de Restream (como su botón "Update Titles").
		public override void Update(string title, Category cat)
		{
			if (title == null)
			{
				return;
			}
			List<Dictionary<string, object>> channels = ActiveChannels();
			if (channels.Count == 0)
			{
				throw new ApiException(0, "no tienes ningún canal encendido en Restream (enciende TikTok en restream.io)");
			}
			foreach (Dictionary<string, object> ch in channels)
			{
				Api("PATCH", ApiBase + "/v2/user/channel/" + Http.Str(ch, "id") + "/meta", null, new Dictionary<string, object> { { "title", title } });
			}
		}
	}
}

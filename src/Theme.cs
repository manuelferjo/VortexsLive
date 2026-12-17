// Aspecto de la ventana: colores, fuentes (incluidas dentro del .exe), escala según los ppp de la
// pantalla y ayudas de dibujo (rectángulos redondeados, degradado de la marca, textos).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace StreamDelay
{
	internal static class Theme
	{
		// ---------- Colores (los mismos que la web y las páginas del chat y el Mando) ----------

		public static readonly Color Bg = Color.FromArgb(9, 9, 12);

		public static readonly Color Surface = Color.FromArgb(17, 17, 22);

		public static readonly Color Elevated = Color.FromArgb(23, 23, 32);

		public static readonly Color Input = Color.FromArgb(14, 14, 19);

		public static readonly Color Border = Color.FromArgb(38, 38, 46);

		public static readonly Color BorderHi = Color.FromArgb(56, 54, 70);

		public static readonly Color Text = Color.FromArgb(244, 244, 245);

		public static readonly Color Muted = Color.FromArgb(192, 192, 202);

		public static readonly Color Dim = Color.FromArgb(156, 156, 168);

		public static readonly Color Violet = Color.FromArgb(192, 154, 253);

		public static readonly Color VioletLight = Color.FromArgb(214, 191, 255);

		public static readonly Color VioletPale = Color.FromArgb(227, 213, 255);

		public static readonly Color Yellow = Color.FromArgb(237, 225, 3);

		public static readonly Color Red = Color.FromArgb(255, 70, 85);

		public static readonly Color Green = Color.FromArgb(52, 211, 153);

		// 1 a 96 ppp (100 %), 1,5 a 144 ppp (150 %)…
		public static float Scale = 1f;

		private static readonly PrivateFontCollection pfc = new PrivateFontCollection();

		private static readonly Dictionary<string, Font> cache = new Dictionary<string, Font>();

		// Medida de diseño → píxeles de esta pantalla.
		public static int S(float v)
		{
			return (int)Math.Round(v * Scale);
		}

		// Al arrancar: lee la escala de la pantalla y carga las fuentes .ttf que van dentro del .exe.
		public static void Init()
		{
			try
			{
				using (Graphics graphics = Graphics.FromHwnd(IntPtr.Zero))
				{
					Scale = graphics.DpiX / 96f;
				}
			}
			catch
			{
				Scale = 1f;
			}
			if (Scale < 1f)
			{
				Scale = 1f;
			}
			Assembly assembly = typeof(Theme).Assembly;
			foreach (string resource in assembly.GetManifestResourceNames())
			{
				if (!resource.EndsWith(".ttf", StringComparison.OrdinalIgnoreCase))
				{
					continue;
				}
				try
				{
					byte[] font;
					using (Stream stream = assembly.GetManifestResourceStream(resource))
					{
						font = new byte[stream.Length];
						int got;
						for (int j = 0; j < font.Length; j += got)
						{
							got = stream.Read(font, j, font.Length - j);
							if (got <= 0)
							{
								break;
							}
						}
					}
					// AddMemoryFont necesita que la memoria siga ahí mientras se use la fuente: no se libera.
					IntPtr memory = Marshal.AllocCoTaskMem(font.Length);
					Marshal.Copy(font, 0, memory, font.Length);
					pfc.AddMemoryFont(memory, font.Length);
				}
				catch
				{
				}
			}
		}

		private static FontFamily Family(string name)
		{
			foreach (FontFamily family in pfc.Families)
			{
				if (string.Equals(family.Name, name, StringComparison.OrdinalIgnoreCase))
				{
					return family;
				}
			}
			return null;
		}

		// Fuente incluida (o la de Windows indicada si no está), a tamaño en puntos y ya escalada.
		// Se guardan para no crear la misma fuente cada vez que se dibuja.
		private static Font Make(string family, float size, FontStyle style, string fallback)
		{
			string key = family + "|" + size + "|" + (int)style;
			Font value;
			if (cache.TryGetValue(key, out value))
			{
				return value;
			}
			float emSize = size * 96f / 72f * Scale;
			try
			{
				FontFamily found = Family(family);
				if (found != null)
				{
					// Si la familia no tiene ese estilo, se usa el que tenga.
					FontStyle available = style;
					if (!found.IsStyleAvailable(available))
					{
						available = ((!found.IsStyleAvailable(FontStyle.Regular)) ? FontStyle.Bold : FontStyle.Regular);
					}
					value = new Font(found, emSize, available, GraphicsUnit.Pixel);
				}
			}
			catch
			{
				value = null;
			}
			if (value == null)
			{
				value = new Font(fallback, emSize, (style != FontStyle.Regular) ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
			}
			cache[key] = value;
			return value;
		}

		// Títulos y cifras grandes.
		public static Font Display(float size)
		{
			return Make("Outfit", size, FontStyle.Bold, "Segoe UI Semibold");
		}

		// Tamaños mínimos para que todo se lea bien: 8 pt el texto y 7,5 pt las etiquetas en mayúsculas
		// (en mayúsculas se ven más grandes). Lo que se pida más pequeño sale con el mínimo.
		public const float MinBody = 8f;

		public const float MinMono = 7.5f;

		public static Font Body(float size)
		{
			return Make("Plus Jakarta Sans", Math.Max(MinBody, size), FontStyle.Regular, "Segoe UI");
		}

		public static Font BodySemi(float size)
		{
			return Make("Plus Jakarta Sans SemiBold", Math.Max(MinBody, size), FontStyle.Regular, "Segoe UI Semibold");
		}

		public static Font BodyBold(float size)
		{
			return Make("Plus Jakarta Sans", Math.Max(MinBody, size), FontStyle.Bold, "Segoe UI Semibold");
		}

		[System.Runtime.InteropServices.DllImport("user32.dll")]
		private static extern bool SystemParametersInfo(uint action, uint param, ref bool value, uint winIni);

		private static int animCache = -1;

		private static DateTime animChecked;

		// "Mostrar animaciones en Windows" (Configuración → Accesibilidad → Efectos visuales). Si está
		// quitado, Vortexs Live tampoco anima los cambios de pestaña ni los avisos.
		public static bool AnimationsOn
		{
			get
			{
				if (animCache < 0 || (DateTime.UtcNow - animChecked).TotalSeconds > 30)
				{
					bool on = true;
					try
					{
						bool v = true;
						if (SystemParametersInfo(0x1042, 0, ref v, 0)) // SPI_GETCLIENTAREAANIMATION
						{
							on = v;
						}
						on = on && SystemInformation.UIEffectsEnabled;
					}
					catch
					{
					}
					animCache = on ? 1 : 0;
					animChecked = DateTime.UtcNow;
				}
				return animCache == 1;
			}
		}

		// Etiquetas en mayúsculas ("DELAY EN DIRECTO"). Las pequeñas (etiquetas) van en la letra normal
		// seminegrita y un poco más grandes, que se leen mejor al lado del juego; la de máquina queda
		// para cifras y textos más grandes.
		public static Font Mono(float size)
		{
			if (size < 9f)
			{
				return Make("Plus Jakarta Sans SemiBold", Math.Max(MinBody, size + 0.75f), FontStyle.Regular, "Segoe UI Semibold");
			}
			return Make("JetBrains Mono Medium", Math.Max(MinMono, size), FontStyle.Regular, "Consolas");
		}

		// Cifras (segundos, espectadores) en la letra de máquina, a cualquier tamaño.
		public static Font Digits(float size)
		{
			return Make("JetBrains Mono Medium", Math.Max(MinMono, size), FontStyle.Regular, "Consolas");
		}

		// La misma fuente un poco más pequeña (para textos largos que no caben en su recuadro).
		private static Font Smaller(Font f, float factor)
		{
			string key = "~" + f.FontFamily.Name + "|" + f.Size * factor + "|" + (int)f.Style;
			Font value;
			if (cache.TryGetValue(key, out value))
			{
				return value;
			}
			value = new Font(f.FontFamily, f.Size * factor, f.Style, f.Unit);
			cache[key] = value;
			return value;
		}

		public static Font Native(float size)
		{
			return Make("", size, FontStyle.Regular, "Segoe UI");
		}

		// ---------- Dibujo ----------

		// Rectángulo con las esquinas redondeadas.
		public static GraphicsPath Round(RectangleF r, float radius)
		{
			GraphicsPath path = new GraphicsPath();
			float d = Math.Min(radius * 2f, Math.Min(r.Width, r.Height));
			if (d <= 1f)
			{
				path.AddRectangle(r);
				return path;
			}
			path.AddArc(r.X, r.Y, d, d, 180f, 90f);
			path.AddArc(r.Right - d, r.Y, d, d, 270f, 90f);
			path.AddArc(r.Right - d, r.Bottom - d, d, d, 0f, 90f);
			path.AddArc(r.X, r.Bottom - d, d, d, 90f, 90f);
			path.CloseFigure();
			return path;
		}

		// Degradado de la marca: violeta → amarillo (con withPale, pasando por violeta claro).
		public static LinearGradientBrush Brand(RectangleF r, bool withPale)
		{
			if (r.Width < 1f)
			{
				r.Width = 1f;
			}
			if (r.Height < 1f)
			{
				r.Height = 1f;
			}
			LinearGradientBrush brush = new LinearGradientBrush(new RectangleF(r.X - 1f, r.Y - 1f, r.Width + 2f, r.Height + 2f), Violet, Yellow, 20f);
			if (withPale)
			{
				ColorBlend blend = new ColorBlend(3);
				blend.Colors = new Color[3] { Violet, VioletPale, Yellow };
				blend.Positions = new float[3] { 0f, 0.45f, 1f };
				brush.InterpolationColors = blend;
			}
			return brush;
		}

		public static void Quality(Graphics g)
		{
			g.SmoothingMode = SmoothingMode.AntiAlias;
			g.PixelOffsetMode = PixelOffsetMode.HighQuality;
			g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
			g.InterpolationMode = InterpolationMode.HighQualityBicubic;
		}

		// Texto en una línea (con "…" si no cabe).
		public static void DrawText(Graphics g, string s, Font f, Color c, RectangleF r, StringAlignment h, StringAlignment v)
		{
			s = I18n.Tr(s);
			// Con emojis, en color (DirectWrite); si no se puede, como siempre.
			if (ColorText.HasEmoji(s) && f.Unit == GraphicsUnit.Pixel)
			{
				Rectangle box = Rectangle.Round(r);
				box.Offset((int)g.Transform.OffsetX, (int)g.Transform.OffsetY);
				if (ColorText.Draw(g, s, f.FontFamily.Name, f.Size, f.Bold, c, box, h, v))
				{
					return;
				}
			}
			using (StringFormat format = new StringFormat())
			{
				using (SolidBrush brush = new SolidBrush(c))
				{
					format.Alignment = h;
					format.LineAlignment = v;
					format.Trimming = StringTrimming.EllipsisCharacter;
					format.FormatFlags = StringFormatFlags.NoWrap;
					// Si no cabe, primero se encoge un poco (hasta un 80 %) antes de cortarlo con "…".
					if (r.Width > 0f && s.Length > 0)
					{
						float w = g.MeasureString(s, f, PointF.Empty, StringFormat.GenericTypographic).Width;
						if (w > r.Width)
						{
							float factor = Math.Max(0.72f, (float)Math.Floor(r.Width / w * 20f) / 20f); // en pasos de 5 % (cada tamaño se guarda en caché)
							f = Smaller(f, factor);
						}
					}
					g.DrawString(s, f, brush, r, format);
				}
			}
		}

		// Texto en varias líneas.
		public static void DrawWrapped(Graphics g, string s, Font f, Color c, RectangleF r)
		{
			s = I18n.Tr(s);
			// Con la letra mínima más grande, algún texto largo puede no caber: se encoge un poco
			// (como mucho hasta el tamaño de antes) en vez de cortarse.
			for (int i = 0; i < 2; i++)
			{
				SizeF need = g.MeasureString(s, f, (int)Math.Max(1f, r.Width));
				if (need.Height <= r.Height + 1f)
				{
					break;
				}
				f = Smaller(f, 0.95f);
			}
			using (StringFormat format = new StringFormat())
			{
				using (SolidBrush brush = new SolidBrush(c))
				{
					format.Trimming = StringTrimming.EllipsisWord;
					g.DrawString(s, f, brush, r, format);
				}
			}
		}

		public static SizeF Measure(Graphics g, string s, Font f)
		{
			return g.MeasureString(s, f, new PointF(0f, 0f), StringFormat.GenericTypographic);
		}

		// Altura de la fuente sobre la línea base, en píxeles (para alinear textos de distinto tamaño).
		public static float Ascent(Graphics g, Font f)
		{
			FontFamily family = f.FontFamily;
			float pixels = ((f.Unit == GraphicsUnit.Pixel) ? f.Size : (f.SizeInPoints * g.DpiY / 72f));
			return pixels * (float)family.GetCellAscent(f.Style) / (float)family.GetEmHeight(f.Style);
		}

		// Mezcla de dos colores (t = 0 → a, t = 1 → b).
		public static Color Mix(Color a, Color b, float t)
		{
			return Color.FromArgb((int)((float)(int)a.A + (float)(b.A - a.A) * t), (int)((float)(int)a.R + (float)(b.R - a.R) * t), (int)((float)(int)a.G + (float)(b.G - a.G) * t), (int)((float)(int)a.B + (float)(b.B - a.B) * t));
		}

		[DllImport("dwmapi.dll")]
		private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

		// Barra de título oscura (Windows 10/11): modo oscuro (atributo 20, o 19 en Windows 10 antiguos),
		// color de la barra (35) y del borde (34). En versiones que no lo admiten no pasa nada.
		public static void DarkTitleBar(IntPtr hwnd)
		{
			try
			{
				int dark = 1;
				if (DwmSetWindowAttribute(hwnd, 20, ref dark, 4) != 0)
				{
					DwmSetWindowAttribute(hwnd, 19, ref dark, 4);
				}
				// Los colores van como 0x00BBGGRR.
				int caption = Bg.R | (Bg.G << 8) | (Bg.B << 16);
				DwmSetWindowAttribute(hwnd, 35, ref caption, 4);
				int border = 3811891;
				DwmSetWindowAttribute(hwnd, 34, ref border, 4);
			}
			catch
			{
			}
		}
	}
}

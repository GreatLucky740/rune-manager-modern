using System.Drawing;
using System;
using System.Collections.Generic;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;

namespace RuneManagerModern
{
	internal sealed class RtaPeekShot
	{
		public string Text = "";

		public string Element = "";

		public Bitmap Portrait;
	}

	internal static class RtaPeekName
	{
		private struct RECT
		{
			public int Left;

			public int Top;

			public int Right;

			public int Bottom;
		}

		private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

		private static readonly string[] GemNames = new string[5] { "water", "fire", "wind", "light", "dark" };

		private static Bitmap[] gemBmps;

		private static bool gemTried;

		private static int lastGemX;

		private static int lastGemY;

		private static int lastGemS;

		public static bool LooksLikeMonsterCard(string text)
		{
			string text2 = Compact(text);
			if (text2.IndexOf("maxlv") < 0)
			{
				return false;
			}
			return text2.IndexOf("attack") >= 0 || text2.IndexOf("atk") >= 0 || text2.IndexOf("def") >= 0 || text2.IndexOf("spd") >= 0 || text2.IndexOf("hp") >= 0;
		}

		public static string Fold(string s)
		{
			if (string.IsNullOrEmpty(s))
			{
				return "";
			}
			string text = s.ToLowerInvariant().Normalize(NormalizationForm.FormD);
			StringBuilder stringBuilder = new StringBuilder(text.Length);
			string text2 = text;
			foreach (char c in text2)
			{
				if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
				{
					stringBuilder.Append(c);
				}
			}
			return stringBuilder.ToString();
		}

		public static RtaMonster Match(string ocr, IList<RtaMonster> all)
		{
			return Match(ocr, all, "", null, null);
		}

		public static RtaMonster Match(string ocr, IList<RtaMonster> all, string element)
		{
			return Match(ocr, all, element, null, null);
		}

		public static RtaMonster Match(string ocr, IList<RtaMonster> all, string element, Bitmap portrait, string iconDir)
		{
			if (all == null || all.Count == 0)
			{
				return null;
			}
			string text = Fold(element ?? "");
			bool flag = LooksLikeMonsterCard(ocr);
			if (!flag && text.Length == 0)
			{
				return null;
			}
			string hay = WordHay(ocr);
			List<RtaMonster> list = new List<RtaMonster>();
			int num = 0;
			for (int i = 0; i < all.Count; i++)
			{
				RtaMonster rtaMonster = all[i];
				if (rtaMonster == null || string.IsNullOrEmpty(rtaMonster.Name))
				{
					continue;
				}
				string text2 = Fold(rtaMonster.Name).Trim();
				if (text2.Length < 3)
				{
					continue;
				}
				string text3 = BareName(text2);
				if (text3.Length >= 3 && ContainsWord(hay, text3))
				{
					if (text3.Length > num)
					{
						list.Clear();
						num = text3.Length;
						list.Add(rtaMonster);
					}
					else if (text3.Length == num)
					{
						list.Add(rtaMonster);
					}
				}
			}
			if (list.Count == 0)
			{
				if (!flag)
				{
					return null;
				}
				return Fuzzy(hay, all, text, portrait, iconDir);
			}
			return PickOne(list, text, portrait, iconDir);
		}

		public static string ElementOf(RtaMonster m)
		{
			if (m == null)
			{
				return "";
			}
			string text = Fold(m.Element ?? "");
			switch (text)
			{
			default:
				if (!(text == "dark"))
				{
					switch (m.Id % 10)
					{
					case 1:
						return "water";
					case 2:
						return "fire";
					case 3:
						return "wind";
					case 4:
						return "light";
					case 5:
						return "dark";
					default:
						return "";
					}
				}
				goto case "water";
			case "water":
			case "fire":
			case "wind":
			case "light":
				return text;
			}
		}

		public static void LoadElementGems(string dir)
		{
			DisposeGems();
			gemTried = true;
			if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir))
			{
				return;
			}
			Bitmap[] array = new Bitmap[5];
			for (int i = 0; i < 5; i++)
			{
				string path = Path.Combine(dir, "el-" + GemNames[i] + ".png");
				if (!File.Exists(path))
				{
					for (int j = 0; j < i; j++)
					{
						array[j].Dispose();
					}
					return;
				}
				using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
				{
					using (Image original = Image.FromStream(stream))
					{
						array[i] = new Bitmap(original);
					}
				}
			}
			gemBmps = array;
		}

		private static void DisposeGems()
		{
			if (gemBmps == null)
			{
				return;
			}
			for (int i = 0; i < gemBmps.Length; i++)
			{
				if (gemBmps[i] != null)
				{
					gemBmps[i].Dispose();
				}
			}
			gemBmps = null;
		}

		private static void EnsureGems()
		{
			if (gemTried)
			{
				return;
			}
			string[] array = new string[2]
			{
				Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "assets", "rta"),
				Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "assets", "rta"))
			};
			for (int i = 0; i < array.Length; i++)
			{
				if (File.Exists(Path.Combine(array[i], "el-water.png")))
				{
					LoadElementGems(array[i]);
					return;
				}
			}
			gemTried = true;
		}

		public static string DetectElement(Bitmap bmp)
		{
			lastGemS = 0;
			if (bmp == null || bmp.Width < 20 || bmp.Height < 20)
			{
				return "";
			}
			string text = MatchGemIcons(bmp, true);
			if (text.Length > 0)
			{
				return text;
			}
			text = MatchGemIcons(bmp, false);
			if (text.Length > 0)
			{
				return text;
			}
			return DetectElementHue(bmp);
		}

		private static string DetectElementHue(Bitmap bmp)
		{
			string text = "";
			int num = -1;
			int num2 = 0;
			double[] array = new double[5] { 0.1, 0.14, 0.18, 0.22, 0.26 };
			for (int i = 0; i < array.Length; i++)
			{
				int num3 = Math.Max(1, (int)((double)bmp.Height * array[i]));
				int num4 = Math.Min(bmp.Height, num3 + Math.Max(8, (int)((double)bmp.Height * 0.055)));
				int num5 = (int)((double)bmp.Width * 0.4);
				int num6 = (int)((double)bmp.Width * 0.48);
				if (num6 - num5 < 8 || num4 - num3 < 6)
				{
					continue;
				}
				int num7 = 0;
				int num8 = 0;
				int num9 = 0;
				int num10 = 0;
				int num11 = 0;
				for (int j = num3; j < num4; j++)
				{
					for (int k = num5; k < num6; k++)
					{
						Color pixel = bmp.GetPixel(k, j);
						float hue = pixel.GetHue();
						float saturation = pixel.GetSaturation();
						float brightness = pixel.GetBrightness();
						if (saturation < 0.18f || brightness < 0.16f || (hue > 18f && hue < 42f && saturation < 0.62f && brightness < 0.5f) || (hue >= 300f && hue < 348f) || (brightness > 0.5f && hue >= 32f && hue < 58f && saturation > 0.34f))
						{
							continue;
						}
						if (saturation < 0.4f && brightness > 0.58f && brightness < 0.92f)
						{
							num10++;
						}
						else if (!(saturation < 0.38f) && !(brightness > 0.88f))
						{
							if (hue <= 16f || hue >= 348f)
							{
								num7++;
							}
							else if (hue < 40f && saturation > 0.52f)
							{
								num7++;
							}
							else if (hue >= 48f && hue < 78f && saturation > 0.45f)
							{
								num9++;
							}
							else if (hue >= 165f && hue < 215f)
							{
								num8++;
							}
							else if (hue >= 255f && hue < 295f)
							{
								num11++;
							}
						}
					}
				}
				int w = 0;
				int w2 = 0;
				string el = "";
				ScoreEl(num7, "fire", ref w, ref w2, ref el);
				ScoreEl(num8, "water", ref w, ref w2, ref el);
				ScoreEl(num9, "wind", ref w, ref w2, ref el);
				ScoreEl(num10, "light", ref w, ref w2, ref el);
				ScoreEl(num11, "dark", ref w, ref w2, ref el);
				int num12 = w - w2;
				if (w >= 5 && (num12 > num || (num12 == num && w > num2)))
				{
					num = num12;
					num2 = w;
					text = el;
				}
			}
			return (num2 >= 5) ? text : "";
		}

		private static void ScoreEl(int n, string name, ref int w0, ref int w1, ref string el)
		{
			if (n > w0)
			{
				w1 = w0;
				w0 = n;
				el = name;
			}
			else if (n > w1)
			{
				w1 = n;
			}
		}

		private static string MatchGemIcons(Bitmap bmp, bool headerOnly)
		{
			int width = bmp.Width;
			int height = bmp.Height;
			int stride;
			byte[] array = Copy32(bmp, out stride);
			byte[] array2 = new byte[width * height];
			for (int i = 0; i < height; i++)
			{
				int num = i * stride;
				int num2 = i * width;
				for (int j = 0; j < width; j++)
				{
					int num3 = num + j * 4;
					int r = array[num3 + 2];
					int g = array[num3 + 1];
					int b = array[num3];
					byte b2 = 0;
					if (IsEl(r, g, b, 0))
					{
						b2 = 1;
					}
					else if (IsEl(r, g, b, 1))
					{
						b2 = 2;
					}
					else if (IsEl(r, g, b, 2))
					{
						b2 = 3;
					}
					else if (IsEl(r, g, b, 3))
					{
						b2 = 4;
					}
					else if (IsEl(r, g, b, 4))
					{
						b2 = 5;
					}
					array2[num2 + j] = b2;
				}
			}
			int[] array3 = new int[4] { 20, 26, 32, 40 };
			long[] array4 = new long[5];
			long[] array5 = array4;
			int[] array6 = new int[5];
			int[] array7 = new int[5];
			int[] array8 = new int[5];
			int num4 = 4;
			int num5 = (headerOnly ? Math.Max(2, (int)((double)height * 0.3)) : 2);
			int num6 = (headerOnly ? Math.Min(height - 2, (int)((double)height * 0.62)) : (height - 2));
			int num7 = (headerOnly ? Math.Max(2, (int)((double)width * 0.12)) : 2);
			int num8 = (headerOnly ? Math.Min(width - 2, (int)((double)width * 0.88)) : (width - 2));
			for (int k = 0; k < 5; k++)
			{
				byte b2 = (byte)(k + 1);
				foreach (int num9 in array3)
				{
					if (num9 >= width || num9 >= height)
					{
						continue;
					}
					int num10 = num9 * num9 / 7;
					for (int i = num5; i + num9 < num6; i += num4)
					{
						int num11 = (i + num9 / 2) * width;
						for (int j = num7; j + num9 < num8; j += num4)
						{
							if (array2[num11 + j + num9 / 2] != b2)
							{
								continue;
							}
							int num12 = CountLab(array2, width, j, i, j + num9, i + num9, height, b2);
							if (num12 < num10)
							{
								continue;
							}
							int num13 = num9;
							int num14 = CountLab(array2, width, j - num13, i - num13, j + num9 + num13, i + num9 + num13, height, b2);
							if (num14 > num12 * 11 / 5)
							{
								continue;
							}
							int num15 = CountLab(array2, width, j - num9 * 3, i, j + num9 * 4, i + num9, height, b2);
							if (num15 <= num12 * 2)
							{
								long num16 = (long)num12 * 1000L / (num9 * num9);
								if (num16 > array5[k])
								{
									array5[k] = num16;
									array6[k] = j;
									array7[k] = i;
									array8[k] = num9;
								}
							}
						}
					}
				}
			}
			int num17 = -1;
			long num18 = 0L;
			long num19 = 0L;
			for (int num3 = 0; num3 < 5; num3++)
			{
				if (array5[num3] > num18)
				{
					num19 = num18;
					num18 = array5[num3];
					num17 = num3;
				}
				else if (array5[num3] > num19)
				{
					num19 = array5[num3];
				}
			}
			if (num17 < 0 || num18 < 160)
			{
				return "";
			}
			if (num19 > 0 && num18 * 100 < num19 * 118)
			{
				return "";
			}
			lastGemX = array6[num17];
			lastGemY = array7[num17];
			lastGemS = array8[num17];
			return GemNames[num17];
		}

		private static int CountLab(byte[] lab, int w, int x0, int y0, int x1, int y1, int h, byte tag)
		{
			if (x0 < 0)
			{
				x0 = 0;
			}
			if (y0 < 0)
			{
				y0 = 0;
			}
			if (x1 > w)
			{
				x1 = w;
			}
			if (y1 > h)
			{
				y1 = h;
			}
			int num = 0;
			for (int i = y0; i < y1; i++)
			{
				int num2 = i * w;
				for (int j = x0; j < x1; j++)
				{
					if (lab[num2 + j] == tag)
					{
						num++;
					}
				}
			}
			return num;
		}

		private static bool IsEl(int r, int g, int b, int el)
		{
			switch (el)
			{
			case 0:
				return b > 90 && b > r + 28 && b > g + 8 && g > 35;
			case 1:
				return r > 130 && r > g + 18 && r > b + 40 && g < 175;
			case 2:
				return r > 140 && g > 105 && b < 115 && r > b + 40 && g > b + 22 && r - g < 85 && g - r < 40;
			case 3:
			{
				int num = ((r > g) ? r : g);
				if (b > num)
				{
					num = b;
				}
				int num2 = ((r < g) ? r : g);
				if (b < num2)
				{
					num2 = b;
				}
				if (num2 <= 140 || num <= 180 || num - num2 >= 52)
				{
					return false;
				}
				if (r > b + 55 && g > b + 35)
				{
					return false;
				}
				return true;
			}
			default:
				return b > 95 && r > 65 && g < r && g < b && r + b > g * 2 + 30 && b - g > 25;
			}
		}

		private static byte[] Copy32(Bitmap bmp, out int stride)
		{
			BitmapData bitmapData = bmp.LockBits(new Rectangle(0, 0, bmp.Width, bmp.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
			stride = bitmapData.Stride;
			byte[] array = new byte[stride * bmp.Height];
			Marshal.Copy(bitmapData.Scan0, array, 0, array.Length);
			bmp.UnlockBits(bitmapData);
			return array;
		}

		public static async Task<string> ReadBitmap(Bitmap bmp)
		{
			if (bmp == null)
			{
				return "";
			}
			string a = "";
			try
			{
				a = await ScreenCaptureLens.ReadPlainText(bmp);
			}
			catch
			{
			}
			if (!string.IsNullOrEmpty(a) && LooksLikeMonsterCard(a))
			{
				return a;
			}
			List<string> parts = new List<string>();
			if (!string.IsNullOrEmpty(a))
			{
				parts.Add(a);
			}
			double[] tops = new double[3] { 0.0, 0.16, 0.28 };
			for (int i = 0; i < tops.Length; i++)
			{
				int y = Math.Max(0, (int)((double)bmp.Height * tops[i]));
				int h = Math.Max(24, (int)((double)bmp.Height * 0.2));
				if (y + h > bmp.Height)
				{
					h = bmp.Height - y;
				}
				if (h < 16)
				{
					continue;
				}
				try
				{
					using (Bitmap band = new Bitmap(bmp.Width, h, PixelFormat.Format32bppArgb))
					{
						using (Graphics graphics = Graphics.FromImage(band))
						{
							graphics.DrawImage(bmp, new Rectangle(0, 0, band.Width, band.Height), new Rectangle(0, y, bmp.Width, h), GraphicsUnit.Pixel);
						}
						string b = await ScreenCaptureLens.ReadPlainText(band);
						if (!string.IsNullOrEmpty(b))
						{
							parts.Add(b);
						}
					}
				}
				catch
				{
				}
				if (LooksLikeMonsterCard(string.Join("\n", parts.ToArray())))
				{
					break;
				}
			}
			return string.Join("\n", parts.ToArray());
		}

		public static bool HasGameWindow()
		{
			return FindGame() != IntPtr.Zero;
		}

		public static async Task<RtaPeekShot> ReadGame()
		{
			RtaPeekShot shot = new RtaPeekShot();
			using (Bitmap full = GrabGame())
			{
				if (full == null)
				{
					return shot;
				}
				shot.Element = DetectElement(full);
				string gemName = "";
				if (lastGemS > 0)
				{
					try
					{
						gemName = await ReadGemName(full);
					}
					catch
					{
					}
				}
				using (Bitmap crop = CenterCrop(full))
				{
					if (crop == null)
					{
						shot.Text = gemName ?? "";
						return shot;
					}
					shot.Portrait = CropPortrait(crop);
					shot.Text = await ReadBitmap(crop);
				}
				if (!string.IsNullOrEmpty(gemName) && shot.Text.IndexOf(gemName, StringComparison.Ordinal) < 0)
				{
					shot.Text = (string.IsNullOrEmpty(shot.Text) ? gemName : (shot.Text + "\n" + gemName));
				}
			}
			return shot;
		}

		private static async Task<string> ReadGemName(Bitmap bmp)
		{
			if (bmp == null || lastGemS <= 0)
			{
				return "";
			}
			int x = Math.Max(0, lastGemX + lastGemS / 2);
			int y = Math.Max(0, lastGemY - lastGemS);
			int w = Math.Min(bmp.Width - x, Math.Max(220, lastGemS * 14));
			int h = Math.Min(bmp.Height - y, Math.Max(48, lastGemS * 4));
			if (w < 40 || h < 20)
			{
				return "";
			}
			using (Bitmap band = new Bitmap(w, h, PixelFormat.Format32bppArgb))
			{
				using (Graphics graphics = Graphics.FromImage(band))
				{
					graphics.DrawImage(bmp, new Rectangle(0, 0, w, h), new Rectangle(x, y, w, h), GraphicsUnit.Pixel);
				}
				return await ScreenCaptureLens.ReadPlainText(band);
			}
		}

		[DllImport("user32.dll")]
		private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

		[DllImport("user32.dll", CharSet = CharSet.Unicode)]
		private static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);

		[DllImport("user32.dll")]
		private static extern bool IsWindowVisible(IntPtr hWnd);

		[DllImport("user32.dll")]
		private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

		[DllImport("user32.dll")]
		private static extern bool PrintWindow(IntPtr hwnd, IntPtr hdcBlt, uint nFlags);

		private static IntPtr FindGame()
		{
			IntPtr best = IntPtr.Zero;
			int bestArea = 0;
			EnumWindowsProc lpEnumFunc = delegate(IntPtr h, IntPtr l)
			{
				if (!IsWindowVisible(h))
				{
					return true;
				}
				StringBuilder stringBuilder = new StringBuilder(260);
				if (GetWindowText(h, stringBuilder, stringBuilder.Capacity) <= 0)
				{
					return true;
				}
				string text = Fold(stringBuilder.ToString());
				if (text.IndexOf("rune manager") >= 0)
				{
					return true;
				}
				if (text.IndexOf("summoners war") < 0 && text.IndexOf("summoner war") < 0)
				{
					return true;
				}
				RECT lpRect;
				if (!GetWindowRect(h, out lpRect))
				{
					return true;
				}
				int num = Math.Max(0, lpRect.Right - lpRect.Left) * Math.Max(0, lpRect.Bottom - lpRect.Top);
				if (num > bestArea)
				{
					best = h;
					bestArea = num;
				}
				return true;
			};
			EnumWindows(lpEnumFunc, IntPtr.Zero);
			return best;
		}

		private static Bitmap GrabGame()
		{
			try
			{
				IntPtr intPtr = FindGame();
				if (intPtr == IntPtr.Zero)
				{
					return null;
				}
				RECT lpRect;
				if (!GetWindowRect(intPtr, out lpRect))
				{
					return null;
				}
				int num = lpRect.Right - lpRect.Left;
				int num2 = lpRect.Bottom - lpRect.Top;
				if (num < 200 || num2 < 160)
				{
					return null;
				}
				Bitmap bitmap = new Bitmap(num, num2, PixelFormat.Format32bppArgb);
				using (Graphics graphics = Graphics.FromImage(bitmap))
				{
					graphics.CopyFromScreen(new Point(lpRect.Left, lpRect.Top), Point.Empty, new Size(num, num2), CopyPixelOperation.SourceCopy);
				}
				if (MostlyBlack(bitmap))
				{
					using (Graphics graphics = Graphics.FromImage(bitmap))
					{
						IntPtr hdc = graphics.GetHdc();
						try
						{
							if (!PrintWindow(intPtr, hdc, 2u))
							{
								PrintWindow(intPtr, hdc, 0u);
							}
						}
						finally
						{
							graphics.ReleaseHdc(hdc);
						}
					}
				}
				return bitmap;
			}
			catch
			{
				return null;
			}
		}

		private static Bitmap CenterCrop(Bitmap full)
		{
			if (full == null)
			{
				return null;
			}
			int width = full.Width;
			int height = full.Height;
			int num = Math.Max(220, (int)((double)width * 0.86));
			int num2 = Math.Max(180, (int)((double)height * 0.82));
			int num3 = Math.Max(0, (width - num) / 2);
			int num4 = Math.Max(0, (int)((double)height * 0.08));
			if (num3 + num > width)
			{
				num = width - num3;
			}
			if (num4 + num2 > height)
			{
				num2 = height - num4;
			}
			Bitmap bitmap = new Bitmap(num, num2, PixelFormat.Format32bppArgb);
			using (Graphics graphics = Graphics.FromImage(bitmap))
			{
				graphics.DrawImage(full, new Rectangle(0, 0, num, num2), new Rectangle(num3, num4, num, num2), GraphicsUnit.Pixel);
			}
			return bitmap;
		}

		private static bool MostlyBlack(Bitmap bmp)
		{
			try
			{
				int width = bmp.Width;
				int height = bmp.Height;
				int num = 0;
				int num2 = 0;
				for (int i = height / 8; i < height; i += Math.Max(8, height / 20))
				{
					for (int j = width / 8; j < width; j += Math.Max(8, width / 20))
					{
						Color pixel = bmp.GetPixel(j, i);
						num++;
						if (pixel.R < 18 && pixel.G < 18 && pixel.B < 18)
						{
							num2++;
						}
					}
				}
				return num > 0 && num2 * 10 >= num * 9;
			}
			catch
			{
				return false;
			}
		}

		private static string Compact(string s)
		{
			string text = Fold(s);
			StringBuilder stringBuilder = new StringBuilder(text.Length);
			string text2 = text;
			foreach (char c in text2)
			{
				if (char.IsLetterOrDigit(c))
				{
					stringBuilder.Append(c);
				}
			}
			return stringBuilder.ToString();
		}

		private static string WordHay(string s)
		{
			string text = Fold(s);
			StringBuilder stringBuilder = new StringBuilder(text.Length + 2);
			stringBuilder.Append(' ');
			string text2 = text;
			foreach (char c in text2)
			{
				stringBuilder.Append(char.IsLetterOrDigit(c) ? c : ' ');
			}
			stringBuilder.Append(' ');
			return stringBuilder.ToString();
		}

		private static bool ContainsWord(string hay, string needle)
		{
			int startIndex = 0;
			while (true)
			{
				bool flag = true;
				startIndex = hay.IndexOf(needle, startIndex, StringComparison.Ordinal);
				if (startIndex < 0)
				{
					return false;
				}
				char c = ((startIndex == 0) ? ' ' : hay[startIndex - 1]);
				int num = startIndex + needle.Length;
				char c2 = ((num >= hay.Length) ? ' ' : hay[num]);
				if (!char.IsLetterOrDigit(c) && !char.IsLetterOrDigit(c2))
				{
					break;
				}
				startIndex++;
			}
			return true;
		}

		private static Bitmap CropPortrait(Bitmap bmp)
		{
			if (bmp == null || bmp.Width < 40 || bmp.Height < 40)
			{
				return null;
			}
			int num = (int)((double)bmp.Width * 0.28);
			int num2 = (int)((double)bmp.Height * 0.32);
			int num3 = (int)((double)bmp.Width * 0.44);
			int num4 = (int)((double)bmp.Height * 0.48);
			if (num + num3 > bmp.Width)
			{
				num3 = bmp.Width - num;
			}
			if (num2 + num4 > bmp.Height)
			{
				num4 = bmp.Height - num2;
			}
			if (num3 < 16 || num4 < 16)
			{
				return null;
			}
			Bitmap bitmap = new Bitmap(num3, num4, PixelFormat.Format32bppArgb);
			using (Graphics graphics = Graphics.FromImage(bitmap))
			{
				graphics.DrawImage(bmp, new Rectangle(0, 0, num3, num4), new Rectangle(num, num2, num3, num4), GraphicsUnit.Pixel);
			}
			return bitmap;
		}

		private static RtaMonster Fuzzy(string hay, IList<RtaMonster> all, string el, Bitmap portrait, string iconDir)
		{
			string[] array = hay.Split(new char[1] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
			List<RtaMonster> list = new List<RtaMonster>();
			int num = 2;
			foreach (string text in array)
			{
				if (text.Length < 5 || Noise(text))
				{
					continue;
				}
				for (int j = 0; j < all.Count; j++)
				{
					RtaMonster rtaMonster = all[j];
					if (rtaMonster == null || string.IsNullOrEmpty(rtaMonster.Name))
					{
						continue;
					}
					string fn = Fold(rtaMonster.Name).Trim();
					string text2 = BareName(fn);
					if (text2.Length < 5 || Math.Abs(text2.Length - text.Length) > 1)
					{
						continue;
					}
					int num2 = Dist(text, text2);
					if (num2 != 0 && num2 <= 1)
					{
						if (num2 < num)
						{
							list.Clear();
							num = num2;
							list.Add(rtaMonster);
						}
						else if (num2 == num)
						{
							list.Add(rtaMonster);
						}
					}
				}
			}
			return PickOne(list, el, portrait, iconDir);
		}

		private static RtaMonster PickOne(List<RtaMonster> hits, string el, Bitmap portrait, string iconDir)
		{
			if (hits == null || hits.Count == 0)
			{
				return null;
			}
			if (hits.Count == 1)
			{
				return hits[0];
			}
			List<RtaMonster> list = hits;
			if (el.Length > 0)
			{
				List<RtaMonster> list2 = new List<RtaMonster>();
				for (int i = 0; i < hits.Count; i++)
				{
					if (ElementOf(hits[i]) == el)
					{
						list2.Add(hits[i]);
					}
				}
				if (list2.Count > 0)
				{
					list = list2;
				}
			}
			else
			{
				RtaMonster rtaMonster = BestIcon(hits, portrait, iconDir);
				if (rtaMonster != null)
				{
					string text = ElementOf(rtaMonster);
					List<RtaMonster> list2 = new List<RtaMonster>();
					for (int i = 0; i < hits.Count; i++)
					{
						if (ElementOf(hits[i]) == text)
						{
							list2.Add(hits[i]);
						}
					}
					if (list2.Count > 0)
					{
						list = list2;
					}
				}
				else
				{
					string text2 = ElementOf(hits[0]);
					for (int i = 1; i < hits.Count; i++)
					{
						if (ElementOf(hits[i]) != text2)
						{
							return null;
						}
					}
				}
			}
			if (list.Count == 1)
			{
				return list[0];
			}
			RtaMonster rtaMonster2 = list[0];
			int num = DupScore(rtaMonster2);
			for (int i = 1; i < list.Count; i++)
			{
				int num2 = DupScore(list[i]);
				if (num2 > num)
				{
					rtaMonster2 = list[i];
					num = num2;
				}
			}
			return rtaMonster2;
		}

		private static RtaMonster BestIcon(List<RtaMonster> hits, Bitmap portrait, string iconDir)
		{
			if (portrait == null || string.IsNullOrEmpty(iconDir) || hits == null || hits.Count < 2)
			{
				return null;
			}
			Dictionary<string, long> dictionary = new Dictionary<string, long>(StringComparer.Ordinal);
			Dictionary<string, RtaMonster> dictionary2 = new Dictionary<string, RtaMonster>(StringComparer.Ordinal);
			for (int i = 0; i < hits.Count; i++)
			{
				long num = LoadIconDist(portrait, iconDir, hits[i].Id);
				if (num >= 0)
				{
					string text = ElementOf(hits[i]);
					if (text.Length == 0)
					{
						text = "?";
					}
					long value;
					if (!dictionary.TryGetValue(text, out value) || num < value)
					{
						dictionary[text] = num;
						dictionary2[text] = hits[i];
					}
				}
			}
			if (dictionary2.Count == 0)
			{
				return null;
			}
			if (dictionary2.Count == 1)
			{
				using (Dictionary<string, RtaMonster>.Enumerator enumerator = dictionary2.GetEnumerator())
				{
					if (enumerator.MoveNext())
					{
						return enumerator.Current.Value;
					}
				}
			}
			string text2 = "";
			long num2 = long.MaxValue;
			long num3 = long.MaxValue;
			foreach (KeyValuePair<string, long> item in dictionary)
			{
				if (item.Value < num2)
				{
					num3 = num2;
					num2 = item.Value;
					text2 = item.Key;
				}
				else if (item.Value < num3)
				{
					num3 = item.Value;
				}
			}
			if (text2.Length == 0 || num2 * 118 >= num3 * 100)
			{
				return null;
			}
			RtaMonster value2;
			dictionary2.TryGetValue(text2, out value2);
			return value2;
		}

		private static long LoadIconDist(Bitmap portrait, string iconDir, int id)
		{
			int[] array = new int[3]
			{
				id,
				id + 10,
				id - 10
			};
			long num = -1L;
			for (int i = 0; i < array.Length; i++)
			{
				string path = Path.Combine(iconDir, array[i] + ".png");
				if (!File.Exists(path))
				{
					continue;
				}
				try
				{
					using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
					{
						using (Image original = Image.FromStream(stream))
						{
							using (Bitmap b = new Bitmap(original))
							{
								long num2 = IconDist(portrait, b);
								if (num < 0 || num2 < num)
								{
									num = num2;
								}
							}
						}
					}
				}
				catch
				{
				}
			}
			return num;
		}

		private static long IconDist(Bitmap a, Bitmap b)
		{
			using (Bitmap bitmap = new Bitmap(a, 20, 20))
			{
				using (Bitmap bitmap2 = new Bitmap(b, 20, 20))
				{
					long num = 0L;
					int num2 = 0;
					for (int i = 2; i < 18; i++)
					{
						for (int j = 2; j < 18; j++)
						{
							Color pixel = bitmap.GetPixel(j, i);
							Color pixel2 = bitmap2.GetPixel(j, i);
							num += Math.Abs(pixel.R - pixel2.R) + Math.Abs(pixel.G - pixel2.G) + Math.Abs(pixel.B - pixel2.B);
							num2++;
						}
					}
					return (num2 > 0) ? (num / num2) : 999999;
				}
			}
		}

		private static string BareName(string fn)
		{
			if (fn.StartsWith("water "))
			{
				return fn.Substring(6);
			}
			if (fn.StartsWith("fire "))
			{
				return fn.Substring(5);
			}
			if (fn.StartsWith("wind "))
			{
				return fn.Substring(5);
			}
			if (fn.StartsWith("light "))
			{
				return fn.Substring(6);
			}
			if (fn.StartsWith("dark "))
			{
				return fn.Substring(5);
			}
			return fn;
		}

		private static int DupScore(RtaMonster m)
		{
			int num = 0;
			if (m.PickRate > 0.0 || m.Played > 0)
			{
				num += 20;
			}
			if (m.Id / 10 % 10 == 1)
			{
				num += 5;
			}
			string text = Fold(m.Name ?? "");
			if (!text.StartsWith("water ") && !text.StartsWith("fire ") && !text.StartsWith("wind ") && !text.StartsWith("light ") && !text.StartsWith("dark "))
			{
				num += 3;
			}
			return num;
		}

		private static bool Noise(string tok)
		{
			int result;
			switch (tok)
			{
			default:
				result = ((tok == "maxlv") ? 1 : 0);
				break;
			case "attack":
			case "leader":
			case "select":
			case "monsters":
			case "monster":
			case "battle":
			case "normal":
			case "accuracy":
			case "resistance":
			case "assassin":
			case "creed":
				result = 1;
				break;
			}
			return (byte)result != 0;
		}

		private static int Dist(string a, string b)
		{
			int length = a.Length;
			int length2 = b.Length;
			if (Math.Abs(length - length2) > 1)
			{
				return 99;
			}
			if (length == 0)
			{
				return length2;
			}
			if (length2 == 0)
			{
				return length;
			}
			int[] array = new int[length2 + 1];
			int[] array2 = new int[length2 + 1];
			for (int i = 0; i <= length2; i++)
			{
				array[i] = i;
			}
			for (int j = 1; j <= length; j++)
			{
				array2[0] = j;
				for (int i = 1; i <= length2; i++)
				{
					int num = ((a[j - 1] != b[i - 1]) ? 1 : 0);
					int num2 = array[i] + 1;
					int num3 = array2[i - 1] + 1;
					int num4 = array[i - 1] + num;
					int num5 = ((num2 < num3) ? num2 : num3);
					if (num4 < num5)
					{
						num5 = num4;
					}
					array2[i] = num5;
				}
				int[] array3 = array;
				array = array2;
				array2 = array3;
			}
			return array[length2];
		}
	}
}

using System.Drawing;
using System;
using System.Collections.Generic;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Text;
using System.Web.Script.Serialization;
using System.Threading;
using System.Threading.Tasks;

namespace RuneManagerModern
{
	internal sealed class RtaMonster
	{
		public int Id;

		public string Name = "";

		public string Slug = "";

		public string ImageFile = "";

		public string Element = "";

		public double WinRate;

		public double PickRate;

		public double BanRate;

		public double LeadRate;

		public int Played;
	}

	internal sealed class RtaPair
	{
		public int OtherId;

		public int Against;

		public int Together;

		public double WinAgainst;

		public double WinTogether;
	}

	internal sealed class RtaRecommendation
	{
		public RtaMonster Source;

		public int Rank { get; set; }

		public Image Icon { get; set; }

		public string Monster { get; set; }

		public string Conseil { get; set; }

		public string WinRate { get; set; }

		public string Pick { get; set; }

		public string Ban { get; set; }

		public string Lead { get; set; }

		public string Games { get; set; }

		public string Sets { get; set; }

		public string Subs { get; set; }

		public string Score { get; set; }

		public double ScoreValue { get; set; }
	}

	internal static class RtaSetIcons
	{
		private static readonly Dictionary<string, Image> Cache = new Dictionary<string, Image>(StringComparer.OrdinalIgnoreCase);

		public static Image Get(string setName)
		{
			if (string.IsNullOrWhiteSpace(setName))
			{
				return null;
			}
			string text = setName.Trim();
			Image value;
			if (Cache.TryGetValue(text, out value))
			{
				return value;
			}
			string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "assets", "sets", text.ToLowerInvariant() + ".png");
			if (!File.Exists(path))
			{
				Cache[text] = null;
				return null;
			}
			try
			{
				using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
				{
					using (Image original = Image.FromStream(stream))
					{
						value = new Bitmap(original);
						Cache[text] = value;
						return value;
					}
				}
			}
			catch
			{
				Cache[text] = null;
				return null;
			}
		}

		public static void Paint(DataGridViewCellPaintingEventArgs e, string text)
		{
			e.Handled = true;
			e.Paint(e.CellBounds, DataGridViewPaintParts.Background | DataGridViewPaintParts.Border | DataGridViewPaintParts.SelectionBackground);
			if (string.IsNullOrEmpty(text) || text == "—" || text.StartsWith("—"))
			{
				TextRenderer.DrawText(e.Graphics, string.IsNullOrEmpty(text) ? "—" : text, e.CellStyle.Font, e.CellBounds, e.CellStyle.ForeColor, TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        return;
      }
			Graphics graphics = e.Graphics;
			graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
			graphics.SmoothingMode = SmoothingMode.AntiAlias;
			graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
			Region clip = graphics.Clip;
			graphics.SetClip(Rectangle.Inflate(e.CellBounds, -3, -2));
			int num = e.CellBounds.X + 4;
			int y = e.CellBounds.Y + (e.CellBounds.Height - 22) / 2;
			using (Font font = new Font("Segoe UI Semibold", 8.5f))
			{
				string[] array = text.Split(new string[1] { ", " }, StringSplitOptions.RemoveEmptyEntries);
				foreach (string text2 in array)
				{
					string text3 = text2.Trim();
					if (text3.Length == 0)
					{
						continue;
					}
					string text4 = text3;
					string text5 = "";
					int num2 = text3.LastIndexOf(' ');
					if (num2 > 0 && text3.IndexOf('%') >= 0)
					{
						text4 = text3.Substring(0, num2).Trim();
						text5 = text3.Substring(num2 + 1).Trim();
					}
					string[] array2 = text4.Split('+');
					foreach (string text6 in array2)
					{
						string text7 = text6.Trim();
						if (text7.Length != 0)
						{
							Image image = Get(text7);
							if (image != null)
							{
								graphics.DrawImage(image, new Rectangle(num, y, 22, 22));
							}
							else
							{
								TextRenderer.DrawText(graphics, (text7.Length <= 3) ? text7 : text7.Substring(0, 3), font, new Rectangle(num, y, 22, 22), Color.Silver, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
							}
							num += 23;
						}
					}
					if (text5.Length > 0)
					{
						Size size = TextRenderer.MeasureText(graphics, text5, font, new Size(80, 22), TextFormatFlags.NoPadding);
						TextRenderer.DrawText(graphics, text5, font, new Rectangle(num + 1, y, size.Width + 2, 22), Color.FromArgb(220, 230, 240), TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
						num += size.Width + 10;
					}
					else
					{
						num += 8;
					}
				}
			}
			graphics.Clip = clip;
		}
	}

	internal static class RtaData
	{
		private static readonly Dictionary<int, Dictionary<int, RtaPair>> SnapshotPairs = new Dictionary<int, Dictionary<int, RtaPair>>();

		private static Dictionary<string, object> D(object x)
		{
			return x as Dictionary<string, object>;
		}

		private static object[] A(object x)
		{
			return (x as object[]) ?? new object[0];
		}

		private static object G(Dictionary<string, object> d, string k, object z = null)
		{
			object value;
			return (d != null && d.TryGetValue(k, out value)) ? value : z;
		}

		private static int I(object x)
		{
			int result;
			return int.TryParse(Convert.ToString(x, CultureInfo.InvariantCulture), out result) ? result : 0;
		}

		private static double F(object x)
		{
			double result;
			return double.TryParse(Convert.ToString(x, CultureInfo.InvariantCulture), NumberStyles.Any, CultureInfo.InvariantCulture, out result) ? result : 0.0;
		}

		private static string ReadShared(string p)
		{
			using (FileStream stream = new FileStream(p, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
			{
				using (StreamReader streamReader = new StreamReader(stream))
				{
					return streamReader.ReadToEnd();
				}
			}
		}

		public static Dictionary<int, string> Owned(string jsonPath, string catalogPath)
		{
			JavaScriptSerializer javaScriptSerializer = new JavaScriptSerializer();
			javaScriptSerializer.MaxJsonLength = int.MaxValue;
			javaScriptSerializer.RecursionLimit = 256;
			JavaScriptSerializer javaScriptSerializer2 = javaScriptSerializer;
			Dictionary<int, string> dictionary = new Dictionary<int, string>();
			Dictionary<int, int> dictionary2 = new Dictionary<int, int>();
			Dictionary<int, string> dictionary3 = new Dictionary<int, string>();
			object[] array = A(javaScriptSerializer2.DeserializeObject(File.ReadAllText(catalogPath)));
			foreach (object x in array)
			{
				Dictionary<string, object> d = D(x);
				int num = I(G(d, "id"));
				if (num > 0)
				{
					dictionary[num] = Convert.ToString(G(d, "name", Loc.T("rta_monster_n", num)));
					dictionary2[num] = I(G(d, "skillgroup"));
					dictionary3[num] = Convert.ToString(G(d, "element"));
				}
			}
			Dictionary<string, object> d2 = D(javaScriptSerializer2.DeserializeObject(ReadShared(jsonPath)));
			Dictionary<int, string> dictionary4 = new Dictionary<int, string>();
			array = A(G(d2, "unit_list"));
			foreach (object x in array)
			{
				Dictionary<string, object> d = D(x);
				int num = I(G(d, "unit_master_id"));
				if (num > 0 && !dictionary4.ContainsKey(num))
				{
					dictionary4[num] = (dictionary.ContainsKey(num) ? dictionary[num] : Loc.T("rta_monster_n", num));
				}
			}
			foreach (int item in RtaPoolTracker.SupportMasterIds(jsonPath))
			{
				if (item > 0 && !dictionary4.ContainsKey(item))
				{
					dictionary4[item] = (dictionary.ContainsKey(item) ? dictionary[item] : Loc.T("rta_monster_n", item)) + Loc.T("rta_support");
				}
			}
			List<int> list = dictionary4.Keys.ToList();
			foreach (int item2 in list)
			{
				int group;
				string value;
				if (!dictionary2.TryGetValue(item2, out group) || group <= 0 || !dictionary3.TryGetValue(item2, out value))
				{
					continue;
				}
				foreach (int item3 in from keyValuePair in dictionary2
					where keyValuePair.Value == @group
					select keyValuePair.Key)
				{
					string value2;
					if (dictionary3.TryGetValue(item3, out value2) && string.Equals(value, value2, StringComparison.OrdinalIgnoreCase) && !dictionary4.ContainsKey(item3))
					{
						dictionary4[item3] = (dictionary.ContainsKey(item3) ? dictionary[item3] : Loc.T("rta_monster_n", item3)) + Loc.T("rta_owned_eq");
					}
				}
			}
			return dictionary4;
		}

		private static string Download(string url)
		{
			ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
			HttpWebRequest httpWebRequest = (HttpWebRequest)WebRequest.Create(url);
			httpWebRequest.UserAgent = "Rune Manager Modern/1.0";
			httpWebRequest.Timeout = 15000;
			httpWebRequest.ReadWriteTimeout = 15000;
			using (WebResponse webResponse = httpWebRequest.GetResponse())
			{
				using (Stream stream = webResponse.GetResponseStream())
				{
					using (StreamReader streamReader = new StreamReader(stream, Encoding.UTF8))
					{
						return streamReader.ReadToEnd();
					}
				}
			}
		}

		public static List<RtaMonster> LoadSeason(string catalogPath)
		{
			string fullPath = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(catalogPath), "..", "rta", "season38.json"));
			if (File.Exists(fullPath))
			{
				JavaScriptSerializer javaScriptSerializer = new JavaScriptSerializer();
				javaScriptSerializer.MaxJsonLength = int.MaxValue;
				javaScriptSerializer.RecursionLimit = 128;
				JavaScriptSerializer javaScriptSerializer2 = javaScriptSerializer;
				Dictionary<string, object> d = D(javaScriptSerializer2.DeserializeObject(File.ReadAllText(fullPath)));
				List<RtaMonster> list = new List<RtaMonster>();
				object[] array = A(G(d, "monsters"));
				foreach (object x in array)
				{
					object[] array2 = A(x);
					if (array2.Length >= 9)
					{
						list.Add(new RtaMonster
						{
							Id = I(array2[0]),
							Name = Convert.ToString(array2[1]),
							Slug = Convert.ToString(array2[2]),
							ImageFile = Convert.ToString(array2[3]),
							WinRate = F(array2[4]),
							PickRate = F(array2[5]),
							BanRate = F(array2[6]),
							LeadRate = F(array2[7]),
							Played = I(array2[8])
						});
					}
				}
				SnapshotPairs.Clear();
				Dictionary<string, object> dictionary = D(G(d, "pairs"));
				if (dictionary != null)
				{
					foreach (KeyValuePair<string, object> item in dictionary)
					{
						int result;
						if (!int.TryParse(item.Key, out result))
						{
							continue;
						}
						Dictionary<int, RtaPair> dictionary2 = new Dictionary<int, RtaPair>();
						array = A(item.Value);
						foreach (object x in array)
						{
							object[] array2 = A(x);
							if (array2.Length >= 5)
							{
								int num = I(array2[0]);
								dictionary2[num] = new RtaPair
								{
									OtherId = num,
									Against = I(array2[1]),
									WinAgainst = F(array2[2]),
									Together = I(array2[3]),
									WinTogether = F(array2[4])
								};
							}
						}
						SnapshotPairs[result] = dictionary2;
					}
				}
				return (from rtaMonster in list
					group rtaMonster by rtaMonster.Id into g
					select g.OrderByDescending((RtaMonster rtaMonster) => rtaMonster.Played).First()).ToList();
			}
			JavaScriptSerializer javaScriptSerializer3 = new JavaScriptSerializer();
			javaScriptSerializer3.MaxJsonLength = int.MaxValue;
			javaScriptSerializer3.RecursionLimit = 128;
			JavaScriptSerializer javaScriptSerializer4 = javaScriptSerializer3;
			List<RtaMonster> list2 = new List<RtaMonster>();
			for (int num2 = 0; num2 < 1000; num2 += 25)
			{
				string url = "https://api.swarena.gg/monsters?season=38&isG3=false&isSL=false&played=0&orderBy=played&orderDirection=DESC&limit=25&offset=" + num2;
				Dictionary<string, object> d2 = D(javaScriptSerializer4.DeserializeObject(Download(url)));
				object[] array3 = A(G(d2, "data"));
				object[] array = array3;
				foreach (object x in array)
				{
					Dictionary<string, object> d3 = D(x);
					list2.Add(new RtaMonster
					{
						Id = I(G(d3, "monster_id")),
						Name = Convert.ToString(G(d3, "name")),
						Slug = Convert.ToString(G(d3, "slug")),
						ImageFile = Convert.ToString(G(d3, "image_filename")),
						WinRate = F(G(d3, "win_rate")),
						PickRate = F(G(d3, "pick_rate")),
						BanRate = F(G(d3, "ban_rate")),
						LeadRate = F(G(d3, "lead_rate")),
						Played = I(G(d3, "played"))
					});
				}
				if (array3.Length < 25)
				{
					break;
				}
			}
			return (from rtaMonster in list2
				where rtaMonster.Id > 0
				group rtaMonster by rtaMonster.Id into g
				select g.First()).ToList();
		}

		public static Dictionary<int, RtaPair> LoadPairs(int id)
		{
			Dictionary<int, RtaPair> value;
			if (SnapshotPairs.TryGetValue(id, out value))
			{
				return value;
			}
			if (SnapshotPairs.Count > 0)
			{
				return new Dictionary<int, RtaPair>();
			}
			JavaScriptSerializer javaScriptSerializer = new JavaScriptSerializer();
			javaScriptSerializer.MaxJsonLength = int.MaxValue;
			javaScriptSerializer.RecursionLimit = 128;
			JavaScriptSerializer javaScriptSerializer2 = javaScriptSerializer;
			Dictionary<int, RtaPair> dictionary = new Dictionary<int, RtaPair>();
			for (int i = 0; i < 600; i += 100)
			{
				string url = "https://api.swarena.gg/monster/" + id + "/pairs?season=38&isG3=false&searchPairName=&orderBy=total_played_against&orderDirection=DESC&minPlayedAgainst=0&minPlayedTogether=0&limit=100&offset=" + i;
				Dictionary<string, object> d = D(javaScriptSerializer2.DeserializeObject(Download(url)));
				object[] array = A(G(d, "data"));
				object[] array2 = array;
				foreach (object x in array2)
				{
					Dictionary<string, object> d2 = D(x);
					int num = I(G(d2, "b_monster_id"));
					if (num > 0)
					{
						dictionary[num] = new RtaPair
						{
							OtherId = num,
							Against = I(G(d2, "total_played_against")),
							Together = I(G(d2, "total_played_together")),
							WinAgainst = F(G(d2, "win_against_rate")),
							WinTogether = F(G(d2, "win_together_rate"))
						};
					}
				}
				if (array.Length < 100)
				{
					break;
				}
			}
			return dictionary;
		}
	}

	internal static class RtaPickScore
	{
		public static double SynergyWeight(int enemyN)
		{
			if (enemyN <= 0)
			{
      return 1.55;
    }
			double num = 1.28 - (double)enemyN * 0.14;
			return (num < 0.45) ? 0.45 : num;
		}

		public static double CounterWeight(int enemyN)
		{
			if (enemyN <= 0)
			{
				return 0.0;
			}
			return 0.62 + (double)enemyN * 0.16;
		}

		public static double TeamFitWeight(int enemyN)
		{
			if (enemyN >= 4)
			{
				return 0.55;
			}
			if (enemyN >= 2)
			{
				return 0.9;
			}
			if (enemyN >= 1)
			{
				return 1.15;
			}
			return 1.55;
		}

		public static double ComboTogetherWeight(int enemyN)
		{
			if (enemyN >= 3)
			{
				return 0.95;
			}
			if (enemyN >= 1)
			{
				return 1.35;
			}
      return 1.85;
    }

		public static double SampleFactor(int n)
		{
			if (n >= 80)
			{
				return 1.0;
			}
			if (n >= 20)
			{
				return (double)n / 80.0;
			}
			if (n >= 8)
			{
				return 0.22;
			}
			return 0.0;
		}

		public static double FoeThreat(double winRate, double pickRate, double banRate, double leadRate)
		{
			return 0.55 + winRate + pickRate * 2.5 + banRate * 1.8 + leadRate;
		}

		public static double MatchupPoints(double winAgainst, int games, double foeWin, double foePick, double foeBan, double foeLead)
		{
			double num = SampleFactor(games);
			if (num <= 0.0)
			{
				return 0.0;
			}
			return (winAgainst - 0.5) * 100.0 * num * FoeThreat(foeWin, foePick, foeBan, foeLead);
		}

		public static double WinPoints(double winRate)
		{
			return winRate * 55.0;
		}

		public static double MetaPoints(double pickRate, double banRate, int played)
		{
			return pickRate * 110.0 + banRate * 18.0 + Math.Min(8.0, Math.Log10(Math.Max(1, played)) * 1.6);
		}

		public static double LeaderPoints(double leadRate, bool needed)
		{
			return needed ? (leadRate * 36.0) : (leadRate * 6.0);
		}

		public static double OpeningScore(double winRate, double pickRate, double banRate, double leadRate, int played)
		{
			return WinPoints(winRate) + MetaPoints(pickRate, banRate, played) + LeaderPoints(leadRate, true);
		}
	}

	internal sealed class RtaAdvisorForm : Form
	{
		private readonly string json;

		private readonly string catalog;

		private readonly string icons;

		private readonly Icon appIcon;

		private readonly Color Bg = Color.FromArgb(7, 13, 22);

		private readonly Color Panel = Color.FromArgb(15, 25, 39);

		private readonly Color Pink = Color.FromArgb(190, 68, 145);

		private readonly Color Cyan = Color.FromArgb(20, 184, 210);

		private readonly List<RtaMonster> ownPicks = new List<RtaMonster>();

		private readonly List<RtaMonster> enemyPicks = new List<RtaMonster>();

		private List<RtaMonster> stats = new List<RtaMonster>();

		private List<RtaMonster> pickerAll = new List<RtaMonster>();

		private Dictionary<int, string> owned = new Dictionary<int, string>();

		private readonly Dictionary<int, Dictionary<int, RtaPair>> pairs = new Dictionary<int, Dictionary<int, RtaPair>>();

		private readonly FlowLayoutPanel ours = new FlowLayoutPanel();

		private readonly FlowLayoutPanel enemies = new FlowLayoutPanel();

		private readonly BufferedGrid grid = new BufferedGrid();

		private readonly Label phase = new Label();

		private readonly Label state = new Label();

		private readonly ComboBox poolSize = new ComboBox();

		private Button poolButton;

		private Button supportButton;

		private Form supportPop;

		private int supportClosedTick;

		private bool supportOnly;

		private readonly CountBadge poolBadge = new CountBadge();

		private RtaPoolDiff poolDiff;

		private List<RtaRecommendation> adviceAll = new List<RtaRecommendation>();

		private string sortCol = "Score";

		private bool sortDesc = true;

		private bool loading;

		private bool draftLive;

		private bool peekBusy;

		private readonly Dictionary<int, Image> iconCache = new Dictionary<int, Image>();

		private readonly Dictionary<int, Image> banIconCache = new Dictionary<int, Image>();

		private readonly Dictionary<int, Control> pickerTiles = new Dictionary<int, Control>();

		private readonly Dictionary<int, string> pickerFold = new Dictionary<int, string>();

		private Panel pickerOverlay;

		private Label pickerTitle;

		private TextBox pickerBox;

		private BufferedFlow pickerStrip;

		private RtaMonster pickerChosen;

		private HashSet<int> iconFiles;

		private System.Windows.Forms.Timer pickerFilterTimer;

		private System.Windows.Forms.Timer peekTimer;

		private Image banMark;

		private bool banMarkTried;

		private int firstSide;

		private int holdOpenId;

		private int lastTurnKey = -1;

		private int lastSide;

		private int holdEnemyN = -1;

		private int pickerIndex;

		private int lastAutoEnemyN = -1;

		private int banAdviceId;

		private int peekHits;

		private int peekLastId;

		private bool pickerMine;

		private bool pickerCommitted;

		private bool ignoreSlotClicks;

		private bool skipAuto;

		private List<RtaMonster> holdTurn;

		private HashSet<int> poolIdCache;

		private int poolIdCacheN = -1;

		public RtaAdvisorForm(string jsonPath, string catalogPath, Icon icon)
		{
			json = jsonPath;
			catalog = catalogPath;
			icons = Path.GetDirectoryName(catalogPath);
			appIcon = icon;
			LoadSupportOnly();
			Text = Loc.T("rta_win");
			base.Icon = icon;
			BackColor = Bg;
			ForeColor = Color.White;
			base.Size = new Size(1680, 860);
			MinimumSize = new Size(1200, 700);
			base.StartPosition = FormStartPosition.CenterParent;
			base.KeyPreview = true;
			KeyEventHandler value = delegate(object s, KeyEventArgs e)
			{
				if (e.KeyCode == Keys.Escape && pickerOverlay != null && pickerOverlay.Visible)
				{
					e.Handled = true;
					ClosePicker();
				}
			};
			base.KeyDown += value;
			Build();
			base.Shown += delegate
			{
				LoadData();
			};
			base.FormClosed += delegate
			{
				if (pickerFilterTimer != null)
				{
					pickerFilterTimer.Stop();
				}
				if (peekTimer != null)
				{
					peekTimer.Stop();
				}
				if (pickerOverlay != null && !pickerOverlay.IsDisposed)
				{
					pickerOverlay.Dispose();
				}
			};
		}

		private Button B(string t, int w, Color c)
		{
			Button button = new Button();
			button.Text = t;
			button.Width = w;
			button.Height = 32;
			button.FlatStyle = FlatStyle.Flat;
			button.BackColor = c;
			button.ForeColor = Color.White;
			button.Font = new Font("Segoe UI Semibold", 9f);
			button.Cursor = Cursors.Hand;
			return button;
		}

		private void Build()
		{
			Panel panel = new Panel();
			panel.Dock = DockStyle.Top;
			panel.Height = 192;
			panel.BackColor = Panel;
			panel.Padding = new Padding(18, 10, 18, 8);
			Panel panel2 = panel;
			panel2.Controls.Add(new Label
			{
				Text = Loc.T("rta_head"),
				AutoSize = true,
				Location = new Point(18, 8),
				ForeColor = Color.FromArgb(255, 82, 180),
				Font = new Font("Segoe UI Semibold", 20f)
			});
			phase.SetBounds(18, 47, 1400, 28);
			phase.ForeColor = Color.FromArgb(255, 210, 90);
			phase.Font = new Font("Segoe UI Semibold", 12f);
			panel2.Controls.Add(phase);
			state.SetBounds(18, 76, 1180, 23);
			state.ForeColor = Color.Silver;
			panel2.Controls.Add(state);
			Label label = new Label();
			label.Text = Loc.T("rta_yours");
			label.Location = new Point(18, 103);
			label.Size = new Size(120, 22);
			label.ForeColor = Cyan;
			label.Font = new Font("Segoe UI Semibold", 10f);
			Label value = label;
			Label label2 = new Label();
			label2.Text = Loc.T("rta_theirs");
			label2.Location = new Point(650, 103);
			label2.Size = new Size(160, 22);
			label2.ForeColor = Color.FromArgb(255, 105, 100);
			label2.Font = new Font("Segoe UI Semibold", 10f);
			Label label3 = label2;
			new ToolTip().SetToolTip(label3, Loc.T("rta_peek_tip"));
			panel2.Controls.Add(value);
			panel2.Controls.Add(label3);
			ours.SetBounds(135, 99, 490, 66);
			ours.WrapContents = false;
			ours.BackColor = Bg;
			enemies.SetBounds(810, 99, 490, 66);
			enemies.WrapContents = false;
			enemies.BackColor = Bg;
			panel2.Controls.Add(ours);
			panel2.Controls.Add(enemies);
			Panel tools = new Panel
			{
				Dock = DockStyle.Top,
				Height = 52,
				BackColor = Color.FromArgb(10, 20, 32),
				Padding = new Padding(18, 9, 18, 7)
			};
			Button button = B(Loc.T("rta_first"), 155, Color.FromArgb(36, 137, 112));
			button.SetBounds(18, 9, 155, 32);
			button.Click += delegate
			{
				StartDraft(1);
			};
			tools.Controls.Add(button);
			Button button2 = B(Loc.T("rta_enemy"), 175, Color.FromArgb(160, 70, 70));
			button2.SetBounds(180, 9, 175, 32);
			button2.Click += delegate
			{
				StartDraft(2);
			};
			tools.Controls.Add(button2);
			Button button3 = B(Loc.T("rta_new"), 135, Pink);
			button3.SetBounds(365, 9, 135, 32);
			button3.Click += delegate
			{
				ownPicks.Clear();
				enemyPicks.Clear();
				firstSide = 0;
				holdOpenId = 0;
				lastTurnKey = -1;
				draftLive = false;
				skipAuto = false;
				lastAutoEnemyN = -1;
				ClearTurnHold();
				LoadData();
			};
			tools.Controls.Add(button3);
			poolSize.DropDownStyle = ComboBoxStyle.DropDownList;
			poolSize.Items.AddRange(new object[6] { 10, 20, 30, 40, 50, 60 });
			poolSize.SetBounds(510, 10, 70, 30);
			int savedPool = RtaBuildOptimizer.LoadPoolSize();
			poolSize.SelectedItem = poolSize.Items.Cast<object>().FirstOrDefault((object x) => Convert.ToInt32(x) == savedPool) ?? ((object)20);
			poolSize.SelectedIndexChanged += delegate
			{
				RtaBuildOptimizer.SavePoolSize(Convert.ToInt32(poolSize.SelectedItem));
				RefreshPoolBadge();
				RefreshAdvice();
			};
			tools.Controls.Add(poolSize);
			poolButton = B(Loc.T("rta_pool"), 188, Color.FromArgb(36, 137, 112));
			poolButton.SetBounds(590, 9, 188, 32);
			poolButton.Padding = new Padding(8, 0, 8, 0);
			poolButton.Click += delegate
			{
				OpenPool();
			};
			tools.Controls.Add(poolButton);
			poolBadge.UseNewTag = false;
			poolBadge.SetBounds(4, 2, 28, 28);
			poolBadge.Text = "0";
			poolBadge.Visible = false;
			poolBadge.Font = new Font("Segoe UI Semibold", 9f);
			poolBadge.BadgeColor = Color.FromArgb(255, 170, 40);
			poolBadge.Click += delegate
			{
				OpenPool();
			};
			poolButton.Controls.Add(poolBadge);
			poolBadge.BringToFront();
			Button button4 = B(Loc.T("rta_pool_edit"), 130, Color.FromArgb(70, 118, 176));
			button4.SetBounds(788, 9, 130, 32);
			button4.Click += delegate
			{
				EditPool();
			};
			tools.Controls.Add(button4);
			supportButton = B(Loc.T("rta_supports"), 200, Color.FromArgb(70, 118, 176));
			supportButton.SetBounds(926, 9, 200, 32);
			supportButton.Click += delegate
			{
				if (Environment.TickCount - supportClosedTick >= 300)
				{
					ShowSupports();
				}
			};
			tools.Controls.Add(supportButton);
			Button refresh = B(Loc.T("rta_meta"), 140, Color.FromArgb(76, 72, 155));
			refresh.SetBounds(1134, 9, 140, 32);
			refresh.Click += delegate
			{
				LoadData(true);
			};
			tools.Controls.Add(refresh);
			Button resetPool = B(Loc.T("rta_reset"), 115, Color.FromArgb(125, 65, 65));
			resetPool.SetBounds(1400, 9, 115, 32);
			resetPool.Click += delegate
			{
				if (MessageBox.Show(Loc.T("rta_reset_q"), "RTA", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
				{
					RtaBuildOptimizer.ResetSettings();
					supportOnly = false;
					SaveSupportOnly();
					poolSize.SelectedItem = 20;
					ownPicks.Clear();
					enemyPicks.Clear();
					firstSide = 0;
					holdOpenId = 0;
					lastTurnKey = -1;
					draftLive = false;
					skipAuto = false;
					lastAutoEnemyN = -1;
					ClearTurnHold();
					RefreshAll();
					RefreshPoolBadge();
					state.Text = Loc.T("rta_reset_ok");
				}
			};
			tools.Controls.Add(resetPool);
			tools.Resize += delegate
			{
				int num = tools.ClientSize.Width - 18 - resetPool.Width;
				if (num < refresh.Right + 8)
				{
					num = refresh.Right + 8;
				}
				if (resetPool.Left != num)
				{
					resetPool.Left = num;
				}
			};
			grid.Dock = DockStyle.Fill;
			grid.BackgroundColor = Bg;
			grid.BorderStyle = BorderStyle.None;
			grid.ReadOnly = true;
			grid.AllowUserToAddRows = false;
			grid.AllowUserToDeleteRows = false;
			grid.RowHeadersVisible = false;
			grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
			grid.RowTemplate.Height = 58;
			grid.AutoGenerateColumns = false;
			grid.EnableHeadersVisualStyles = false;
			grid.ColumnHeadersHeight = 42;
			grid.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
			{
				BackColor = Color.FromArgb(138, 45, 117),
				ForeColor = Color.White,
				Font = new Font("Segoe UI Semibold", 10f),
				SelectionBackColor = Color.FromArgb(138, 45, 117)
			};
			grid.DefaultCellStyle = new DataGridViewCellStyle
			{
				BackColor = Bg,
				ForeColor = Color.White,
				Font = new Font("Segoe UI", 10f),
				SelectionBackColor = Color.FromArgb(45, 55, 83),
				SelectionForeColor = Color.White
			};
			grid.Columns.Add(new DataGridViewTextBoxColumn
			{
				DataPropertyName = "Rank",
				HeaderText = "#",
				Width = 40
			});
			grid.Columns.Add(new DataGridViewImageColumn
			{
				DataPropertyName = "Icon",
				HeaderText = Loc.T("rta_col_mon"),
				Width = 58,
				ImageLayout = DataGridViewImageCellLayout.Zoom
			});
			grid.Columns.Add(new DataGridViewTextBoxColumn
			{
				DataPropertyName = "Monster",
				HeaderText = Loc.T("rta_col_name"),
				Width = 150
			});
			grid.Columns.Add(new DataGridViewTextBoxColumn
			{
				DataPropertyName = "WinRate",
				HeaderText = "WR",
				Width = 70
			});
			grid.Columns.Add(new DataGridViewTextBoxColumn
			{
				DataPropertyName = "Pick",
				HeaderText = "Pick",
				Width = 70
			});
			grid.Columns.Add(new DataGridViewTextBoxColumn
			{
				DataPropertyName = "Ban",
				HeaderText = "Ban",
				Width = 70
			});
			grid.Columns.Add(new DataGridViewTextBoxColumn
			{
				DataPropertyName = "Lead",
				HeaderText = "Lead",
				Width = 70
			});
			grid.Columns.Add(new DataGridViewTextBoxColumn
			{
				DataPropertyName = "Games",
				HeaderText = "Games",
				Width = 80
			});
			grid.Columns.Add(new DataGridViewTextBoxColumn
			{
				DataPropertyName = "Sets",
				HeaderText = "Sets SWLens",
				Width = 300
			});
			grid.Columns.Add(new DataGridViewTextBoxColumn
			{
				DataPropertyName = "Subs",
				HeaderText = "Top subs",
				Width = 220
			});
			grid.Columns.Add(new DataGridViewTextBoxColumn
			{
				DataPropertyName = "Score",
				HeaderText = Loc.T("rta_col_score"),
				Width = 80
			});
			grid.Columns.Add(new DataGridViewTextBoxColumn
			{
				DataPropertyName = "Conseil",
				HeaderText = Loc.T("rta_col_why"),
				AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill
			});
			foreach (DataGridViewColumn column in grid.Columns)
			{
				int sortMode;
				switch (column.DataPropertyName)
				{
				default:
					sortMode = 0;
					break;
				case "WinRate":
				case "Pick":
				case "Ban":
				case "Lead":
				case "Games":
				case "Score":
					sortMode = 2;
					break;
				}
				column.SortMode = (DataGridViewColumnSortMode)sortMode;
				if (column.SortMode == DataGridViewColumnSortMode.Programmatic)
				{
					column.HeaderCell.ToolTipText = Loc.T("rta_sort_tip");
				}
			}
			grid.CellPainting += delegate(object s, DataGridViewCellPaintingEventArgs e)
			{
				if (e.RowIndex >= 0 && e.ColumnIndex >= 0 && !(grid.Columns[e.ColumnIndex].DataPropertyName != "Sets"))
				{
					RtaRecommendation rtaRecommendation = grid.Rows[e.RowIndex].DataBoundItem as RtaRecommendation;
					RtaSetIcons.Paint(e, (rtaRecommendation == null) ? Convert.ToString(e.FormattedValue) : rtaRecommendation.Sets);
				}
			};
			grid.CellFormatting += delegate(object s, DataGridViewCellFormattingEventArgs e)
			{
				if (e.RowIndex >= 0)
				{
					RtaRecommendation rtaRecommendation = ((e.RowIndex < grid.Rows.Count) ? (grid.Rows[e.RowIndex].DataBoundItem as RtaRecommendation) : null);
					if (BanPhase() && rtaRecommendation != null && rtaRecommendation.Source != null && rtaRecommendation.Source.Id == banAdviceId)
					{
						e.CellStyle.BackColor = Color.FromArgb(78, 28, 28);
						e.CellStyle.ForeColor = Color.FromArgb(255, 196, 186);
						e.CellStyle.SelectionBackColor = Color.FromArgb(110, 40, 40);
						e.CellStyle.SelectionForeColor = Color.FromArgb(255, 220, 210);
					}
					else if (e.RowIndex == 0 && draftLive && OurTurn())
					{
						e.CellStyle.BackColor = Color.FromArgb(42, 78, 48);
						e.CellStyle.ForeColor = Color.FromArgb(255, 214, 96);
						e.CellStyle.SelectionBackColor = Color.FromArgb(55, 98, 60);
						e.CellStyle.SelectionForeColor = Color.FromArgb(255, 230, 140);
					}
				}
			};
			grid.ColumnHeaderMouseClick += delegate(object s, DataGridViewCellMouseEventArgs e)
			{
				if (e.ColumnIndex >= 0)
				{
					string dataPropertyName = grid.Columns[e.ColumnIndex].DataPropertyName;
					if (grid.Columns[e.ColumnIndex].SortMode == DataGridViewColumnSortMode.Programmatic)
					{
						if (sortCol == dataPropertyName)
						{
							sortDesc = !sortDesc;
						}
						else
						{
							sortCol = dataPropertyName;
							sortDesc = true;
						}
						ApplyAdviceSort();
					}
				}
			};
			base.Controls.Add(grid);
			base.Controls.Add(tools);
			base.Controls.Add(panel2);
			peekTimer = new System.Windows.Forms.Timer
			{
				Interval = 550
			};
			peekTimer.Tick += async delegate
			{
				await PeekTick();
			};
      peekTimer.Start();
			RenderSlots();
			SetPhase();
		}

		private string SupportName(int id)
		{
			RtaMonster rtaMonster = ((stats == null) ? null : stats.FirstOrDefault((RtaMonster x) => x.Id == id));
			if (rtaMonster != null && !string.IsNullOrEmpty(rtaMonster.Name))
			{
				return rtaMonster.Name;
			}
			string value;
			if (owned != null && owned.TryGetValue(id, out value) && !string.IsNullOrEmpty(value))
			{
				string text = Loc.T("rta_support");
				if (value.EndsWith(text, StringComparison.Ordinal))
				{
					value = value.Substring(0, value.Length - text.Length);
				}
				string text2 = Loc.T("rta_owned_eq");
				if (value.EndsWith(text2, StringComparison.Ordinal))
				{
					value = value.Substring(0, value.Length - text2.Length);
				}
				return value;
			}
			return Loc.T("rta_monster_n", id);
		}

		private void ShowSupports()
		{
			if (supportPop != null && !supportPop.IsDisposed)
			{
				supportPop.Close();
				supportPop = null;
          return;
        }
			List<int> list = RtaPoolTracker.SeasonSupportIds(json);
			Form pop = new Form
			{
				FormBorderStyle = FormBorderStyle.None,
				ShowInTaskbar = false,
				StartPosition = FormStartPosition.Manual,
				BackColor = Color.FromArgb(18, 32, 48),
				ShowIcon = false,
				KeyPreview = true
			};
			pop.Paint += delegate(object s, PaintEventArgs e)
			{
				using (Pen pen = new Pen(Color.FromArgb(70, 118, 176)))
				{
					e.Graphics.DrawRectangle(pen, 0, 0, pop.ClientSize.Width - 1, pop.ClientSize.Height - 1);
				}
			};
			int num = 420;
			if (list.Count == 0)
			{
				pop.Controls.Add(new Label
				{
					Text = Loc.T("rta_supports_empty"),
					ForeColor = Color.Silver,
					AutoSize = false,
					Bounds = new Rectangle(12, 12, num - 24, 28)
				});
				pop.ClientSize = new Size(num, 52);
			}
			else
			{
				Panel panel = new Panel();
				panel.Dock = DockStyle.Top;
				panel.Height = 72;
				panel.BackColor = pop.BackColor;
				Panel panel2 = panel;
				panel2.Controls.Add(new Label
				{
					Text = Loc.T("rta_supports_title", list.Count),
					ForeColor = Color.FromArgb(255, 210, 90),
					Font = new Font("Segoe UI Semibold", 10f),
					AutoSize = false,
					Bounds = new Rectangle(12, 8, num - 24, 22)
				});
				CheckBox only = new CheckBox
				{
					Text = Loc.T("rta_supports_only"),
					Checked = supportOnly,
					ForeColor = Color.White,
					BackColor = pop.BackColor,
					FlatStyle = FlatStyle.Flat,
					Font = new Font("Segoe UI", 9f),
					AutoSize = false,
					Bounds = new Rectangle(12, 36, num - 24, 28)
				};
				only.FlatAppearance.BorderSize = 0;
				only.CheckedChanged += delegate
				{
					supportOnly = only.Checked;
					SaveSupportOnly();
      RefreshAll();
				};
				panel2.Controls.Add(only);
				Panel panel3 = new Panel();
				panel3.Dock = DockStyle.Fill;
				panel3.AutoScroll = true;
				panel3.BackColor = pop.BackColor;
				Panel panel4 = panel3;
				int num2 = 4;
				foreach (int item in list)
				{
					int id = item;
					Panel panel5 = new Panel();
					panel5.Height = 52;
					panel5.Width = num - 8;
					panel5.Location = new Point(4, num2);
					panel5.BackColor = Color.FromArgb(15, 25, 39);
					Panel panel6 = panel5;
					panel6.Controls.Add(new PictureBox
					{
						Image = IconFor(id),
						Bounds = new Rectangle(6, 2, 48, 48),
						SizeMode = PictureBoxSizeMode.Zoom,
						Enabled = false
					});
					panel6.Controls.Add(new Label
					{
						Text = SupportName(id),
						ForeColor = Color.White,
						Font = new Font("Segoe UI Semibold", 11f),
						AutoSize = false,
						Bounds = new Rectangle(62, 14, num - 78, 26)
					});
					panel4.Controls.Add(panel6);
					num2 += 54;
				}
				pop.Controls.Add(panel4);
				pop.Controls.Add(panel2);
				int num3 = 72 + num2 + 8;
				int num4 = Math.Max(160, Screen.FromControl(this).WorkingArea.Height - 80);
				pop.ClientSize = new Size(num, (num3 > num4) ? num4 : num3);
			}
			Point location = supportButton.PointToScreen(new Point(0, supportButton.Height + 2));
			Rectangle workingArea = Screen.FromControl(this).WorkingArea;
			if (location.X + pop.Width > workingArea.Right)
			{
				location.X = workingArea.Right - pop.Width;
			}
			if (location.Y + pop.Height > workingArea.Bottom)
			{
				location.Y = supportButton.PointToScreen(Point.Empty).Y - pop.Height - 2;
			}
			pop.Location = location;
			pop.KeyDown += delegate(object s, KeyEventArgs e)
			{
				if (e.KeyCode == Keys.Escape)
				{
					pop.Close();
				}
			};
			pop.Deactivate += delegate
			{
				supportClosedTick = Environment.TickCount;
				if (!pop.IsDisposed)
				{
					pop.Close();
				}
			};
			pop.FormClosed += delegate
			{
				if (supportPop == pop)
				{
					supportPop = null;
				}
			};
			supportPop = pop;
			pop.Show(this);
		}

		private bool PeekWanted()
		{
			if (!draftLive || firstSide == 0 || loading || enemyPicks.Count >= 5)
			{
				return false;
			}
			if (OurTurn() || BanPhase())
			{
				return false;
			}
			if (pickerOverlay != null && pickerOverlay.Visible)
			{
				return false;
			}
			return pickerAll != null && pickerAll.Count > 0;
		}

		private async Task PeekTick()
		{
			if (peekBusy || base.IsDisposed || !PeekWanted())
			{
				peekHits = 0;
				peekLastId = 0;
				return;
			}
			peekBusy = true;
			RtaPeekShot shot = null;
			try
			{
				if (!RtaPeekName.HasGameWindow())
				{
					state.Text = Loc.T("rta_peek_no_game");
					peekHits = 0;
					peekLastId = 0;
					return;
				}
				shot = await RtaPeekName.ReadGame();
				if (base.IsDisposed || !PeekWanted())
				{
					return;
				}
				if (shot == null || !RtaPeekName.LooksLikeMonsterCard(shot.Text))
				{
					peekHits = 0;
					peekLastId = 0;
					state.Text = Loc.T("rta_peek_watch");
					return;
				}
				RtaMonster hit = RtaPeekName.Match(shot.Text, pickerAll, shot.Element, shot.Portrait, icons);
				if (hit == null || hit.Id <= 0)
				{
					peekHits = 0;
					peekLastId = 0;
					state.Text = Loc.T("rta_peek_watch");
					return;
				}
				if (Taken(hit.Id))
				{
					peekHits = 0;
					peekLastId = 0;
					return;
				}
				if (hit.Id == peekLastId)
				{
					peekHits++;
				}
				else
				{
					peekLastId = hit.Id;
					peekHits = 1;
				}
				state.Text = Loc.T("rta_peek_seeing", hit.Name);
				if (peekHits >= 2)
				{
					peekHits = 0;
					peekLastId = 0;
					CommitPick(false, enemyPicks.Count, hit);
					if (!base.IsDisposed)
					{
						state.Text = Loc.T("rta_peek_placed", hit.Name);
					}
				}
			}
			catch
			{
			}
			finally
			{
				if (shot != null && shot.Portrait != null)
				{
					shot.Portrait.Dispose();
					shot.Portrait = null;
				}
				peekBusy = false;
			}
		}

		private void StartDraft(int side)
		{
			firstSide = side;
			draftLive = true;
			if (ownPicks.Count == 0)
			{
				holdOpenId = 0;
			}
			lastTurnKey = -1;
			skipAuto = false;
			lastAutoEnemyN = -1;
			ClearTurnHold();
			RefreshAll();
			if (side == 1)
			{
				state.Text = Loc.T("rta_hint_first");
			}
			else
			{
				state.Text = Loc.T("rta_hint_enemy");
			}
		}

		private void LoadData(bool live = false)
		{
			if (loading)
			{
				return;
			}
			loading = true;
			state.Text = (live ? Loc.T("rta_load_live") : Loc.T("rta_load"));
			grid.DataSource = null;
			ThreadPool.QueueUserWorkItem(delegate
			{
				List<RtaMonster> loaded = null;
				Dictionary<int, string> roster = null;
				Exception error = null;
				string note = null;
				try
				{
					if (live)
					{
						note = RtaMetaRefresh.Run(catalog);
					}
					RtaBuildOptimizer.RtaMetaBuilds.EnsureLoaded(catalog);
					roster = RtaData.Owned(json, catalog);
					loaded = RtaData.LoadSeason(catalog);
				}
				catch (Exception ex)
				{
					error = ex;
				}
				try
				{
					BeginInvoke((MethodInvoker)delegate
					{
						loading = false;
						if (error != null)
						{
							state.Text = Loc.T("rta_load_fail", error.Message);
						}
						else
						{
							owned = roster;
							stats = loaded;
							poolIdCache = null;
							poolIdCacheN = -1;
							LoadPickerList();
							state.Text = Loc.T("rta_loaded", note ?? Loc.T("rta_loaded_stats", stats.Count), owned.Count);
							RefreshAll();
							RefreshPoolBadge();
						}
					});
				}
				catch
				{
				}
			});
		}

		private void LoadPickerList()
		{
			List<RtaMonster> list = new List<RtaMonster>();
			HashSet<int> hashSet = new HashSet<int>();
			try
			{
				JavaScriptSerializer javaScriptSerializer = new JavaScriptSerializer();
				javaScriptSerializer.MaxJsonLength = int.MaxValue;
				javaScriptSerializer.RecursionLimit = 256;
				JavaScriptSerializer javaScriptSerializer2 = javaScriptSerializer;
				object[] array = javaScriptSerializer2.DeserializeObject(File.ReadAllText(catalog)) as object[];
				if (array != null)
				{
					object[] array2 = array;
					foreach (object obj in array2)
					{
						Dictionary<string, object> dictionary = obj as Dictionary<string, object>;
						object value;
						int id;
						if (dictionary == null || !dictionary.TryGetValue("id", out value) || !int.TryParse(Convert.ToString(value, CultureInfo.InvariantCulture), out id) || id <= 0)
						{
							continue;
						}
						object value2;
						string text = (dictionary.TryGetValue("name", out value2) ? Convert.ToString(value2) : Loc.T("rta_monster_n", id));
						if (string.IsNullOrEmpty(text))
						{
							text = Loc.T("rta_monster_n", id);
						}
						object value3;
						string text2 = (dictionary.TryGetValue("element", out value3) ? Convert.ToString(value3) : "");
						RtaMonster rtaMonster = stats.FirstOrDefault((RtaMonster x) => x.Id == id);
						if (rtaMonster != null)
						{
							if (string.IsNullOrEmpty(rtaMonster.Element))
							{
								rtaMonster.Element = text2 ?? "";
							}
							list.Add(rtaMonster);
						}
						else
						{
							list.Add(new RtaMonster
							{
								Id = id,
								Name = text,
								Element = (text2 ?? "")
							});
						}
						hashSet.Add(id);
					}
				}
			}
			catch
			{
			}
			foreach (RtaMonster stat in stats)
			{
				if (stat != null && stat.Id > 0 && !hashSet.Contains(stat.Id))
				{
					list.Add(stat);
					hashSet.Add(stat.Id);
				}
			}
			pickerAll = list.OrderBy((RtaMonster x) => x.Name ?? "", StringComparer.OrdinalIgnoreCase).ToList();
			pickerFold.Clear();
			foreach (RtaMonster item in pickerAll)
			{
				if (item != null && item.Id > 0)
				{
					pickerFold[item.Id] = Fold(item.Name);
				}
			}
      pickerTiles.Clear();
			if (pickerOverlay != null && !pickerOverlay.IsDisposed)
			{
				pickerOverlay.Dispose();
				pickerOverlay = null;
				pickerStrip = null;
				pickerBox = null;
				pickerTitle = null;
			}
		}

		private static string Fold(string s)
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

		private static bool NameMatch(string name, string q)
		{
			string text = Fold(name);
			if (text.IndexOf(q) >= 0)
			{
				return true;
			}
			int num = 0;
			string text2 = text;
			foreach (char c in text2)
			{
				if (num < q.Length && c == q[num])
				{
					num++;
				}
			}
			return num == q.Length;
		}

		private static void BindClick(Control c, EventHandler h)
		{
			c.Cursor = Cursors.Hand;
			c.Click += h;
			foreach (Control control in c.Controls)
			{
				BindClick(control, h);
			}
		}

		private bool PickerMatch(RtaMonster m, string q)
		{
			if (m == null)
			{
				return false;
			}
			string value;
			if (!pickerFold.TryGetValue(m.Id, out value))
			{
				value = Fold(m.Name);
			}
			if (value.IndexOf(q) >= 0)
			{
				return true;
			}
			int num = 0;
			string text = value;
			foreach (char c in text)
			{
				if (num < q.Length && c == q[num])
				{
					num++;
				}
			}
			return num == q.Length;
		}

		private Control PickerTile(RtaMonster m)
		{
			Control value;
			if (pickerTiles.TryGetValue(m.Id, out value))
			{
				return value;
			}
			Panel panel = new Panel();
			panel.Width = 64;
			panel.Height = 80;
			panel.Margin = new Padding(3);
			panel.BackColor = Color.FromArgb(20, 34, 49);
			panel.Cursor = Cursors.Hand;
			panel.Tag = m;
			Panel panel2 = panel;
			PictureBox pictureBox = new PictureBox();
			pictureBox.Image = IconFor(m.Id);
			pictureBox.Bounds = new Rectangle(8, 4, 48, 48);
			pictureBox.SizeMode = PictureBoxSizeMode.Zoom;
			pictureBox.Enabled = false;
			PictureBox value2 = pictureBox;
			Label label = new Label();
			label.Text = m.Name ?? "";
			label.Bounds = new Rectangle(2, 54, 60, 24);
			label.ForeColor = Color.Silver;
			label.Font = new Font("Segoe UI", 7f);
			label.TextAlign = ContentAlignment.TopCenter;
			label.AutoEllipsis = true;
			label.Enabled = false;
			Label value3 = label;
			panel2.Controls.Add(value2);
			panel2.Controls.Add(value3);
			RtaMonster pick = m;
			panel2.Click += delegate
			{
				AcceptPicker(pick);
			};
			pickerTiles[m.Id] = panel2;
			return panel2;
		}

		private void FillPicker()
		{
			if (pickerStrip == null || pickerBox == null)
			{
				return;
			}
			string q = Fold(pickerBox.Text.Trim());
			IEnumerable<RtaMonster> enumerable;
			if (q.Length == 0)
			{
				List<RtaMonster> list = (from x in stats
					orderby x.PickRate descending, x.Played descending
					select x).Take(80).ToList();
				enumerable = ((list.Count > 0) ? list : pickerAll.Take(80));
			}
			else
			{
				enumerable = pickerAll.Where((RtaMonster x) => PickerMatch(x, q));
			}
      pickerStrip.SuspendLayout();
      pickerStrip.Controls.Clear();
			int num = 0;
			foreach (RtaMonster item in enumerable)
			{
				if (item != null)
				{
					pickerStrip.Controls.Add(PickerTile(item));
					if (++num >= 160)
					{
						break;
					}
				}
			}
      pickerStrip.ResumeLayout();
    }

		private void EnsurePickerOverlay()
		{
			if (pickerOverlay != null && !pickerOverlay.IsDisposed)
			{
				return;
			}
      pickerTiles.Clear();
			pickerOverlay = new Panel
			{
				Dock = DockStyle.Fill,
				Visible = false,
				BackColor = Bg
			};
			Panel top = new Panel
			{
				Dock = DockStyle.Top,
				Height = 80,
				BackColor = Color.FromArgb(10, 20, 32)
			};
			pickerTitle = new Label
			{
				Text = Loc.T("rta_pick_title"),
				Location = new Point(12, 8),
				Size = new Size(900, 22),
				ForeColor = Color.Silver
			};
			Button close = B(Loc.T("close"), 90, Pink);
			close.Anchor = AnchorStyles.Top | AnchorStyles.Right;
			close.Click += delegate
			{
				ClosePicker();
			};
			pickerBox = new TextBox
			{
				Location = new Point(12, 42),
				Size = new Size(900, 28),
				Font = new Font("Segoe UI", 12f),
				BackColor = Bg,
				ForeColor = Color.White,
				BorderStyle = BorderStyle.FixedSingle,
				Anchor = (AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right)
			};
			top.Controls.Add(pickerTitle);
			top.Controls.Add(pickerBox);
			top.Controls.Add(close);
			top.Layout += delegate
			{
				close.Location = new Point(Math.Max(12, top.ClientSize.Width - close.Width - 12), 8);
				pickerBox.Width = Math.Max(120, top.ClientSize.Width - 24);
			};
			pickerStrip = new BufferedFlow
			{
				Dock = DockStyle.Fill,
				AutoScroll = true,
				WrapContents = true,
				BackColor = Bg,
				Padding = new Padding(8)
			};
			if (pickerFilterTimer == null)
			{
				pickerFilterTimer = new System.Windows.Forms.Timer
				{
					Interval = 35
				};
				pickerFilterTimer.Tick += delegate
				{
					pickerFilterTimer.Stop();
					FillPicker();
				};
			}
			pickerBox.TextChanged += delegate
			{
				pickerFilterTimer.Stop();
				pickerFilterTimer.Start();
			};
			pickerBox.KeyDown += delegate(object s, KeyEventArgs e)
			{
				if (e.KeyCode == Keys.Escape)
				{
					e.Handled = true;
					ClosePicker();
				}
				else if (e.KeyCode == Keys.Return && pickerStrip != null && pickerStrip.Controls.Count != 0)
				{
					e.Handled = true;
					e.SuppressKeyPress = true;
					RtaMonster rtaMonster = pickerStrip.Controls[0].Tag as RtaMonster;
					if (rtaMonster != null)
					{
						AcceptPicker(rtaMonster);
					}
				}
			};
			pickerOverlay.Controls.Add(pickerStrip);
			pickerOverlay.Controls.Add(top);
			base.Controls.Add(pickerOverlay);
		}

		private void OpenMonsterPicker(string title)
		{
			pickerChosen = null;
			pickerCommitted = false;
      EnsurePickerOverlay();
			pickerTitle.Text = title + Loc.T("rta_pick_hint");
      pickerFilterTimer.Stop();
			pickerBox.Text = "";
      pickerFilterTimer.Stop();
      FillPicker();
			pickerOverlay.Visible = true;
      pickerOverlay.BringToFront();
      pickerBox.Focus();
    }

		private void ClosePicker()
		{
			if (pickerOverlay != null)
			{
				pickerOverlay.Visible = false;
			}
		}

		private void AcceptPicker(RtaMonster m)
		{
			if (m == null || pickerCommitted)
			{
				return;
			}
			pickerChosen = m;
			pickerCommitted = true;
			ignoreSlotClicks = true;
			bool mine = pickerMine;
			int index = pickerIndex;
			BeginInvoke((MethodInvoker)delegate
			{
				try
				{
					ClosePicker();
					CommitPick(mine, index, m);
				}
				finally
				{
					BeginInvoke((MethodInvoker)delegate
					{
						ignoreSlotClicks = false;
					});
				}
			});
		}

		private void CommitPick(bool mine, int index, RtaMonster picked)
		{
			if (picked == null)
			{
				return;
			}
			RtaMonster placed = Resolve(picked);
			if (placed == null)
			{
          return;
        }
			if (Taken(placed.Id))
			{
				state.Text = Loc.T("rta_already", placed.Name);
				return;
			}
			if (mine)
			{
				if (index < ownPicks.Count)
				{
					ownPicks[index] = placed;
				}
				else if (ownPicks.Count < 5)
				{
					ownPicks.Add(placed);
				}
			}
			else if (index < enemyPicks.Count)
			{
				enemyPicks[index] = placed;
			}
			else if (enemyPicks.Count < 5)
			{
				enemyPicks.Add(placed);
			}
			lastSide = (mine ? 1 : 2);
			draftLive = true;
			if (!mine)
			{
				ClearTurnHold();
			}
			else if (holdTurn != null && !holdTurn.Any((RtaMonster x) => x.Id == placed.Id))
			{
				ClearTurnHold();
			}
			RefreshAll();
		}

		private void EnsureIconIndex()
		{
			if (iconFiles != null)
			{
				return;
			}
			iconFiles = new HashSet<int>();
			try
			{
				string[] files = Directory.GetFiles(icons, "*.png");
				foreach (string path in files)
				{
					int result;
					if (int.TryParse(Path.GetFileNameWithoutExtension(path), out result))
					{
						iconFiles.Add(result);
					}
				}
			}
			catch
			{
			}
		}

		private void RefreshPoolBadge()
		{
			try
			{
				if (RtaPoolTracker.HasCustom())
				{
					int count = RtaPoolTracker.LoadCustomIds().Count;
					poolBadge.UseNewTag = false;
					poolBadge.Text = count.ToString();
					poolBadge.Visible = count > 0;
					poolButton.Padding = ((count > 0) ? new Padding(30, 0, 8, 0) : new Padding(8, 0, 8, 0));
					Color color = Color.FromArgb(20, 184, 210);
					poolBadge.BadgeColor = color;
					poolButton.FlatAppearance.BorderColor = color;
					poolBadge.Invalidate();
				}
				else
				{
					int num = ((poolSize.SelectedItem == null) ? RtaBuildOptimizer.LoadPoolSize() : Convert.ToInt32(poolSize.SelectedItem));
					poolDiff = RtaPoolTracker.Diff(json, catalog, stats, num);
					int num2 = ((poolDiff != null) ? poolDiff.Count : 0);
					poolBadge.UseNewTag = false;
					poolBadge.Text = num2.ToString();
					poolBadge.Visible = num2 > 0;
					poolButton.Padding = ((num2 > 0) ? new Padding(30, 0, 8, 0) : new Padding(8, 0, 8, 0));
					Color color2 = ((num2 > 0) ? Color.FromArgb(218, 70, 62) : Color.FromArgb(255, 170, 40));
					poolBadge.BadgeColor = color2;
					poolButton.FlatAppearance.BorderColor = color2;
					poolBadge.Invalidate();
				}
			}
			catch
			{
				poolBadge.Text = "0";
				poolBadge.Visible = false;
				poolButton.Padding = new Padding(8, 0, 8, 0);
			}
		}

		private void EditPool()
		{
			int num = ((poolSize.SelectedItem == null) ? 20 : Convert.ToInt32(poolSize.SelectedItem));
			bool flag = RtaPoolTracker.ShowEditor(this, owned, IconFor, json, catalog, stats, num);
			poolIdCache = null;
			poolIdCacheN = -1;
			RefreshPoolBadge();
			RefreshAdvice();
			if (flag)
			{
				state.Text = Loc.T("rta_pool_saved", RtaPoolTracker.LoadCustomIds().Count);
      OpenPool();
    }
		}

		private void OpenPool()
		{
			int num = ((poolSize.SelectedItem == null) ? 20 : Convert.ToInt32(poolSize.SelectedItem));
			if (!RtaPoolTracker.HasCustom())
			{
				if (poolDiff == null)
				{
					poolDiff = RtaPoolTracker.Diff(json, catalog, stats, num);
				}
				if (poolDiff != null && poolDiff.Count > 0)
				{
					RtaPoolTracker.ShowChanges(this, poolDiff, IconFor);
					RtaPoolTracker.SaveSnapshot(num, poolDiff.Current);
					poolDiff.Entered.Clear();
					poolDiff.Left.Clear();
          RefreshPoolBadge();
        }
      }
			RtaBuildOptimizer.Show(this, json, catalog, stats, IconFor, num);
		}

		private int ResolveIconFile(int id)
		{
			if (iconFiles == null || iconFiles.Count == 0)
			{
				return 0;
			}
			if (iconFiles.Contains(id))
			{
				return id;
			}
			int[] array = new int[10] { 10, -10, 20, -20, 1, -1, 11, -11, 21, -21 };
			for (int i = 0; i < array.Length; i++)
			{
				int num = id + array[i];
				if (iconFiles.Contains(num))
				{
					return num;
				}
			}
			int num2 = id % 10;
			if (num2 < 1 || num2 > 5)
			{
				return 0;
			}
			int num3 = id / 100;
			int result = 0;
			int num4 = int.MaxValue;
			foreach (int iconFile in iconFiles)
			{
				if (iconFile / 100 == num3 && iconFile % 10 == num2)
				{
					int num5 = Math.Abs(iconFile - id);
					if (num5 < num4)
					{
						num4 = num5;
						result = iconFile;
					}
				}
			}
			return result;
		}

		private Image IconFor(int id)
		{
			Image value;
			if (iconCache.TryGetValue(id, out value))
			{
				return value;
			}
      EnsureIconIndex();
			int num = ResolveIconFile(id);
			if (num > 0)
			{
				string path = Path.Combine(icons, num + ".png");
				try
				{
					using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
					{
						using (Image original = Image.FromStream(stream))
						{
							Bitmap bitmap = new Bitmap(original, new Size(48, 48));
							iconCache[id] = bitmap;
							return bitmap;
						}
					}
				}
				catch
				{
				}
			}
			Bitmap bitmap2 = new Bitmap(48, 48);
			using (Graphics graphics = Graphics.FromImage(bitmap2))
			{
				graphics.SmoothingMode = SmoothingMode.AntiAlias;
				using (SolidBrush brush = new SolidBrush(Color.FromArgb(30, 40, 52)))
				{
					graphics.FillRectangle(brush, 0, 0, 48, 48);
				}
				using (SolidBrush brush2 = new SolidBrush(Color.FromArgb(90, 105, 120)))
				{
					graphics.FillEllipse(brush2, 4, 4, 40, 40);
				}
				using (Pen pen = new Pen(Color.FromArgb(150, 165, 180), 1.5f))
				{
					graphics.DrawEllipse(pen, 4, 4, 40, 40);
				}
			}
			iconCache[id] = bitmap2;
			return bitmap2;
		}

		private bool BanPhase()
		{
			return ownPicks.Count >= 5 && enemyPicks.Count >= 5;
		}

		private Image BanMark()
		{
			if (banMarkTried)
			{
      return banMark;
    }
			banMarkTried = true;
			try
			{
				string path = Path.GetFullPath(Path.Combine(icons, "..", "rta", "ban.png"));
				if (!File.Exists(path))
				{
					path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "assets", "rta", "ban.png");
				}
				if (File.Exists(path))
				{
					using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
					{
						using (Image original = Image.FromStream(stream))
						{
							banMark = new Bitmap(original);
						}
					}
				}
			}
			catch
			{
			}
			return banMark;
		}

		private Image IconWithBan(int id)
		{
			Image value;
			if (banIconCache.TryGetValue(id, out value))
			{
				return value;
			}
			Bitmap bitmap = new Bitmap(48, 48);
			using (Graphics graphics = Graphics.FromImage(bitmap))
			{
				graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
				graphics.SmoothingMode = SmoothingMode.AntiAlias;
				graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
				Image image = IconFor(id);
				if (image != null)
				{
					graphics.DrawImage(image, 0, 0, 48, 48);
				}
				Image image2 = BanMark();
				if (image2 != null)
				{
					graphics.DrawImage(image2, 0, 0, 48, 48);
				}
			}
			banIconCache[id] = bitmap;
			return bitmap;
		}

		private void RenderSlots()
		{
			ours.Controls.Clear();
			enemies.Controls.Clear();
			List<RtaMonster> list = (OurTurn() ? SuggestedOurs() : new List<RtaMonster>());
			int num = (BanPhase() ? banAdviceId : 0);
			for (int i = 0; i < 5; i++)
			{
				if (i < ownPicks.Count)
				{
					ours.Controls.Add(Slot(ownPicks[i], true, false, i, false));
				}
				else if (i - ownPicks.Count < list.Count)
				{
					ours.Controls.Add(Slot(list[i - ownPicks.Count], true, true, i, false));
				}
				else
				{
					ours.Controls.Add(Slot(null, true, false, i, false));
				}
				RtaMonster rtaMonster = ((i < enemyPicks.Count) ? enemyPicks[i] : null);
				enemies.Controls.Add(Slot(rtaMonster, false, false, i, num > 0 && rtaMonster != null && rtaMonster.Id == num));
			}
		}

		private List<RtaMonster> SuggestedOurs()
		{
			List<RtaMonster> list = new List<RtaMonster>();
			if (!draftLive || adviceAll == null || adviceAll.Count == 0 || ownPicks.Count >= 5)
			{
        return list;
      }
			if (firstSide == 0 || !OurTurn())
			{
      return list;
    }
			HashSet<int> hashSet = new HashSet<int>(from p in ownPicks.Concat(enemyPicks)
				select p.Id into id
				where id > 0
				select id);
			HashSet<string> hashSet2 = new HashSet<string>(from p in ownPicks.Concat(enemyPicks)
				select p.Name ?? "" into nm
				where nm.Length > 0 && nm != "pick"
				select nm, StringComparer.OrdinalIgnoreCase);
			int num = PicksThisTurn();
			if (num <= 0)
			{
				return list;
			}
			if (holdTurn != null && holdEnemyN == enemyPicks.Count)
			{
				foreach (RtaMonster item in holdTurn)
				{
					if (item != null && !hashSet.Contains(item.Id) && !hashSet2.Contains(item.Name ?? ""))
					{
						list.Add(item);
						if (list.Count >= num)
						{
							break;
						}
					}
				}
				if (list.Count > 0)
				{
					return list;
				}
			}
			if (firstSide == 1 && ownPicks.Count == 0)
			{
				RtaMonster rtaMonster = null;
				foreach (RtaRecommendation item2 in adviceAll.OrderByDescending((RtaRecommendation x) => x.ScoreValue))
				{
					if (item2 != null && item2.Source != null)
					{
						if (holdOpenId == 0)
						{
							holdOpenId = item2.Source.Id;
							rtaMonster = item2.Source;
							break;
						}
						if (item2.Source.Id == holdOpenId || (item2.Source.Id / 100 == holdOpenId / 100 && item2.Source.Id % 10 == holdOpenId % 10))
						{
							rtaMonster = item2.Source;
							break;
						}
					}
				}
				if (rtaMonster != null)
				{
					list.Add(rtaMonster);
				}
				holdTurn = list;
				holdEnemyN = enemyPicks.Count;
				return list;
			}
			list = (holdTurn = PickCombo(num, hashSet, hashSet2));
			holdEnemyN = enemyPicks.Count;
			return list;
		}

		private List<RtaMonster> PickCombo(int n, HashSet<int> takenId, HashSet<string> takenName)
		{
			List<RtaMonster> list = new List<RtaMonster>();
			foreach (RtaRecommendation item in adviceAll.OrderByDescending((RtaRecommendation x) => x.ScoreValue))
			{
				if (item == null || item.Source == null)
				{
					continue;
				}
				RtaMonster m = item.Source;
				if (!takenId.Contains(m.Id) && !takenName.Contains(m.Name ?? "") && !ownPicks.Concat(enemyPicks).Any((RtaMonster p) => p.Id > 0 && m.Id > 0 && p.Id / 100 == m.Id / 100 && p.Id % 10 == m.Id % 10))
				{
					list.Add(m);
					if (list.Count >= 20)
					{
						break;
					}
				}
			}
			if (n <= 1 || list.Count <= 1)
			{
				return list.Take(Math.Max(0, n)).ToList();
			}
			double num = -1000000000.0;
			int num2 = -1;
			int index = -1;
			double num3 = RtaPickScore.ComboTogetherWeight(enemyPicks.Count);
			bool flag = ownPicks.Count == 0 || ownPicks.Max((RtaMonster x) => x.LeadRate) < 0.25;
			for (int num4 = 0; num4 < list.Count; num4++)
			{
				for (int num5 = num4 + 1; num5 < list.Count; num5++)
				{
					double num6 = SoloScore(list[num4]) + SoloScore(list[num5]) + TogetherScore(list[num4], list[num5]) * num3 + TeamFit(list[num4]) + TeamFit(list[num5]);
					if (flag)
					{
						double leadRate = list[num4].LeadRate;
						double leadRate2 = list[num5].LeadRate;
						num6 += Math.Max(leadRate, leadRate2) * 22.0;
						if (leadRate < 0.18 && leadRate2 < 0.18)
						{
							num6 -= 12.0;
						}
					}
					if (num6 > num)
					{
						num = num6;
						num2 = num4;
						index = num5;
					}
				}
			}
			List<RtaMonster> list2 = new List<RtaMonster>();
			if (num2 < 0)
			{
				return list.Take(n).ToList();
			}
			if (SoloScore(list[num2]) >= SoloScore(list[index]))
			{
				list2.Add(list[num2]);
				list2.Add(list[index]);
			}
			else
			{
				list2.Add(list[index]);
				list2.Add(list[num2]);
			}
			return list2;
		}

		private double SoloScore(RtaMonster m)
		{
			if (m == null || adviceAll == null)
			{
				return 0.0;
			}
			foreach (RtaRecommendation item in adviceAll)
			{
				if (item != null && item.Source != null && item.Source.Id == m.Id)
				{
					return item.ScoreValue;
				}
			}
			return 0.0;
		}

		private double TeamFit(RtaMonster m)
		{
			if (m == null || ownPicks.Count == 0)
			{
				return 0.0;
			}
			double num = 0.0;
			foreach (RtaMonster ownPick in ownPicks)
			{
				num += TogetherScore(m, ownPick);
			}
			return num * RtaPickScore.TeamFitWeight(enemyPicks.Count);
		}

		private void ClearTurnHold()
		{
			holdTurn = null;
			holdEnemyN = -1;
		}

		private Control Slot(RtaMonster m, bool mine, bool suggested, int index, bool banned)
		{
			Panel panel = new Panel();
			panel.Width = 90;
			panel.Height = 58;
			panel.Margin = new Padding(3);
			panel.BackColor = (banned ? Color.FromArgb(72, 22, 22) : (suggested ? Color.FromArgb(42, 58, 22) : Color.FromArgb(20, 34, 49)));
			Panel panel2 = panel;
			if (m == null)
			{
				panel2.Controls.Add(new Label
				{
					Text = "?",
					Dock = DockStyle.Fill,
					TextAlign = ContentAlignment.MiddleCenter,
					ForeColor = Color.DimGray,
					Font = new Font("Segoe UI", 20f)
				});
				BindClick(panel2, delegate
				{
					PlaceOnSlot(mine, index, false, null);
				});
				return panel2;
			}
			PictureBox pictureBox = new PictureBox();
			pictureBox.Image = (banned ? IconWithBan(m.Id) : IconFor(m.Id));
			pictureBox.Location = new Point(2, 2);
			pictureBox.Size = new Size(48, 48);
			pictureBox.SizeMode = PictureBoxSizeMode.Zoom;
			PictureBox value = pictureBox;
			string text = (suggested ? Loc.T("rta_slot_advice") : (string.IsNullOrEmpty(m.Name) ? "?" : m.Name));
			if (suggested && !string.IsNullOrEmpty(m.Name))
			{
				text = m.Name;
			}
			Label label = new Label();
			label.Text = text;
			label.Location = new Point(51, 3);
			label.Size = new Size(37, 48);
			label.ForeColor = (suggested ? Color.FromArgb(255, 214, 96) : (mine ? Color.FromArgb(95, 220, 255) : Color.FromArgb(255, 120, 115)));
			label.Font = new Font("Segoe UI", 7f);
			label.AutoEllipsis = true;
			Label value2 = label;
			panel2.Controls.Add(value);
			panel2.Controls.Add(value2);
			BindClick(panel2, delegate
			{
				PlaceOnSlot(mine, index, suggested, m);
			});
			return panel2;
		}

		private void PlaceOnSlot(bool mine, int index, bool suggested, RtaMonster current)
		{
			if (ignoreSlotClicks || (pickerOverlay != null && pickerOverlay.Visible))
			{
				return;
			}
			if (current != null && !suggested)
			{
				skipAuto = true;
				if (mine)
				{
					ownPicks.Remove(current);
				}
				else
				{
					enemyPicks.Remove(current);
				}
				RefreshAll();
			}
			else if (suggested && current != null)
			{
				CommitPick(mine, index, current);
			}
			else
			{
				pickerMine = mine;
				pickerIndex = index;
				pickerCommitted = false;
				OpenMonsterPicker(mine ? Loc.T("rta_pick_mine") : Loc.T("rta_pick_foe"));
			}
		}

		private RtaMonster Resolve(RtaMonster m)
		{
			if (m == null)
			{
				return null;
			}
			RtaMonster rtaMonster = stats.FirstOrDefault((RtaMonster x) => x.Id == m.Id);
			return rtaMonster ?? m;
		}

		private bool Taken(int id)
		{
			return ownPicks.Any((RtaMonster x) => x.Id == id) || enemyPicks.Any((RtaMonster x) => x.Id == id);
		}

		private void RememberFirstPick()
		{
			if (firstSide == 0)
			{
				if (ownPicks.Count == 1 && enemyPicks.Count == 0)
				{
					firstSide = 1;
				}
				else if (ownPicks.Count == 0 && enemyPicks.Count == 1)
				{
					firstSide = 2;
				}
			}
		}

		private int PoolN()
		{
			return (poolSize.SelectedItem == null) ? RtaBuildOptimizer.LoadPoolSize() : Convert.ToInt32(poolSize.SelectedItem);
		}

		private HashSet<int> CurrentPoolIds()
		{
			int num = PoolN();
			if (poolIdCache != null && poolIdCacheN == num)
			{
      return poolIdCache;
    }
			poolIdCache = ((stats.Count == 0) ? new HashSet<int>() : RtaPoolTracker.PickableIds(json, catalog, stats, num));
			poolIdCacheN = num;
			return poolIdCache;
		}

		private string BestNames(int n)
		{
			if (holdTurn != null && holdTurn.Count > 0 && OurTurn())
			{
				string[] array = (from x in holdTurn.Where((RtaMonster m) => m != null && !ownPicks.Any((RtaMonster p) => p.Id == m.Id)).Take(Math.Max(1, n))
					select x.Name).ToArray();
				if (array.Length > 0)
				{
					return string.Join("  +  ", array);
				}
			}
			if (adviceAll == null || adviceAll.Count == 0)
			{
				return "—";
			}
			return string.Join("  +  ", (from x in adviceAll.OrderByDescending((RtaRecommendation x) => x.ScoreValue).Take(Math.Max(1, n))
				select x.Monster).ToArray());
		}

		private bool OurTurn()
		{
			int count = ownPicks.Count;
			int count2 = enemyPicks.Count;
			if (count >= 5)
			{
				return false;
			}
			if (firstSide == 1)
			{
				if (count2 >= 4)
				{
					return true;
				}
				if (count2 >= 2)
				{
					return count < 3;
				}
				return count == 0;
			}
			if (firstSide == 2)
			{
				if (count2 >= 5)
				{
					return true;
				}
				if (count2 >= 3)
				{
					return count < 4;
				}
				if (count2 >= 1)
				{
					return count < 2;
				}
				return false;
			}
			return count == 0 && count2 == 0;
		}

		private int PicksThisTurn()
		{
			int count = ownPicks.Count;
			if (firstSide == 1)
			{
				if (count == 0)
				{
      return 1;
    }
				if (count < 3)
				{
					return 3 - count;
				}
				return Math.Max(1, 5 - count);
			}
			if (firstSide == 2)
			{
				if (count < 2)
				{
					return 2 - count;
				}
				if (count < 4)
				{
					return 4 - count;
				}
				return Math.Max(1, 5 - count);
			}
			return 1;
		}

		private void SetPhase()
		{
      RememberFirstPick();
			int count = ownPicks.Count;
			int count2 = enemyPicks.Count;
			int num = PoolN();
			if (firstSide == 0 && count == 0 && count2 == 0)
			{
				phase.Text = Loc.T("rta_phase_idle");
				phase.ForeColor = Color.Silver;
				return;
			}
			if (count >= 5 && count2 >= 5)
			{
				phase.Text = Loc.T("rta_phase_ban", BestNames(1));
				phase.ForeColor = Pink;
				return;
			}
			if (firstSide == 1 && count == 0)
			{
				phase.Text = Loc.T("rta_phase_you_first", BestNames(1));
				phase.ForeColor = Color.FromArgb(120, 235, 160);
				return;
			}
			if (firstSide == 2 && count2 == 0)
			{
				phase.Text = Loc.T("rta_phase_foe_first");
				phase.ForeColor = Color.FromArgb(255, 170, 80);
				return;
			}
			if (firstSide == 2 && count == 0)
			{
				phase.Text = Loc.T("rta_phase_answer", PicksThisTurn(), BestNames(PicksThisTurn()));
				phase.ForeColor = Color.FromArgb(120, 235, 160);
				return;
			}
			if (firstSide == 1 && count >= 1 && count2 == 0)
			{
				phase.Text = Loc.T("rta_phase_wait_two");
				phase.ForeColor = Cyan;
				return;
			}
			if (!OurTurn())
			{
				phase.Text = Loc.T("rta_phase_wait");
				phase.ForeColor = Color.FromArgb(255, 140, 130);
				return;
			}
			int num2 = PicksThisTurn();
			phase.Text = ((num2 == 1) ? Loc.T("rta_phase_one", num, BestNames(num2)) : Loc.T("rta_phase_many", num2, num, BestNames(num2)));
			phase.ForeColor = Color.FromArgb(120, 235, 160);
		}

		private void EnsurePairs(IEnumerable<RtaMonster> monsters)
		{
			foreach (RtaMonster item in monsters.Where((RtaMonster x) => x != null && !pairs.ContainsKey(x.Id)).Take(40))
			{
				try
				{
					pairs[item.Id] = RtaData.LoadPairs(item.Id);
				}
				catch
				{
					pairs[item.Id] = new Dictionary<int, RtaPair>();
				}
			}
		}

		private double PairValue(int a, int b, bool together, out int sample)
		{
			sample = 0;
			Dictionary<int, RtaPair> value;
			if (!pairs.TryGetValue(a, out value))
			{
				try
				{
					value = RtaData.LoadPairs(a);
				}
				catch
				{
					value = new Dictionary<int, RtaPair>();
				}
				pairs[a] = value;
			}
			RtaPair value2;
			if (!value.TryGetValue(b, out value2))
			{
				return 0.5;
			}
			sample = (together ? value2.Together : value2.Against);
			return together ? value2.WinTogether : value2.WinAgainst;
		}

		private double TogetherScore(RtaMonster a, RtaMonster b)
		{
			if (a == null || b == null || a.Id == b.Id)
			{
				return 0.0;
			}
			int sample;
			double num = PairValue(a.Id, b.Id, true, out sample);
			if (sample < 20)
			{
				int sample2;
				double num2 = PairValue(b.Id, a.Id, true, out sample2);
				if (sample2 > sample)
				{
					sample = sample2;
					num = num2;
				}
			}
			double num3 = ((sample >= 12) ? ((num - 0.5) * 100.0 * Math.Min(1.0, (double)sample / 220.0)) : 0.0);
			double num4 = ((sample >= 25) ? Math.Min(10.0, Math.Log10(sample) * 2.8) : 0.0);
			int num5 = RtaBuildOptimizer.RtaMetaBuilds.SynCount(a.Id, a.Name, b.Id, b.Name);
			double num6 = ((num5 >= 40) ? Math.Min(12.0, Math.Log10(Math.Max(1, num5)) * 2.4) : 0.0);
			return num3 + num4 + num6;
		}

		private void ScoreCandidate(RtaMonster m, bool ban, out double score, out string why)
		{
			double num = 0.0;
			double num2 = 0.0;
			double num3 = 0.0;
			double num4 = 0.0;
			int num5 = 0;
			int num6 = 0;
			int num7 = 0;
			List<string> list = new List<string>();
			foreach (RtaMonster ownPick in ownPicks)
			{
				num += TogetherScore(m, ownPick);
				num5++;
			}
			foreach (RtaMonster enemyPick in enemyPicks)
			{
				int sample;
				double num8 = PairValue(m.Id, enemyPick.Id, false, out sample);
				if (sample >= 20)
				{
					num3 += (num8 - 0.5) * 100.0 * Math.Min(1.0, (double)sample / 300.0);
					num6++;
				}
				num2 += RtaPickScore.MatchupPoints(num8, sample, enemyPick.WinRate, enemyPick.PickRate, enemyPick.BanRate, enemyPick.LeadRate);
				if (sample >= 8 && num8 >= 0.52 && !string.IsNullOrEmpty(enemyPick.Name))
				{
					list.Add(enemyPick.Name);
				}
				if (ban && enemyPick.Id != m.Id)
				{
					num4 += TogetherScore(m, enemyPick);
					num7++;
				}
			}
			int count = enemyPicks.Count;
			bool flag = ownPicks.Count == 0 || ownPicks.Max((RtaMonster x) => x.LeadRate) < 0.25;
			score = RtaPickScore.WinPoints(m.WinRate) + RtaPickScore.MetaPoints(m.PickRate, m.BanRate, m.Played) + RtaPickScore.LeaderPoints(m.LeadRate, flag);
			if (num5 > 0)
			{
				score += num * RtaPickScore.SynergyWeight(count);
			}
			if (count > 0)
			{
				score += num2 * RtaPickScore.CounterWeight(count);
			}
			if (ban)
			{
				score = m.BanRate * 35.0 + m.WinRate * 20.0 + m.PickRate * 12.0 - num3 / (double)Math.Max(1, num6) + ((num7 > 0) ? (num4 / (double)num7 * 1.2) : 0.0);
			}
			string text = string.Join(", ", (from ally in ownPicks
				where TogetherScore(m, ally) > 1.0
				select ally.Name).ToArray());
			string text2 = string.Join(", ", list.ToArray());
			if (ban)
			{
				why = ((num7 > 0 && num4 > 0.0) ? Loc.T("rta_why_glue") : Loc.T("rta_why_threat")) + Loc.T("rta_why_ban", (m.BanRate * 100.0).ToString("0.0"));
			}
			else if (count > 0 && num2 > 2.0 && text2.Length > 0)
			{
				why = Loc.T("rta_why_vs", list.Count) + ((text2.Length > 0) ? (" • " + text2) : "");
			}
			else if (text.Length > 0)
			{
				why = Loc.T("rta_why_syn", text);
			}
			else if (flag && m.LeadRate >= 0.22)
			{
				why = Loc.T("rta_why_lead", (m.LeadRate * 100.0).ToString("0"));
			}
			else if (m.PickRate >= 0.08)
			{
				why = Loc.T("rta_why_meta", (m.PickRate * 100.0).ToString("0.0"));
			}
			else if (num6 > 0 || (count > 0 && num2 != 0.0))
			{
				why = Loc.T("rta_why_vs", Math.Max(1, num6));
			}
			else
			{
				why = Loc.T("rta_why_flex");
			}
		}

		private string SupportOnlyPath()
		{
			return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "rta-support-only.txt");
		}

		private void LoadSupportOnly()
		{
			try
			{
				supportOnly = File.Exists(SupportOnlyPath()) && File.ReadAllText(SupportOnlyPath()).Trim() == "1";
			}
			catch
			{
				supportOnly = false;
			}
		}

		private void SaveSupportOnly()
		{
			try
			{
				File.WriteAllText(SupportOnlyPath(), supportOnly ? "1" : "0");
			}
			catch
			{
			}
		}

		private List<RtaMonster> BuildCandidates(bool ban, HashSet<int> used, HashSet<string> usedNames, HashSet<int> usedFam)
		{
			if (ban)
			{
				List<RtaMonster> list = new List<RtaMonster>();
				foreach (RtaMonster enemyPick in enemyPicks)
				{
					if (enemyPick != null && enemyPick.Id > 0)
					{
						list.Add(enemyPick);
					}
				}
				return list;
			}
			if (supportOnly)
			{
				List<int> list2 = RtaPoolTracker.SeasonSupportIds(json);
				List<RtaMonster> list3 = new List<RtaMonster>();
				foreach (int sid in list2)
				{
					if (sid > 0 && !used.Contains(sid) && !usedFam.Contains(sid / 100 * 10 + sid % 10) && !list3.Any((RtaMonster x) => x.Id == sid))
					{
						RtaMonster rtaMonster = stats.FirstOrDefault((RtaMonster x) => x.Id == sid);
						if (rtaMonster == null)
						{
							RtaMonster rtaMonster2 = new RtaMonster();
							rtaMonster2.Id = sid;
							rtaMonster2.Name = SupportName(sid);
							rtaMonster = rtaMonster2;
						}
						if (!usedNames.Contains(rtaMonster.Name))
						{
							list3.Add(rtaMonster);
						}
					}
				}
				return HideDupes(list3);
			}
			int num = ((poolSize.SelectedItem == null) ? RtaBuildOptimizer.LoadPoolSize() : Convert.ToInt32(poolSize.SelectedItem));
			HashSet<int> poolIds = RtaPoolTracker.PickableIds(json, catalog, stats, num);
			if (poolIds.Count == 0)
			{
				poolIds = new HashSet<int>(owned.Keys);
			}
			List<RtaMonster> list4 = stats.Where((RtaMonster x) => poolIds.Contains(x.Id) && !used.Contains(x.Id) && !usedNames.Contains(x.Name) && !usedFam.Contains(x.Id / 100 * 10 + x.Id % 10)).ToList();
			if (list4.Count == 0)
			{
				list4 = stats.Where((RtaMonster x) => owned.ContainsKey(x.Id) && !used.Contains(x.Id) && !usedNames.Contains(x.Name) && !usedFam.Contains(x.Id / 100 * 10 + x.Id % 10)).ToList();
			}
			foreach (int sid2 in RtaPoolTracker.SupportMasterIds(json))
			{
				if (sid2 <= 0 || used.Contains(sid2) || usedFam.Contains(sid2 / 100 * 10 + sid2 % 10) || list4.Any((RtaMonster x) => x.Id == sid2))
				{
					continue;
				}
				RtaMonster rtaMonster = stats.FirstOrDefault((RtaMonster x) => x.Id == sid2);
				if (rtaMonster == null)
				{
					string value = "";
					if (owned != null)
					{
						owned.TryGetValue(sid2, out value);
					}
					if (string.IsNullOrEmpty(value))
					{
						value = Loc.T("rta_monster_n", sid2);
					}
					RtaMonster rtaMonster3 = new RtaMonster();
					rtaMonster3.Id = sid2;
					rtaMonster3.Name = value;
					rtaMonster = rtaMonster3;
				}
				if (!usedNames.Contains(rtaMonster.Name))
				{
					list4.Add(rtaMonster);
				}
			}
			return HideDupes(list4);
		}

		private static string BareName(string name)
		{
			if (string.IsNullOrEmpty(name))
			{
				return "";
			}
			string text = name.Trim();
			string text2 = Loc.T("rta_support");
			string text3 = Loc.T("rta_owned_eq");
			if (!string.IsNullOrEmpty(text2) && text.EndsWith(text2, StringComparison.Ordinal))
			{
				text = text.Substring(0, text.Length - text2.Length).Trim();
			}
			if (!string.IsNullOrEmpty(text3) && text.EndsWith(text3, StringComparison.Ordinal))
			{
				text = text.Substring(0, text.Length - text3.Length).Trim();
			}
			return text;
		}

		private static List<RtaMonster> HideDupes(List<RtaMonster> list)
		{
			Dictionary<int, RtaMonster> dictionary = new Dictionary<int, RtaMonster>();
			List<RtaMonster> list2 = new List<RtaMonster>();
			RtaMonster value;
			foreach (RtaMonster item in list)
			{
				if (item == null)
				{
					continue;
				}
				if (item.Id <= 0)
				{
					list2.Add(item);
					continue;
				}
				int key = item.Id / 100 * 10 + item.Id % 10;
				if (!dictionary.TryGetValue(key, out value) || item.Played > value.Played)
				{
					dictionary[key] = item;
				}
			}
			Dictionary<string, RtaMonster> dictionary2 = new Dictionary<string, RtaMonster>(StringComparer.OrdinalIgnoreCase);
			List<RtaMonster> list3 = new List<RtaMonster>();
			foreach (RtaMonster item2 in dictionary.Values.Concat(list2))
			{
				string text = BareName(item2.Name);
				if (text.Length == 0)
				{
					list3.Add(item2);
				}
				else if (!dictionary2.TryGetValue(text, out value))
				{
					dictionary2[text] = item2;
					list3.Add(item2);
				}
				else if (item2.Played > value.Played)
				{
					int num = list3.IndexOf(value);
					if (num >= 0)
					{
						list3[num] = item2;
					}
					dictionary2[text] = item2;
				}
			}
			return list3;
		}

		private void RefreshAdvice()
		{
			if (stats.Count == 0)
			{
				banAdviceId = 0;
				return;
			}
			EnsurePairs(ownPicks.Concat(enemyPicks));
			bool ban = ownPicks.Count >= 5 && enemyPicks.Count >= 5;
			HashSet<int> used = new HashSet<int>(from x in ownPicks.Concat(enemyPicks)
				select x.Id into id
				where id > 0
				select id);
			HashSet<string> usedNames = new HashSet<string>(from x in ownPicks.Concat(enemyPicks)
				select x.Name ?? "" into nm
				where nm.Length > 0 && nm != "pick" && !nm.StartsWith("#")
				select nm, StringComparer.OrdinalIgnoreCase);
			HashSet<int> usedFam = new HashSet<int>(from x in ownPicks.Concat(enemyPicks)
				where x.Id > 0
				select x.Id / 100 * 10 + x.Id % 10);
			List<RtaMonster> list = BuildCandidates(ban, used, usedNames, usedFam);
			List<RtaMonster> list2 = list;
			EnsurePairs(list.Take(60));
			List<Tuple<RtaMonster, double, string>> list3 = new List<Tuple<RtaMonster, double, string>>();
			string value = Loc.T("rta_support");
			foreach (RtaMonster item2 in list2)
			{
				double score;
				string why;
				ScoreCandidate(item2, ban, out score, out why);
				string value2;
				if (!ban && owned != null && owned.TryGetValue(item2.Id, out value2) && value2.EndsWith(value, StringComparison.Ordinal))
				{
					why = (why ?? "") + " • " + Loc.T("rta_support_tag");
				}
				list3.Add(Tuple.Create(item2, score, why));
			}
			List<RtaRecommendation> list4 = (adviceAll = (from x in list3
				orderby x.Item2 descending, x.Item1.Played descending
				select x).Select(delegate(Tuple<RtaMonster, double, string> x, int i)
			{
				RtaMonster item = x.Item1;
				RtaBuildOptimizer.RtaMetaBuilds.Info info = RtaBuildOptimizer.RtaMetaBuilds.ForId(item.Id) ?? RtaBuildOptimizer.RtaMetaBuilds.For(item.Name);
				return new RtaRecommendation
				{
					Rank = i + 1,
					Icon = ((ban && i == 0) ? IconWithBan(item.Id) : IconFor(item.Id)),
					Monster = item.Name,
					WinRate = (item.WinRate * 100.0).ToString("0.00") + " %",
					Pick = (item.PickRate * 100.0).ToString("0.00") + " %",
					Ban = (item.BanRate * 100.0).ToString("0.00") + " %",
					Lead = (item.LeadRate * 100.0).ToString("0") + " %",
					Games = item.Played.ToString("N0"),
					Sets = ((info != null) ? info.SetsText(2) : "—"),
					Subs = ((info != null && !string.IsNullOrEmpty(info.SubsText)) ? info.SubsText : ((info != null && info.Focus != null) ? string.Join(" > ", info.Focus) : "—")),
					Score = x.Item2.ToString("0.0"),
					ScoreValue = x.Item2,
					Conseil = x.Item3 + ((item.LeadRate >= 0.25) ? (" • leader " + (item.LeadRate * 100.0).ToString("0") + " %") : "") + ((info != null && !string.IsNullOrEmpty(info.SynergyText)) ? (" • duo " + info.SynergyText) : "") + ((info != null && !string.IsNullOrEmpty(info.SlotMains)) ? (" • " + info.SlotMains) : ""),
					Source = item
				};
			}).ToList());
			banAdviceId = ((ban && list4.Count > 0 && list4[0].Source != null) ? list4[0].Source.Id : 0);
			ApplyAdviceSort();
		}

		private void ApplyAdviceSort()
		{
			if (adviceAll == null || adviceAll.Count == 0)
			{
				grid.DataSource = null;
				return;
			}
			Func<RtaRecommendation, double> keySelector = delegate(RtaRecommendation x)
			{
				if (x == null || x.Source == null)
				{
					return 0.0;
				}
				if (sortCol == "WinRate")
				{
					return x.Source.WinRate;
				}
				if (sortCol == "Pick")
				{
					return x.Source.PickRate;
				}
				if (sortCol == "Ban")
				{
					return x.Source.BanRate;
				}
				if (sortCol == "Lead")
				{
					return x.Source.LeadRate;
				}
				return (sortCol == "Games") ? ((double)x.Source.Played) : x.ScoreValue;
			};
			IEnumerable<RtaRecommendation> source = (sortDesc ? adviceAll.OrderByDescending(keySelector).ThenByDescending((RtaRecommendation x) => (x.Source != null) ? x.Source.Played : 0) : adviceAll.OrderBy(keySelector).ThenByDescending((RtaRecommendation x) => (x.Source != null) ? x.Source.Played : 0));
			List<RtaRecommendation> dataSource = source.Take(80).Select(delegate(RtaRecommendation x, int i)
			{
				x.Rank = i + 1;
				return x;
			}).ToList();
			grid.DataSource = null;
			grid.DataSource = dataSource;
			foreach (DataGridViewColumn column in grid.Columns)
			{
				column.HeaderCell.SortGlyphDirection = SortOrder.None;
			}
			foreach (DataGridViewColumn column2 in grid.Columns)
			{
				if (column2.DataPropertyName == sortCol)
				{
					column2.HeaderCell.SortGlyphDirection = ((!sortDesc) ? SortOrder.Ascending : SortOrder.Descending);
				}
			}
		}

		private static string BuildHint(string name)
		{
			RtaBuildOptimizer.RtaMetaBuilds.Info info = RtaBuildOptimizer.RtaMetaBuilds.For(name);
			if (info == null)
			{
				return "";
			}
			return " • SWLens : " + info.SetsText(2) + " • subs " + string.Join("/", info.Focus);
		}

		private int TurnKey()
		{
			return firstSide * 1000 + ownPicks.Count * 20 + enemyPicks.Count * 2 + (OurTurn() ? 1 : 0);
		}

		private void AutoCommitTurn()
		{
			if (!draftLive || firstSide == 0 || ownPicks.Count >= 5 || !OurTurn())
			{
				return;
			}
			if (enemyPicks.Count != lastAutoEnemyN)
			{
				skipAuto = false;
				lastAutoEnemyN = enemyPicks.Count;
			}
			if (skipAuto)
			{
				return;
			}
			int num = PicksThisTurn();
			if (num <= 0)
			{
				return;
			}
			foreach (RtaMonster item in SuggestedOurs())
			{
				if (num <= 0 || ownPicks.Count >= 5)
				{
					break;
				}
				if (item != null)
				{
					RtaMonster rtaMonster = Resolve(item);
					if (rtaMonster != null && !Taken(rtaMonster.Id))
					{
						ownPicks.Add(rtaMonster);
						num--;
						lastSide = 1;
					}
				}
			}
		}

		private void RefreshAll()
		{
			int num = TurnKey();
			bool flag = draftLive && firstSide == 1 && ownPicks.Count == 0 && OurTurn();
			bool flag2 = draftLive && firstSide != 0 && !OurTurn();
			if ((!flag || holdOpenId == 0 || adviceAll == null || adviceAll.Count <= 0) && (!flag2 || lastTurnKey != num || adviceAll == null || adviceAll.Count <= 0))
			{
        RefreshAdvice();
				lastTurnKey = num;
      }
			int count = ownPicks.Count;
      AutoCommitTurn();
			if (ownPicks.Count != count)
			{
				RefreshAdvice();
				lastTurnKey = TurnKey();
			}
			if (ownPicks.Count > 0)
			{
				holdOpenId = 0;
			}
			RenderSlots();
			SetPhase();
		}

		private void Undo()
		{
			skipAuto = true;
			if (lastSide == 2 && enemyPicks.Count > 0)
			{
				enemyPicks.RemoveAt(enemyPicks.Count - 1);
			}
			else if (ownPicks.Count > 0)
			{
				ownPicks.RemoveAt(ownPicks.Count - 1);
			}
			else if (enemyPicks.Count > 0)
			{
				enemyPicks.RemoveAt(enemyPicks.Count - 1);
			}
			RefreshAll();
		}
  }
}

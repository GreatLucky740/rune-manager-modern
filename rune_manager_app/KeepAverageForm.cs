using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace RuneManagerModern {
  sealed class KeepAverageForm : Form {
    readonly List<RuneRow> rows;
    readonly Color Bg = Color.FromArgb(7, 13, 22);
    readonly Color PanelC = Color.FromArgb(15, 25, 39);
    readonly Color Cyan = Color.FromArgb(20, 184, 210);
    Label scoreValue, allValue, scoreMeta, allMeta, setTitle, forcedTitle;
    Panel setHost;
    DataGridView grid;
    readonly Action<DataGridView, List<RuneRow>, List<string>> bindGrid;
    readonly Func<string, Image> setIcon;

    public KeepAverageForm(List<RuneRow> source, Icon icon, Action<DataGridView, List<RuneRow>, List<string>> bind, Action detach, Func<string, Image> iconOf) {
      rows = source ?? new List<RuneRow>();
      bindGrid = bind;
      setIcon = iconOf;
      Text = Loc.T("moy_title");
      Icon = icon;
      BackColor = Bg;
      ForeColor = Color.White;
      Size = new Size(980, 760);
      MinimumSize = new Size(720, 520);
      StartPosition = FormStartPosition.CenterParent;
      Build();
      Shown += delegate { Fill(); };
      FormClosed += delegate { if (detach != null) detach(); };
    }

    void Build() {
      var top = new Panel { Dock = DockStyle.Top, Height = 108, BackColor = PanelC };
      var title = new Label {
        Text = Loc.T("moy_title"),
        AutoSize = true,
        Location = new Point(16, 10),
        ForeColor = Color.FromArgb(255, 82, 180),
        Font = new Font("Segoe UI Semibold", 16f)
      };
      scoreValue = Big(16);
      allValue = Big(280);
      scoreMeta = Meta(16, Loc.T("moy_score"));
      allMeta = Meta(280, Loc.T("moy_all"));
      top.Controls.Add(title);
      top.Controls.Add(scoreValue);
      top.Controls.Add(allValue);
      top.Controls.Add(scoreMeta);
      top.Controls.Add(allMeta);
      var split = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, BackColor = Bg };
      split.RowStyles.Add(new RowStyle(SizeType.Percent, 42f));
      split.RowStyles.Add(new RowStyle(SizeType.Percent, 58f));
      var sets = new Panel { Dock = DockStyle.Fill, BackColor = Bg, Padding = new Padding(12, 8, 12, 4) };
      setTitle = new Label {
        Text = Loc.T("moy_sets"),
        Dock = DockStyle.Top,
        Height = 26,
        ForeColor = Cyan,
        Font = new Font("Segoe UI Semibold", 11f)
      };
      setHost = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Bg };
      sets.Controls.Add(setHost);
      sets.Controls.Add(setTitle);
      var forced = new Panel { Dock = DockStyle.Fill, BackColor = Bg, Padding = new Padding(12, 4, 12, 12) };
      forcedTitle = new Label {
        Text = Loc.T("moy_forced"),
        Dock = DockStyle.Top,
        Height = 26,
        ForeColor = Color.FromArgb(230, 160, 70),
        Font = new Font("Segoe UI Semibold", 11f)
      };
      grid = new BufferedGrid {
        Dock = DockStyle.Fill,
        BackgroundColor = Bg,
        BorderStyle = BorderStyle.None,
        RowHeadersVisible = false,
        AllowUserToAddRows = false,
        AllowUserToDeleteRows = false,
        ReadOnly = true,
        AutoGenerateColumns = false
      };
      forced.Controls.Add(grid);
      forced.Controls.Add(forcedTitle);
      split.Controls.Add(sets, 0, 0);
      split.Controls.Add(forced, 0, 1);
      Controls.Add(split);
      Controls.Add(top);
    }

    Label Big(int x) {
      return new Label {
        Text = "—",
        Location = new Point(x, 40),
        Size = new Size(240, 36),
        ForeColor = Color.White,
        Font = new Font("Segoe UI Semibold", 22f)
      };
    }

    Label Meta(int x, string text) {
      return new Label {
        Text = text,
        Location = new Point(x, 78),
        Size = new Size(240, 20),
        ForeColor = Color.Silver,
        Font = new Font("Segoe UI", 9f)
      };
    }

    void Fill() {
      RuneEngine.KeepScoreReport report = RuneEngine.KeepScores(rows);
      scoreValue.Text = Num(report.ScoreAverage);
      allValue.Text = Num(report.AllAverage);
      scoreMeta.Text = Loc.T("moy_score") + "  ·  " + string.Format(Loc.T("moy_count"), report.ScoreCount);
      allMeta.Text = Loc.T("moy_all") + "  ·  " + string.Format(Loc.T("moy_count"), report.AllCount);
      if (report.AllCount == 0) scoreValue.Text = "—";
      FillSets(report);
      FillForced(report);
    }

    void FillSets(RuneEngine.KeepScoreReport report) {
      setHost.Controls.Clear();
      if (report.BySet.Count == 0) {
        setHost.Controls.Add(new Label { Text = Loc.T("moy_none"), ForeColor = Color.Silver, AutoSize = true, Location = new Point(4, 8) });
        return;
      }
      double max = 0;
      for (int i = 0; i < report.BySet.Count; i++) if (report.BySet[i].Average > max) max = report.BySet[i].Average;
      if (max < 0.001) max = 1;
      int y = 4;
      int w = Math.Max(280, setHost.ClientSize.Width - 8);
      for (int i = 0; i < report.BySet.Count; i++) {
        RuneEngine.KeepSetAverage row = report.BySet[i];
        var line = new Panel { Location = new Point(0, y), Size = new Size(w, 30), BackColor = Bg };
        Image icon = setIcon == null ? null : setIcon(row.Set);
        if (icon != null) line.Controls.Add(new PictureBox { Image = new Bitmap(icon), Location = new Point(0, 4), Size = new Size(22, 22), SizeMode = PictureBoxSizeMode.Zoom, BackColor = Bg });
        var name = new Label { Text = row.Set, Location = new Point(26, 5), Size = new Size(108, 20), ForeColor = Color.Gainsboro, Font = new Font("Segoe UI", 9f) };
        int barMax = Math.Max(40, w - 236);
        int barW = (int)Math.Round(barMax * (row.Average / max));
        if (barW < 4) barW = 4;
        var bar = new Panel { Location = new Point(138, 9), Size = new Size(barW, 12), BackColor = Cyan };
        var val = new Label {
          Text = Num(row.Average) + "  ·  " + row.Count.ToString(CultureInfo.InvariantCulture),
          Location = new Point(138 + barMax + 8, 5),
          Size = new Size(80, 20),
          ForeColor = Color.White,
          Font = new Font("Segoe UI", 9f)
        };
        line.Controls.Add(name);
        line.Controls.Add(bar);
        line.Controls.Add(val);
        setHost.Controls.Add(line);
        y += 32;
      }
      setHost.AutoScrollMinSize = new Size(0, y);
    }

    void FillForced(RuneEngine.KeepScoreReport report) {
      forcedTitle.Text = Loc.T("moy_forced") + "  ·  " + string.Format(Loc.T("moy_count"), report.Forced.Count);
      var list = new List<RuneRow>();
      var reasons = new List<string>();
      for (int i = 0; i < report.Forced.Count; i++) {
        if (report.Forced[i].Rune == null) continue;
        list.Add(report.Forced[i].Rune);
        reasons.Add(ReasonText(report.Forced[i].Reason));
      }
      if (bindGrid != null) bindGrid(grid, list, reasons);
    }

    string ReasonText(string key) {
      if (key == "deck") return Loc.T("moy_deck");
      if (key == "wb") return Loc.T("moy_wb");
      if (key == "reeval") return Loc.T("moy_reeval");
      if (key == "spd") return Loc.T("moy_spd");
      if (key == "Flat46Spd") return Loc.T("moy_flat46");
      if (string.IsNullOrEmpty(key) || key == "rule") return Loc.T("moy_rule");
      return string.Format(Loc.T("moy_autokeep"), key);
    }

    static string Num(double v) {
      CultureInfo culture = Loc.En ? CultureInfo.InvariantCulture : CultureInfo.GetCultureInfo("fr-FR");
      return v.ToString("0.0", culture);
    }
  }
}

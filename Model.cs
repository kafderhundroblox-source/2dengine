using System.Drawing.Design;
using System.Globalization;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using System.ComponentModel;
using System.Text.Json;

public class Inst {
  [ReadOnly(true)] public string Class { get; set; } = "Frame";
  public string Name { get; set; } = "Frame";
  [Browsable(false)] public int X { get; set; }
  [Browsable(false)] public int Y { get; set; }
  [Browsable(false)] public int W { get; set; } = 120;
  [Browsable(false)] public int H { get; set; } = 60;
  [Browsable(false)] public float ScaleX { get; set; }
  [Browsable(false)] public float ScaleY { get; set; }
  [Browsable(false)] public float ScaleW { get; set; }
  [Browsable(false)] public float ScaleH { get; set; }

  // Roblox format: {scaleX, offsetX}, {scaleY, offsetY}
  [JsonIgnore] public string Position {
    get => Format(ScaleX, X, ScaleY, Y);
    set { var n = Parse(value); ScaleX = n[0]; X = (int)n[1]; ScaleY = n[2]; Y = (int)n[3]; }
  }
  [JsonIgnore] public string Size {
    get => Format(ScaleW, W, ScaleH, H);
    set { var n = Parse(value); ScaleW = n[0]; W = (int)n[1]; ScaleH = n[2]; H = (int)n[3]; }
  }
  public static string Format(float a, float b, float c, float d) => FormattableString.Invariant($"{{{a}, {b}}}, {{{c}, {d}}}");
  public static float[] Parse(string s) {
    var n = Regex.Matches(s, @"-?\d*\.?\d+").Select(m => float.Parse(m.Value, CultureInfo.InvariantCulture)).ToArray();     if (n.Length == 1) return new[] { n[0], 0, n[0], 0 };   // "1" means {1,0},{1,0}
    if (n.Length == 2) return new[] { n[0], 0, n[1], 0 };   // "1, 1" means scale only
    if (n.Length != 4) throw new FormatException("Use x, y or {scale, offset}, {scale, offset}");
    return n;
  }

  [Editor(typeof(ColorPicker), typeof(UITypeEditor))] public string Color { get; set; } = "#ffffff";
  [Editor(typeof(ColorPicker), typeof(UITypeEditor))] public string TextColor { get; set; } = "#000000";
  public string Text { get; set; } = "";
  public int TextSize { get; set; } = 24;
  [DisplayName("TextXAlignment")] public HAlign TextX { get; set; }
  [DisplayName("TextYAlignment")] public VAlign TextY { get; set; }
  [Editor(typeof(ImagePicker), typeof(UITypeEditor))] public string Image { get; set; } = "";
  [Browsable(false)] public float AnchorX { get; set; }
  [Browsable(false)] public float AnchorY { get; set; }
  [JsonIgnore] public string AnchorPoint {
    get => FormattableString.Invariant($"{AnchorX}, {AnchorY}");
    set { var n = Parse(value); AnchorX = n[0]; AnchorY = n[2]; }
  }
  public ScaleType ScaleType { get; set; }  // ImageLabel: Stretch or Repeat
  public bool CanCollide { get; set; }      // solid: blocks other solid objects
  public int Layer { get; set; } = 1;        // lower = further back
  public int LayoutOrder { get; set; }       // order inside a ListLayout
  [Browsable(false)] public float Alpha { get; set; } = 1;
  [JsonIgnore] public string Opacity {
    get => Alpha.ToString(CultureInfo.InvariantCulture);
    set => Alpha = Math.Clamp(Number(value), 0, 1);
  }
  public static float Number(string v) => float.Parse(v.Replace(',', '.'), CultureInfo.InvariantCulture);
  public bool Visible { get; set; } = true;

  // Corner
  [Browsable(false)] public float[] Radii { get; set; } = { 0, 8, 0, 8, 0, 8, 0, 8 };
  // ListLayout
  [Browsable(false)] public float[] Cell { get; set; } = { 0, 100, 0, 100 };
  [Browsable(false)] public float[] Pad { get; set; } = { 0, 5, 0, 5 };
  [Browsable(false)] public int FillDirectionMaxCells { get; set; }
  [Browsable(false)] public int StartCorner { get; set; }   // only read from old projects
  [Browsable(false)] public HAlign HAlign { get; set; }
  [Browsable(false)] public VAlign VAlign { get; set; }
  // Shadow
  [Browsable(false)] public float ShadowX { get; set; } = 4;
  [Browsable(false)] public float ShadowY { get; set; } = 4;
  [Browsable(false)] public float Spread { get; set; }
  [Browsable(false)] public float Blur { get; set; } = 6;
  [Browsable(false)] public ShadowMode ShadowMode { get; set; }
  // Audio
  [Browsable(false)] public string Audio { get; set; } = "";
  [Browsable(false)] public float Volume { get; set; } = 1;
  [Browsable(false)] public bool Looped { get; set; }
  [Browsable(false)] public bool AutoPlay { get; set; }

  [Browsable(false)] public List<Inst> Children { get; set; } = new();
  [JsonIgnore, Browsable(false)] public bool IsGui => Class is "Frame" or "TextLabel" or "ImageLabel";
}

public enum ScaleType { Stretch, Repeat }
public enum HAlign { Left, Center, Right }
public enum VAlign { Top, Center, Bottom }
public enum ShadowMode { Border, Text }

// What the Properties window shows for the special classes
public abstract class InstView {
  protected readonly Inst i; protected InstView(Inst inst) => i = inst;
  public string Name { get => i.Name; set => i.Name = value; }
  public static object For(object o) => o switch {
    Inst { Class: "Corner" } x => new CornerView(x), Inst { Class: "ListLayout" } x => new ListLayoutView(x),
    Inst { Class: "Shadow" } x => new ShadowView(x), Inst { Class: "Audio" } x => new AudioView(x), _ => o };
}
public class ListLayoutView : InstView {
  public ListLayoutView(Inst i) : base(i) { }
  static string F(float[] v) => Inst.Format(v[0], v[1], v[2], v[3]);
  public string CellSize { get => F(i.Cell); set => i.Cell = Inst.Parse(value); }
  public string CellPadding { get => F(i.Pad); set => i.Pad = Inst.Parse(value); }
  public int FillDirectionMaxCells { get => i.FillDirectionMaxCells; set => i.FillDirectionMaxCells = value; }
  public HAlign HorizontalAlignment { get => i.HAlign; set => i.HAlign = value; }
  public VAlign VerticalAlignment { get => i.VAlign; set => i.VAlign = value; }
}
public class CornerView : InstView {
  public CornerView(Inst i) : base(i) { }
  string Get(int c) => FormattableString.Invariant($"{i.Radii[c * 2]}, {i.Radii[c * 2 + 1]}");
  void Set(int c, string v) {
    var n = Regex.Matches(v, @"-?\d*\.?\d+").Select(m => Inst.Number(m.Value)).ToArray();
    if (n.Length < 1 || n.Length > 2) throw new FormatException("Use scale or scale, offset");
    i.Radii[c * 2] = n[0]; i.Radii[c * 2 + 1] = n.Length == 2 ? n[1] : 0;
  }
  public string CornerRadius { get => Get(0); set { for (int c = 0; c < 4; c++) Set(c, value); } }
  public string TopLeftRadius { get => Get(0); set => Set(0, value); }
  public string TopRightRadius { get => Get(1); set => Set(1, value); }
  public string BottomRightRadius { get => Get(2); set => Set(2, value); }
  public string BottomLeftRadius { get => Get(3); set => Set(3, value); }
}
public class ShadowView : InstView {
  public ShadowView(Inst i) : base(i) { }
  [Editor(typeof(ColorPicker), typeof(UITypeEditor))] public string Color { get => i.Color; set => i.Color = value; }
  public string Opacity { get => i.Opacity; set => i.Opacity = value; }
  public ShadowMode ApplyTo { get => i.ShadowMode; set => i.ShadowMode = value; }
  public float OffsetX { get => i.ShadowX; set => i.ShadowX = value; }
  public float OffsetY { get => i.ShadowY; set => i.ShadowY = value; }
  public float Spread { get => i.Spread; set => i.Spread = value; }
  public float BlurRadius { get => i.Blur; set => i.Blur = Math.Clamp(value, 0, 50); }
  public bool Visible { get => i.Visible; set => i.Visible = value; }
}
public class AudioView : InstView {
  public AudioView(Inst i) : base(i) { }
  [Editor(typeof(AudioPicker), typeof(UITypeEditor))] public string Audio { get => i.Audio; set => i.Audio = value; }
  public float Volume { get => i.Volume; set => i.Volume = Math.Clamp(value, 0, 1); }
  public bool Looped { get => i.Looped; set => i.Looped = value; }
  public bool AutoPlay { get => i.AutoPlay; set => i.AutoPlay = value; }
}

public class FilePicker : UITypeEditor {
  public static string ProjectDir;
  protected virtual string Filter => "All files|*.*";
  public override UITypeEditorEditStyle GetEditStyle(ITypeDescriptorContext c) => UITypeEditorEditStyle.Modal;
  public override object EditValue(ITypeDescriptorContext c, IServiceProvider p, object value) {
    using var d = new OpenFileDialog { Filter = Filter };
    if (d.ShowDialog() != DialogResult.OK) return value;
    var assets = Path.Combine(ProjectDir, "assets"); Directory.CreateDirectory(assets);
    var name = Path.GetFileName(d.FileName);
    var bytes = File.ReadAllBytes(d.FileName);
    for (int i = 2; File.Exists(Path.Combine(assets, name)) && !File.ReadAllBytes(Path.Combine(assets, name)).SequenceEqual(bytes); i++)
      name = $"{Path.GetFileNameWithoutExtension(d.FileName)}_{i}{Path.GetExtension(d.FileName)}";
    var target = Path.Combine(assets, name);
    if (!File.Exists(target)) File.WriteAllBytes(target, bytes);
    return "assets/" + name;
  }
}
public class ImagePicker : FilePicker { protected override string Filter => "Images|*.png;*.jpg;*.jpeg;*.bmp"; }
public class AudioPicker : FilePicker { protected override string Filter => "Audio|*.mp3;*.wav;*.ogg"; }

public class Scene {
  public string Name { get; set; } = "Scene";
  public string Script { get; set; } = "";
  [Browsable(false)] public List<Inst> Children { get; set; } = new();
}
public class Project {
  public string Name { get; set; } = "MyGame";
  public int Width { get; set; } = 800; public int Height { get; set; } = 600;
  public string StartScene { get; set; } = "MainMenu";
  [Browsable(false)] public List<Scene> Scenes { get; set; } = new();

  static readonly JsonSerializerOptions O = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, WriteIndented = true };
  public static Project Load(string dir) {
    var f = Path.Combine(dir, "game.json");
    if (!File.Exists(f)) return Starter();
    var p = JsonSerializer.Deserialize<Project>(File.ReadAllText(f), O);
    foreach (var sc in p.Scenes) Upgrade(sc.Children);
    return p;
  }
  static void Upgrade(List<Inst> l) {
    foreach (var i in l) {
      if (i.Class == "UICorner") { i.Class = "Corner"; if (i.Name == "UICorner") i.Name = "Corner"; }
      if (i.Class == "UIGridLayout") {
        i.Class = "ListLayout"; if (i.Name == "UIGridLayout") i.Name = "ListLayout";
        if ((i.StartCorner & 1) != 0) i.HAlign = HAlign.Right;
        if ((i.StartCorner & 2) != 0) i.VAlign = VAlign.Bottom;
      }
      Upgrade(i.Children);
    }
  }
  public void Save(string dir) {
    Directory.CreateDirectory(Path.Combine(dir, "scenes")); Directory.CreateDirectory(Path.Combine(dir, "assets"));
    foreach (var s in Scenes) {
      s.Script = $"scenes/{s.Name}.luau"; var p = Path.Combine(dir, s.Script);
      if (!File.Exists(p)) File.WriteAllText(p, "-- " + s.Name + "\n");
    }
    File.WriteAllText(Path.Combine(dir, "game.json"), JsonSerializer.Serialize(this, O));
  }
  static Project Starter() {
    var p = new Project();
    var menu = new Scene { Name = "MainMenu" };
    menu.Children.Add(new Inst { Name = "Background", W = 800, H = 600, Color = "#202030" });
    menu.Children.Add(new Inst { Class = "TextLabel", Name = "Title", X = 300, Y = 120, Text = "My Game", TextColor = "#ffffff", TextSize = 48 });
    var btn = new Inst { Name = "PlayButton", X = 320, Y = 300, W = 160, H = 60, Color = "#3a7bd5" };
    btn.Children.Add(new Inst { Class = "TextLabel", Name = "PlayText", X = 50, Y = 15, Text = "Play", TextColor = "#ffffff" });
    menu.Children.Add(btn);
    var game = new Scene { Name = "Game" };
    game.Children.Add(new Inst { Name = "Background", W = 800, H = 600, Color = "#103010" });
    game.Children.Add(new Inst { Name = "Player", X = 380, Y = 280, W = 40, H = 40, Color = "#ffcc00" });
    p.Scenes.Add(menu); p.Scenes.Add(game); return p;
  }
  public static void WriteStarterScripts(string dir) {
    Directory.CreateDirectory(Path.Combine(dir, "scenes"));
    var m = Path.Combine(dir, "scenes/MainMenu.luau");
    if (!File.Exists(m)) File.WriteAllText(m, "local play = Engine.Find(\"PlayButton\")\nplay.OnClick = function()\n\tEngine.LoadScene(\"Game\")\nend\n");
    var g = Path.Combine(dir, "scenes/Game.luau");
    if (!File.Exists(g)) File.WriteAllText(g, "local player = Engine.Find(\"Player\")\nfunction Update(dt)\n\tif Engine.KeyDown(\"D\") then player.x += 250 * dt end\n\tif Engine.KeyDown(\"A\") then player.x -= 250 * dt end\n\tif Engine.KeyDown(\"W\") then player.y -= 250 * dt end\n\tif Engine.KeyDown(\"S\") then player.y += 250 * dt end\nend\n");
  }
}

// ---------- Color picker ----------
public class ColorPicker : UITypeEditor {
  public override UITypeEditorEditStyle GetEditStyle(ITypeDescriptorContext c) => UITypeEditorEditStyle.Modal;
  public override bool GetPaintValueSupported(ITypeDescriptorContext c) => true;
  public override void PaintValue(PaintValueEventArgs e) {
    using var b = new SolidBrush(FromHex(e.Value as string)); e.Graphics.FillRectangle(b, e.Bounds);
  }
  public override object EditValue(ITypeDescriptorContext c, IServiceProvider p, object value) {
    using var f = new ColorForm(FromHex(value as string));
    return f.ShowDialog() == DialogResult.OK ? f.Hex : value;
  }
  public static Color FromHex(string h) { try { return ColorTranslator.FromHtml(h); } catch { return Color.White; } }
}

public class ColorForm : Form {
  float hue, sat, val;   // hue 0..360, others 0..1
  readonly Panel preview = new() { Bounds = new Rectangle(8, 16, 160, 128) };
  readonly List<(Panel bar, TextBox box, Func<float> get, float max)> rows = new();
  static readonly string[][] Swatches = {
    "#ea3323 #ef8b33 #eefc52 #8dfc4c #75fb50 #75fbbf #50b0f6 #0b2ff5 #5015f5 #cc2ef5 #e9338c".Split(' '),
    "#f08782 #f6c68b #f7fe9b #c2fd97 #a0fb9a #a0fcdc #93d9fa #8697f9 #a783f9 #e288f9 #f182c0".Split(' '),
    "#75140c #784716 #777e25 #457e22 #367e26 #387e5f #27587b #05177b #28087a #66147a #751646".Split(' '),
    "#000000 #1a1a1a #333333 #4d4d4d #666666 #808080 #999999 #b3b3b3 #cccccc #e6e6e6 #ffffff".Split(' ') };

  public Color Picked => FromHsv(hue, sat, val);
  public string Hex => $"#{Picked.R:x2}{Picked.G:x2}{Picked.B:x2}";

  public ColorForm(Color start) {
    Text = "Color"; FormBorderStyle = FormBorderStyle.FixedToolWindow; StartPosition = FormStartPosition.CenterParent;
    AutoScaleDimensions = new SizeF(96, 96); AutoScaleMode = AutoScaleMode.Dpi;
    ClientSize = new Size(472, 420); BackColor = Color.FromArgb(64, 64, 64); ForeColor = Color.Gainsboro;
    Font = new Font("Segoe UI", 11);
    SetRgb(start);

    var sw = new Panel { Bounds = new Rectangle(191, 16, 253, 104), Cursor = Cursors.Hand };
    sw.Paint += (s, e) => {
      for (int y = 0; y < 4; y++) for (int x = 0; x < 11; x++) {
        using var b = new SolidBrush(ColorTranslator.FromHtml(Swatches[y][x]));
        e.Graphics.FillRectangle(b, x * sw.Width / 11f, y * sw.Height / 4f, sw.Width / 11f + 1, sw.Height / 4f + 1);
      }
    };
    sw.MouseDown += (s, e) => {
      int x = Math.Clamp(e.X * 11 / sw.Width, 0, 10), y = Math.Clamp(e.Y * 4 / sw.Height, 0, 3);
      SetRgb(ColorTranslator.FromHtml(Swatches[y][x])); Sync();
    };
    Controls.Add(preview); Controls.Add(sw);

    Row("Hue", 168, 360, () => hue, v => hue = v, t => FromHsv(t * 360, 1, 1));
    Row("Sat", 200, 1, () => sat, v => sat = v, t => FromHsv(hue, t, val));
    Row("Value", 232, 1, () => val, v => val = v, t => FromHsv(hue, sat, t));
    Row("Red", 282, 1, () => Picked.R / 255f, v => SetRgb(Color.FromArgb((int)(v * 255), Picked.G, Picked.B)),
      t => Color.FromArgb((int)(t * 255), Picked.G, Picked.B));
    Row("Green", 314, 1, () => Picked.G / 255f, v => SetRgb(Color.FromArgb(Picked.R, (int)(v * 255), Picked.B)),
      t => Color.FromArgb(Picked.R, (int)(t * 255), Picked.B));
    Row("Blue", 346, 1, () => Picked.B / 255f, v => SetRgb(Color.FromArgb(Picked.R, Picked.G, (int)(v * 255))),
      t => Color.FromArgb(Picked.R, Picked.G, (int)(t * 255)));

    var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, Bounds = new Rectangle(268, 382, 84, 30), ForeColor = Color.Black, BackColor = SystemColors.Control };
    var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, Bounds = new Rectangle(360, 382, 84, 30), ForeColor = Color.Black, BackColor = SystemColors.Control };
    Controls.Add(ok); Controls.Add(cancel); AcceptButton = ok; CancelButton = cancel;
    Sync();
  }

  void Row(string name, int y, float max, Func<float> get, Action<float> set, Func<float, Color> gradient) {
    var label = new Label { Text = name, Bounds = new Rectangle(8, y, 68, 26), TextAlign = ContentAlignment.MiddleRight };
    var box = new TextBox { Bounds = new Rectangle(80, y, 66, 26) };
    var bar = new Panel { Bounds = new Rectangle(154, y, 302, 26), Cursor = Cursors.Hand };
    typeof(Panel).GetProperty("DoubleBuffered", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(bar, true);
    bar.Paint += (s, e) => {
      for (int x = 0; x < bar.Width; x++) {
        using var pen = new Pen(gradient(x / (bar.Width - 1f))); e.Graphics.DrawLine(pen, x, 0, x, bar.Height);
      }
      int thumb = (int)(get() / max * (bar.Width - 14));
      e.Graphics.FillRectangle(Brushes.DimGray, thumb + 2, 3, 10, bar.Height - 6);
      e.Graphics.DrawRectangle(Pens.White, thumb + 1, 2, 11, bar.Height - 5);
    };
    void Drag(MouseEventArgs e) {
      if (e.Button != MouseButtons.Left) return;
      set(Math.Clamp((e.X - 7f) / (bar.Width - 14), 0, 1) * max); Sync();
    }
    bar.MouseDown += (s, e) => Drag(e); bar.MouseMove += (s, e) => Drag(e);
    void Commit() {
      if (box.Modified && float.TryParse(box.Text.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var v)) {
        set(Math.Clamp(v, 0, max)); Sync();
      }
    }
    box.Leave += (s, e) => Commit();
    box.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { Commit(); e.SuppressKeyPress = true; } };
    Controls.Add(label); Controls.Add(box); Controls.Add(bar);
    rows.Add((bar, box, get, max));
  }

  void Sync() {
    preview.BackColor = Picked;
    foreach (var r in rows) { r.box.Text = r.get().ToString("0.##", CultureInfo.InvariantCulture); r.box.Modified = false; r.bar.Invalidate(); }
  }
  void SetRgb(Color c) {
    float max = Math.Max(c.R, Math.Max(c.G, c.B)) / 255f, min = Math.Min(c.R, Math.Min(c.G, c.B)) / 255f;
    if (max > min) hue = c.GetHue();   // keep the old hue for greys
    val = max; sat = max == 0 ? 0 : (max - min) / max;
  }
  static Color FromHsv(float h, float s, float v) {
    int F(int n) { float k = (n + h / 60) % 6; return (int)Math.Round(255 * (v - v * s * Math.Max(0, Math.Min(Math.Min(k, 4 - k), 1)))); }
    return Color.FromArgb(F(5), F(3), F(1));
  }
}

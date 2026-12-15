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

  public string Color { get; set; } = "#ffffff";
  public string TextColor { get; set; } = "#000000";
  public string Text { get; set; } = "";
  public int TextSize { get; set; } = 24;
  [Editor(typeof(ImagePicker), typeof(UITypeEditor))] public string Image { get; set; } = "";
    [Browsable(false)] public float AnchorX { get; set; }
  [Browsable(false)] public float AnchorY { get; set; }
  [JsonIgnore] public string AnchorPoint {
    get => FormattableString.Invariant($"{AnchorX}, {AnchorY}");
    set { var n = Parse(value); AnchorX = n[0]; AnchorY = n[2]; }
  }
  [Browsable(false)] public float[] Radii { get; set; } = { 0, 8, 0, 8, 0, 8, 0, 8 };
    public int Layer { get; set; } = 1;        // lower = further back
  public int LayoutOrder { get; set; }       // order inside a UIGridLayout
  [Browsable(false)] public float[] Cell { get; set; } = { 0, 100, 0, 100 };
  [Browsable(false)] public float[] Pad { get; set; } = { 0, 5, 0, 5 };
  [Browsable(false)] public int FillDirectionMaxCells { get; set; }
  [Browsable(false)] public int StartCorner { get; set; }
    [Browsable(false)] public float Alpha { get; set; } = 1;
  [JsonIgnore] public string Opacity {
    get => Alpha.ToString(CultureInfo.InvariantCulture);
    set => Alpha = Math.Clamp(float.Parse(value.Replace(',', '.'), CultureInfo.InvariantCulture), 0, 1);
  }
  public bool Visible { get; set; } = true;
  [Browsable(false)] public List<Inst> Children { get; set; } = new();
}

public enum Corner { TopLeft, TopRight, BottomLeft, BottomRight }
public class GridView {
  readonly Inst i; public GridView(Inst inst) => i = inst;
  static string F(float[] v) => Inst.Format(v[0], v[1], v[2], v[3]);
  public string Name { get => i.Name; set => i.Name = value; }
  public string CellSize { get => F(i.Cell); set => i.Cell = Inst.Parse(value); }
  public string CellPadding { get => F(i.Pad); set => i.Pad = Inst.Parse(value); }
  public int FillDirectionMaxCells { get => i.FillDirectionMaxCells; set => i.FillDirectionMaxCells = value; }
  public Corner StartCorner { get => (Corner)i.StartCorner; set => i.StartCorner = (int)value; }
}

public class CornerView {
  readonly Inst i; public CornerView(Inst inst) => i = inst;
  string Get(int c) => FormattableString.Invariant($"{i.Radii[c * 2]}, {i.Radii[c * 2 + 1]}");
  void Set(int c, string v) {
    var n = Regex.Matches(v, @"-?\d*\.?\d+").Select(m => float.Parse(m.Value, CultureInfo.InvariantCulture)).ToArray();
    if (n.Length < 1 || n.Length > 2) throw new FormatException("Use scale or scale, offset");
    i.Radii[c * 2] = n[0]; i.Radii[c * 2 + 1] = n.Length == 2 ? n[1] : 0;
  }
  public string Name { get => i.Name; set => i.Name = value; }
  public string CornerRadius { get => Get(0); set { for (int c = 0; c < 4; c++) Set(c, value); } }
  public string TopLeftRadius { get => Get(0); set => Set(0, value); }
  public string TopRightRadius { get => Get(1); set => Set(1, value); }
  public string BottomRightRadius { get => Get(2); set => Set(2, value); }
  public string BottomLeftRadius { get => Get(3); set => Set(3, value); }
}

public class ImagePicker : UITypeEditor {
  public static string ProjectDir;
  public override UITypeEditorEditStyle GetEditStyle(ITypeDescriptorContext c) => UITypeEditorEditStyle.Modal;
  public override object EditValue(ITypeDescriptorContext c, IServiceProvider p, object value) {
    using var d = new OpenFileDialog { Filter = "Images|*.png;*.jpg;*.jpeg;*.bmp" };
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
    return File.Exists(f) ? JsonSerializer.Deserialize<Project>(File.ReadAllText(f), O) : Starter();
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

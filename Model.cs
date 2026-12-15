using System.ComponentModel;
using System.Text.Json;

public class Inst {
  [ReadOnly(true)] public string Class { get; set; } = "Frame";
  public string Name { get; set; } = "Frame";
  public int X { get; set; } public int Y { get; set; }
  public int W { get; set; } = 120; public int H { get; set; } = 60;
  public string Color { get; set; } = "#ffffff";
  public string TextColor { get; set; } = "#000000";
  public string Text { get; set; } = "";
  public int TextSize { get; set; } = 24;
  public string Image { get; set; } = "";   // path relative to project, e.g. assets/hero.png
  public bool Visible { get; set; } = true;
  [Browsable(false)] public List<Inst> Children { get; set; } = new();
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

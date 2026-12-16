using System.Diagnostics;

public class MainForm : Form {
  Project proj; string dir; Scene cur; Inst sel;
  readonly Panel canvas = new() { Dock = DockStyle.Fill, BackColor = Color.FromArgb(60, 60, 60) };
  readonly TreeView tree = new() { LabelEdit = true, HideSelection = false };
  readonly PropertyGrid grid = new();
  readonly Dictionary<string, Image> imgs = new();
    ToolStripItem playBtn;
  Form explorer, props; Point dragOff; bool dragging;

  public MainForm() {
    Text = "Luau 2D Engine"; Width = 1100; Height = 720;   // native OS title bar + borders; nothing custom drawn
    using (var fb = new FolderBrowserDialog { Description = "Choose / create a project folder" }) {
      if (fb.ShowDialog() != DialogResult.OK) { Environment.Exit(0); }
      dir = fb.SelectedPath;
    }
    ImagePicker.ProjectDir = dir; proj = Project.Load(dir); Project.WriteStarterScripts(dir); cur = proj.Scenes.FirstOrDefault();
    typeof(Panel).GetProperty("DoubleBuffered", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(canvas, true);
    canvas.Paint += (s, e) => Render(e.Graphics);
        canvas.Resize += (s, e) => canvas.Invalidate();
    canvas.MouseDown += CanvasDown; canvas.MouseMove += CanvasMove; canvas.MouseUp += (s, e) => dragging = false;

    var ts = new ToolStrip();
    ts.Items.Add("Save", null, (s, e) => proj.Save(dir));
        playBtn = ts.Items.Add("▶ Playtest", null, (s, e) => Playtest());
    ts.Items.Add("Export EXE", null, (s, e) => ExportExe());
    ts.Items.Add("Export APK", null, (s, e) => ExportApk());
    var view = new ToolStripDropDownButton("View");
    view.DropDownItems.Add("Explorer", null, (s, e) => { explorer.Show(); explorer.Activate(); });
    view.DropDownItems.Add("Properties", null, (s, e) => { props.Show(); props.Activate(); });
    ts.Items.Add(view);
    Controls.Add(canvas); Controls.Add(ts);

    grid.PropertyValueChanged += (s, e) => { RefreshTree(); canvas.Invalidate(); };
    tree.AfterSelect += (s, e) => Select(e.Node.Tag);
    tree.NodeMouseClick += TreeClick;
    tree.AfterLabelEdit += (s, e) => { if (e.Label == null) return;
      if (e.Node.Tag is Inst i) i.Name = e.Label; else if (e.Node.Tag is Scene sc) sc.Name = e.Label;
      BeginInvoke(() => { RefreshTree(); grid.Refresh(); }); };
    tree.KeyDown += (s, e) => { if (e.KeyCode == Keys.Delete) DeleteSelected(); if (e.KeyCode == Keys.F2) tree.SelectedNode?.BeginEdit(); };
    KeyPreview = true; KeyDown += (s, e) => { if (e.Control && e.KeyCode == Keys.S) proj.Save(dir); if (e.KeyCode == Keys.F5) Playtest(); };

    Shown += (s, e) => {
      // Modeless, resizable tool windows owned by the main window; Windows draws the frame per OS version.
      explorer = Tool("Explorer", tree, new Rectangle(Left + 10, Top + 90, 260, 480));
      props = Tool("Properties", grid, new Rectangle(Right - 300, Top + 90, 280, 480));
      RefreshTree();
    };
  }

  protected override void OnFormClosing(FormClosingEventArgs e) {
    var a = MessageBox.Show(this, "Save your game before closing?\n\nYes: save and close\nNo: close without saving",
      "Close editor", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Warning);
    if (a == DialogResult.Yes) proj.Save(dir);
    e.Cancel = a == DialogResult.Cancel;
    base.OnFormClosing(e);
  }
  
  Form Tool(string title, Control c, Rectangle b) {
    var f = new Form { Text = title, FormBorderStyle = FormBorderStyle.SizableToolWindow, ShowInTaskbar = false,
      StartPosition = FormStartPosition.Manual, Bounds = b, Owner = this };
    c.Dock = DockStyle.Fill; f.Controls.Add(c);
    f.FormClosing += (s, e) => { if (e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; f.Hide(); } };
    f.Show(this); return f;
  }

  // ---------- Explorer ----------
  void RefreshTree() {
    tree.BeginUpdate(); tree.Nodes.Clear();
    var root = tree.Nodes.Add(proj.Name); root.Tag = proj;
    foreach (var s in proj.Scenes) { var sn = root.Nodes.Add(s.Name); sn.Tag = s; Add(sn, s.Children); }
    root.ExpandAll(); tree.EndUpdate();
  }
  void Add(TreeNode p, List<Inst> l) { foreach (var i in l) { var n = p.Nodes.Add($"{i.Name}  [{i.Class}]"); n.Tag = i; Add(n, i.Children); } }
  void Select(object o) {
            grid.SelectedObject = o switch { Inst { Class: "UIGridLayout" } x => new GridView(x), Inst { Class: "UICorner" } x => new CornerView(x), _ => o }; sel = o as Inst;
    for (var n = tree.SelectedNode; n != null; n = n.Parent) if (n.Tag is Scene s) { cur = s; break; }
    canvas.Invalidate();
  }
  void TreeClick(object s, TreeNodeMouseClickEventArgs e) {
    if (e.Button != MouseButtons.Right) return; tree.SelectedNode = e.Node;
    var m = new ContextMenuStrip(); var t = e.Node.Tag;
    if (t is Project) m.Items.Add("New Scene", null, (a, b) => { proj.Scenes.Add(new Scene { Name = "Scene" + (proj.Scenes.Count + 1) }); RefreshTree(); });
    if (t is Scene || t is Inst) foreach (var c in new[] { "Frame", "TextLabel", "ImageLabel", "UIGridLayout", "UICorner" })
      m.Items.Add("Insert " + c, null, (a, b) => Insert(t, c));
    if (t is Scene sc) { m.Items.Add("Set as Start Scene", null, (a, b) => proj.StartScene = sc.Name);
      m.Items.Add("Open Script", null, (a, b) => { proj.Save(dir); Process.Start(new ProcessStartInfo(Path.Combine(dir, $"scenes/{sc.Name}.luau")) { UseShellExecute = true }); }); }
        if (t is Inst di) m.Items.Add("Duplicate", null, (a, b) => Duplicate(di, e.Node.Parent.Tag));
    if (t is Scene || t is Inst) m.Items.Add("Delete", null, (a, b) => DeleteSelected());
    m.Show(tree, e.Location);
  }
  void Insert(object parent, string cls) {
    var i = new Inst { Class = cls, Name = cls, Text = cls == "TextLabel" ? "Label" : "" };
    if (cls == "Frame") i.Color = "#888888"; if (cls == "TextLabel") i.TextColor = "#ffffff";
    (parent is Scene s ? s.Children : ((Inst)parent).Children).Add(i); RefreshTree(); canvas.Invalidate();
  }
    void Duplicate(Inst i, object parent) {
    var copy = System.Text.Json.JsonSerializer.Deserialize<Inst>(System.Text.Json.JsonSerializer.Serialize(i));
    var list = parent is Scene s ? s.Children : ((Inst)parent).Children;
    list.Insert(list.IndexOf(i) + 1, copy); RefreshTree(); canvas.Invalidate();
  }
  void DeleteSelected() {
    var n = tree.SelectedNode; if (n == null) return;
    if (n.Tag is Scene s) proj.Scenes.Remove(s);
    else if (n.Tag is Inst i) (n.Parent.Tag is Scene ps ? ps.Children : ((Inst)n.Parent.Tag).Children).Remove(i);
    grid.SelectedObject = null; sel = null; RefreshTree(); canvas.Invalidate();
  }

  // ---------- Canvas ----------
    int OX => Math.Max(20, (canvas.ClientSize.Width - proj.Width) / 2);
  int OY => Math.Max(20, (canvas.ClientSize.Height - proj.Height) / 2);
  Color C(string h) { try { return ColorTranslator.FromHtml(h); } catch { return Color.White; } }
    Rectangle Stage => new(OX, OY, proj.Width, proj.Height);
    static Rectangle Place(Inst i, Rectangle p) {
    int w = (int)(p.Width * i.ScaleW) + i.W, h = (int)(p.Height * i.ScaleH) + i.H;
    return new(p.X + (int)(p.Width * i.ScaleX + i.X - w * i.AnchorX), p.Y + (int)(p.Height * i.ScaleY + i.Y - h * i.AnchorY), w, h);
  }
  static List<(Inst i, Rectangle r)> Layout(List<Inst> kids, Rectangle p) {
    var g = kids.FirstOrDefault(k => k.Class == "UIGridLayout");
    var items = kids.Where(k => k.Class != "UIGridLayout" && k.Class != "UICorner" && k.Visible);
    List<(Inst i, Rectangle r)> list;
    if (g == null) list = items.Select(k => (k, Place(k, p))).ToList();
    else {
      int cw = (int)(p.Width * g.Cell[0] + g.Cell[1]), ch = (int)(p.Height * g.Cell[2] + g.Cell[3]);
      int px = (int)(p.Width * g.Pad[0] + g.Pad[1]), py = (int)(p.Height * g.Pad[2] + g.Pad[3]);
      int cols = cw + px > 0 ? Math.Max(1, (p.Width + px) / (cw + px)) : 1;
      if (g.FillDirectionMaxCells > 0) cols = Math.Min(cols, g.FillDirectionMaxCells);
      list = items.OrderBy(k => k.LayoutOrder).Select((k, n) => {
        int dx = n % cols * (cw + px), dy = n / cols * (ch + py);
        int x = (g.StartCorner & 1) != 0 ? p.Right - cw - dx : p.X + dx;
        int y = (g.StartCorner & 2) != 0 ? p.Bottom - ch - dy : p.Y + dy;
        return (k, new Rectangle(x, y, cw, ch));
      }).ToList();
    }
    return list.OrderBy(t => t.i.Layer).ToList();
  }
  static System.Drawing.Drawing2D.GraphicsPath Shape(Inst i, Rectangle r) {
    var u = i.Children.FirstOrDefault(k => k.Class == "UICorner");
    float m = Math.Max(0, Math.Min(r.Width, r.Height));
    var p = new System.Drawing.Drawing2D.GraphicsPath();
    void Add(int n, float ax, float ay, float px, float py, float start) {
      float rad = u == null ? 0 : Math.Clamp(m * u.Radii[n * 2] + u.Radii[n * 2 + 1], 0, m / 2);
      if (rad > 0) p.AddArc(px - ax * rad * 2, py - ay * rad * 2, rad * 2, rad * 2, start, 90);
      else p.AddLine(px, py, px, py);
    }
    Add(0, 0, 0, r.Left, r.Top, 180); Add(1, 1, 0, r.Right, r.Top, 270);
    Add(2, 1, 1, r.Right, r.Bottom, 0); Add(3, 0, 1, r.Left, r.Bottom, 90);
    p.CloseFigure(); return p;
  }
  void Render(Graphics g) {
    g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
    g.FillRectangle(Brushes.Black, Stage);
    if (cur != null) foreach (var (i, r) in Layout(cur.Children, Stage)) Draw(g, i, r);
  }
  void Draw(Graphics g, Inst i, Rectangle r) {
    using var path = Shape(i, r);
    if (i.Class == "Frame") { using var b = new SolidBrush(Color.FromArgb((int)(i.Alpha * 255), C(i.Color))); g.FillPath(b, path); }
    else if (i.Class == "TextLabel") { using var f = new Font("Segoe UI", i.TextSize * 0.75f); using var b = new SolidBrush(Color.FromArgb((int)(i.Alpha * 255), C(i.TextColor))); g.DrawString(i.Text, f, b, r.X, r.Y); }
    else if (i.Class == "ImageLabel" && i.Image != "") {
      var p = Path.Combine(dir, i.Image);
      if (!imgs.ContainsKey(p) && File.Exists(p)) imgs[p] = Image.FromFile(p);
      if (imgs.TryGetValue(p, out var im)) {
        var state = g.Save(); g.SetClip(path, System.Drawing.Drawing2D.CombineMode.Intersect);
        using var at = new System.Drawing.Imaging.ImageAttributes();         at.SetColorMatrix(new System.Drawing.Imaging.ColorMatrix { Matrix33 = i.Alpha });         g.DrawImage(im, r, 0, 0, im.Width, im.Height, GraphicsUnit.Pixel, at); g.Restore(state);
      }
    }
    if (i == sel) g.DrawRectangle(Pens.Cyan, r);
    foreach (var (c, cr) in Layout(i.Children, r)) Draw(g, c, cr);
  }
  Inst Hit(List<Inst> l, Point pt, Rectangle parent) {
    var items = Layout(l, parent); items.Reverse();
    foreach (var (i, r) in items) {
      var c = Hit(i.Children, pt, r); if (c != null) return c;
      using var path = Shape(i, r); if (path.IsVisible(pt)) return i;
    }
    return null;
  }
  static bool InGrid(List<Inst> l, Inst t) => l.Contains(t) ? l.Any(k => k.Class == "UIGridLayout") : l.Any(k => InGrid(k.Children, t));
  void CanvasDown(object s, MouseEventArgs e) {
    if (cur == null) return; var h = Hit(cur.Children, e.Location, Stage); if (h == null) return;
    sel = h; grid.SelectedObject = h; dragging = !InGrid(cur.Children, h); dragOff = new Point(e.X - h.X, e.Y - h.Y); canvas.Invalidate();
  }
  void CanvasMove(object s, MouseEventArgs e) {
    if (!dragging || sel == null) return; sel.X += e.X - dragOff.X - sel.X; sel.Y += e.Y - dragOff.Y - sel.Y;
    grid.Refresh(); canvas.Invalidate();
  }

  // ---------- Playtest / Export ----------
  string RuntimeDir => Path.Combine(AppContext.BaseDirectory, "runtime");
  string RuntimeExe => Path.Combine(RuntimeDir, "runtime.exe");
    void Playtest() {
    if (!playBtn.Enabled) return;   // also blocks F5
    proj.Save(dir);
    if (!File.Exists(RuntimeExe)) { MessageBox.Show("Runtime not found."); return; }
    var game = Process.Start(RuntimeExe, $"\"{dir}\"");
    playBtn.Enabled = false;
    game.SynchronizingObject = this;
    game.Exited += (s, e) => { playBtn.Enabled = true; game.Dispose(); };
    game.EnableRaisingEvents = true;
  }
  static void Copy(string a, string b) {
    Directory.CreateDirectory(b);
    foreach (var f in Directory.GetFiles(a)) File.Copy(f, Path.Combine(b, Path.GetFileName(f)), true);
    foreach (var d in Directory.GetDirectories(a)) Copy(d, Path.Combine(b, Path.GetFileName(d)));
  }
  void ExportExe() {
    proj.Save(dir); if (!File.Exists(RuntimeExe)) { MessageBox.Show("Runtime not found."); return; }
    using var fb = new FolderBrowserDialog { Description = "Export folder" }; if (fb.ShowDialog() != DialogResult.OK) return;
    var o = Path.Combine(fb.SelectedPath, proj.Name); Copy(RuntimeDir, o); Copy(dir, Path.Combine(o, "data"));
    File.Move(Path.Combine(o, "runtime.exe"), Path.Combine(o, proj.Name + ".exe"), true);
    Process.Start("explorer.exe", o);
  }
  void ExportApk() {
    proj.Save(dir); var android = Path.Combine(AppContext.BaseDirectory, "android");
    if (!Directory.Exists(android)) { MessageBox.Show("Set up the 'android' Gradle project next to the editor first (see README)."); return; }
    var assets = Path.Combine(android, "app", "src", "main", "assets", "data");
    if (Directory.Exists(assets)) Directory.Delete(assets, true); Copy(dir, assets);
    Process.Start(new ProcessStartInfo("cmd", "/k gradlew.bat assembleDebug") { WorkingDirectory = android, UseShellExecute = true });
  }
}

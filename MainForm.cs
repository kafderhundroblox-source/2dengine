using System.Diagnostics;

public class MainForm : Form {
  Project proj; string dir; Scene cur; Inst sel;
  readonly Panel canvas = new() { Dock = DockStyle.Fill, BackColor = Color.FromArgb(60, 60, 60) };
  readonly TreeView tree = new() { LabelEdit = true, HideSelection = false };
  readonly PropertyGrid grid = new();
  readonly Dictionary<string, Image> imgs = new();
    ToolStripItem playBtn;
  Form explorer, props; string clip; bool restoring;
  readonly Button openScript = new() { Text = "Open Script", Dock = DockStyle.Bottom, Height = 34, Visible = false };
  Point dragOff; bool dragging;

  public MainForm() {
    Text = "Luau 2D Engine"; Width = 1100; Height = 720;   // native OS title bar + borders; nothing custom drawn
    using (var fb = new FolderBrowserDialog { Description = "Choose / create a project folder" }) {
      if (fb.ShowDialog() != DialogResult.OK) { Environment.Exit(0); }
      dir = fb.SelectedPath;
    }
    FilePicker.ProjectDir = dir; proj = Project.Load(dir); Project.WriteStarterScripts(dir); cur = proj.Scenes.FirstOrDefault();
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
    tree.AfterSelect += (s, e) => { if (!restoring) Select(e.Node.Tag); };
    openScript.Click += (s, e) => { if (tree.SelectedNode?.Tag is Scene sc) OpenScript(sc); };
    tree.NodeMouseClick += TreeClick;
    tree.AfterLabelEdit += (s, e) => { if (e.Label == null) return;
      if (e.Node.Tag is Inst i) i.Name = e.Label; else if (e.Node.Tag is Scene sc) sc.Name = e.Label;
      BeginInvoke(() => { RefreshTree(); grid.Refresh(); }); };
    tree.KeyDown += (s, e) => {
      if (e.Control && e.KeyCode == Keys.C) { CopySelected(); e.SuppressKeyPress = true; }
      if (e.Control && e.KeyCode == Keys.V) { Paste(false); e.SuppressKeyPress = true; }
      if (e.KeyCode == Keys.Delete) DeleteSelected(); if (e.KeyCode == Keys.F2) tree.SelectedNode?.BeginEdit(); };
    KeyPreview = true; KeyDown += (s, e) => { if (e.Control && e.KeyCode == Keys.S) proj.Save(dir); if (e.KeyCode == Keys.F5) Playtest(); };

    Shown += (s, e) => {
      // Modeless, resizable tool windows owned by the main window; Windows draws the frame per OS version.
      explorer = Tool("Explorer", tree, new Rectangle(Left + 10, Top + 90, 260, 480));
      props = Tool("Properties", grid, new Rectangle(Right - 300, Top + 90, 280, 480));
      props.Controls.Add(openScript);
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
    var keep = tree.SelectedNode?.Tag;
    tree.BeginUpdate(); tree.Nodes.Clear();
    var root = tree.Nodes.Add(proj.Name); root.Tag = proj;
    foreach (var s in proj.Scenes) { var sn = root.Nodes.Add(s.Name); sn.Tag = s; Add(sn, s.Children); }
    root.ExpandAll(); tree.EndUpdate();
    restoring = true; tree.SelectedNode = keep == null ? null : FindNode(tree.Nodes, keep); restoring = false;
  }
  static TreeNode FindNode(TreeNodeCollection l, object tag) {
    foreach (TreeNode n in l) { if (n.Tag == tag) return n; var r = FindNode(n.Nodes, tag); if (r != null) return r; }
    return null;
  }
  void Add(TreeNode p, List<Inst> l) { foreach (var i in l) { var n = p.Nodes.Add($"{i.Name}  [{i.Class}]"); n.Tag = i; Add(n, i.Children); } }
  void Select(object o) {
    grid.SelectedObject = InstView.For(o); sel = o as Inst; openScript.Visible = o is Scene;
    for (var n = tree.SelectedNode; n != null; n = n.Parent) if (n.Tag is Scene s) { cur = s; break; }
    canvas.Invalidate();
  }
  void TreeClick(object s, TreeNodeMouseClickEventArgs e) {
    if (e.Button != MouseButtons.Right) return; tree.SelectedNode = e.Node;
    var m = new ContextMenuStrip(); var t = e.Node.Tag;
    if (t is Project) m.Items.Add("New Scene", null, (a, b) => { proj.Scenes.Add(new Scene { Name = "Scene" + (proj.Scenes.Count + 1) }); RefreshTree(); });
    if (t is Scene || t is Inst) foreach (var c in new[] { "Frame", "TextLabel", "ImageLabel", "ListLayout", "Corner", "Shadow", "Audio" })
      m.Items.Add("Insert " + c, null, (a, b) => Insert(t, c));
    if (t is Scene sc) { m.Items.Add("Set as Start Scene", null, (a, b) => proj.StartScene = sc.Name);
      m.Items.Add("Open Script", null, (a, b) => OpenScript(sc)); }
    if (t is Inst) m.Items.Add("Copy", null, (a, b) => CopySelected());
    if (clip != null && (t is Scene || t is Inst)) m.Items.Add("Paste Into", null, (a, b) => Paste(true));
        if (t is Inst di) m.Items.Add("Duplicate", null, (a, b) => Duplicate(di, e.Node.Parent.Tag));
    if (t is Scene || t is Inst) m.Items.Add("Delete", null, (a, b) => DeleteSelected());
    m.Show(tree, e.Location);
  }
  void Insert(object parent, string cls) {
    var i = new Inst { Class = cls, Name = cls, Text = cls == "TextLabel" ? "Label" : "" };
    if (cls == "Shadow") { i.Color = "#000000"; i.Alpha = 0.5f; }
    if (cls == "Frame") i.Color = "#888888"; if (cls == "TextLabel") i.TextColor = "#ffffff";
    (parent is Scene s ? s.Children : ((Inst)parent).Children).Add(i); RefreshTree(); canvas.Invalidate();
  }
    void Duplicate(Inst i, object parent) {
    var copy = System.Text.Json.JsonSerializer.Deserialize<Inst>(System.Text.Json.JsonSerializer.Serialize(i));
    var list = parent is Scene s ? s.Children : ((Inst)parent).Children;
    list.Insert(list.IndexOf(i) + 1, copy); RefreshTree(); canvas.Invalidate();
  }
  void OpenScript(Scene sc) {
    proj.Save(dir); Process.Start(new ProcessStartInfo(Path.Combine(dir, $"scenes/{sc.Name}.luau")) { UseShellExecute = true });
  }
  void CopySelected() {
    if (tree.SelectedNode?.Tag is Inst i) clip = System.Text.Json.JsonSerializer.Serialize(i);
  }
  void Paste(bool into) {
    var n = tree.SelectedNode; if (clip == null || n == null) return;
    var target = !into && n.Tag is Inst ? n.Parent.Tag : n.Tag;   // Ctrl+V pastes next to the selection
    var list = target switch { Scene s => s.Children, Inst p => p.Children, _ => null }; if (list == null) return;
    list.Add(System.Text.Json.JsonSerializer.Deserialize<Inst>(clip)); RefreshTree(); canvas.Invalidate();
  }
  void DeleteSelected() {
    var n = tree.SelectedNode; if (n == null) return;
    if (n.Tag is Scene s) proj.Scenes.Remove(s);
    else if (n.Tag is Inst i) (n.Parent.Tag is Scene ps ? ps.Children : ((Inst)n.Parent.Tag).Children).Remove(i);
    grid.SelectedObject = null; sel = null; openScript.Visible = false; RefreshTree(); canvas.Invalidate();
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
    var g = kids.FirstOrDefault(k => k.Class == "ListLayout");
    var items = kids.Where(k => k.IsGui && k.Visible);
    List<(Inst i, Rectangle r)> list;
    if (g == null) list = items.Select(k => (k, Place(k, p))).ToList();
    else {
      int cw = (int)(p.Width * g.Cell[0] + g.Cell[1]), ch = (int)(p.Height * g.Cell[2] + g.Cell[3]);
      int px = (int)(p.Width * g.Pad[0] + g.Pad[1]), py = (int)(p.Height * g.Pad[2] + g.Pad[3]);
      int cols = cw + px > 0 ? Math.Max(1, (p.Width + px) / (cw + px)) : 1;
      if (g.FillDirectionMaxCells > 0) cols = Math.Min(cols, g.FillDirectionMaxCells);
      var sorted = items.OrderBy(k => k.LayoutOrder).ToList();
      int rows = (sorted.Count + cols - 1) / cols, height = rows * (ch + py) - py;
      int top = p.Y + (p.Height - height) * (int)g.VAlign / 2;
      list = sorted.Select((k, n) => {
        int inRow = Math.Min(cols, sorted.Count - n / cols * cols), width = inRow * (cw + px) - px;
        int left = p.X + (p.Width - width) * (int)g.HAlign / 2;
        return (k, new Rectangle(left + n % cols * (cw + px), top + n / cols * (ch + py), cw, ch));
      }).ToList();
    }
    return list.OrderBy(t => t.i.Layer).ToList();
  }
  static System.Drawing.Drawing2D.GraphicsPath Shape(Inst i, RectangleF r, float grow = 0) {
    var u = i.Children.FirstOrDefault(k => k.Class == "Corner");
    float m = Math.Max(0, Math.Min(r.Width - 2 * grow, r.Height - 2 * grow));
    var p = new System.Drawing.Drawing2D.GraphicsPath();
    void Add(int n, float ax, float ay, float px, float py, float start) {
      float rad = u == null ? 0 : Math.Clamp(m * u.Radii[n * 2] + u.Radii[n * 2 + 1], 0, m / 2);
      if (rad > 0) rad = Math.Clamp(rad + grow, 0, Math.Max(0, Math.Min(r.Width, r.Height) / 2));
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
  Color Fade(string hex, float alpha) => Color.FromArgb((int)(Math.Clamp(alpha, 0, 1) * 255), C(hex));
  void DrawText(Graphics g, Inst i, RectangleF r, Color color) {
    using var f = new Font("Segoe UI", i.TextSize * 0.75f); using var b = new SolidBrush(color);
    using var fmt = new StringFormat { Alignment = (StringAlignment)(int)i.TextX, LineAlignment = (StringAlignment)(int)i.TextY,
      FormatFlags = StringFormatFlags.NoWrap | StringFormatFlags.NoClip };
    g.DrawString(i.Text, f, b, r, fmt);
  }
  void DrawShadow(Graphics g, Inst i, Inst s, Rectangle r) {
    if (s.ShadowMode == ShadowMode.Text) {
      if (i.Class != "TextLabel") return;
      float rad = Math.Max(0, s.Spread + s.Blur / 2);
      int n = rad > 0 ? 8 : 0;
      var col = Fade(s.Color, n == 0 ? s.Alpha : 1 - MathF.Pow(1 - Math.Min(s.Alpha, 0.99f), 1f / 4));
      for (int k = 0; k <= n; k++) {
        float dx = k < n ? MathF.Cos(k * MathF.Tau / n) * rad : 0, dy = k < n ? MathF.Sin(k * MathF.Tau / n) * rad : 0;
        DrawText(g, i, new RectangleF(r.X + s.ShadowX + dx, r.Y + s.ShadowY + dy, r.Width, r.Height), col);
      }
      return;
    }
    int layers = s.Blur > 0 ? 8 : 1;
    using var b = new SolidBrush(Fade(s.Color, layers == 1 ? s.Alpha : 1 - MathF.Pow(1 - Math.Min(s.Alpha, 0.99f), 1f / layers)));
    for (int k = 0; k < layers; k++) {
      float grow = s.Spread + (layers == 1 ? 0 : s.Blur * (k / (layers - 1f) - 0.5f));
      var box = new RectangleF(r.X + s.ShadowX - grow, r.Y + s.ShadowY - grow, r.Width + grow * 2, r.Height + grow * 2);
      if (box.Width <= 0 || box.Height <= 0) continue;
      using var path = Shape(i, box, grow); g.FillPath(b, path);
    }
  }
  void Draw(Graphics g, Inst i, Rectangle r) {
    foreach (var s in i.Children.Where(k => k.Class == "Shadow" && k.Visible)) DrawShadow(g, i, s, r);
    using var path = Shape(i, r);
    if (i.Class == "Frame") { using var b = new SolidBrush(Fade(i.Color, i.Alpha)); g.FillPath(b, path); }
    else if (i.Class == "TextLabel") DrawText(g, i, r, Fade(i.TextColor, i.Alpha));
    else if (i.Class == "ImageLabel" && i.Image != "") {
      var p = Path.Combine(dir, i.Image);
      if (!imgs.ContainsKey(p) && File.Exists(p)) imgs[p] = Image.FromFile(p);
      if (imgs.TryGetValue(p, out var im)) {
        using var at = new System.Drawing.Imaging.ImageAttributes();
        at.SetColorMatrix(new System.Drawing.Imaging.ColorMatrix { Matrix33 = i.Alpha });
        if (i.ScaleType == ScaleType.Repeat) {
          using var tile = new TextureBrush(im, new Rectangle(0, 0, im.Width, im.Height), at);
          tile.WrapMode = System.Drawing.Drawing2D.WrapMode.Tile; tile.TranslateTransform(r.X, r.Y);
          g.FillPath(tile, path);
        } else {
          var state = g.Save(); g.SetClip(path, System.Drawing.Drawing2D.CombineMode.Intersect);
          g.DrawImage(im, r, 0, 0, im.Width, im.Height, GraphicsUnit.Pixel, at); g.Restore(state);
        }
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
  static bool InGrid(List<Inst> l, Inst t) => l.Contains(t) ? l.Any(k => k.Class == "ListLayout") : l.Any(k => InGrid(k.Children, t));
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

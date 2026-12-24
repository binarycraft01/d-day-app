using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

// exe 파일 속성과 작업 관리자에 표시되는 정보
[assembly: AssemblyTitle(AppInfo.NAME)]
[assembly: AssemblyProduct(AppInfo.NAME)]
[assembly: AssemblyDescription(AppInfo.TAGLINE)]
[assembly: AssemblyCopyright(AppInfo.COPYRIGHT)]
[assembly: AssemblyVersion("9.2.0.0")]

// ── 테마 정의 ────────────────────────────────────────────────
struct ColorTheme {
    public string Key, Label;
    public Color  Raw;         // 원래 색. 밝음과 어두움에 맞춘 색은 Look이 만든다
}

static class Themes {
    public const string BASIC = "basic";      // 색을 고르지 않은 상태: 밝으면 흰 바탕, 어두우면 검정 바탕

    static ColorTheme Mk(string key, string label, int r, int g, int b) {
        return new ColorTheme { Key=key, Label=label, Raw=Color.FromArgb(r, g, b) };
    }
    static readonly ColorTheme Basic = Mk(BASIC, "기본", 49, 130, 246);

    // 창 테마와 일정마다 고르는 색이 같이 쓴다
    public static readonly ColorTheme[] All = new ColorTheme[] {
        Mk("red",    "빨강", 244,  78,  92),
        Mk("orange", "주황", 240, 115,   0),
        Mk("yellow", "노랑", 255, 190,  40),
        Mk("green",  "초록",   0, 170, 100),
        Mk("blue",   "파랑",  49, 130, 246),
        Mk("indigo", "남색",  97,  94, 240),
        Mk("violet", "보라", 164,  92, 246),
    };

    public static bool IsValidKey(string key) {
        if (string.IsNullOrEmpty(key)) return false;
        foreach (var c in All) if (c.Key == key) return true;
        return false;
    }

    // 없는 이름이면 기본
    public static ColorTheme Get(string key) {
        foreach (var c in All) if (c.Key == key) return c;
        return Basic;
    }
}

// ── 색 묶음 (Design token) ───────────────────────────────────
// 기본 테마는 흰색과 검정 바탕에 강조색 하나만 쓴다. 색 테마는 창 전체를 그 색으로 물들이되
// 밝을 때는 연하게, 어두울 때는 채도(Saturation)와 명도(Lightness)를 낮춰 눈이 편하게 한다
class Look {
    public readonly bool   Light;
    public readonly string ThemeKey;
    public readonly Color  Bg, Surface, Card, Popup;   // 창 바탕, 하위 창, 카드, 맨 위에 뜨는 면(메뉴, 달력)
    public readonly Color  Tx, Sub, Faint, Ac;         // 글자 세 단계와 강조색
    public readonly Color  Fill, FillHover;            // 버튼과 입력 칸 (반투명이라 어느 면 위에서든 어울린다)
    public readonly Color  Line, Red;

    public Look(string key, bool light) {
        ColorTheme t = Themes.Get(key);
        Light = light; ThemeKey = t.Key;
        bool  plain = t.Key == Themes.BASIC;
        Color c = t.Raw, white = Color.White;
        float h = c.GetHue();
        if (light) {
            Bg      = plain ? white : Ui.Blend(white, c, 0.17f);
            Surface = plain ? white : Ui.Blend(white, c, 0.05f);
            Card    = plain ? Color.FromArgb(243, 244, 246) : white;
            Popup   = white;
            Tx      = Color.FromArgb(25, 31, 40);
            Sub     = Ui.EnsureContrast(Color.FromArgb(107, 118, 132), plain ? Card : Bg, 4.2f);
            Faint   = Ui.EnsureContrast(Color.FromArgb(176, 184, 193), plain ? Card : Bg, 2.0f);
        } else {
            Bg      = plain ? Color.Black                : Ui.Hsl(h, 0.44f, 0.125f);
            Surface = plain ? Color.FromArgb(24, 24, 27) : Ui.Hsl(h, 0.34f, 0.145f);
            Card    = plain ? Color.FromArgb(28, 28, 32) : Ui.Hsl(h, 0.34f, 0.19f);
            Popup   = plain ? Color.FromArgb(40, 40, 45) : Ui.Hsl(h, 0.28f, 0.215f);
            Tx      = plain ? Color.FromArgb(232, 233, 237) : Ui.Hsl(h, 0.16f, 0.88f);
            Sub     = Ui.EnsureContrast(plain ? Color.FromArgb(158, 160, 170) : Ui.Hsl(h, 0.10f, 0.66f), Card, 4.5f);
            Faint   = Ui.EnsureContrast(plain ? Color.FromArgb(98, 100, 110)  : Ui.Hsl(h, 0.10f, 0.42f), Card, 2.2f);
        }
        Color ink = light ? Color.FromArgb(2, 32, 71) : Color.FromArgb(225, 225, 245);
        Fill      = Color.FromArgb(light ? 15 : 24, ink);
        FillHover = Color.FromArgb(light ? 28 : 44, ink);
        Line      = Color.FromArgb(light ? 22 : 26, ink);
        Red       = light ? Color.FromArgb(240, 68, 82) : Color.FromArgb(235, 108, 114);
        Ac        = Ui.EnsureContrast(Paint(""), light ? Bg : Popup, light ? 3.1f : 4f);
    }

    // 일정에 지정한 색. 지정하지 않았으면 테마 색
    // Paint = 면을 채우는 색, Tint = 카드 위의 글자용 (읽히게 조정한 색)
    public Color Paint(string key) {
        Color c = Themes.Get(key.Length == 0 ? ThemeKey : key).Raw;
        return Light ? c : Ui.Hsl(c.GetHue(), c.GetSaturation() * 0.55f, Math.Min(0.47f, c.GetBrightness() * 1.08f));
    }
    public Color Tint(string key) { return key.Length == 0 ? Ac : TintOn(key, Card); }
    public Color PillOn(string key) { return Ui.Over(Color.FromArgb(Light ? 28 : 52, Paint(key)), Bg); }      // 목록에서 7일 안쪽 일정의 옅은 알약
    public Color TintOn(string key, Color back) { return Ui.EnsureContrast(Paint(key), back, Light ? 3.1f : 4f); }
}

// ── 공용 그리기 유틸 ─────────────────────────────────────────
static class Ui {
    // 화면 배율 (DPI scale). 125%로 쓰는 PC에서도 흐려지지 않게 직접 키워 그린다
    public static readonly float Dpi = ReadDpi();
    static Ui() {}      // 처음 쓰는 순간에 배율을 읽게 한다 (SetDpiAware보다 먼저 읽으면 항상 100%로 나온다)
    static float ReadDpi() {
        // 가장 긴 설정 창(780)이 화면에 다 들어오게 맞춘다. 1080p의 150%는 덜 키우고, 1366x768은 조금 줄인다
        float fit = Screen.PrimaryScreen.WorkingArea.Height / 796f;
        using (var g = Graphics.FromHwnd(IntPtr.Zero)) return Math.Max(0.7f, Math.Min(fit, g.DpiX / 96f));
    }
    public static int Px(float v) { return (int)Math.Round(v * Dpi); }

    public static GraphicsPath Rounded(RectangleF r, float rad) {
        float d = Math.Max(0.5f, Math.Min(rad * 2, Math.Min(r.Width, r.Height)));
        var gp = new GraphicsPath();
        gp.AddArc(r.X, r.Y, d, d, 180, 90);
        gp.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        gp.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        gp.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        gp.CloseFigure();
        return gp;
    }

    public static void Plate(Graphics g, RectangleF r, float rad, Color fill) {
        if (r.Width < 1 || r.Height < 1 || fill.A == 0) return;
        using (var gp = Rounded(r, rad))
        using (var br = new SolidBrush(fill)) g.FillPath(br, gp);
    }

    public static void Outline(Graphics g, RectangleF r, float rad, Color c, float width) {
        using (var gp = Rounded(r, rad))
        using (var pen = new Pen(c, width)) g.DrawPath(pen, gp);
    }

    // ── 글자 ──────────────────────────────────────────────
    static readonly Dictionary<string, Font> fonts = new Dictionary<string, Font>();
    static readonly Graphics ruler = Graphics.FromImage(new Bitmap(1, 1));
    static readonly StringFormat measureFormat = MakeFormat(StringAlignment.Near, StringTrimming.None);

    static StringFormat MakeFormat(StringAlignment a, StringTrimming trim) {
        return new StringFormat(StringFormat.GenericTypographic) {
            Alignment=a, LineAlignment=StringAlignment.Center, Trimming=trim,
            FormatFlags=StringFormatFlags.NoWrap
        };
    }

    // px는 화면 배율을 적용하기 전 크기. 만든 글꼴은 앱이 끝날 때까지 돌려쓴다 (Cache)
    static Font Get(string family, float px, FontStyle st) {
        float size = Math.Max(1f, (float)Math.Round(px * Dpi * 2) / 2f);
        string key = family + size + st;
        Font f;
        if (!fonts.TryGetValue(key, out f)) fonts[key] = f = new Font(family, size, st, GraphicsUnit.Pixel);
        return f;
    }
    public static Font Font(float px, FontStyle st) { return Get("Malgun Gothic", px, st); }

    static float Width(string s, Font f) { return ruler.MeasureString(s, f, PointF.Empty, measureFormat).Width; }
    public static float Measure(string s, float px, FontStyle st) { return Width(s, Font(px, st)); }

    // fit = 넘치면 글자를 줄여서 맞춘다 (아니면 말줄임표)
    public static void Text(Graphics g, string s, float px, FontStyle st, Color c, RectangleF r, StringAlignment a, bool fit) {
        Draw(g, s, "Malgun Gothic", px, st, c, r, a, fit);
    }

    // 큰 숫자. 한글이 섞이면(24일째) 한글 글꼴로 그린다
    public static void Number(Graphics g, string s, float px, Color c, RectangleF r, StringAlignment a) {
        bool ascii = true;
        foreach (char ch in s) if (ch > 127) ascii = false;
        Draw(g, s, ascii ? "Segoe UI" : "Malgun Gothic", ascii ? px : px * 0.86f, FontStyle.Bold, c, r, a, true);
    }

    static void Draw(Graphics g, string s, string family, float px, FontStyle st, Color c, RectangleF r, StringAlignment a, bool fit) {
        if (s.Length == 0 || r.Width < 2 || r.Height < 2) return;
        Font f = Get(family, px, st);
        if (fit) {
            float w = Width(s, f);
            // 글꼴 크기는 0.5px 단위로 반올림되므로, 실제로 들어갈 때까지 줄인다
            for (float q = Math.Min(1, r.Width / w * 0.98f); w > r.Width && q >= 0.55f; q -= 0.04f) { f = Get(family, px * q, st); w = Width(s, f); }
        }
        g.TextRenderingHint = f.Size < 17 ? System.Drawing.Text.TextRenderingHint.AntiAliasGridFit
                                          : System.Drawing.Text.TextRenderingHint.AntiAlias;
        using (var br = new SolidBrush(c))
        using (var sf = MakeFormat(a, StringTrimming.EllipsisCharacter)) g.DrawString(s, f, br, r, sf);
    }

    // 창 오른쪽 아래의 크기 조절 표시 (Resize grip)
    public static void Grip(Graphics g, Size size, float k, Color c) {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        int d = Math.Max(2, (int)Math.Round(2 * k));
        int[] ox = { 7, 12, 7, 17, 12, 7 };
        int[] oy = { 7, 7, 12, 7, 12, 17 };
        using (var br = new SolidBrush(c))
            for (int i = 0; i < ox.Length; i++)
                g.FillEllipse(br, size.Width - ox[i] * k - d / 2f, size.Height - oy[i] * k - d / 2f, d, d);
    }

    // ── 색 ────────────────────────────────────────────────
    // 색상(0~360), 채도, 명도로 색을 만든다 (HSL)
    public static Color Hsl(float h, float s, float l) {
        float c = (1 - Math.Abs(2 * l - 1)) * s, m = l - c / 2, x = c * (1 - Math.Abs(h / 60 % 2 - 1));
        float r = 0, g = 0, b = 0;
        switch ((int)(h / 60) % 6) {
            case 0: r = c; g = x; break;
            case 1: r = x; g = c; break;
            case 2: g = c; b = x; break;
            case 3: g = x; b = c; break;
            case 4: r = x; b = c; break;
            default: r = c; b = x; break;
        }
        return Color.FromArgb((int)Math.Round((r + m) * 255), (int)Math.Round((g + m) * 255), (int)Math.Round((b + m) * 255));
    }
    public static Color Blend(Color a, Color b, float t) {
        return Color.FromArgb(
            (int)(a.R + (b.R - a.R) * t),
            (int)(a.G + (b.G - a.G) * t),
            (int)(a.B + (b.B - a.B) * t));
    }
    public static Color Fade(Color c, float t) {
        return Color.FromArgb((int)(c.A * Math.Max(0, Math.Min(1, t))), c);
    }
    // 반투명까지 섞는다 (hover 전환용)
    public static Color Mix(Color a, Color b, float t) {
        t = Math.Max(0, Math.Min(1, t));
        return Color.FromArgb((int)(a.A + (b.A - a.A) * t), Blend(a, b, t));
    }
    // 반투명 색을 불투명한 면에 올렸을 때 보이는 색
    public static Color Over(Color c, Color back) { return Blend(back, Color.FromArgb(c.R, c.G, c.B), c.A / 255f); }

    static double Lin(int c) {
        double v = c / 255.0;
        return v <= 0.03928 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
    }

    // WCAG 상대 휘도
    public static double Luminance(Color c) {
        return 0.2126 * Lin(c.R) + 0.7152 * Lin(c.G) + 0.0722 * Lin(c.B);
    }

    public static double Contrast(Color a, Color b) {
        double la = Luminance(a), lb = Luminance(b);
        if (la < lb) { double t = la; la = lb; lb = t; }
        return (la + 0.05) / (lb + 0.05);
    }

    // 배경 대비가 target 이상이 될 때까지 배경 반대쪽(검정/흰색)으로 조금씩 섞는다
    public static Color EnsureContrast(Color c, Color bg, float target) {
        Color toward = Luminance(bg) > 0.5 ? Color.Black : Color.White;
        Color r = c;
        for (float t = 0.02f; t <= 1.0f && Contrast(r, bg) < target; t += 0.02f)
            r = Blend(c, toward, t);
        return r;
    }

    // 강조색 위에 올릴 글자색. 굵은 글자 기준에 가까우면 흰색을 쓴다
    public static Color ReadableOn(Color bg) {
        return Contrast(Color.White, bg) >= 2.8 ? Color.White : Color.FromArgb(25, 31, 40);
    }
}

// ── 애니메이션 (Spring animation) ────────────────────────────
// 용수철처럼 목표값을 따라간다. 도중에 목표가 바뀌어도 끊기지 않고 이어진다
class Spring {
    public float X, V, Target;
    readonly float stiffness, damping;

    public Spring(float x) : this(x, 300f, 30f) {}
    public Spring(float x, float stiffness, float damping) {
        X = Target = x; this.stiffness = stiffness; this.damping = damping;
    }
    public void Jump(float x) { X = Target = x; V = 0; }

    // 아직 움직이는 중이면 true
    public bool Step(float dt) {
        if (!Animator.Enabled) { X = Target; V = 0; return false; }
        // 느린 PC에서 프레임이 비어도 발산하지 않게 잘게 나눈다
        for (float left = dt; left > 0; left -= 0.008f) {
            float h = Math.Min(left, 0.008f);
            V += ((Target - X) * stiffness - V * damping) * h;
            X += V * h;
        }
        if (Math.Abs(Target - X) < 0.002f * Math.Max(1f, Math.Abs(Target)) && Math.Abs(V) < 0.05f) { X = Target; V = 0; return false; }
        return true;
    }
}

static class Animator {
    class Job { public Control Owner; public string Name; public Func<float, bool> Step; }
    static readonly List<Job> jobs = new List<Job>();
    static readonly System.Diagnostics.Stopwatch clock = new System.Diagnostics.Stopwatch();
    static Timer timer;

    // Windows 접근성 설정에서 애니메이션을 껐으면 따른다 (Reduce motion)
    public static bool Enabled = Native.AnimationsAllowed();

    // step(dt)이 false를 돌려줄 때까지 매 프레임 부른다. 같은 이름이면 겹쳐 돌리지 않는다
    public static void Run(Control owner, string name, Func<float, bool> step) {
        if (!Enabled) { step(0); return; }
        foreach (Job j in jobs) if (j.Owner == owner && j.Name == name) { j.Step = step; return; }
        jobs.Add(new Job { Owner=owner, Name=name, Step=step });
        if (timer == null) {
            timer = new Timer { Interval = 15 };
            timer.Tick += Tick;
        }
        if (!timer.Enabled) { clock.Reset(); clock.Start(); timer.Start(); }
    }

    // 마우스를 계속 움직이면 WM_TIMER가 뒤로 밀린다. 창 크기를 끄는 동안에는 직접 불러 움직임이 멈추지 않게 한다
    public static void CatchUp() {
        if (timer != null && timer.Enabled && clock.ElapsedMilliseconds >= 15) Tick(null, EventArgs.Empty);
    }

    static void Tick(object s, EventArgs e) {
        float dt = Math.Min(0.05f, (float)clock.Elapsed.TotalSeconds);
        clock.Reset(); clock.Start();
        foreach (Job j in jobs.ToArray())
            if (j.Owner.IsDisposed || !j.Step(dt)) jobs.Remove(j);
        if (jobs.Count == 0) timer.Stop();   // 움직일 것이 없으면 CPU를 쓰지 않는다
    }
}

// ── 컨트롤 바탕 (Base control) ───────────────────────────────
// 마우스를 올리거나 누를 때의 움직임을 모든 컨트롤이 똑같이 갖는다
class UiControl : Control {
    Look look;
    protected bool Hovering, Pressing;
    protected readonly Spring HoverAnim = new Spring(0, 340, 34);
    protected readonly Spring PressAnim = new Spring(0, 520, 30);

    public Look Look { get { return look; } set { look = value; OnLook(); Invalidate(); } }
    protected virtual void OnLook() {}

    public UiControl() {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        SetStyle(ControlStyles.Selectable, false);
        TabStop = false;
    }

    // 하위 클래스가 자기 Spring을 더한다. 아직 움직이는 중이면 true
    protected virtual bool StepAnim(float dt) {
        bool a = HoverAnim.Step(dt), b = PressAnim.Step(dt);
        return a || b;
    }
    protected void Animate() {
        Animator.Run(this, "ui", delegate(float dt) { bool go = StepAnim(dt); Invalidate(); return go; });
    }

    protected override void OnMouseEnter(EventArgs e) { Hovering = true;  HoverAnim.Target = 1; Animate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { Hovering = false; HoverAnim.Target = 0; Animate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) {
        if (e.Button == MouseButtons.Left) { Pressing = true; PressAnim.Target = 1; Animate(); }
        base.OnMouseDown(e);
    }
    protected override void OnMouseUp(MouseEventArgs e) { Pressing = false; PressAnim.Target = 0; Animate(); base.OnMouseUp(e); }
    protected override void OnTextChanged(EventArgs e)    { Invalidate(); base.OnTextChanged(e); }
    protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

    // BackColor는 정하지 않으면 부모의 색을 따라간다 (Ambient property)
    protected override void OnPaint(PaintEventArgs e) {
        e.Graphics.Clear(BackColor);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        Draw(e.Graphics);
    }
    protected virtual void Draw(Graphics g) {}

    // 부모의 그림판에 안쪽 컨트롤까지 함께 그린다
    public void Compose(Graphics g, Size parent) {
        if (!Visible || Width <= 0 || Height <= 0 || !Bounds.IntersectsWith(new Rectangle(Point.Empty, parent))) return;
        GraphicsState st = g.Save();
        g.TranslateTransform(Left, Top);
        g.IntersectClip(new Rectangle(0, 0, Width, Height));
        g.SmoothingMode = SmoothingMode.AntiAlias;
        Draw(g);
        for (int i = Controls.Count - 1; i >= 0; i--) {
            var u = Controls[i] as UiControl;
            if (u == null) continue;
            var seen = new Rectangle(Left + u.Left, Top + u.Top, u.Width, u.Height);
            if (seen.IntersectsWith(new Rectangle(Point.Empty, parent))) u.Compose(g, Size);
        }
        g.Restore(st);
    }

    // Windows는 컨트롤을 옮길 때 예전 화면 조각을 복사해 쓴다. 창 크기를 끄는 중에는 어긋난 조각이 남아
    // 글자가 깨져 보이므로 복사하지 않고 새로 그리게 한다. 스크롤되는 목록은 복사가 더 매끄러워 그대로 둔다
    protected override void WndProc(ref Message m) {
        const int WM_WINDOWPOSCHANGING = 0x46, SWP_NOREDRAW = 8, SWP_NOCOPYBITS = 0x100;
        if (m.Msg == WM_WINDOWPOSCHANGING && Native.IsWindows && !(Parent is ScrollPane)) {
            int at = IntPtr.Size * 2 + 16;      // WINDOWPOS.flags
            Marshal.WriteInt32(m.LParam, at, Marshal.ReadInt32(m.LParam, at) | SWP_NOCOPYBITS | (WindowFrame.Moving ? SWP_NOREDRAW : 0));
        }
        base.WndProc(ref m);
    }

    // 눌렀을 때 살짝 줄어드는 네모
    protected RectangleF Squeezed(float amount) {
        float d = Ui.Px(amount) * PressAnim.X;
        return new RectangleF(d, d, Width - 1 - d * 2, Height - 1 - d * 2);
    }
}

// ── 이벤트 데이터 (Data model) ───────────────────────────────
enum CountMode  { DDay, Days, Months, Age, Birthday }   // 세는 방법
enum RepeatRule { None, Weekly, Monthly, Yearly }       // 반복

class DEvent {
    public string     Name = "";
    public int        Y, M, D;               // 입력한 날짜 그대로 (Lunar면 음력 날짜)
    public bool       Lunar;
    public CountMode  Mode   = CountMode.DDay;
    public RepeatRule Repeat = RepeatRule.None;
    public string     Group    = "";         // "" = 그룹 없음
    public string     Icon     = "calendar";
    public string     ColorKey = "";         // "" = 테마 기본색
    public string     Image    = "";         // images 폴더 안 파일 이름, "" = 사진 없음
    public List<int>  Alarms   = new List<int>();   // 며칠 전에 알릴지 (0 = 당일)

    public void SetDate(DateTime t) { Y = t.Year; M = t.Month; D = t.Day; }

    // 입력한 날짜를 양력으로 바꾼 값
    public DateTime BaseDate {
        get {
            DateTime r;
            if (Lunar) { if (LunarDate.TryToSolar(Y, M, D, out r)) return r; }
            else if (IsValidDate(false, Y, M, D)) return new DateTime(Y, M, D);
            return DateTime.Today;
        }
    }

    public static bool IsValidDate(bool lunar, int y, int m, int d) {
        if (y < 1900 || y > 2100 || m < 1 || m > 12 || d < 1) return false;
        if (!lunar) return d <= DateTime.DaysInMonth(y, m);
        DateTime tmp;
        return d <= 30 && LunarDate.TryToSolar(y, m, d, out tmp);
    }

    public DEvent Clone() {
        var c = (DEvent)MemberwiseClone();
        c.Alarms = new List<int>(Alarms);
        return c;
    }
}

// ── 음력 → 양력 변환 (.NET 내장 한국 음력 달력) ──────────────
static class LunarDate {
    static readonly KoreanLunisolarCalendar Cal = new KoreanLunisolarCalendar();

    // 평달이 그 해의 몇 번째 달인지
    static int Index(int y, int m) {
        int leap = Cal.GetLeapMonth(y);                  // 윤달의 순번 (없으면 0)
        return leap > 0 && m >= leap ? m + 1 : m;
    }

    // 음력 평달의 날 수 (29 또는 30)
    public static int DaysInMonth(int y, int m) {
        try { return Cal.GetDaysInMonth(y, Index(y, m)); }
        catch (ArgumentException) { return 30; }
    }

    // 윤달이 아닌 평달 기준. 그 해에 30일이 없으면 그 달의 마지막 날로 맞춘다
    public static bool TryToSolar(int y, int m, int d, out DateTime solar) {
        solar = DateTime.MinValue;
        try {
            int idx  = Index(y, m);
            int last = Cal.GetDaysInMonth(y, idx);
            solar = Cal.ToDateTime(y, idx, Math.Min(d, last), 0, 0, 0, 0);
            return true;
        } catch (ArgumentException) { return false; }    // 지원 범위(약 2050년까지) 밖
    }
}

// ── D-Day 계산 (화면과 분리된 순수 로직) ─────────────────────
class DDayInfo {
    public DateTime Target;      // 세는 기준이 되는 양력 날짜
    public int      Diff;        // 오늘부터 Target까지 남은 일수 (음수 = 지남)
    public string   Main;        // 큰 글씨: D-36, 24일째, 32세 …
    public string   Sub = "";    // 작은 글씨
    public bool     LiveSub;     // Sub가 1초마다 바뀌는지 (남은 시간)
    public bool     CountingUp;  // 지난 날부터 세어 올라가는 방식인지
    public bool     Past { get { return Diff < 0 && !CountingUp; } }
    public bool     Near { get { return Diff >= 0 && Diff <= 7 && !CountingUp; } }   // 당일 ~ D-7
}

static class DDayCalc {
    public static string DayKr(DayOfWeek d) { return "일월화수목금토".Substring((int)d, 1); }

    public static string DateStr(DateTime t) {
        return t.ToString("yyyy.MM.dd", CultureInfo.InvariantCulture) + "(" + DayKr(t.DayOfWeek) + ")";
    }

    // 카드에 보여줄 입력 날짜
    public static string InputDateStr(DEvent ev) {
        if (!ev.Lunar) return DateStr(ev.BaseDate);
        return string.Format(CultureInfo.InvariantCulture, "음력 {0:0000}.{1:00}.{2:00}", ev.Y, ev.M, ev.D);
    }

    static DateTime Clamped(int y, int m, int d) {
        return new DateTime(y, m, Math.Min(d, DateTime.DaysInMonth(y, m)));
    }

    // from 이후(당일 포함) 가장 가까운 매년 돌아오는 날. year = 그때의 연도(음력이면 음력 연도)
    static DateTime NextYearly(DEvent ev, DateTime from, out int year) {
        for (int y = Math.Max(ev.Y, from.Year - 1); y <= Math.Max(ev.Y, from.Year + 1); y++) {
            DateTime t;
            if (ev.Lunar) { if (!LunarDate.TryToSolar(y, ev.M, ev.D, out t)) continue; }
            else t = Clamped(y, ev.M, ev.D);
            if (t >= from) { year = y; return t; }
        }
        year = ev.Y;
        return ev.BaseDate;
    }

    public static DateTime NextTarget(DEvent ev, DateTime today) {
        DateTime b = ev.BaseDate;
        if (b >= today) return b;
        int year;
        RepeatRule rule = ev.Mode == CountMode.Birthday ? RepeatRule.Yearly
                        : ev.Mode == CountMode.DDay     ? ev.Repeat : RepeatRule.None;
        switch (rule) {
            case RepeatRule.Yearly:
                return NextYearly(ev, today, out year);
            case RepeatRule.Monthly: {
                DateTime t = Clamped(today.Year, today.Month, b.Day);
                if (t >= today) return t;
                DateTime n = new DateTime(today.Year, today.Month, 1).AddMonths(1);
                return Clamped(n.Year, n.Month, b.Day);
            }
            case RepeatRule.Weekly:
                return today.AddDays((7 - (today - b).Days % 7) % 7);
            default:
                return b;
        }
    }

    // from → to 사이에 꽉 채운 개월 수
    static int FullMonths(DateTime from, DateTime to) {
        int m = (to.Year - from.Year) * 12 + to.Month - from.Month;
        // 31일에 시작했는데 이번 달이 30일까지면 말일을 채운 것으로 본다
        if (to.Day < Math.Min(from.Day, DateTime.DaysInMonth(to.Year, to.Month))) m--;
        return m;
    }

    static string DText(int d) { return d > 0 ? "D-" + d : d == 0 ? "D-DAY" : "D+" + (-d); }

    static string RemainText(DateTime target, DateTime now) {
        TimeSpan r = target - now;
        if (r < TimeSpan.Zero) r = TimeSpan.Zero;
        return string.Format(CultureInfo.InvariantCulture, "{0:#,0}시간 {1}분 {2}초 남음",
                             (int)Math.Floor(r.TotalHours), r.Minutes, r.Seconds);
    }

    public static DDayInfo Compute(DEvent ev, DateTime now) {
        DateTime today = now.Date, b = ev.BaseDate;
        var r = new DDayInfo();
        r.Target = NextTarget(ev, today);
        r.Diff   = (r.Target - today).Days;

        if (b <= today && ev.Mode == CountMode.Days) {
            r.CountingUp = true;
            r.Main = ((today - b).Days + 1).ToString("#,0", CultureInfo.InvariantCulture) + "일째";
        } else if (b <= today && ev.Mode == CountMode.Months) {
            r.CountingUp = true;
            r.Main = FullMonths(b, today) + "개월";
            r.Sub  = ((today - b).Days + 1).ToString("#,0", CultureInfo.InvariantCulture) + "일째";
        } else if (b <= today && ev.Mode == CountMode.Age) {
            r.CountingUp = true;
            int yearAge = today.Year - b.Year;
            r.Main = FullMonths(b, today) / 12 + "세";
            r.Sub  = "연 나이 " + yearAge + "세, 세는 나이 " + (yearAge + 1) + "세";
        } else {
            r.Main = DText(r.Diff);
            if (ev.Mode == CountMode.Birthday) {
                int year;
                NextYearly(ev, r.Target, out year);
                r.Sub = (ev.Lunar ? "양력 " : "") + DateStr(r.Target);
                if (year > ev.Y) r.Sub += ", 만 " + (year - ev.Y) + "세";
            } else if (ev.Lunar) {
                r.Sub = "양력 " + DateStr(r.Target);
            } else if (r.Target != b) {
                r.Sub = "다음 " + DateStr(r.Target);
            } else if (r.Diff > 0) {
                r.Sub = RemainText(r.Target, now);
                r.LiveSub = true;
            }
        }
        return r;
    }

    // 알림 기준일까지 남은 일수. what = 알림에 쓸 이름 (100일 단위, 매년 돌아오는 날)
    public static int DaysToMilestone(DEvent ev, DateTime today, out string what) {
        what = "";
        DDayInfo i = Compute(ev, today);
        if (!i.CountingUp) return i.Diff;
        if (ev.Mode == CountMode.Days) {
            int n = (today - ev.BaseDate).Days + 1;
            int next = (n + 99) / 100 * 100;
            what = " " + next.ToString("#,0", CultureInfo.InvariantCulture) + "일";
            return next - n;
        }
        int year;
        DateTime t = NextYearly(ev, today, out year);
        what = " " + (year - ev.Y) + "주년";
        return (t - today).Days;
    }

    // 가까운 미래 → 세어 올라가는 날 → 지난 날 순
    public static int Compare(DDayInfo a, DDayInfo b) {
        int ra = Rank(a), rb = Rank(b);
        if (ra != rb) return ra.CompareTo(rb);
        return ra == 0 ? a.Diff.CompareTo(b.Diff) : b.Diff.CompareTo(a.Diff);
    }
    static int Rank(DDayInfo i) { return i.CountingUp ? 1 : i.Diff >= 0 ? 0 : 2; }
}

// ── events.txt 읽기/쓰기 (Persistence) ───────────────────────
static class EventStore {
    const string Header =
        "# D-Day 이벤트 설정\r\n" +
        "# 형식: 이름=YYYY-MM-DD  뒤에 |로 구분해 옵션을 붙일 수 있습니다 (모두 생략 가능)\r\n" +
        "#   색상  red, orange, yellow, green, blue, indigo, violet\r\n" +
        "#   세는 방법  mode:days(날짜수) mode:months(개월수) mode:age(만 나이) mode:birthday(생일)\r\n" +
        "#   반복  repeat:weekly  repeat:monthly  repeat:yearly      음력  lunar\r\n" +
        "#   group:그룹이름   icon:아이콘   img:사진파일   alarm:0,1,7 (며칠 전 알림, 0=당일)\r\n" +
        "# 앱의 + 버튼과 카드 클릭으로도 편집할 수 있습니다\r\n\r\n";

    static bool TryEnum<T>(string s, out T v) where T : struct {
        return Enum.TryParse<T>(s, true, out v) && Enum.IsDefined(typeof(T), v);
    }

    public static DEvent ParseLine(string line) {
        string l = line.Trim();
        if (l.Length == 0 || l.StartsWith("#")) return null;
        // 값에는 '='가 없으므로 마지막 '=' 기준 분리 → 이름에 '=' 허용
        int i = l.LastIndexOf('=');
        if (i <= 0) return null;
        var ev = new DEvent();
        ev.Name = l.Substring(0, i).Trim();
        if (ev.Name.Length == 0) return null;

        string[] tok = l.Substring(i + 1).Split('|');
        bool hasIcon = false;
        for (int k = 1; k < tok.Length; k++) {
            string t = tok[k].Trim();
            int c = t.IndexOf(':');
            string key = (c < 0 ? t : t.Substring(0, c)).Trim().ToLowerInvariant();
            string val = c < 0 ? "" : t.Substring(c + 1).Trim();
            if (c < 0) {
                if (key == "lunar") ev.Lunar = true;
                else if (Themes.IsValidKey(key)) ev.ColorKey = key;
                continue;
            }
            CountMode cm; RepeatRule rr;
            if      (key == "mode"   && TryEnum(val, out cm)) ev.Mode   = cm;
            else if (key == "repeat" && TryEnum(val, out rr)) ev.Repeat = rr;
            else if (key == "group") ev.Group = val;
            else if (key == "icon" && Icons.IsValid(val)) { ev.Icon = val; hasIcon = true; }
            else if (key == "img")   ev.Image = ImageStore.SafeName(val);
            else if (key == "alarm") {
                foreach (string a in val.Split(',')) {
                    int n;
                    if (int.TryParse(a.Trim(), out n) && n >= 0 && n <= 365 && !ev.Alarms.Contains(n))
                        ev.Alarms.Add(n);
                }
            }
        }
        if (!hasIcon && ev.Mode == CountMode.Birthday) ev.Icon = "cake";

        string[] p = tok[0].Trim().Split('-');
        if (p.Length != 3 || p[0].Length != 4 ||
            !int.TryParse(p[0], out ev.Y) || !int.TryParse(p[1], out ev.M) || !int.TryParse(p[2], out ev.D) ||
            !DEvent.IsValidDate(ev.Lunar, ev.Y, ev.M, ev.D)) return null;
        return ev;
    }

    // UTF-8로 읽고, 메모장에서 ANSI(한글 Windows는 CP949)로 저장한 파일이면 그 방식으로 다시 읽는다
    static string[] ReadLines(string path) {
        try { return File.ReadAllLines(path, new UTF8Encoding(true, true)); }
        catch (DecoderFallbackException) { return File.ReadAllLines(path, Encoding.Default); }
    }

    // 화면 표시용. 파일을 못 읽으면 빈 목록
    public static List<DEvent> Load(string path) {
        try { return Read(path); }
        catch (IOException) {} catch (UnauthorizedAccessException) {}
        return new List<DEvent>();
    }

    // 고쳐서 다시 저장할 때 쓴다. 못 읽으면 예외를 내서, 빈 목록으로 덮어쓰지 않게 한다
    public static List<DEvent> Read(string path) {
        var r = new List<DEvent>();
        if (!File.Exists(path)) return r;
        foreach (var line in ReadLines(path)) {
            DEvent ev = ParseLine(line);
            if (ev != null) r.Add(ev);
        }
        return r;
    }

    // 날짜 오타처럼 알아볼 수 없는 줄. 저장할 때 지우지 않고 그대로 남긴다
    static List<string> UnreadableLines(string path) {
        var r = new List<string>();
        if (!File.Exists(path)) return r;
        foreach (var line in ReadLines(path)) {
            string l = line.Trim();
            if (l.Length > 0 && !l.StartsWith("#") && ParseLine(l) == null) r.Add(l);
        }
        return r;
    }

    static string Sanitize(string name) {
        string s = (name ?? "").Replace("\r", " ").Replace("\n", " ").Trim();
        if (s.StartsWith("#")) s = "＃" + s.Substring(1);   // 주석으로 오인 방지
        return s;
    }

    // 그룹 이름에는 구분 기호를 쓸 수 없다
    public static string SanitizeGroup(string g) {
        return Sanitize(g).Replace("|", " ").Replace("=", " ").Trim();
    }

    public static string FormatLine(DEvent ev) {
        var sb = new StringBuilder();
        sb.Append(Sanitize(ev.Name)).Append('=')
          .AppendFormat(CultureInfo.InvariantCulture, "{0:0000}-{1:00}-{2:00}", ev.Y, ev.M, ev.D);
        if (Themes.IsValidKey(ev.ColorKey))  sb.Append('|').Append(ev.ColorKey);
        if (ev.Lunar)                        sb.Append("|lunar");
        if (ev.Mode   != CountMode.DDay)     sb.Append("|mode:").Append(ev.Mode.ToString().ToLowerInvariant());
        if (ev.Repeat != RepeatRule.None)    sb.Append("|repeat:").Append(ev.Repeat.ToString().ToLowerInvariant());
        string g = SanitizeGroup(ev.Group);
        if (g.Length > 0)                    sb.Append("|group:").Append(g);
        if (ev.Icon != "calendar")           sb.Append("|icon:").Append(ev.Icon);
        if (ev.Image.Length > 0)             sb.Append("|img:").Append(ev.Image);
        if (ev.Alarms.Count > 0) {
            ev.Alarms.Sort();
            sb.Append("|alarm:").Append(string.Join(",", ev.Alarms.ConvertAll<string>(
                delegate(int n) { return n.ToString(CultureInfo.InvariantCulture); }).ToArray()));
        }
        return sb.ToString();
    }

    // 임시 파일에 먼저 쓴 뒤 교체 → 쓰기 도중 실패해도 원본 보존. 직전 내용은 events.txt.bak에 남긴다
    public static void Save(string path, List<DEvent> list) {
        var sb = new StringBuilder(Header);
        foreach (var ev in list)
            if (Sanitize(ev.Name).Length > 0) sb.Append(FormatLine(ev)).Append("\r\n");
        foreach (string l in UnreadableLines(path)) sb.Append(l).Append("\r\n");
        string tmp = path + ".tmp";
        try {
            File.WriteAllText(tmp, sb.ToString(), new UTF8Encoding(true));
            if (File.Exists(path)) File.Copy(path, path + ".bak", true);
            File.Copy(tmp, path, true);
        } finally {
            try { if (File.Exists(tmp)) File.Delete(tmp); } catch {}
        }
    }

    // 한 건만 바꾼다. 메모장으로 그 사이 고쳤을 수 있으니 파일을 다시 읽어 같은 줄을 찾는다.
    // before == null 이면 추가, after == null 이면 삭제
    public static void Replace(string path, DEvent before, DEvent after) {
        var list = Read(path);
        int at = -1;
        if (before != null) {
            string key = FormatLine(before);
            at = list.FindIndex(delegate(DEvent e) { return FormatLine(e) == key; });
        }
        if (at >= 0) list.RemoveAt(at);
        if (after != null) list.Insert(at >= 0 ? at : list.Count, after);
        Save(path, list);
    }
}

// ── 카드 배경 사진 보관 (앱 폴더의 images 폴더) ──────────────
static class ImageStore {
    const int  MAX_SIDE   = 900;
    const long MAX_PIXELS = 120000000;     // 파일은 작아도 펼치면 메모리를 다 쓰는 사진(Decompression bomb) 차단
    public static readonly string Dir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "images");

    // 폴더 밖을 가리키는 값은 무시
    public static string SafeName(string s) {
        try { return Path.GetFileName(s) == s ? s : ""; } catch (ArgumentException) { return ""; }
    }

    // 사진 파일을 읽어 방향 보정 + 축소한 사본을 만든다 (원본 파일은 잠그지 않음)
    public static Bitmap ReadScaled(string file) {
        using (var ms = new MemoryStream(File.ReadAllBytes(file)))
        using (var src = Image.FromStream(ms, false, false)) {     // 크기만 먼저 읽는다
            if ((long)src.Width * src.Height > MAX_PIXELS) throw new NotSupportedException("사진이 너무 큽니다");
            Rotate(src);
            float k = Math.Min(1f, MAX_SIDE / (float)Math.Max(src.Width, src.Height));
            var bmp = new Bitmap(Math.Max(1, (int)(src.Width * k)), Math.Max(1, (int)(src.Height * k)));
            using (var g = Graphics.FromImage(bmp)) {
                g.Clear(Color.White);
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(src, new Rectangle(0, 0, bmp.Width, bmp.Height));
            }
            return bmp;
        }
    }

    // 휴대폰 사진의 EXIF 방향 정보 반영
    static void Rotate(Image img) {
        const int ORIENTATION = 0x0112;
        if (Array.IndexOf(img.PropertyIdList, ORIENTATION) < 0) return;
        byte[] v = img.GetPropertyItem(ORIENTATION).Value;
        if (v == null || v.Length == 0) return;
        if (v[0] == 3) img.RotateFlip(RotateFlipType.Rotate180FlipNone);
        if (v[0] == 6) img.RotateFlip(RotateFlipType.Rotate90FlipNone);
        if (v[0] == 8) img.RotateFlip(RotateFlipType.Rotate270FlipNone);
    }

    public static string Add(Bitmap bmp) {
        Directory.CreateDirectory(Dir);
        string name = "bg_" + DateTime.Now.ToString("yyyyMMddHHmmssfff", CultureInfo.InvariantCulture) + ".jpg";
        bmp.Save(Path.Combine(Dir, name), System.Drawing.Imaging.ImageFormat.Jpeg);
        return name;
    }

    public static Bitmap Load(string name) {
        if (string.IsNullOrEmpty(name)) return null;
        try { return ReadScaled(Path.Combine(Dir, name)); }
        catch { return null; }   // 파일이 없거나 깨졌으면 색 배경으로 대신한다
    }

    // 더 이상 쓰는 일정이 없으면 앱이 만든 사본을 지운다
    public static void DeleteIfUnused(string name, List<DEvent> events) {
        if (string.IsNullOrEmpty(name) || !name.StartsWith("bg_")) return;
        foreach (var ev in events) if (ev.Image == name) return;
        try { File.Delete(Path.Combine(Dir, name)); } catch {}
    }
}

// ── 키워드 템플릿 (Template) ─────────────────────────────────
class EventTemplate {
    public string Name, Icon, DateLabel, Category;
    public CountMode Mode; public RepeatRule Repeat; public bool Lunar;
    public int M, D;       // 날짜가 정해진 템플릿 (설날 등), 0 = 오늘

    EventTemplate(string name, string icon, CountMode mode, string dateLabel, string category) {
        Name = name; Icon = icon; Mode = mode; DateLabel = dateLabel; Category = category;
    }
    EventTemplate Rep(RepeatRule r)       { Repeat = r; return this; }
    EventTemplate On(int m, int d)        { M = m; D = d; return Rep(RepeatRule.Yearly); }   // 해마다 같은 양력 날짜
    EventTemplate Lun(int m, int d)       { Lunar = true; M = m; D = d; return this; }

    // 분류는 쉼표로 여러 개를 적는다 (음력 생일 = 음력, 가족)
    public bool In(string category) { return Array.IndexOf(Category.Split(','), category) >= 0; }

    public DEvent Create(DateTime today) {
        var ev = new DEvent { Name=Name, Icon=Icon, Mode=Mode, Repeat=Repeat, Lunar=Lunar };
        ev.SetDate(today);
        if (M > 0) { ev.Y = today.Year; ev.M = M; ev.D = D; }
        if (Lunar && ev.D > 30) ev.D = 30;   // 음력에는 31일이 없다
        return ev;
    }

    public static readonly EventTemplate Custom = new EventTemplate("직접 등록", "plus", CountMode.DDay, "날짜", "");

    public static readonly EventTemplate[] Main = new EventTemplate[] {
        new EventTemplate("커플",       "heart", CountMode.Days,     "사귄 날",         "커플"),
        new EventTemplate("생일",       "cake",  CountMode.Birthday, "태어난 날",       "가족"),
        new EventTemplate("입덕한지",   "star",  CountMode.Days,     "입덕한 날",       "취미"),
        new EventTemplate("시험",       "exam",  CountMode.DDay,     "시험일",          "학생"),
        new EventTemplate("아기 개월수","baby",  CountMode.Months,   "태어난 날",       "가족"),
        new EventTemplate("반려동물",   "paw",   CountMode.Days,     "처음 만난 날",    "가족"),
        new EventTemplate("여행",       "plane", CountMode.DDay,     "출발일",          "취미"),
        new EventTemplate("다이어트",   "scale", CountMode.Days,     "다이어트 시작일", "건강"),
        Custom
    };

    public static readonly string[] Categories = { "전체", "커플", "학생", "아이돌", "음력", "건강", "가족", "직장", "군대", "명절", "취미", "생활" };

    // 이름 가나다순. 새로 넣을 때도 이 순서를 지킨다
    public static readonly EventTemplate[] More = new EventTemplate[] {
        new EventTemplate("100일", "heart", CountMode.DDay, "100일이 되는 날", "커플"),
        new EventTemplate("가족 모임", "home", CountMode.DDay, "모이는 날", "가족"),
        new EventTemplate("개학", "school", CountMode.DDay, "개학일", "학생"),
        new EventTemplate("건강검진", "health", CountMode.DDay, "검진일", "건강"),
        new EventTemplate("게임 출시", "gift", CountMode.DDay, "출시일", "취미"),
        new EventTemplate("결혼기념일", "ring", CountMode.DDay, "결혼한 날", "커플,가족").Rep(RepeatRule.Yearly),
        new EventTemplate("결혼식", "ring", CountMode.DDay, "예식일", "커플"),
        new EventTemplate("경기 일정", "star", CountMode.DDay, "경기일", "취미"),
        new EventTemplate("계약 만료", "work", CountMode.DDay, "만료일", "직장,생활"),
        new EventTemplate("곰신", "medal", CountMode.DDay, "전역일", "커플,군대"),
        new EventTemplate("공무원 시험", "exam", CountMode.DDay, "시험일", "학생,직장"),
        new EventTemplate("공부 시작", "exam", CountMode.Days, "시작한 날", "학생"),
        new EventTemplate("과제 제출", "exam", CountMode.DDay, "마감일", "학생"),
        new EventTemplate("구독 갱신", "coin", CountMode.DDay, "결제일", "생활").Rep(RepeatRule.Monthly),
        new EventTemplate("군대 휴가", "plane", CountMode.DDay, "휴가 시작일", "군대"),
        new EventTemplate("금연", "health", CountMode.Days, "금연 시작일", "건강"),
        new EventTemplate("금주", "health", CountMode.Days, "금주 시작일", "건강"),
        new EventTemplate("기말고사", "exam", CountMode.DDay, "시험 시작일", "학생"),
        new EventTemplate("기일", "moon", CountMode.DDay, "음력 날짜", "음력,가족").Rep(RepeatRule.Yearly).Lun(0, 0),
        new EventTemplate("단오", "moon", CountMode.DDay, "음력 날짜", "음력,명절").Rep(RepeatRule.Yearly).Lun(5, 5),
        new EventTemplate("대출 상환", "coin", CountMode.DDay, "상환일", "생활").Rep(RepeatRule.Monthly),
        new EventTemplate("독립", "home", CountMode.Days, "독립한 날", "생활"),
        new EventTemplate("돌잔치", "cake", CountMode.DDay, "돌잔치 날", "가족"),
        new EventTemplate("동호회 모임", "heart", CountMode.DDay, "모이는 날", "취미"),
        new EventTemplate("마라톤", "health", CountMode.DDay, "대회일", "건강,취미"),
        new EventTemplate("만 나이", "cake", CountMode.Age, "태어난 날", "가족"),
        new EventTemplate("면접", "work", CountMode.DDay, "면접일", "직장"),
        new EventTemplate("면회", "heart", CountMode.DDay, "면회일", "군대"),
        new EventTemplate("모의고사", "exam", CountMode.DDay, "시험일", "학생"),
        new EventTemplate("무지개다리", "paw", CountMode.Days, "떠난 날", "가족"),
        new EventTemplate("바디프로필", "star", CountMode.DDay, "촬영일", "건강"),
        new EventTemplate("반려동물 생일", "paw", CountMode.Birthday, "태어난 날", "가족"),
        new EventTemplate("방학", "school", CountMode.DDay, "방학식", "학생"),
        new EventTemplate("밸런타인데이", "heart", CountMode.DDay, "날짜", "커플,명절").On(2, 14),
        new EventTemplate("병원 예약", "health", CountMode.DDay, "예약일", "건강"),
        new EventTemplate("복무 일수", "medal", CountMode.Days, "입대한 날", "군대"),
        new EventTemplate("부처님오신날", "moon", CountMode.DDay, "음력 날짜", "음력,명절").Rep(RepeatRule.Yearly).Lun(4, 8),
        new EventTemplate("빼빼로데이", "gift", CountMode.DDay, "날짜", "커플,명절").On(11, 11),
        new EventTemplate("상견례", "calendar", CountMode.DDay, "상견례 날", "커플,가족"),
        new EventTemplate("새해", "star", CountMode.DDay, "날짜", "명절").On(1, 1),
        new EventTemplate("생리 예정일", "calendar", CountMode.DDay, "예정일", "건강").Rep(RepeatRule.Monthly),
        new EventTemplate("설날", "home", CountMode.DDay, "음력 날짜", "음력,명절").Rep(RepeatRule.Yearly).Lun(1, 1),
        new EventTemplate("수강 신청", "calendar", CountMode.DDay, "신청일", "학생"),
        new EventTemplate("수능", "exam", CountMode.DDay, "수능 날", "학생"),
        new EventTemplate("수술", "health", CountMode.DDay, "수술일", "건강"),
        new EventTemplate("수학여행", "plane", CountMode.DDay, "출발일", "학생"),
        new EventTemplate("스승의날", "school", CountMode.DDay, "날짜", "명절,학생").On(5, 15),
        new EventTemplate("승진", "star", CountMode.DDay, "승진일", "직장"),
        new EventTemplate("신혼여행", "plane", CountMode.DDay, "출발일", "커플"),
        new EventTemplate("썸 탄 지", "heart", CountMode.Days, "시작한 날", "커플"),
        new EventTemplate("아기 100일", "baby", CountMode.DDay, "100일 되는 날", "가족"),
        new EventTemplate("아이돌 데뷔일", "mic", CountMode.DDay, "데뷔한 날", "아이돌").Rep(RepeatRule.Yearly),
        new EventTemplate("아이돌 생일", "cake", CountMode.Birthday, "태어난 날", "아이돌"),
        new EventTemplate("앨범 발매", "gift", CountMode.DDay, "발매일", "아이돌"),
        new EventTemplate("어린이날", "gift", CountMode.DDay, "날짜", "명절,가족").On(5, 5),
        new EventTemplate("어버이날", "heart", CountMode.DDay, "날짜", "명절,가족").On(5, 8),
        new EventTemplate("어학 시험", "exam", CountMode.DDay, "시험일", "학생,직장"),
        new EventTemplate("여권 만료", "plane", CountMode.DDay, "만료일", "생활"),
        new EventTemplate("영화 개봉", "star", CountMode.DDay, "개봉일", "취미"),
        new EventTemplate("예방접종", "health", CountMode.DDay, "접종일", "건강"),
        new EventTemplate("예비군", "medal", CountMode.DDay, "훈련일", "군대"),
        new EventTemplate("운동 시작", "scale", CountMode.Days, "시작한 날", "건강"),
        new EventTemplate("원서 접수", "work", CountMode.DDay, "마감일", "학생"),
        new EventTemplate("월급날", "coin", CountMode.DDay, "월급날", "직장").Rep(RepeatRule.Monthly),
        new EventTemplate("음력 생일", "cake", CountMode.Birthday, "음력 생일", "음력,가족").Lun(0, 0),
        new EventTemplate("이사", "home", CountMode.DDay, "이사일", "생활"),
        new EventTemplate("임신", "baby", CountMode.Days, "임신 시작일", "가족"),
        new EventTemplate("입대", "medal", CountMode.DDay, "입대일", "군대"),
        new EventTemplate("입사일", "work", CountMode.Days, "입사한 날", "직장"),
        new EventTemplate("입학", "school", CountMode.DDay, "입학식", "학생"),
        new EventTemplate("자격증 시험", "exam", CountMode.DDay, "시험일", "학생,직장"),
        new EventTemplate("자동차 검사", "car", CountMode.DDay, "검사일", "생활"),
        new EventTemplate("자동차 보험", "car", CountMode.DDay, "만기일", "생활").Rep(RepeatRule.Yearly),
        new EventTemplate("적금 만기", "coin", CountMode.DDay, "만기일", "생활"),
        new EventTemplate("전세 만기", "home", CountMode.DDay, "만기일", "생활"),
        new EventTemplate("전역일", "medal", CountMode.DDay, "전역일", "군대"),
        new EventTemplate("정월대보름", "moon", CountMode.DDay, "음력 날짜", "음력,명절").Rep(RepeatRule.Yearly).Lun(1, 15),
        new EventTemplate("제사", "moon", CountMode.DDay, "음력 날짜", "음력,가족").Rep(RepeatRule.Yearly).Lun(0, 0),
        new EventTemplate("졸업", "school", CountMode.DDay, "졸업식", "학생"),
        new EventTemplate("중간고사", "exam", CountMode.DDay, "시험 시작일", "학생"),
        new EventTemplate("진급", "medal", CountMode.DDay, "진급일", "군대"),
        new EventTemplate("차 산 날", "car", CountMode.Days, "출고일", "생활"),
        new EventTemplate("창업", "work", CountMode.Days, "창업한 날", "직장"),
        new EventTemplate("첫 데이트", "heart", CountMode.Days, "처음 데이트한 날", "커플"),
        new EventTemplate("첫 출근", "work", CountMode.DDay, "출근일", "직장"),
        new EventTemplate("최애 전역일", "medal", CountMode.DDay, "전역일", "아이돌,군대"),
        new EventTemplate("추석", "moon", CountMode.DDay, "음력 날짜", "음력,명절").Rep(RepeatRule.Yearly).Lun(8, 15),
        new EventTemplate("축제", "star", CountMode.DDay, "축제일", "학생,취미"),
        new EventTemplate("출산 예정일", "baby", CountMode.DDay, "예정일", "가족"),
        new EventTemplate("취미 시작", "star", CountMode.Days, "시작한 날", "취미"),
        new EventTemplate("치과 예약", "health", CountMode.DDay, "예약일", "건강"),
        new EventTemplate("칠석", "moon", CountMode.DDay, "음력 날짜", "음력,명절").Rep(RepeatRule.Yearly).Lun(7, 7),
        new EventTemplate("칠순", "cake", CountMode.DDay, "칠순 날", "가족"),
        new EventTemplate("카드 결제일", "coin", CountMode.DDay, "결제일", "생활").Rep(RepeatRule.Monthly),
        new EventTemplate("커플 기념일", "heart", CountMode.DDay, "기념일", "커플").Rep(RepeatRule.Yearly),
        new EventTemplate("컴백", "mic", CountMode.DDay, "컴백일", "아이돌"),
        new EventTemplate("콘서트", "mic", CountMode.DDay, "공연일", "아이돌,취미"),
        new EventTemplate("크리스마스", "gift", CountMode.DDay, "날짜", "명절").On(12, 25),
        new EventTemplate("택배 도착", "gift", CountMode.DDay, "도착 예정일", "생활"),
        new EventTemplate("퇴사", "work", CountMode.DDay, "마지막 출근일", "직장"),
        new EventTemplate("퇴원", "home", CountMode.DDay, "퇴원일", "건강"),
        new EventTemplate("티켓팅", "calendar", CountMode.DDay, "예매 시작일", "아이돌,취미"),
        new EventTemplate("팬미팅", "heart", CountMode.DDay, "팬미팅 날", "아이돌"),
        new EventTemplate("팬사인회", "star", CountMode.DDay, "사인회 날", "아이돌"),
        new EventTemplate("팬클럽 창단일", "star", CountMode.DDay, "창단한 날", "아이돌").Rep(RepeatRule.Yearly),
        new EventTemplate("프러포즈", "ring", CountMode.DDay, "프러포즈하는 날", "커플"),
        new EventTemplate("프로젝트 마감", "work", CountMode.DDay, "마감일", "직장"),
        new EventTemplate("합격자 발표", "star", CountMode.DDay, "발표일", "학생,직장"),
        new EventTemplate("핼러윈", "moon", CountMode.DDay, "날짜", "명절").On(10, 31),
        new EventTemplate("화이트데이", "gift", CountMode.DDay, "날짜", "커플,명절").On(3, 14),
        new EventTemplate("환갑", "cake", CountMode.DDay, "환갑 날", "가족"),
        new EventTemplate("휴가", "plane", CountMode.DDay, "휴가 시작일", "직장,취미"),
    };
}

// ── 화면 모드 (Dark mode / Light mode) ───────────────────────
enum ColorMode { Dark, Light, Auto }   // Auto = Windows 앱 테마를 따라간다

static class SystemTheme {
    const string RegPath = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";

    // Windows 설정이나 PowerToys Light Switch가 바꾸는 값. 읽지 못하면 null
    static bool? AppsLight() {
        try {
            using (var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RegPath, false)) {
                object v = key == null ? null : key.GetValue("AppsUseLightTheme");
                return v is int ? (int)v != 0 : (bool?)null;
            }
        } catch { return null; }
    }

    // 이 모드에서 지금 라이트 화면을 써야 하는지. 읽기에 실패하면 current를 유지한다
    public static bool IsLight(ColorMode mode, bool current) {
        if (mode != ColorMode.Auto) return mode == ColorMode.Light;
        bool? v = AppsLight();
        return v.HasValue ? v.Value : current;
    }
}

// ── 자동 시작 관리 ───────────────────────────────────────────
static class AutoStart {
    const string RegPath    = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string RegName    = "D-Day_Desk";
    // 예전 이름, 최신 것부터 (v6.4~v6.5, v6.3 이전)
    static readonly string[] LegacyNames = { "D-Day_App", "DDayWidget" };

    // 작업 관리자의 '시작 앱'에서 끄면 Windows가 여기에 기록한다 (첫 바이트가 홀수면 꺼짐)
    const string ApprovedPath = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";

    static string Quote(string path) { return "\"" + path + "\""; }

    // 실제로 Windows와 함께 켜지는지. 작업 관리자에서 끈 것까지 반영한다
    public static bool IsEnabled() {
        try {
            using (var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RegPath, false))
                if (key == null || key.GetValue(RegName) == null) return false;
            using (var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(ApprovedPath, false)) {
                var v = key == null ? null : key.GetValue(RegName) as byte[];
                return v == null || v.Length == 0 || (v[0] & 1) == 0;
            }
        } catch { return false; }
    }

    static void ClearApproved() {
        using (var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(ApprovedPath, true))
            if (key != null) key.DeleteValue(RegName, false);
    }

    public static bool Enable(string exePath) {
        try {
            using (var key = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(RegPath)) {
                key.SetValue(RegName, Quote(exePath));
                ClearApproved();
            }
        } catch { return false; }
        return IsEnabled();
    }

    public static void Disable() {
        try {
            using (var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RegPath, true)) {
                if (key == null) return;
                key.DeleteValue(RegName, false);
                foreach (string old in LegacyNames) key.DeleteValue(old, false);
                ClearApproved();
            }
        } catch {}
    }

    // 시작 시 1회: 예전 이름 등록을 새 이름으로 옮기고,
    // 다른 폴더의 exe가 등록되어 있으면 지금 실행한 것으로 바꾼다 (새 버전 폴더에서 처음 켰을 때).
    // 예전 앱이 등록되어 있었으면 그 폴더를 돌려준다 (일정과 설정을 이어받을 때 사용)
    public static string Migrate(string exePath) {
        string oldDir = null;
        try {
            using (var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RegPath, true)) {
                if (key == null) return null;
                bool hadLegacy = false;
                foreach (string old in LegacyNames) {
                    string v = key.GetValue(old) as string;
                    if (v == null) continue;
                    hadLegacy = true;
                    if (oldDir == null) oldDir = Path.GetDirectoryName(v.Trim('"'));
                    key.DeleteValue(old, false);
                }

                string cur  = key.GetValue(RegName) as string;
                bool moved  = cur != null && !string.Equals(cur, Quote(exePath), StringComparison.OrdinalIgnoreCase);
                if (moved && oldDir == null) oldDir = Path.GetDirectoryName(cur.Trim('"'));
                if (hadLegacy || moved) key.SetValue(RegName, Quote(exePath));
            }
        } catch {}
        return oldDir;
    }
}

// ── 첫 실행 준비 (Data migration) ────────────────────────────
static class FirstRun {
    static readonly string[] DataFiles = { "events.txt", "settings.txt", "position.txt" };

    // 이 폴더에 아직 데이터가 없을 때만: 예전 폴더의 것을 복사하고, 없으면 샘플 일정을 넣는다.
    // 예전 폴더의 원본은 건드리지 않는다
    public static void Prepare(string dir, string oldDir) {
        foreach (string f in DataFiles) if (File.Exists(Path.Combine(dir, f))) return;
        try {
            if (oldDir != null && File.Exists(Path.Combine(oldDir, DataFiles[0]))) {
                foreach (string f in DataFiles) {
                    string src = Path.Combine(oldDir, f);
                    if (File.Exists(src)) File.Copy(src, Path.Combine(dir, f), false);
                }
                string oldImg = Path.Combine(oldDir, "images"), newImg = Path.Combine(dir, "images");
                if (Directory.Exists(oldImg)) {
                    Directory.CreateDirectory(newImg);
                    foreach (string src in Directory.GetFiles(oldImg))
                        File.Copy(src, Path.Combine(newImg, Path.GetFileName(src)), true);
                }
                return;
            }
            string sample = Path.Combine(dir, "events.sample.txt");
            if (File.Exists(sample)) File.Copy(sample, Path.Combine(dir, DataFiles[0]), false);
        } catch (IOException) {} catch (UnauthorizedAccessException) {}
    }
}

// ── 아이콘 (직접 그린 벡터 그림) ─────────────────────────────
static class Icons {
    public static readonly string[] Keys = {
        "calendar", "heart", "cake", "star", "exam", "baby", "paw", "plane",
        "scale", "home", "school", "health", "ring", "work",
        "mic", "medal", "moon", "gift", "coin", "car"
    };
    static readonly string[] Labels = {
        "달력", "하트", "케이크", "별", "시험지", "아기", "발자국", "비행기",
        "체중계", "집", "학교", "건강", "반지", "가방",
        "마이크", "훈장", "달", "선물", "동전", "자동차"
    };

    public static bool IsValid(string key) { return Array.IndexOf(Keys, key) >= 0; }
    public static string LabelOf(string key) {
        int i = Array.IndexOf(Keys, key);
        return i < 0 ? Labels[0] : Labels[i];
    }

    static Color C(int rgb) { return Color.FromArgb(255, (rgb >> 16) & 255, (rgb >> 8) & 255, rgb & 255); }

    static void Box(Graphics g, int rgb, float x, float y, float w, float h, float r) {
        using (var br = new SolidBrush(C(rgb)))
        using (var gp = new GraphicsPath()) {
            float d = Math.Max(0.2f, r * 2);
            gp.AddArc(x, y, d, d, 180, 90);
            gp.AddArc(x + w - d, y, d, d, 270, 90);
            gp.AddArc(x + w - d, y + h - d, d, d, 0, 90);
            gp.AddArc(x, y + h - d, d, d, 90, 90);
            gp.CloseFigure();
            g.FillPath(br, gp);
        }
    }
    static void Dot(Graphics g, int rgb, float cx, float cy, float rx, float ry) {
        using (var br = new SolidBrush(C(rgb))) g.FillEllipse(br, cx - rx, cy - ry, rx * 2, ry * 2);
    }
    static void Poly(Graphics g, int rgb, params float[] xy) {
        var p = new PointF[xy.Length / 2];
        for (int i = 0; i < p.Length; i++) p[i] = new PointF(xy[i * 2], xy[i * 2 + 1]);
        using (var br = new SolidBrush(C(rgb))) g.FillPolygon(br, p);
    }
    static void Line(Graphics g, Color c, float w, params float[] xy) {
        var p = new PointF[xy.Length / 2];
        for (int i = 0; i < p.Length; i++) p[i] = new PointF(xy[i * 2], xy[i * 2 + 1]);
        using (var pen = new Pen(c, w)) {
            pen.StartCap = pen.EndCap = LineCap.Round;
            pen.LineJoin = LineJoin.Round;
            g.DrawLines(pen, p);
        }
    }
    static void Heart(Graphics g, int rgb, float cx, float cy, float s) {
        using (var gp = new GraphicsPath())
        using (var br = new SolidBrush(C(rgb))) {
            gp.AddBezier(cx, cy + s, cx - s * 1.9f, cy - s * 0.25f, cx - s * 0.85f, cy - s * 1.35f, cx, cy - s * 0.45f);
            gp.AddBezier(cx, cy - s * 0.45f, cx + s * 0.85f, cy - s * 1.35f, cx + s * 1.9f, cy - s * 0.25f, cx, cy + s);
            gp.CloseFigure();
            g.FillPath(br, gp);
        }
    }

    // 32×32 좌표계에 그린 뒤 r 크기로 맞춘다
    static GraphicsState Begin(Graphics g, RectangleF r) {
        var st = g.Save();
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TranslateTransform(r.X, r.Y);
        g.ScaleTransform(r.Width / 32f, r.Height / 32f);
        return st;
    }

    public static void Draw(Graphics g, string key, RectangleF r) {
        var st = Begin(g, r);
        switch (key) {
            case "heart":
                Heart(g, 0xF0616D, 16, 16.5f, 11.5f);
                break;
            case "cake":
                Box(g, 0xF7C85B, 15, 6, 2, 7, 1);
                Dot(g, 0xF0616D, 16, 4.5f, 1.8f, 2.6f);
                Box(g, 0xF6A9C0, 4, 12, 24, 8, 3);
                Box(g, 0xFFF3DC, 4, 17, 24, 11, 2);
                Box(g, 0xEFA35C, 4, 21, 24, 2.5f, 1);
                break;
            case "star": {
                var p = new float[20];
                for (int i = 0; i < 10; i++) {
                    double a = -Math.PI / 2 + i * Math.PI / 5;
                    float rad = i % 2 == 0 ? 13.5f : 6.2f;
                    p[i * 2]     = 16 + (float)(Math.Cos(a) * rad);
                    p[i * 2 + 1] = 17 + (float)(Math.Sin(a) * rad);
                }
                Poly(g, 0x9B7BF0, p);
                break;
            }
            case "exam":
                Box(g, 0xE1E5EE, 6, 3, 18, 26, 2.5f);
                Line(g, C(0x8A8F9C), 1.6f, 10, 10, 20, 10);
                Line(g, C(0x8A8F9C), 1.6f, 10, 15, 20, 15);
                Line(g, C(0x8A8F9C), 1.6f, 10, 20, 15, 20);
                Line(g, C(0x3F86E0), 4f, 26, 15, 19, 25);
                Line(g, C(0xF0616D), 4f, 27, 13.5f, 26.3f, 14.5f);
                break;
            case "baby":
                Dot(g, 0xF6CFAE, 5.5f, 17, 2.5f, 3);
                Dot(g, 0xF6CFAE, 26.5f, 17, 2.5f, 3);
                Dot(g, 0xF9D9BC, 16, 16.5f, 11, 11.5f);
                Line(g, C(0x6B4A36), 2f, 14, 5.5f, 17, 8.5f, 19, 5.5f);
                Dot(g, 0x4A3A33, 11.5f, 16, 1.3f, 1.6f);
                Dot(g, 0x4A3A33, 20.5f, 16, 1.3f, 1.6f);
                Line(g, C(0xE0736F), 1.6f, 13, 21, 16, 23, 19, 21);
                break;
            case "paw":
                Dot(g, 0x8A6A55, 16, 21, 7.5f, 6.5f);
                Dot(g, 0x8A6A55, 6, 14.5f, 2.8f, 3.6f);
                Dot(g, 0x8A6A55, 12, 8.5f, 2.9f, 3.9f);
                Dot(g, 0x8A6A55, 20, 8.5f, 2.9f, 3.9f);
                Dot(g, 0x8A6A55, 26, 14.5f, 2.8f, 3.6f);
                break;
            case "plane":
                Poly(g, 0x3F86E0, 12, 14, 20, 14, 13, 2, 9.5f, 2);
                Poly(g, 0x3F86E0, 12, 18, 20, 18, 13, 30, 9.5f, 30);
                Poly(g, 0x3F86E0, 2, 8, 5.5f, 8, 9, 16, 5, 17);
                Box(g, 0xDDE5F1, 3, 12.5f, 27, 7, 3.5f);
                Dot(g, 0x7DB6F2, 25.5f, 15, 1.4f, 1.2f);
                Dot(g, 0x7DB6F2, 20.5f, 15, 1.2f, 1.2f);
                Dot(g, 0x7DB6F2, 16, 15, 1.2f, 1.2f);
                break;
            case "scale":
                Box(g, 0x6FB1EE, 3, 3, 26, 26, 4);
                using (var br = new SolidBrush(Color.White)) g.FillPie(br, 7, 7, 18, 18, 200, 140);
                Line(g, C(0xF0616D), 1.8f, 16, 15, 19.5f, 9.5f);
                break;
            case "home":
                Box(g, 0xE8604C, 22, 5, 4, 8, 0.5f);
                Box(g, 0xF7F1E8, 6, 14, 20, 15, 1.5f);
                Poly(g, 0xF0616D, 2, 16, 16, 3, 30, 16, 27.5f, 18, 16, 7.5f, 4.5f, 18);
                Poly(g, 0xF7F1E8, 16, 7.5f, 25, 15.7f, 7, 15.7f);
                Box(g, 0x9A6B4F, 10, 19, 5, 10, 0.5f);
                Box(g, 0x7DB6F2, 18.5f, 18.5f, 5, 5, 0.5f);
                break;
            case "school":
                Line(g, C(0x8A8F9C), 1.2f, 16, 2, 16, 8);
                Poly(g, 0xF0616D, 16, 2, 22, 4, 16, 6);
                Box(g, 0xDCE1EA, 2, 16, 28, 13, 1);
                Box(g, 0xF2F4F8, 9, 11, 14, 18, 0.5f);
                Poly(g, 0xF0888F, 7.5f, 12.5f, 16, 6.5f, 24.5f, 12.5f);
                Dot(g, 0x7DB6F2, 16, 16, 2.6f, 2.6f);
                Box(g, 0x9A6B4F, 13.5f, 22, 5, 7, 1);
                Box(g, 0x7DB6F2, 4, 20, 3, 4, 0.3f);
                Box(g, 0x7DB6F2, 25, 20, 3, 4, 0.3f);
                break;
            case "health":
                Box(g, 0x46B98A, 3, 3, 26, 26, 6);
                Box(g, 0xFFFFFF, 13.5f, 8, 5, 16, 1);
                Box(g, 0xFFFFFF, 8, 13.5f, 16, 5, 1);
                break;
            case "ring":
                using (var pen = new Pen(C(0xE3B34C), 3f)) g.DrawEllipse(pen, 7, 12, 18, 17);
                Poly(g, 0x8FD0F5, 11, 3, 21, 3, 24.5f, 7, 16, 14.5f, 7.5f, 7);
                Poly(g, 0xD3EEFC, 13, 7, 19, 7, 16, 14.5f);
                break;
            case "work":
                using (var pen = new Pen(C(0x6F4D38), 2.4f)) g.DrawRectangle(pen, 11.5f, 5, 9, 6);
                Box(g, 0xA97452, 3, 9, 26, 19, 3);
                Box(g, 0x8A5C40, 3, 16, 26, 2.4f, 0.2f);
                Box(g, 0xF4CF7A, 14, 15, 4, 5, 1);
                break;
            case "mic":
                Line(g, C(0x8A8F9C), 2.2f, 16, 24, 16, 29);
                Line(g, C(0x8A8F9C), 2.2f, 11, 29, 21, 29);
                using (var pen = new Pen(C(0x8A8F9C), 2.2f)) g.DrawArc(pen, 7, 8, 18, 16, 0, 180);
                Box(g, 0x8B6FE8, 11, 2, 10, 18, 5);
                Box(g, 0xB7A3F5, 13, 7, 6, 1.6f, 0.6f);
                Box(g, 0xB7A3F5, 13, 11, 6, 1.6f, 0.6f);
                break;
            case "medal":
                Poly(g, 0x4C7A5B, 7, 2, 14, 2, 19, 15, 13, 15);
                Poly(g, 0x6FA37F, 25, 2, 18, 2, 13, 15, 19, 15);
                Dot(g, 0xE3B34C, 16, 21, 9, 9);
                Dot(g, 0xF4CF7A, 16, 21, 6.4f, 6.4f);
                Dot(g, 0xE3B34C, 16, 21, 2.6f, 2.6f);
                break;
            case "moon":
                using (var gp = new GraphicsPath())
                using (var br = new SolidBrush(C(0xF2C14E))) {
                    gp.AddArc(4, 4, 24, 24, 300, -240);
                    gp.AddArc(11, 5.5f, 17, 21, 100, 160);
                    gp.CloseFigure();
                    g.FillPath(br, gp);
                }
                Dot(g, 0xF7DC8F, 24, 10, 1.6f, 1.6f);
                Dot(g, 0xF7DC8F, 21, 17, 1.2f, 1.2f);
                break;
            case "gift":
                Box(g, 0xF0888F, 5, 14, 22, 15, 2);
                Box(g, 0xF0616D, 3, 9, 26, 6, 1.5f);
                Box(g, 0xF9D77E, 14, 9, 4, 20, 0.3f);
                Line(g, C(0xF4CF7A), 2.2f, 16, 9, 10, 3, 8, 7, 16, 9);
                Line(g, C(0xF4CF7A), 2.2f, 16, 9, 22, 3, 24, 7, 16, 9);
                break;
            case "coin":
                Dot(g, 0xE3A93C, 16, 16, 13, 13);
                Dot(g, 0xF7CF6B, 16, 16, 10.4f, 10.4f);
                Line(g, C(0xB9822A), 2f, 10.5f, 12, 13, 21, 16, 13, 19, 21, 21.5f, 12);
                Line(g, C(0xB9822A), 1.6f, 9.5f, 16, 22.5f, 16);
                break;
            case "car":
                Poly(g, 0x5E9BEA, 8, 14, 11, 7, 21, 7, 24, 14);
                Poly(g, 0xD3EEFC, 10.5f, 14, 12.5f, 9, 19.5f, 9, 21.5f, 14);
                Box(g, 0x3F86E0, 3, 13.5f, 26, 10.5f, 3);
                Dot(g, 0xF9E3A0, 7.5f, 18, 1.8f, 1.8f);
                Dot(g, 0xF9E3A0, 24.5f, 18, 1.8f, 1.8f);
                Dot(g, 0x4A5060, 9.5f, 25, 3.4f, 3.4f);
                Dot(g, 0x4A5060, 22.5f, 25, 3.4f, 3.4f);
                break;
            case "plus":
                Line(g, C(0x9AA0AE), 2.6f, 16, 5, 16, 27);
                Line(g, C(0x9AA0AE), 2.6f, 5, 16, 27, 16);
                break;
            default:   // calendar
                Box(g, 0xE9ECF3, 4, 5, 24, 24, 4);
                Box(g, 0xF0616D, 4, 5, 24, 8, 4);
                Box(g, 0xF0616D, 4, 9, 24, 4, 0.2f);
                Line(g, C(0x596070), 2f, 10, 3, 10, 7);
                Line(g, C(0x596070), 2f, 22, 3, 22, 7);
                Heart(g, 0xF0616D, 16, 20.5f, 4.6f);
                break;
        }
        g.Restore(st);
    }

    // 버튼용 단색 그림
    public static void DrawGlyph(Graphics g, string key, RectangleF r, Color c) {
        var st = Begin(g, r);
        using (var br = new SolidBrush(c)) {
            switch (key) {
                case "small":
                    g.FillRectangle(br, 3, 3, 11.5f, 11.5f);   g.FillRectangle(br, 17.5f, 3, 11.5f, 11.5f);
                    g.FillRectangle(br, 3, 17.5f, 11.5f, 11.5f); g.FillRectangle(br, 17.5f, 17.5f, 11.5f, 11.5f);
                    break;
                case "medium":
                    for (int i = 0; i < 3; i++) g.FillRectangle(br, 3, 3 + i * 9.5f, 26, 7);
                    break;
                case "large":
                    g.FillRectangle(br, 3, 3, 26, 20);
                    g.FillRectangle(br, 3, 26, 26, 3);
                    break;
                case "list":
                    g.FillEllipse(br, 3, 6, 7, 7);  g.FillEllipse(br, 3, 19, 7, 7);
                    g.FillRectangle(br, 13, 8, 16, 3); g.FillRectangle(br, 13, 21, 16, 3);
                    break;
                case "refresh":
                    using (var pen = new Pen(c, 3.2f)) g.DrawArc(pen, 5, 5, 22, 22, -30, 290);
                    g.FillPolygon(br, new PointF[] { new PointF(30, 4), new PointF(30, 15), new PointF(19.5f, 12.5f) });
                    break;
                case "edit":
                    Line(g, c, 6f, 9, 23, 22, 10);
                    Line(g, c, 6f, 25, 7, 25.2f, 6.8f);
                    g.FillPolygon(br, new PointF[] { new PointF(3, 29), new PointF(5, 20), new PointF(12, 27) });
                    break;
                case "settings":
                    for (int i = 0; i < 8; i++) {
                        double a = i * Math.PI / 4;
                        float ax = (float)Math.Cos(a), ay = (float)Math.Sin(a);
                        using (var pen = new Pen(c, 5f)) g.DrawLine(pen, 16 + ax * 8, 16 + ay * 8, 16 + ax * 13.5f, 16 + ay * 13.5f);
                    }
                    using (var pen = new Pen(c, 4.4f)) g.DrawEllipse(pen, 9, 9, 14, 14);
                    break;
                case "plus":
                    Line(g, c, 3.4f, 16, 4, 16, 28); Line(g, c, 3.4f, 4, 16, 28, 16);
                    break;
                case "close":
                    Line(g, c, 3.4f, 6, 6, 26, 26);  Line(g, c, 3.4f, 26, 6, 6, 26);
                    break;
                case "down":
                    Line(g, c, 4f, 6, 11, 16, 21, 26, 11);
                    break;
                case "up":
                    Line(g, c, 4f, 6, 21, 16, 11, 26, 21);
                    break;
                case "left":
                    Line(g, c, 4f, 21, 6, 11, 16, 21, 26);
                    break;
                case "check":
                    Line(g, c, 4.4f, 4, 17, 13, 26, 28, 7);
                    break;
                case "calendar":
                    using (var pen = new Pen(c, 3f)) using (var gp = Ui.Rounded(new RectangleF(3.5f, 5.5f, 25, 23), 5)) g.DrawPath(pen, gp);
                    Line(g, c, 3f, 4, 13, 28, 13);
                    Line(g, c, 3f, 10.5f, 2.5f, 10.5f, 7);
                    Line(g, c, 3f, 21.5f, 2.5f, 21.5f, 7);
                    break;
                case "right":
                    Line(g, c, 4f, 11, 6, 21, 16, 11, 26);
                    break;
            }
        }
        g.Restore(st);
    }
}

// ── 글자 (Label) ─────────────────────────────────────────────
enum Tone { Main, Sub, Faint, Accent }     // 글자의 중요도. 실제 색은 Look이 정한다

class TextLabel : UiControl {
    public float Px = 14;                  // 글자 크기 (화면 배율 적용 전)
    public FontStyle Style = FontStyle.Regular;
    public Tone Tone = Tone.Main;
    public bool Wrap;                      // 여러 줄
    StringAlignment align = StringAlignment.Near;
    public StringAlignment Align { get { return align; } set { align = value; Invalidate(); } }

    const TextFormatFlags WrapFlags = TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl | TextFormatFlags.NoPrefix;
    public int HeightFor(int width) {
        return TextRenderer.MeasureText(Text, Ui.Font(Px, Style), new Size(width, int.MaxValue), WrapFlags).Height;
    }
    protected override void Draw(Graphics g) {
        Color c = Tone == Tone.Main ? Look.Tx : Tone == Tone.Sub ? Look.Sub : Tone == Tone.Faint ? Look.Faint : Look.Ac;
        if (Wrap) TextRenderer.DrawText(g, Text, Ui.Font(Px, Style), ClientRectangle, c, WrapFlags);
        else      Ui.Text(g, Text, Px, Style, c, new RectangleF(0, 0, Width, Height), align, false);
    }
}

// ── 키보드로도 누를 수 있는 컨트롤 (Tab으로 이동, Space나 Enter로 실행) ──
class ActionControl : UiControl {
    public ActionControl() {
        SetStyle(ControlStyles.Selectable, true);
        TabStop = true;
        Cursor  = Cursors.Hand;
    }
    protected override void OnGotFocus(EventArgs e)  { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
    protected override void OnKeyDown(KeyEventArgs e) {
        if (e.KeyCode == Keys.Space) { e.Handled = true; Press(); }
        base.OnKeyDown(e);
    }
    public virtual void Press() { OnClick(EventArgs.Empty); }
    protected bool ShowFocus { get { return Focused && ShowFocusCues; } }
}

// 여러 값 가운데 하나를 고르는 컨트롤 공통. 고른 표시가 새 자리로 미끄러진다
abstract class ChoiceControl : ActionControl {
    protected int Count, Sel;
    protected readonly Spring Thumb = new Spring(0, 360, 28);
    public event EventHandler Changed;
    public int Selected { get { return Sel; } }

    protected void Init(int count, int sel) { Count = count; Sel = sel; Thumb.Jump(sel); }
    public void Select(int i) {
        i = Math.Max(0, Math.Min(Count - 1, i));
        if (i == Sel) return;
        Sel = i; Thumb.Target = i; Animate();
        if (Changed != null) Changed(this, EventArgs.Empty);
    }
    public override void Press() { Select((Sel + 1) % Count); }
    protected override bool StepAnim(float dt) { bool a = Thumb.Step(dt); return base.StepAnim(dt) || a; }
    protected override void OnMouseUp(MouseEventArgs e) {
        if (e.Button == MouseButtons.Left) Select(e.X * Count / Math.Max(1, Width));
        base.OnMouseUp(e);
    }
    protected override bool IsInputKey(Keys k) { return k == Keys.Left || k == Keys.Right || base.IsInputKey(k); }
    protected override void OnKeyDown(KeyEventArgs e) {
        if (e.KeyCode == Keys.Left)  Select(Sel - 1);
        if (e.KeyCode == Keys.Right) Select(Sel + 1);
        base.OnKeyDown(e);
    }
}

// ── 버튼 (Push button) ───────────────────────────────────────
class PushButton : ActionControl {
    public bool Primary, Danger;
    protected override void Draw(Graphics g) {
        RectangleF r = Squeezed(2.5f);
        float rad = Math.Min(r.Height / 2f, Ui.Px(15));
        Color main = Danger ? Look.Red : Look.Paint("");
        Color fill = Primary ? Ui.Blend(main, Look.Light ? Color.Black : Color.White, 0.10f * Math.Min(1, HoverAnim.X))
                             : Ui.Mix(Look.Fill, Look.FillHover, HoverAnim.X);
        Ui.Plate(g, r, rad, fill);
        if (ShowFocus) Ui.Outline(g, RectangleF.Inflate(r, -Ui.Px(2), -Ui.Px(2)), rad - Ui.Px(2), Primary ? Color.White : Look.Ac, Ui.Px(2));
        Ui.Text(g, Text, 15 * (1 - 0.02f * PressAnim.X), FontStyle.Bold, Primary ? Ui.ReadableOn(main) : Danger ? Look.Red : Look.Tx,
                r, StringAlignment.Center, true);
    }
}

// ── 동그란 아이콘 버튼 (Icon button) ─────────────────────────
class IconButton : ActionControl {
    public string Glyph = "";
    public bool   Danger;
    public IconButton() { TabStop = false; }
    protected override void Draw(Graphics g) {
        RectangleF r = Squeezed(3);
        Ui.Plate(g, r, r.Height / 2f, Ui.Fade(Look.Fill, HoverAnim.X));
        float s = Math.Min(Width, Height) * 0.36f * (1 - 0.1f * PressAnim.X);
        Icons.DrawGlyph(g, Glyph, new RectangleF((Width - s) / 2f, (Height - s) / 2f, s, s), Danger && Hovering ? Look.Red : Look.Sub);
    }
}

// ── 위젯 위쪽 버튼 묶음 (Toolbar) ────────────────────────────
// 강조 표시 하나가 버튼 사이를 미끄러진다
class Toolbar : UiControl {
    public class Item { public string Glyph, Hint; public bool Accent; public Action<Point> Click; }
    public readonly List<Item> Items = new List<Item>();
    readonly Spring pos = new Spring(0, 420, 32), spin = new Spring(0, 90, 16);
    readonly ToolTip tip = new ToolTip();
    int hot = -1, spinning = -1;

    public Toolbar() { Cursor = Cursors.Hand; }
    protected override void Dispose(bool d) { if (d) tip.Dispose(); base.Dispose(d); }
    float Cell { get { return Width / (float)Math.Max(1, Items.Count); } }

    protected override bool StepAnim(float dt) { bool a = pos.Step(dt), b = spin.Step(dt); return base.StepAnim(dt) || a || b; }

    // 버튼 그림을 한 바퀴 돌린다 (새로고침 표시)
    public void Spin(int i) { spinning = i; spin.Jump(0); spin.Target = 360; Animate(); }

    // 버튼 아래쪽 끝. 메뉴를 여기에 붙인다
    public Point Below(int i) { return new Point((int)(Cell * (i + 1)), Height + Ui.Px(6)); }

    protected override void OnMouseMove(MouseEventArgs e) {
        int i = Math.Max(0, Math.Min(Items.Count - 1, (int)(e.X / Cell)));
        if (i != hot) {
            if (hot < 0) pos.Jump(i); else pos.Target = i;
            hot = i;
            tip.SetToolTip(this, Items[i].Hint);
            Animate();
        }
        base.OnMouseMove(e);
    }
    protected override void OnMouseLeave(EventArgs e) { hot = -1; base.OnMouseLeave(e); }
    protected override void OnMouseUp(MouseEventArgs e) {
        bool click = Pressing && e.Button == MouseButtons.Left && ClientRectangle.Contains(e.Location) && hot >= 0;
        int i = hot;
        base.OnMouseUp(e);
        if (click) Items[i].Click(Below(i));
    }

    protected override void Draw(Graphics g) {
        float c = Cell, d = Math.Min(c, Height) - 1 - Ui.Px(2) * PressAnim.X;
        if (HoverAnim.X > 0.01f)
            Ui.Plate(g, new RectangleF((pos.X + 0.5f) * c - d / 2, (Height - d) / 2f, d, d), d * 0.36f, Ui.Fade(Look.FillHover, HoverAnim.X));
        for (int i = 0; i < Items.Count; i++) {
            float s = Height * 0.46f * (i == hot ? 1 - 0.12f * PressAnim.X : 1), cx = (i + 0.5f) * c, cy = Height / 2f;
            var st = g.Save();
            g.TranslateTransform(cx, cy);
            if (i == spinning) g.RotateTransform(spin.X);
            Color col = Items[i].Accent ? Look.Ac : i == hot ? Look.Tx : Look.Sub;
            Icons.DrawGlyph(g, Items[i].Glyph, new RectangleF(-s / 2, -s / 2, s, s), col);
            g.Restore(st);
        }
    }
}

// ── 창 오른쪽 위의 최소화, 최대화, 닫기 (Caption buttons) ─────
// Windows 기본 창과 같은 모양과 순서
class CaptionButtons : UiControl {
    public const int CELL = 46, TALL = 32;
    public bool   Maximized;
    public string CloseHint = "닫기";
    public float  Scale1 = 1f;           // 화면 배율
    public event MethodInvoker Minimize, ToggleMaximize, CloseWindow;
    readonly ToolTip tip = new ToolTip();
    int hot = -1, press = -1;

    protected override void Dispose(bool d) { if (d) tip.Dispose(); base.Dispose(d); }

    int At(Point p) { return ClientRectangle.Contains(p) ? Math.Min(2, p.X * 3 / Math.Max(1, Width)) : -1; }
    string HintOf(int i) { return i == 0 ? "최소화" : i == 1 ? (Maximized ? "이전 크기로 복원" : "최대화") : i == 2 ? CloseHint : ""; }

    void SetHot(int i) {
        if (i == hot) return;
        hot = i;
        tip.SetToolTip(this, HintOf(i));
        Invalidate();
    }
    protected override void OnMouseMove(MouseEventArgs e)  { SetHot(At(e.Location)); base.OnMouseMove(e); }
    protected override void OnMouseLeave(EventArgs e)      { SetHot(-1); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e)  { press = e.Button == MouseButtons.Left ? At(e.Location) : -1; Invalidate(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) {
        int i = press;
        press = -1;
        Invalidate();
        base.OnMouseUp(e);
        if (i < 0 || e.Button != MouseButtons.Left || At(e.Location) != i) return;    // 누른 채 밖에서 떼면 취소
        SetHot(-1);
        MethodInvoker run = i == 0 ? Minimize : i == 1 ? ToggleMaximize : CloseWindow;
        if (run != null) run();
    }

    // 맨 위와 오른쪽 몇 픽셀은 창에 넘겨 크기 조절을 할 수 있게 한다
    protected override void WndProc(ref Message m) {
        base.WndProc(ref m);
        if (m.Msg != 0x84 || Maximized) return;       // WM_NCHITTEST
        long v = m.LParam.ToInt64();
        Point p = PointToClient(new Point((short)(v & 0xFFFF), (short)((v >> 16) & 0xFFFF)));
        int edge = Math.Max(3, Ui.Px(4));
        if (p.Y < edge || p.X >= Width - edge) m.Result = (IntPtr)(-1);     // HTTRANSPARENT
    }

    protected override void Draw(Graphics g) {
        g.SmoothingMode = SmoothingMode.None;         // 가로세로 선은 번지지 않게
        int d = Math.Max(8, (int)Math.Round(10 * Scale1)), t = Math.Max(1, (int)Scale1);
        for (int i = 0; i < 3; i++) {
            int x0 = Width * i / 3, x1 = Width * (i + 1) / 3;
            bool on = i == hot && (press < 0 || press == i), down = on && press == i, red = i == 2 && on;
            if (on) using (var b = new SolidBrush(red ? Color.FromArgb(down ? 200 : 255, 196, 43, 28) : down ? Look.Fill : Look.FillHover))
                g.FillRectangle(b, x0, 0, x1 - x0, Height);
            int x = x0 + (x1 - x0 - d) / 2, y = (Height - d) / 2;
            Color c = red ? Color.White : Look.Tx;
            using (var b = new SolidBrush(c)) {
                if (i == 0) g.FillRectangle(b, x, y + d / 2, d, t);
                else if (i == 1 && !Maximized) Box(g, b, x, y, d, t);
                else if (i == 1) {
                    int o = Math.Max(2, d / 5), s = d - o;
                    Box(g, b, x, y + o, s, t);
                    g.FillRectangle(b, x + o, y, s, t);          // 뒤 창은 앞 창에 가려지지 않은 두 변만
                    g.FillRectangle(b, x + d - t, y, t, s);
                }
            }
            if (i == 2) using (var pen = new Pen(c, t * 1.1f)) {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.DrawLine(pen, x, y, x + d - 1, y + d - 1);
                g.DrawLine(pen, x + d - 1, y, x, y + d - 1);
            }
        }
    }
    static void Box(Graphics g, Brush b, int x, int y, int s, int t) {
        g.FillRectangle(b, x, y, s, t); g.FillRectangle(b, x, y + s - t, s, t);
        g.FillRectangle(b, x, y, t, s); g.FillRectangle(b, x + s - t, y, t, s);
    }
}

// ── 그룹 선택 버튼과 필터 칩 (Dropdown button, Filter chip) ──
class ChipButton : ActionControl {
    public bool  Arrow, On, Flat;       // Arrow = 누르면 메뉴가 열림, On = 선택됨, Flat = 바탕 없이 글자만
    public float Px = 14;

    public int FitWidth(int max) {
        float w = Ui.Measure(Text, Px, FontStyle.Bold) + Ui.Px(4) + (Flat ? 0 : Height * 0.8f) + (Arrow ? Height * 0.55f : 0);
        return Math.Min((int)Math.Ceiling(w), max);
    }
    protected override void Draw(Graphics g) {
        RectangleF r = Squeezed(1.5f);
        if (On)         Ui.Plate(g, r, r.Height / 2f, Look.Tx);
        else if (!Flat) Ui.Plate(g, r, r.Height / 2f, Ui.Mix(Look.Fill, Look.FillHover, HoverAnim.X));
        Color fg = On ? Look.Surface : Tag is Color ? (Color)Tag : Look.Tx;
        float pad = Flat ? 0 : Height * 0.4f, right = Width - pad;
        if (Arrow) {
            float a = Height * 0.28f, dy = Height * 0.06f * HoverAnim.X;
            Icons.DrawGlyph(g, "down", new RectangleF(right - a, (Height - a) / 2f + dy, a, a), Look.Sub);
            right -= Height * 0.5f;
        }
        Ui.Text(g, Text, Px, FontStyle.Bold, fg, new RectangleF(pad, 0, Math.Max(1, right - pad + Ui.Px(2)), Height),
                Arrow ? StringAlignment.Near : StringAlignment.Center, false);
    }
}

// ── 켜고 끄는 스위치 (Toggle switch) ─────────────────────────
class ToggleSwitch : ActionControl {
    readonly Spring knob = new Spring(0, 380, 26);
    bool on;
    public event EventHandler Toggled;
    public ToggleSwitch(bool on) { this.on = on; knob.Jump(on ? 1 : 0); }
    public bool On { get { return on; } set { on = value; knob.Target = on ? 1 : 0; Animate(); } }

    protected override bool StepAnim(float dt) { bool a = knob.Step(dt); return base.StepAnim(dt) || a; }
    protected override void OnClick(EventArgs e) {
        On = !on;
        if (Toggled != null) Toggled(this, EventArgs.Empty);
        base.OnClick(e);
    }
    protected override void Draw(Graphics g) {
        var r = new RectangleF(0, 0, Width - 1, Height - 1);
        Ui.Plate(g, r, r.Height / 2f, Ui.Mix(Ui.Over(Look.FillHover, BackColor), Look.Ac, knob.X));
        float p = Ui.Px(3), d = r.Height - p * 2, w = d * (1 + 0.22f * PressAnim.X);   // 누르고 있으면 옆으로 늘어난다
        float x = p + (r.Width - p * 2 - w) * Math.Max(-0.05f, Math.Min(1.05f, knob.X));
        Ui.Plate(g, new RectangleF(x, p, w, d), d / 2f, Look.Light ? Color.White : Look.Tx);
        if (ShowFocus) Ui.Outline(g, r, r.Height / 2f, Look.Tx, Ui.Px(1.5f));
    }
}

// ── 나란히 놓고 하나만 고르는 버튼 (Segmented control) ───────
class SegmentedControl : ChoiceControl {
    readonly string[] names;
    public SegmentedControl(string[] names, int sel) { this.names = names; Init(names.Length, sel); }
    protected override void Draw(Graphics g) {
        var r = new RectangleF(0, 0, Width - 1, Height - 1);
        float rad = Ui.Px(12), p = Ui.Px(3), c = (r.Width - p * 2) / names.Length;
        Ui.Plate(g, r, rad, Look.Fill);
        if (ShowFocus) Ui.Outline(g, r, rad, Look.Ac, Ui.Px(1.5f));
        Ui.Plate(g, new RectangleF(p + Thumb.X * c, p, c, r.Height - p * 2), rad - p, Look.Light ? Color.White : Ui.Blend(Look.Popup, Color.White, 0.15f));
        for (int i = 0; i < names.Length; i++)
            Ui.Text(g, names[i], 13.5f, i == Sel ? FontStyle.Bold : FontStyle.Regular, i == Sel ? Look.Tx : Look.Sub,
                    new RectangleF(p + i * c, 0, c, Height), StringAlignment.Center, true);
    }
}

// ── 슬라이더 (Slider) ────────────────────────────────────────
class Slider : ActionControl {
    readonly int min, max;
    int val;
    public event EventHandler Changed;
    public Slider(int min, int max, int val) { this.min = min; this.max = max; this.val = val; }
    public int Value {
        get { return val; }
        set {
            int v = Math.Max(min, Math.Min(max, value));
            if (v == val) return;
            val = v; Invalidate();
            if (Changed != null) Changed(this, EventArgs.Empty);
        }
    }
    public override void Press() {}
    void Drag(int x) { Value = min + (int)Math.Round((x - Height / 2f) / Math.Max(1, Width - Height) * (max - min)); }
    protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); if (Pressing) { Focus(); Drag(e.X); } }
    protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); if (Pressing) Drag(e.X); }
    protected override bool IsInputKey(Keys k) { return k == Keys.Left || k == Keys.Right || base.IsInputKey(k); }
    protected override void OnKeyDown(KeyEventArgs e) {
        if (e.KeyCode == Keys.Left)  Value -= 5;
        if (e.KeyCode == Keys.Right) Value += 5;
        base.OnKeyDown(e);
    }
    protected override void Draw(Graphics g) {
        float x = Height / 2f + (val - min) / (float)(max - min) * (Width - Height), th = Ui.Px(5), y = (Height - th) / 2f;
        Ui.Plate(g, new RectangleF(0, y, Width - 1, th), th / 2, Look.FillHover);
        Ui.Plate(g, new RectangleF(0, y, x, th), th / 2, Look.Ac);
        float d = Height * (0.72f + 0.08f * HoverAnim.X + 0.12f * PressAnim.X);
        Ui.Plate(g, new RectangleF(x - d / 2, (Height - d) / 2f, d, d), d / 2, Look.Ac);
        d -= Ui.Px(5);
        Ui.Plate(g, new RectangleF(x - d / 2, (Height - d) / 2f, d, d), d / 2, Look.Light ? Color.White : Look.Tx);
        if (ShowFocus) Ui.Outline(g, new RectangleF(0, 0, Width - 1, Height - 1), Height / 2f, Look.Line, Ui.Px(1));
    }
}

// ── 색 고르는 줄 (Color swatch) ──────────────────────────────
class SwatchRow : ChoiceControl {
    readonly string[] keys;
    // first = 첫 칸의 값. ""이면 테마 색을 따름, Themes.BASIC이면 흰색과 검정
    public SwatchRow(string key, string first) {
        var l = new List<string> { first };
        foreach (ColorTheme t in Themes.All) l.Add(t.Key);
        keys = l.ToArray();
        Init(keys.Length, Math.Max(0, Array.IndexOf(keys, key)));
    }
    public string Key { get { return keys[Sel]; } }
    protected override void Draw(Graphics g) {
        float c = Width / (float)keys.Length, d = Math.Min(c, Height) - Ui.Px(11), o = d + Ui.Px(8);
        Ui.Outline(g, new RectangleF((Thumb.X + 0.5f) * c - o / 2, (Height - o) / 2f, o, o), o / 2,
                   ShowFocus ? Look.Tx : Sel == 0 ? Look.Sub : Look.Paint(keys[Sel]), Ui.Px(2));
        for (int i = 0; i < keys.Length; i++) {
            var r = new RectangleF((i + 0.5f) * c - d / 2, (Height - d) / 2f, d, d);
            if (keys[i] == Themes.BASIC) {      // 반은 흰색, 반은 검정
                using (var br = new SolidBrush(Color.White))                  g.FillPie(br, r.X, r.Y, d, d, 90, 180);
                using (var br = new SolidBrush(Color.FromArgb(20, 20, 23)))   g.FillPie(br, r.X, r.Y, d, d, 270, 180);
                Ui.Outline(g, r, d / 2, Look.Sub, Math.Max(1, Ui.Px(1.4f)));
                continue;
            }
            Ui.Plate(g, r, d / 2, keys[i].Length == 0 ? Look.FillHover : Look.Paint(keys[i]));
            if (keys[i].Length == 0) Ui.Text(g, "기본", 9.5f, FontStyle.Bold, Look.Sub, r, StringAlignment.Center, true);
        }
    }
}

// 표에서 쓰는 색 점 하나 (클릭: 다음 색 / 우클릭: 이전 색)
class ColorDot : ActionControl {
    static readonly string[] Cycle = { "", "red", "orange", "yellow", "green", "blue", "indigo", "violet" };
    int i;
    public string Key { get { return Cycle[i]; } set { i = Math.Max(0, Array.IndexOf(Cycle, value)); Invalidate(); } }
    public override void Press() { i = (i + 1) % Cycle.Length; Invalidate(); }
    protected override void OnMouseUp(MouseEventArgs e) {
        if (e.Button == MouseButtons.Left)  Press();
        if (e.Button == MouseButtons.Right) i = (i + Cycle.Length - 1) % Cycle.Length;
        base.OnMouseUp(e);
    }
    protected override void Draw(Graphics g) {
        float d = Ui.Px(20) * (1 + 0.15f * HoverAnim.X - 0.2f * PressAnim.X);
        var r = new RectangleF((Width - d) / 2f, (Height - d) / 2f, d, d);
        if (i > 0) Ui.Plate(g, r, d / 2, Look.Paint(Cycle[i]));
        else       Ui.Outline(g, RectangleF.Inflate(r, -1, -1), d / 2, Look.Faint, Ui.Px(2));
        if (ShowFocus) Ui.Outline(g, new RectangleF(1, 1, Width - 3, Height - 3), Width / 2f, Look.Ac, Ui.Px(1.5f));
    }
}

// ── 설정 줄 (이름 + 현재 값 + ›), 누르면 메뉴가 열린다 (List row) ──
class SelectRow : ActionControl {
    string val = "";
    public string IconKey = "";
    public string Value { get { return val; } set { val = value; Invalidate(); } }
    protected override void Draw(Graphics g) {
        Ui.Plate(g, Squeezed(2), Ui.Px(12), Ui.Fade(Look.Fill, ShowFocus ? 1 : Enabled ? HoverAnim.X : 0));
        float pad = Ui.Px(12), a = Ui.Px(10), right = Width - pad;
        Ui.Text(g, Text, 14.5f, FontStyle.Regular, Enabled ? Look.Tx : Look.Faint, new RectangleF(pad, 0, Width * 0.4f, Height), StringAlignment.Near, false);
        Icons.DrawGlyph(g, "right", new RectangleF(right - a, (Height - a) / 2f, a, a), Look.Faint);
        right -= a + Ui.Px(8);
        float max = right - Width * 0.42f, w = Math.Min(max, Ui.Measure(val, 14, FontStyle.Regular) + Ui.Px(2));
        Ui.Text(g, val, 14, FontStyle.Regular, Enabled ? Look.Sub : Look.Faint, new RectangleF(right - max, 0, max, Height), StringAlignment.Far, false);
        if (IconKey.Length > 0) Icons.Draw(g, IconKey, new RectangleF(right - w - Ui.Px(28), (Height - Ui.Px(20)) / 2f, Ui.Px(20), Ui.Px(20)));
    }
}

// ── 글자 입력 칸 (Text field) ────────────────────────────────
// 실제 입력은 Windows 입력 상자가 맡아 한글 입력기가 그대로 동작한다
class TextField : UiControl {
    public readonly TextBox Box = new TextBox { BorderStyle = BorderStyle.None };
    protected bool Invalid;
    readonly Spring focus = new Spring(0, 340, 34), shake = new Spring(0, 900, 14);
    int home;                             // 흔들기 전 위치

    public TextField(string text, float px, FontStyle st) {
        Cursor   = Cursors.IBeam;
        Box.Text = text;
        Box.Font = Ui.Font(px, st);
        Box.GotFocus  += delegate { focus.Target = 1; Animate(); };
        Box.LostFocus += delegate { focus.Target = 0; Animate(); };
        Box.KeyDown   += delegate(object o, KeyEventArgs e) {
            if (e.KeyData == (Keys.Control | Keys.A)) { Box.SelectAll(); e.SuppressKeyPress = true; }
        };
        Controls.Add(Box);
    }
    protected virtual int RightPad { get { return 0; } }     // 오른쪽에 비워 둘 폭

    protected override void OnLook() { Tint(); }
    protected override void OnParentChanged(EventArgs e)          { base.OnParentChanged(e); Tint(); }
    protected override void OnParentBackColorChanged(EventArgs e) { base.OnParentBackColorChanged(e); Tint(); }
    // Windows 입력 상자는 반투명 색을 쓸 수 없어, 화면에 보이는 색을 계산해 넣는다
    void Tint() {
        if (Look == null) return;
        Box.BackColor = Ui.Over(Look.Fill, BackColor);
        Box.ForeColor = Look.Tx;
    }

    protected override void OnLayout(LayoutEventArgs e) {
        base.OnLayout(e);
        int pad = Ui.Px(14);
        Box.SetBounds(pad, (Height - Box.PreferredHeight) / 2, Math.Max(10, Width - pad * 2 - RightPad), Box.PreferredHeight);
    }
    protected override void OnMouseDown(MouseEventArgs e) { Box.Focus(); base.OnMouseDown(e); }
    protected override bool StepAnim(float dt) { bool a = focus.Step(dt); return base.StepAnim(dt) || a; }

    // 값이 잘못됐다고 고개를 젓듯 흔든다
    public void Shake() {
        if (shake.X == 0) home = Left;
        shake.V = Ui.Px(420);
        Animator.Run(this, "shake", delegate(float dt) { bool go = shake.Step(dt); Left = home + (int)Math.Round(shake.X); return go; });
    }

    protected override void Draw(Graphics g) {
        var r = new RectangleF(1, 1, Width - 3, Height - 3);
        Ui.Plate(g, r, Ui.Px(13), Ui.Over(Look.Fill, BackColor));
        Color c = Invalid ? Look.Red : Ui.Fade(Look.Ac, focus.X);
        if (c.A > 0) Ui.Outline(g, r, Ui.Px(13), c, Ui.Px(2));
    }
}

// ── 날짜 칸 (Date field): 직접 입력하거나 달력에서 고른다 ────
class DateField : TextField {
    int y, m, d;
    bool lunar, setting, entered;
    ToolStripDropDown drop;
    public event EventHandler Changed;
    public bool Valid { get { return !Invalid; } }
    public int  Y { get { return y; } }
    public int  M { get { return m; } }
    public int  D { get { return d; } }

    public DateField(int y, int m, int d, bool lunar) : base("", 14, FontStyle.Regular) {
        Box.MaxLength = 10;
        Box.TextChanged += delegate { if (!setting) ReadText(); };
        Box.KeyDown     += delegate(object s, KeyEventArgs e) {
            if (e.KeyCode == Keys.Down) { e.Handled = true; OpenCalendar(); }
        };
        // 처음 누르면 전체 선택: 10글자가 꽉 차 있어 선택하지 않으면 새로 쓸 수 없다
        Box.GotFocus    += delegate { entered = true; };
        Box.MouseUp     += delegate { if (entered && Box.SelectionLength == 0) Box.SelectAll(); entered = false; };
        SetDate(y, m, d, lunar);
    }
    protected override int RightPad { get { return Ui.Px(lunar ? 34 : 18); } }
    protected override void Dispose(bool x) { if (x && drop != null) { drop.Dispose(); drop = null; } base.Dispose(x); }

    public void SetDate(int y, int m, int d, bool lunar) {
        this.y = y; this.m = m; this.d = d; this.lunar = lunar;
        setting = true;
        Box.Text = string.Format(CultureInfo.InvariantCulture, "{0:0000}.{1:00}.{2:00}", y, m, d);
        setting = false;
        Invalid = !DEvent.IsValidDate(lunar, y, m, d);
        PerformLayout();
        Invalidate();
    }

    // 2026.12.23, 2026-12-23, 20261223 모두 받는다
    public static bool Parse(string s, bool lunar, out int y, out int m, out int d) {
        y = m = d = 0;
        s = s.Trim().Replace('-', '.').Replace('/', '.').TrimEnd('.');
        string[] p = s.Length == 8 && s.IndexOf('.') < 0
            ? new string[] { s.Substring(0, 4), s.Substring(4, 2), s.Substring(6, 2) } : s.Split('.');
        return p.Length == 3 && p[0].Trim().Length == 4 && int.TryParse(p[0], out y) && int.TryParse(p[1], out m) &&
               int.TryParse(p[2], out d) && DEvent.IsValidDate(lunar, y, m, d);
    }

    void ReadText() {
        int a, b, c;
        Invalid = !Parse(Box.Text, lunar, out a, out b, out c);
        if (!Invalid) { y = a; m = b; d = c; }
        Invalidate();
        if (Changed != null) Changed(this, EventArgs.Empty);
    }

    protected override void OnMouseMove(MouseEventArgs e) {
        Cursor = e.X > Box.Right ? Cursors.Hand : Cursors.IBeam;
        base.OnMouseMove(e);
    }
    protected override void OnMouseUp(MouseEventArgs e) {
        base.OnMouseUp(e);
        if (e.Button == MouseButtons.Left && e.X > Box.Right) OpenCalendar();
        else if (entered) { Box.SelectAll(); entered = false; }
    }

    public CalendarView OpenCalendar() {
        if (drop != null) drop.Dispose();
        var cal = Valid ? new CalendarView(Look, y, m, d, lunar)
                        : new CalendarView(Look, DateTime.Today.Year, DateTime.Today.Month, 1, lunar);
        drop = new DropPopup { Padding=Padding.Empty, BackColor=Look.Popup, Renderer=new FlatMenu(Look) };
        drop.Items.Add(new ToolStripControlHost(cal) { Margin=Padding.Empty, Padding=Padding.Empty, AutoSize=false, Size=cal.Size });
        ToolStripDropDown me = drop;
        cal.Picked += delegate {
            SetDate(cal.Y, cal.M, cal.D, lunar);
            if (Changed != null) Changed(this, EventArgs.Empty);
            BeginInvoke((MethodInvoker)me.Close);
        };
        cal.Cancelled += delegate { BeginInvoke((MethodInvoker)me.Close); };
        drop.Opened   += delegate { Native.RoundCorners(me, FlatMenu.Radius); cal.Focus(); };
        drop.Show(this, new Point(Width, Height + Ui.Px(6)), ToolStripDropDownDirection.BelowLeft);
        return cal;
    }

    protected override void Draw(Graphics g) {
        base.Draw(g);
        float s = Ui.Px(16), x = Width - s - Ui.Px(12);
        Icons.DrawGlyph(g, "calendar", new RectangleF(x, (Height - s) / 2f, s, s), Hovering ? Look.Ac : Look.Sub);
        if (lunar) Ui.Text(g, "음", 11.5f, FontStyle.Bold, Look.Ac, new RectangleF(x - Ui.Px(18), 0, Ui.Px(16), Height), StringAlignment.Center, false);
    }
}

// ── 달력 (Date picker) ───────────────────────────────────────
// 제목을 누르면 일 → 월 → 연도로 넓어져 생일처럼 먼 날짜도 빨리 찾는다
class CalendarView : Control {
    enum Page { Days, Months, Years }
    const int COLS = 7;

    readonly Look look;
    readonly bool lunar;
    int selY, selM, selD;                // 고른 날
    int curY, curM;                      // 보고 있는 달
    int oldY, oldM;                      // 밀려 나가는 달
    Page page = Page.Days;
    readonly Spring slide = new Spring(1, 230, 27);   // 0 = 이전 화면, 1 = 새 화면
    readonly Spring open  = new Spring(0, 320, 26);
    int dir;                             // 1 = 다음, -1 = 이전, 0 = 제자리 확대
    Point hot = new Point(-1, -1);

    public int Y { get { return selY; } }
    public int M { get { return selM; } }
    public int D { get { return selD; } }
    public event EventHandler Picked, Cancelled;

    public CalendarView(Look look, int y, int m, int d, bool lunar) {
        this.look = look; this.lunar = lunar;
        selY = curY = oldY = y; selM = curM = oldM = m; selD = d;
        BackColor = look.Popup;
        Size = new Size(Ui.Px(316), Ui.Px(lunar ? 330 : 370));
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.Selectable, true);
        open.Target = 1;
        Animator.Run(this, "open", delegate(float dt) { bool go = open.Step(dt); Invalidate(); return go; });
    }

    int MaxYear { get { return lunar ? 2050 : 2100; } }
    const int MIN_YEAR = 1900;
    int HeadH { get { return Ui.Px(54); } }
    int WeekH { get { return lunar ? 0 : Ui.Px(24); } }
    int FootH { get { return Ui.Px(44); } }
    int Pad   { get { return Ui.Px(16); } }
    RectangleF Body { get { return new RectangleF(Pad, HeadH + WeekH, Width - Pad * 2, Height - HeadH - WeekH - FootH); } }

    int DaysIn(int y, int m) { return lunar ? LunarDate.DaysInMonth(y, m) : DateTime.DaysInMonth(y, m); }
    // 1일이 놓일 칸. 한 주는 월요일부터, 음력은 요일 없이 1일부터
    int Lead(int y, int m) { return lunar ? 0 : ((int)new DateTime(y, m, 1).DayOfWeek + 6) % 7; }

    // ── 이동 ──────────────────────────────────────────────
    void Show(int y, int m, int direction) {
        if (y < MIN_YEAR || y > MaxYear) return;
        oldY = curY; oldM = curM; curY = y; curM = m; dir = direction;
        slide.Jump(0); slide.Target = 1;
        Animator.Run(this, "slide", delegate(float dt) { bool go = slide.Step(dt); Invalidate(); return go; });
    }
    public void Turn(int step) {
        if (page == Page.Days) {
            int n = curY * 12 + curM - 1 + step;
            Show(n / 12, n % 12 + 1, step);
        } else Show(Math.Max(MIN_YEAR, Math.Min(MaxYear, curY + step * (page == Page.Months ? 1 : 16))), curM, step);
    }
    void Zoom(Page p) { page = p; hot = new Point(-1, -1); Show(curY, curM, 0); }
    int FirstYear(int y) { return MIN_YEAR + (y - MIN_YEAR) / 16 * 16; }

    protected override void OnMouseWheel(MouseEventArgs e) {
        Turn(e.Delta > 0 ? -1 : 1);
        var h = e as HandledMouseEventArgs;
        if (h != null) h.Handled = true;
    }

    // ── 칸 위치 ───────────────────────────────────────────
    int GridCols { get { return page == Page.Days ? COLS : page == Page.Months ? 3 : 4; } }
    int GridRows { get { return page == Page.Days ? (lunar ? 5 : 6) : 4; } }
    RectangleF CellRect(int c, int r) {
        RectangleF b = Body;
        float w = b.Width / GridCols, h = b.Height / GridRows;
        return new RectangleF(b.X + c * w, b.Y + r * h, w, h);
    }
    Point CellAt(Point p) {
        RectangleF b = Body;
        if (!b.Contains(p)) return new Point(-1, -1);
        return new Point(Math.Min(GridCols - 1, (int)((p.X - b.X) / b.Width * GridCols)),
                         Math.Min(GridRows - 1, (int)((p.Y - b.Y) / b.Height * GridRows)));
    }
    RectangleF PrevRect  { get { float s = Ui.Px(32); return new RectangleF(Width - Pad - s * 2 - Ui.Px(4), (HeadH - s) / 2f + Ui.Px(4), s, s); } }
    RectangleF NextRect  { get { float s = Ui.Px(32); return new RectangleF(Width - Pad - s, (HeadH - s) / 2f + Ui.Px(4), s, s); } }
    RectangleF TodayRect { get { return new RectangleF(Pad, Height - FootH + Ui.Px(4), Ui.Px(64), Ui.Px(30)); } }

    protected override void OnMouseMove(MouseEventArgs e) {
        Point c = CellAt(e.Location);
        if (PrevRect.Contains(e.Location)) c = new Point(-2, 0);
        else if (NextRect.Contains(e.Location)) c = new Point(-2, 1);
        else if (TodayRect.Contains(e.Location) && !lunar) c = new Point(-2, 2);
        else if (e.Y < HeadH) c = new Point(-2, 3);
        if (c != hot) { hot = c; Cursor = c.X == -1 ? Cursors.Default : Cursors.Hand; Invalidate(); }
        base.OnMouseMove(e);
    }
    protected override void OnMouseLeave(EventArgs e) { hot = new Point(-1, -1); Invalidate(); base.OnMouseLeave(e); }

    protected override void OnMouseUp(MouseEventArgs e) {
        base.OnMouseUp(e);
        if (e.Button == MouseButtons.Left) Press(e.Location);
    }

    public void Press(Point p) {
        if (PrevRect.Contains(p)) { Turn(-1); return; }
        if (NextRect.Contains(p)) { Turn(1); return; }
        if (TodayRect.Contains(p) && !lunar) { DateTime t = DateTime.Today; Pick(t.Year, t.Month, t.Day); return; }
        if (p.Y < HeadH) { Zoom(page == Page.Days ? Page.Months : page == Page.Months ? Page.Years : Page.Days); return; }
        Point c = CellAt(p);
        if (c.X < 0) return;
        int i = c.Y * GridCols + c.X;
        if (page == Page.Days) {
            int d = i - Lead(curY, curM) + 1;
            if (d >= 1 && d <= DaysIn(curY, curM)) Pick(curY, curM, d);
        } else if (page == Page.Months) { curM = i + 1; Zoom(Page.Days); }
        else {
            int y = FirstYear(curY) + i;
            if (y <= MaxYear) { curY = y; Zoom(Page.Months); }
        }
    }

    void Pick(int y, int m, int d) {
        selY = y; selM = m; selD = d;
        if (Picked != null) Picked(this, EventArgs.Empty);
    }

    // ── 키보드: 방향키로 하루나 한 주씩, Enter로 확정 ─────
    protected override bool IsInputKey(Keys k) { return true; }
    protected override void OnKeyDown(KeyEventArgs e) {
        int step = e.KeyCode == Keys.Left ? -1 : e.KeyCode == Keys.Right ? 1 : e.KeyCode == Keys.Up ? -7 : e.KeyCode == Keys.Down ? 7 : 0;
        if (e.KeyCode == Keys.Escape && Cancelled != null) Cancelled(this, EventArgs.Empty);
        else if (e.KeyCode == Keys.Enter) Pick(selY, selM, selD);
        else if (e.KeyCode == Keys.PageUp) Turn(-1);
        else if (e.KeyCode == Keys.PageDown) Turn(1);
        else if (step != 0) {
            int y = selY, m = selM, d = selD + step;
            if (d < 1) { if (--m < 1) { m = 12; y--; } if (y >= MIN_YEAR) d += DaysIn(y, m); }
            else if (d > DaysIn(y, m)) { d -= DaysIn(y, m); if (++m > 12) { m = 1; y++; } }
            if (y >= MIN_YEAR && y <= MaxYear) {
                selY = y; selM = m; selD = d;
                if (page != Page.Days) page = Page.Days;
                if (y != curY || m != curM) Show(y, m, step); else Invalidate();
            }
        }
        base.OnKeyDown(e);
    }

    // ── 그리기 ────────────────────────────────────────────
    protected override void OnPaint(PaintEventArgs e) {
        var g = e.Graphics;
        g.Clear(BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        Ui.Outline(g, new RectangleF(0, 0, Width - 1, Height - 1), FlatMenu.Radius, look.Line, 1);
        float o = Math.Min(1, open.X);

        string title = page == Page.Days ? (lunar ? "음력 " : "") + curY + "년 " + curM + "월"
                     : page == Page.Months ? curY + "년" : FirstYear(curY) + " ~ " + Math.Min(MaxYear, FirstYear(curY) + 15);
        float tw = Ui.Measure(title, 17, FontStyle.Bold), ty = Ui.Px(4);
        if (hot == new Point(-2, 3))
            Ui.Plate(g, new RectangleF(Pad - Ui.Px(4), Ui.Px(14), tw + Ui.Px(34), Ui.Px(34)), Ui.Px(17), look.Fill);
        Ui.Text(g, title, 17, FontStyle.Bold, look.Tx, new RectangleF(Pad + Ui.Px(4), ty, tw + Ui.Px(8), HeadH), StringAlignment.Near, false);
        Icons.DrawGlyph(g, page == Page.Years ? "up" : "down", new RectangleF(Pad + tw + Ui.Px(12), HeadH / 2f + ty - Ui.Px(5), Ui.Px(10), Ui.Px(10)), look.Ac);
        Round(g, PrevRect, "left", hot == new Point(-2, 0));
        Round(g, NextRect, "right", hot == new Point(-2, 1));

        if (page == Page.Days && !lunar)
            for (int i = 0; i < 7; i++) {
                RectangleF b = Body;
                Ui.Text(g, "월화수목금토일".Substring(i, 1), 11.5f, FontStyle.Bold, i == 6 ? Ui.Fade(look.Red, 0.85f) : look.Faint,
                    new RectangleF(b.X + b.Width / 7 * i, HeadH, b.Width / 7, WeekH), StringAlignment.Center, false);
            }

        // 이전 화면은 밀려 나가고 새 화면이 들어온다
        var st = g.Save();
        g.SetClip(new RectangleF(0, HeadH + WeekH, Width, Height - HeadH - WeekH - FootH + Ui.Px(3)));
        float t = slide.X;
        if (dir != 0 && t < 0.995f) {
            DrawGrid(g, oldY, oldM, -Math.Sign(dir) * t * Width, 1 - t);
            DrawGrid(g, curY, curM, Math.Sign(dir) * (1 - t) * Width, t);
        } else {
            if (dir == 0 && t < 0.995f) {      // 연 → 월 → 일 확대
                float k = 0.86f + 0.14f * t, cx = Width / 2f, cy = Body.Y + Body.Height / 2f;
                g.TranslateTransform(cx, cy); g.ScaleTransform(k, k); g.TranslateTransform(-cx, -cy);
            }
            DrawGrid(g, curY, curM, 0, Math.Min(o, dir == 0 ? t : 1));
        }
        g.Restore(st);

        if (!lunar) {
            Ui.Plate(g, TodayRect, TodayRect.Height / 2f, hot == new Point(-2, 2) ? look.FillHover : look.Fill);
            Ui.Text(g, "오늘", 12.5f, FontStyle.Bold, look.Ac, TodayRect, StringAlignment.Center, false);
        }
        string foot = lunar ? "평달 기준" : DDayText();
        Ui.Text(g, foot, 12, FontStyle.Regular, look.Sub,
            new RectangleF(Width / 2f - Pad, Height - FootH + Ui.Px(4), Width / 2f, Ui.Px(30)), StringAlignment.Far, true);
    }

    // 가리키는 날이 며칠 남았는지 바로 보여준다
    string DDayText() {
        int y = selY, m = selM, d = selD;
        if (page == Page.Days && hot.X >= 0) {
            int n = hot.Y * COLS + hot.X - Lead(curY, curM) + 1;
            if (n >= 1 && n <= DaysIn(curY, curM)) { y = curY; m = curM; d = n; }
        }
        if (!DEvent.IsValidDate(false, y, m, d)) return "";
        int k = (new DateTime(y, m, d) - DateTime.Today).Days;
        return m + "월 " + d + "일, " + (k > 0 ? "D-" + k : k == 0 ? "오늘" : "D+" + -k);
    }

    void Round(Graphics g, RectangleF r, string glyph, bool on) {
        Ui.Plate(g, r, r.Height / 2f, on ? look.FillHover : look.Fill);
        float s = r.Height * 0.36f;
        Icons.DrawGlyph(g, glyph, new RectangleF(r.X + (r.Width - s) / 2f, r.Y + (r.Height - s) / 2f, s, s), look.Tx);
    }

    void DrawGrid(Graphics g, int y, int m, float dx, float alpha) {
        alpha = Math.Max(0, Math.Min(1, alpha));
        DateTime today = DateTime.Today;
        int n = GridCols * GridRows, lead = page == Page.Days ? Lead(y, m) : 0, days = page == Page.Days ? DaysIn(y, m) : 0;
        for (int i = 0; i < n; i++) {
            RectangleF r = CellRect(i % GridCols, i / GridCols);
            r.Offset(dx, 0);
            string s; bool sel, now;
            if (page == Page.Days) {
                int d = i - lead + 1;
                if (d < 1 || d > days) continue;
                s = d.ToString(); sel = y == selY && m == selM && d == selD;
                now = !lunar && y == today.Year && m == today.Month && d == today.Day;
            } else if (page == Page.Months) {
                if (i >= 12) break;
                s = (i + 1) + "월"; sel = y == selY && i + 1 == selM; now = y == today.Year && i + 1 == today.Month;
            } else {
                int v = FirstYear(y) + i;
                if (v > MaxYear) break;
                s = v.ToString(); sel = v == selY; now = v == today.Year;
            }
            bool over = dx == 0 && hot.X == i % GridCols && hot.Y == i / GridCols;
            float h = Math.Min(r.Height, Ui.Px(38)) - Ui.Px(2), w = page == Page.Days ? h : Math.Min(r.Width - Ui.Px(8), Ui.Px(74));
            var p = new RectangleF(r.X + (r.Width - w) / 2f, r.Y + (r.Height - h) / 2f, w, h);
            if (sel)       Ui.Plate(g, p, h / 2f, Ui.Fade(look.Paint(""), alpha));
            else if (over) Ui.Plate(g, p, h / 2f, Ui.Fade(look.FillHover, alpha));
            if (now && !sel) Ui.Outline(g, p, h / 2f, Ui.Fade(look.Ac, alpha), Ui.Px(1.6f));
            Color c = sel ? Ui.ReadableOn(look.Paint("")) : now ? look.Ac : page == Page.Days && !lunar && i % 7 == 6 ? look.Red : look.Tx;
            Ui.Text(g, s, 14, sel || now ? FontStyle.Bold : FontStyle.Regular, Ui.Fade(c, alpha), p, StringAlignment.Center, true);
        }
    }
}

// ── 메뉴 (Context menu, Dropdown menu) ───────────────────────
// 메뉴와 달력도 열려 있는 동안 작업 표시줄에 버튼이 생기지 않게 한다
class MenuPopup : ContextMenuStrip {
    protected override CreateParams CreateParams { get { return Native.HideFromTaskbar(base.CreateParams); } }
}
class DropPopup : ToolStripDropDown {
    protected override CreateParams CreateParams { get { return Native.HideFromTaskbar(base.CreateParams); } }
}

class FlatMenu : ToolStripRenderer {
    public static int Radius { get { return Ui.Px(Native.RoundsWindows ? 8 : 16); } }   // Windows 11이 깎는 모서리는 8px
    readonly Look look;
    public FlatMenu(Look look) { this.look = look; }

    public static ContextMenuStrip New(Look look) {
        var m = new MenuPopup { Renderer=new FlatMenu(look), BackColor=look.Popup, Font=Ui.Font(14, FontStyle.Regular),
                                       Padding=new Padding(Ui.Px(6)), ShowImageMargin=false, ShowCheckMargin=true };
        m.Opened += delegate { Native.RoundCorners(m, Radius); };
        return m;
    }

    public static ToolStripMenuItem Add(ContextMenuStrip m, string text, bool check, MethodInvoker action) {
        var it = new ToolStripMenuItem(text) { Checked=check, Padding=new Padding(Ui.Px(2), Ui.Px(6), Ui.Px(12), Ui.Px(6)) };
        // 메뉴가 닫힌 뒤에 실행 → 메뉴를 해제하거나 새 창을 띄워도 안전
        it.Click += delegate { m.BeginInvoke(action); };
        m.Items.Add(it);
        return it;
    }

    protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e) { e.Graphics.Clear(look.Popup); }
    protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e) {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        Ui.Outline(e.Graphics, new RectangleF(0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1), Radius, look.Line, 1);
    }
    protected override void OnRenderImageMargin(ToolStripRenderEventArgs e) {}
    protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e) {
        if (!e.Item.Selected || !e.Item.Enabled) return;
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        Ui.Plate(e.Graphics, new RectangleF(Ui.Px(1), 0, e.Item.Width - Ui.Px(3), e.Item.Height - 1), Ui.Px(10), look.Fill);
    }
    protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e) {
        using (var pen = new Pen(look.Line, Ui.Px(1)))
            e.Graphics.DrawLine(pen, Ui.Px(10), e.Item.Height / 2, e.Item.Width - Ui.Px(10), e.Item.Height / 2);
    }
    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e) {
        var mi = e.Item as ToolStripMenuItem;
        bool badge = mi != null && e.Text == mi.ShortcutKeyDisplayString;
        Color c = !e.Item.Enabled ? look.Faint : badge ? look.Sub : mi != null && mi.Checked ? look.Ac : look.Tx;
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var r = badge ? new RectangleF(e.Item.Width - Ui.Px(70), 0, Ui.Px(54), e.Item.Height)
                      : new RectangleF(e.TextRectangle.X, 0, e.Item.Width - e.TextRectangle.X, e.Item.Height);
        Ui.Text(e.Graphics, e.Text.Replace("&&", "&"), 14, mi != null && mi.Checked && !badge ? FontStyle.Bold : FontStyle.Regular, c,
                r, badge ? StringAlignment.Far : StringAlignment.Near, false);
        string icon = e.Item.Tag as string;
        float s = Ui.Px(20);
        if (icon != null) Icons.Draw(e.Graphics, icon, new RectangleF(e.Item.Width - s - Ui.Px(14), (e.Item.Height - s) / 2f, s, s));
    }
    protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e) {
        float s = Ui.Px(13);
        Rectangle r = e.ImageRectangle;
        Icons.DrawGlyph(e.Graphics, "check", new RectangleF(r.X + (r.Width - s) / 2f, (e.Item.Height - s) / 2f, s, s), look.Ac);
    }
    protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e) {
        float s = Ui.Px(9);
        Icons.DrawGlyph(e.Graphics, "right", new RectangleF(e.Item.Width - s - Ui.Px(14), (e.Item.Height - s) / 2f, s, s), look.Faint);
    }
}

// ── 부드럽게 넘기는 목록 (Smooth scroll view) ────────────────
class ScrollPane : UiControl {
    public readonly UiControl Inner = new UiControl();
    readonly Spring pos = new Spring(0, 210, 29);

    public ScrollPane() { Controls.Add(Inner); }
    protected override void OnLook() { Inner.Look = Look; }

    public void Clear() {
        while (Inner.Controls.Count > 0) Inner.Controls[0].Dispose();   // 해제하면 목록에서도 빠진다
    }
    public void SetContentHeight(int h) {
        Inner.SetBounds(0, Inner.Top, Width - Ui.Px(8), Math.Max(h, Height));
        ScrollTo(pos.Target);
    }
    public void ScrollTo(float y) {
        pos.Target = Math.Max(0, Math.Min(y, Inner.Height - Height));
        Animator.Run(this, "scroll", delegate(float dt) {
            bool go = pos.Step(dt);
            Inner.Top = -(int)Math.Round(pos.X);
            Invalidate();
            return go;
        });
    }
    // 키보드로 옮겨 간 컨트롤이 가려져 있으면 보이는 곳까지 넘긴다
    public void Reveal(Control c) {
        int pad = Ui.Px(8);
        if (c.Top - pad < pos.Target) ScrollTo(c.Top - pad);
        else if (c.Bottom + pad > pos.Target + Height) ScrollTo(c.Bottom + pad - Height);
    }
    public void ScrollBy(float d) { ScrollTo(pos.Target + d); }
    // 내용을 새로 채운 뒤 맨 위에서 살짝 올라오게 한다
    public void SlideIn() { pos.Jump(0); pos.X = -Ui.Px(18); ScrollTo(0); }

    public void Wheel(int delta) { ScrollTo(pos.Target - delta * Ui.Px(90) / 120f); }
    protected override void OnMouseWheel(MouseEventArgs e) {
        Wheel(e.Delta);
        var h = e as HandledMouseEventArgs;
        if (h != null) h.Handled = true;
    }
    protected override void Draw(Graphics g) {      // 스크롤 위치 표시 (Scroll indicator)
        if (Inner.Height <= Height) return;
        float h = Math.Max(Ui.Px(28), Height * (float)Height / Inner.Height), w = Ui.Px(4);
        float y = Math.Max(0, Math.Min(1, pos.X / (Inner.Height - Height))) * (Height - h);
        Ui.Plate(g, new RectangleF(Width - w - 1, y, w, h), w / 2, Look.Faint);
    }
}

// ── 카드 그리기 (위젯 목록과 편집 창 미리보기가 같이 쓴다) ───
enum ViewMode { Small, Medium, Large, List }

class CardPainter : IDisposable {
    readonly Dictionary<string, Bitmap> cache   = new Dictionary<string, Bitmap>();   // 카드 크기에 맞춰 자른 것
    readonly Dictionary<string, Bitmap> sources = new Dictionary<string, Bitmap>();   // 파일에서 읽은 것

    public void Dispose() { ClearCache(); }

    static void Clear(Dictionary<string, Bitmap> d) {
        foreach (Bitmap b in d.Values) if (b != null) b.Dispose();
        d.Clear();
    }
    public void ClearCache() { Clear(cache); Clear(sources); }
    public void ClearSized() { Clear(cache); }   // 카드 크기만 바뀌었을 때

    // 비율을 유지하며 칸을 꽉 채우게 자른다 (Cover fit) + 글자가 읽히게 어둡게 덮는다
    public bool Fast;      // 창 크기를 끄는 동안에는 사진을 빠르게 줄인다
    static Bitmap Cover(Bitmap src, int w, int h, bool fast) {
        var bmp = new Bitmap(w, h);
        float k  = Math.Max(w / (float)src.Width, h / (float)src.Height);
        float sw = w / k, sh = h / k;
        using (var g = Graphics.FromImage(bmp)) {
            g.InterpolationMode = fast ? InterpolationMode.Bilinear : InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode   = fast ? PixelOffsetMode.HighSpeed  : PixelOffsetMode.HighQuality;
            g.DrawImage(src, new Rectangle(0, 0, w, h),
                (src.Width - sw) / 2f, (src.Height - sh) / 2f, sw, sh, GraphicsUnit.Pixel);
            using (var lb = new LinearGradientBrush(new Rectangle(0, -1, w, h + 2), Color.FromArgb(110, 0, 0, 0), Color.FromArgb(140, 0, 0, 0), 90f)) {
                var cb = new ColorBlend(3);
                cb.Positions = new float[] { 0, 0.45f, 1 };
                cb.Colors = new Color[] { Color.FromArgb(120, 0, 0, 0), Color.FromArgb(55, 0, 0, 0), Color.FromArgb(150, 0, 0, 0) };
                lb.InterpolationColors = cb;
                g.FillRectangle(lb, 0, 0, w, h);
            }
        }
        return bmp;
    }

    Bitmap Photo(string name, int w, int h) {
        if (name.Length == 0) return null;
        string key = name + "|" + w + "|" + h;
        Bitmap b;
        if (cache.TryGetValue(key, out b)) return b;
        Bitmap src;
        if (!sources.TryGetValue(name, out src))
            sources[name] = src = ImageStore.Load(name);   // 읽지 못한 사진도 기억해 매초 다시 읽지 않는다
        cache[key] = b = src == null ? null : Cover(src, w, h, Fast);
        return b;
    }

    // photo: 아직 저장하지 않은 사진 미리보기 (없으면 ev.Image를 읽는다). k = 배율
    public void Card(Graphics g, Rectangle r, DEvent ev, DDayInfo info, Look look, float k, ViewMode view, Bitmap photo) {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float rad = 22 * k, u = k / Ui.Dpi;
        var  face = new RectangleF(r.X, r.Y, r.Width - 1, r.Height - 1);
        bool today = info.Diff == 0 && !info.CountingUp;
        Color tint = look.Tint(ev.ColorKey), fill = look.Card;
        Color name = look.Tx, sub = look.Sub, num = ev.ColorKey.Length > 0 ? tint : look.Tx;

        // 색은 급한 순서대로 진해진다: 평소에는 무채색, 7일 안쪽은 옅은 색, 당일은 꽉 찬 색
        if (info.Past)      { name = look.Sub; num = sub = look.Faint; }
        else if (today)     { fill = look.Paint(ev.ColorKey); name = num = Ui.ReadableOn(fill); sub = Color.FromArgb(205, name); }
        else if (info.Near) { fill = Ui.Blend(look.Card, look.Paint(ev.ColorKey), look.Light ? (look.ThemeKey == Themes.BASIC ? 0.14f : 0.30f) : 0.24f); num = look.TintOn(ev.ColorKey, fill); }

        Bitmap temp = photo == null ? null : Cover(photo, r.Width, r.Height, false);
        Bitmap bg   = temp ?? Photo(ev.Image, r.Width, r.Height);
        if (bg != null) {
            name = num = Color.White; sub = Color.FromArgb(215, 255, 255, 255);
            using (var gp = Ui.Rounded(face, rad))
            using (var tb = new TextureBrush(bg)) { tb.TranslateTransform(r.X, r.Y); g.FillPath(tb, gp); }
            if (info.Near) Ui.Outline(g, RectangleF.Inflate(face, -1.5f * k, -1.5f * k), rad - 1.5f * k, tint, 3 * k);
        } else Ui.Plate(g, face, rad, fill);
        if (temp != null) temp.Dispose();

        // 아이콘은 둥근 네모 배지 위에 올린다. 작은 카드에서는 배지 없이 그림만
        string date = DDayCalc.InputDateStr(ev);
        bool  big = view == ViewMode.Large;
        float pad = (big ? 22 : 16) * k, x = r.X + pad, w = r.Width - pad * 2;
        Color badge = today || bg != null ? Color.FromArgb(56, 255, 255, 255) : look.Fill;

        if (view == ViewMode.Small) {
            float ic = 28 * k;
            Icons.Draw(g, ev.Icon, new RectangleF(x, r.Y + pad, ic, ic));
            Ui.Text(g, date, 11 * u, FontStyle.Regular, sub, new RectangleF(x + ic + 6 * k, r.Y + pad, w - ic - 6 * k, 16 * k), StringAlignment.Far, true);
            Ui.Text(g, info.Sub, 11 * u, FontStyle.Regular, sub, new RectangleF(x, r.Bottom - pad - 14 * k, w, 16 * k), StringAlignment.Near, true);
            float ny = r.Bottom - pad - (info.Sub.Length > 0 ? 50 : 36) * k;
            Ui.Number(g, info.Main, 31 * u, num, new RectangleF(x - 1 * k, ny, w, 36 * k), StringAlignment.Near);
            Ui.Text(g, ev.Name, 13.5f * u, FontStyle.Bold, name, new RectangleF(x, ny - 19 * k, w, 20 * k), StringAlignment.Near, false);
            return;
        }

        float bd = (big ? 52 : 46) * k, tx = x + bd + 13 * k;
        var br = new RectangleF(x, big ? r.Y + pad : r.Y + (r.Height - bd) / 2f, bd, bd);
        Ui.Plate(g, br, bd * 0.34f, badge);
        Icons.Draw(g, ev.Icon, RectangleF.Inflate(br, -bd * 0.21f, -bd * 0.21f));

        if (big) {
            Ui.Text(g, ev.Name, 20 * u, FontStyle.Bold, name, new RectangleF(tx, br.Y + 1 * k, r.Right - pad - tx, 27 * k), StringAlignment.Near, false);
            Ui.Text(g, date, 13 * u, FontStyle.Regular, sub, new RectangleF(tx, br.Y + 29 * k, r.Right - pad - tx, 19 * k), StringAlignment.Near, true);
            float ny = r.Bottom - pad - (info.Sub.Length > 0 ? 82 : 60) * k;
            Ui.Number(g, info.Main, 56 * u, num, new RectangleF(x - 2 * k, ny, w, 62 * k), StringAlignment.Near);
            Ui.Text(g, info.Sub, 13.5f * u, FontStyle.Regular, sub, new RectangleF(x, r.Bottom - pad - 17 * k, w, 19 * k), StringAlignment.Near, true);
            return;
        }

        // 중간: 왼쪽에 이름과 날짜, 오른쪽에 숫자와 설명
        float y1 = r.Y + r.Height / 2f - 22 * k, y2 = y1 + 25 * k;
        float room = r.Right - pad - tx, subW = Math.Min(room * 0.56f, Ui.Measure(info.Sub, 11.5f * u, FontStyle.Regular) + 3 * k);
        float numW = Math.Min(room * 0.5f, 104 * k);
        Ui.Text(g, ev.Name, 15 * u, FontStyle.Bold, name, new RectangleF(tx, y1, room - numW - 6 * k, 23 * k), StringAlignment.Near, false);
        Ui.Text(g, date, 12 * u, FontStyle.Regular, sub, new RectangleF(tx, y2, room - subW - 8 * k, 18 * k), StringAlignment.Near, true);
        bool alone = info.Sub.Length == 0;
        Ui.Number(g, info.Main, (alone ? 27 : 24) * u, num, new RectangleF(r.Right - pad - numW, alone ? r.Y : y1 - 3 * k, numW, alone ? r.Height : 28 * k), StringAlignment.Far);
        Ui.Text(g, info.Sub, 11.5f * u, FontStyle.Regular, sub, new RectangleF(r.Right - pad - subW, y2, subW, 18 * k), StringAlignment.Far, true);
    }

    // 이름과 날짜가 잘리지 않는 줄 너비 (이름은 420까지)
    public static int RowWidth(List<DEvent> events, float k) {
        float max = 0;
        foreach (var ev in events) max = Math.Max(max, Math.Min(Ui.Measure(ev.Name, 14.5f * k / Ui.Dpi, FontStyle.Bold), 420 * k));
        return (int)(max + 182 * k);
    }

    // 목록 보기 한 줄
    public void Row(Graphics g, Rectangle r, DEvent ev, DDayInfo info, Look look, float k) {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        Color name = look.Tx, date = look.Sub, num = look.TintOn(ev.ColorKey, look.Bg);
        if (info.Past) { name = look.Sub; num = date = look.Faint; }
        float pad = 10 * k, ic = 40 * k, numW = 100 * k, u = k / Ui.Dpi, mid = r.Y + r.Height / 2f;
        var b = new RectangleF(r.X + pad, mid - ic / 2f, ic, ic);
        Ui.Plate(g, b, ic * 0.34f, look.Fill);
        Icons.Draw(g, ev.Icon, RectangleF.Inflate(b, -ic * 0.21f, -ic * 0.21f));
        float tx = r.X + pad + ic + 12 * k, tw = r.Right - pad - numW - 6 * k - tx;
        Ui.Text(g, ev.Name, 14.5f * u, FontStyle.Bold, name, new RectangleF(tx, mid - 20 * k, tw, 22 * k), StringAlignment.Near, false);
        Ui.Text(g, DDayCalc.InputDateStr(ev), 12 * u, FontStyle.Regular, date, new RectangleF(tx, mid + 2 * k, tw, 17 * k), StringAlignment.Near, false);
        var nr = new RectangleF(r.Right - pad - numW, r.Y, numW, r.Height);
        if (info.Diff == 0 && !info.CountingUp) {      // 당일은 꽉 찬 색, 7일 안쪽은 옅은 색 알약
            var pill = new RectangleF(nr.Right - 80 * k, mid - 15 * k, 80 * k, 30 * k);
            Color solid = look.Paint(ev.ColorKey);
            Ui.Plate(g, pill, pill.Height / 2f, solid);
            Ui.Number(g, info.Main, 16 * u, Ui.ReadableOn(solid), pill, StringAlignment.Center);
        } else if (info.Near) {
            float w = Ui.Measure(info.Main, 18 * u, FontStyle.Bold) + 22 * k;
            var pill = new RectangleF(nr.Right - w, mid - 15 * k, w, 30 * k);
            Ui.Plate(g, pill, pill.Height / 2f, look.PillOn(ev.ColorKey));
            Ui.Number(g, info.Main, 18 * u, look.TintOn(ev.ColorKey, look.PillOn(ev.ColorKey)), pill, StringAlignment.Center);
        } else Ui.Number(g, info.Main, 20 * u, num, nr, StringAlignment.Far);
    }
}

// ── 창 한 장으로 그리기 (Offscreen compositing) ──────────────
// 컨트롤마다 따로 그리면 크기가 바뀔 때 덜 그려진 모습이 잠깐씩 보인다. 새 크기의 화면 전체를
// 메모리에 먼저 그려 두고, 창 크기가 바뀌는 순간 한 번에 옮긴다 (Double buffering을 창 단위로 넓힌 것)
class WindowFrame : IDisposable {
    [DllImport("user32.dll")] static extern IntPtr GetDCEx(IntPtr h, IntPtr region, uint flags);
    [DllImport("user32.dll")] static extern int    ReleaseDC(IntPtr h, IntPtr dc);
    [DllImport("user32.dll")] static extern bool   RedrawWindow(IntPtr h, IntPtr rect, IntPtr region, uint flags);

    public static bool Moving;      // 컨트롤 자리를 옮기는 중이라 Windows가 다시 그릴 필요가 없음

    readonly Form form;
    readonly BufferedGraphicsContext context = new BufferedGraphicsContext();
    BufferedGraphics buffer;
    Size cap;
    bool ready;

    public WindowFrame(Form f) { form = f; }
    public void Dispose() { Release(); context.Dispose(); }
    public void Release() { if (buffer != null) { buffer.Dispose(); buffer = null; } cap = Size.Empty; ready = false; }

    public bool Usable { get { return Native.IsWindows && form.IsHandleCreated && form.Visible; } }

    // 컨트롤은 이미 새 자리에 있어야 한다. under = 창 바탕에 그릴 것
    public void Render(Size size, Action<Graphics> under) {
        if (buffer == null || size.Width > cap.Width || size.Height > cap.Height) {
            Release();
            Size wa = Screen.FromControl(form).WorkingArea.Size;     // 끄는 동안 다시 만들지 않게 넉넉히
            cap = new Size(Math.Max(size.Width, wa.Width), Math.Max(size.Height, wa.Height));
            context.MaximumBuffer = new Size(cap.Width + 1, cap.Height + 1);
            using (var g = Graphics.FromHwnd(form.Handle)) buffer = context.Allocate(g, new Rectangle(Point.Empty, cap));
        }
        Graphics b = buffer.Graphics;
        GraphicsState st = b.Save();
        b.SetClip(new Rectangle(Point.Empty, size));
        b.Clear(form.BackColor);
        under(b);
        for (int i = form.Controls.Count - 1; i >= 0; i--) {
            var u = form.Controls[i] as UiControl;
            if (u != null) u.Compose(b, size);
        }
        b.Restore(st);
        ready = true;
    }

    // 그려 둔 화면을 창과 컨트롤 위에 한 번에 옮긴다
    public void Present() {
        const uint DCX_CACHE = 2, RDW_VALIDATE = 8, RDW_NOERASE = 0x20, RDW_ALLCHILDREN = 0x80;
        if (!ready) return;
        ready = false;
        IntPtr dc = GetDCEx(form.Handle, IntPtr.Zero, DCX_CACHE);
        if (dc == IntPtr.Zero) { Native.RedrawNow(form); return; }
        try { buffer.Render(dc); } finally { ReleaseDC(form.Handle, dc); }
        RedrawWindow(form.Handle, IntPtr.Zero, IntPtr.Zero, RDW_VALIDATE | RDW_NOERASE | RDW_ALLCHILDREN);
    }

    // 창이 커지는 순간 Windows가 새 자리를 지우라고 부른다(WM_ERASEBKGND). 이때 칠하지 않으면 검은색으로 남는다
    public bool Erase(ref Message m) {
        if (m.Msg != 0x14 || !Native.IsWindows || m.WParam == IntPtr.Zero) return false;
        if (ready) buffer.Render(m.WParam);
        else using (var g = Graphics.FromHdc(m.WParam))
             using (var b = new SolidBrush(form.BackColor)) g.FillRectangle(b, form.ClientRectangle);
        m.Result = (IntPtr)1;
        return true;
    }
}

// ── 카드 목록 (Card grid) ────────────────────────────────────
// 카드마다 컨트롤을 만들지 않고 한 컨트롤이 전부 그린다 (Custom drawing).
// 카드 그림은 한 번 그려 보관하고, 움직일 때는 그 그림을 옮기기만 한다
class CardBoard : UiControl {
    class Item {
        public DEvent Ev; public DDayInfo Info; public string Key;
        public Rectangle Rect;          // 있어야 할 자리
        public Bitmap Face;             // 그려 둔 카드
        public readonly Spring X = new Spring(0, 210, 25), Y = new Spring(0, 210, 25), W = new Spring(0, 260, 30), H = new Spring(0, 260, 30);
        public readonly Spring Show = new Spring(0, 190, 28), Lift = new Spring(0, 380, 26);
        public void Drop() { if (Face != null) { Face.Dispose(); Face = null; } }
    }

    readonly CardPainter painter = new CardPainter();
    readonly ToolTip     tip     = new ToolTip();
    readonly List<Item>  items   = new List<Item>();
    readonly Spring      scroll  = new Spring(0, 210, 29);

    float    k = 1f;
    ViewMode view;
    int      layoutW, cols = 1, contentH, bodyH, hover = -1, press = -1;
    int      cardW, cardH;           // 지금 카드 크기
    float    zoom = 1f;              // 카드 크기에 맞춘 글자와 그림의 배율
    int      wheel;                  // 한 칸이 안 되는 휠 움직임을 모은다
    Point    downAt;
    bool     down;

    public event Action<DEvent>        CardClick;
    public event Action<DEvent, Point> CardMenu;     // 빈 곳이면 null
    public event MethodInvoker         DragStart;

    protected override void Dispose(bool disposing) {
        if (disposing) {
            foreach (Item it in items) it.Drop();
            painter.Dispose(); tip.Dispose();
        }
        base.Dispose(disposing);
    }

    int S(float v) { return (int)Math.Round(v * k); }

    // 오른쪽 끝 여백은 스크롤 표시 자리, 위아래와 왼쪽 여백은 카드가 커질 자리
    public const int GUTTER = 10, BLEED = 4;
    const int ROW_H = 54;
    int CardsWidth { get { return layoutW - S(GUTTER) - S(BLEED); } }

    public int ContentHeight { get { return contentH; } }
    public int Scroll        { get { return (int)Math.Round(scroll.Target); } }

    bool Rows { get { return view == ViewMode.List; } }
    int  Gap  { get { return Rows ? 0 : S(10); } }
    int  Pitch { get { return cardH + Gap; } }

    // 보기마다 다른 카드의 기준 크기와 한계 (배율 1 기준)
    float RefW { get { return view == ViewMode.Small ? 140 : 300; } }
    float RefH { get { return view == ViewMode.Small ? 140 : view == ViewMode.Medium ? 84 : view == ViewMode.Large ? 200 : ROW_H; } }
    float MinH { get { return view == ViewMode.Small ? 132 : view == ViewMode.Large ? 184 : RefH; } }        // 이보다 낮으면 글자가 겹친다
    float MaxZoom { get { return view == ViewMode.Small ? 2.2f : Rows ? 1.25f : 1.8f; } }                       // 카드가 커질 때 글자를 키우는 한계
    float MaxTall { get { return view == ViewMode.Small ? 1.3f : view == ViewMode.Medium ? 0.5f : 0.9f; } }    // 너비에 대한 높이의 한계

    // 카드 한 줄(목록은 세 줄)이 온전히 보이는 높이. 창은 이보다 작아지지 않는다
    public int MinBody { get { return items.Count == 0 ? S(90) : S(MinH) * (Rows ? Math.Min(3, items.Count) : 1); } }

    // events는 표시 순서대로. 이미 있던 카드는 새 자리로 미끄러지고, 새 카드는 떠오른다
    public void SetItems(List<DEvent> events, Look look, float scale, ViewMode view, DateTime now) {
        this.Look = look; this.k = scale; this.view = view;
        painter.ClearCache();
        hover = press = -1; down = false;
        var old = new List<Item>(items);
        items.Clear();
        foreach (var ev in events) {
            string key = EventStore.FormatLine(ev);
            int at = old.FindIndex(delegate(Item o) { return o.Key == key; });
            Item it = at >= 0 ? old[at] : new Item();
            if (at >= 0) old.RemoveAt(at); else it.Key = key;
            it.Drop();
            it.Ev = ev; it.Info = DDayCalc.Compute(ev, now);
            it.Lift.Jump(0);
            items.Add(it);
        }
        foreach (Item o in old) o.Drop();
        // 자리는 창 너비가 정해진 뒤 Relayout이 잡는다
    }

    // 카드 크기에 어울리는 글자 배율
    float ZoomFor(int w, int h) { return Math.Max(0.9f, Math.Min(MaxZoom, Math.Min(w / (RefW * k), h / (RefH * k)))); }

    // cols열일 때의 카드 높이. room = 보여줄 줄 수에 나눠 줄 높이
    int CardHeight(int w, int room, int lines) {
        int h = (room - Gap * (lines - 1)) / lines;
        float most = Rows ? S(RefH * MaxZoom) : Math.Min(w * MaxTall, S(RefH * MaxZoom) * 1.2f);
        return Math.Min(h, Math.Max(S(MinH), (int)most));
    }

    // 창 크기에 맞춰 열 수와 카드 크기를 정한다 (Responsive layout). 너비와 높이를 함께 본다.
    // body = 쓸 수 있는 높이 (0 = 내용에 맞춰 정함, 그때는 limit까지). 정해진 높이를 돌려준다
    int Choose(int body, int limit) {
        int n = items.Count, W = CardsWidth, gap = Gap, minH = S(MinH);
        int most = Math.Max(1, Math.Min(Math.Max(1, n), (W + gap) / (S(RefW) + gap)));
        cols = most;
        if (n == 0) { cardW = Math.Max(10, W); cardH = minH; zoom = 1; bodyH = contentH = body; return body; }

        if (body <= 0) {         // 자동 높이: 내용만큼, 넘치면 온전한 줄 수만큼만
            if (Rows) cols = 1;
            cardW = Math.Max(10, (W - gap * (cols - 1)) / cols);
            zoom  = Rows ? 1 : Math.Max(0.9f, Math.Min(1.6f, cardW / (RefW * k)));
            if (view != ViewMode.Small) zoom = Math.Min(zoom, 1.3f);
            cardH = Math.Max(minH, (int)(S(RefH) * zoom));
            int all = (n + cols - 1) / cols, show = view == ViewMode.Small ? 3 : view == ViewMode.Medium ? 5 : view == ViewMode.Large ? 2 : all;
            show  = Math.Max(1, Math.Min(Math.Min(all, show), (limit + gap) / (cardH + gap)));
            bodyH = show * Pitch - gap;
            contentH = all * Pitch - gap;
            return bodyH;
        }

        // 한 화면에 다 들어가는 배치 가운데, 카드가 가장 넓게 자리를 채우고 글자가 큰 것
        double best = 0;
        for (int c = 1; c <= most; c++) {
            int lines = (n + c - 1) / c, w = (W - gap * (c - 1)) / c;
            if ((body - gap * (lines - 1)) / lines < minH) continue;
            int h = CardHeight(w, body, lines);
            if (!Rows) w = Math.Min(w, (int)(h * (view == ViewMode.Medium ? 6 : 2.6f)));
            double filled = (lines * (h + gap) - gap) / (double)body;
            double score  = (double)w * h * n * ZoomFor(w, h) * (0.5 + 0.5 * filled);
            if (score <= best) continue;
            best = score; cols = c; cardW = w; cardH = h;
            if (Rows) break;                          // 목록은 한 줄로 다 보이면 그대로 둔다
        }
        int total;
        if (best > 0) {
            total = (n + cols - 1) / cols;
            bodyH = body;
            contentH = total * Pitch - gap;
        } else {                 // 다 안 들어가면 온전한 줄만 보이게 나누고 나머지는 넘겨 본다
            cardW = Math.Max(10, (W - gap * (cols - 1)) / cols);
            total = (n + cols - 1) / cols;
            int want = Math.Max(minH, S(RefH));       // 카드를 키우기보다 여러 개를 보여준다
            int show = Math.Max(1, Math.Min((body + gap) / (minH + gap), (int)Math.Round((body + gap) / (double)(want + gap))));
            show  = Math.Min(show, total);
            cardH = Math.Max(minH, (body - gap * (show - 1)) / show);
            bodyH = show * Pitch - gap;               // 나머지 몇 픽셀에 다음 줄이 비치지 않게
            contentH = total * Pitch - gap;
        }
        zoom = ZoomFor(cardW, cardH);
        return body;
    }

    // 카드 목록이 차지할 높이 (위아래 여백 제외)
    public int BodyHeight { get { return bodyH; } }

    // live = 창 크기를 끄는 중. 카드 크기는 바로 따라가고(그림을 늘리지 않아 글자가 선명하다),
    // 열 수가 바뀔 때만 자리를 옮겨 간다
    public int Relayout(int width, int body, int limit, bool live) {
        layoutW = width; painter.Fast = live;
        int oldCols = cols, oldPitch = Math.Max(1, Pitch), first = (int)Math.Round(scroll.Target / oldPitch) * cols;   // 맨 위에 보이던 일정
        float oldZoom = zoom;
        int used = Choose(body, limit);
        int off = S(BLEED), gap = Gap, w = cardW, h = cardH;
        if (cols != oldCols || Pitch != oldPitch) scroll.Jump(first / cols * Pitch);
        bool resized = false, follow = live && cols == oldCols;
        for (int i = 0; i < items.Count; i++) {
            Item it = items[i];
            var r = new Rectangle(off + i % cols * (w + gap), off + i / cols * (h + gap), w, h);
            if (r.Size != it.Rect.Size || zoom != oldZoom) { it.Drop(); resized = true; }
            it.Rect = r;
            if (it.Show.Target == 0) {   // 처음 나타나는 카드
                it.X.Jump(r.X); it.Y.Jump(r.Y + S(18)); it.W.Jump(w); it.H.Jump(h);
                it.Show.Jump(Math.Max(-0.5f, -0.06f * i));   // 차례로 떠오르게 (Stagger)
                it.Show.Target = 1;
            }
            if (follow) { it.X.X += r.X - it.X.Target; it.Y.X += r.Y - it.Y.Target; }
            if (live)   { it.W.Jump(w); it.H.Jump(h); }
            it.X.Target = r.X; it.Y.Target = r.Y; it.W.Target = w; it.H.Target = h;
        }
        if (resized) painter.ClearSized();
        contentH += off * 2;
        Animate();
        return used;
    }

    // 크기 조절이 끝나면 빠르게 그린 사진을 제대로 다시 그린다
    public void EndLive() {
        painter.Fast = false;
        painter.ClearSized();
        foreach (Item it in items) it.Drop();
        Invalidate();
    }

    protected override bool StepAnim(float dt) {
        bool go = base.StepAnim(dt);
        go |= scroll.Step(dt);
        foreach (Item it in items)
            go |= it.X.Step(dt) | it.Y.Step(dt) | it.W.Step(dt) | it.H.Step(dt) | it.Show.Step(dt) | it.Lift.Step(dt);
        return go;
    }

    public void ScrollTo(int y) {
        int page = Math.Max(1, Pitch);           // 줄 단위로 멈춰 카드가 잘리지 않게 한다 (Scroll snapping)
        float v = Math.Max(0, Math.Min((int)Math.Round(y / (double)page) * page, contentH - Height));
        if (v == scroll.Target) return;
        scroll.Target = v;
        Animate();
    }

    public void Wheel(int delta) {
        wheel += delta;
        int notch = wheel / 120;
        wheel -= notch * 120;
        if (notch != 0) ScrollTo((int)scroll.Target - notch * Pitch * (Rows ? 2 : 1));
    }

    // 1초마다: 남은 시간이 보이는 카드만 다시 그린다
    public void Tick(DateTime now) {
        if (Rows) return;   // 남은 시간을 보여주지 않음
        foreach (Item it in items) {
            if (!it.Info.LiveSub) continue;
            it.Info = DDayCalc.Compute(it.Ev, now);
            Rectangle r = it.Rect;
            r.Offset(0, -(int)scroll.X);
            r.Inflate(S(BLEED), S(BLEED));
            if (!r.IntersectsWith(ClientRectangle)) { it.Drop(); continue; }
            it.Drop();
            Invalidate(r);
        }
    }

    int HitTest(Point p) {
        p.Offset(0, (int)scroll.X);
        return items.FindIndex(delegate(Item it) { return it.Rect.Contains(p); });
    }

    void SetHover(int i) {
        if (i == hover) return;
        hover = i;
        for (int n = 0; n < items.Count; n++) items[n].Lift.Target = n == i ? 1 : 0;
        Cursor = i >= 0 ? Cursors.Hand : Cursors.Default;
        tip.SetToolTip(this, i >= 0 ? items[i].Ev.Name : "");
        Animate();
    }

    protected override void OnMouseLeave(EventArgs e) { SetHover(-1); base.OnMouseLeave(e); }

    protected override void OnMouseDown(MouseEventArgs e) {
        down   = e.Button == MouseButtons.Left;
        downAt = e.Location;
        press  = down ? HitTest(e.Location) : -1;
        if (press >= 0) items[press].Lift.Target = -1;   // 누르면 살짝 들어간다
        base.OnMouseDown(e);
    }

    protected override void OnMouseMove(MouseEventArgs e) {
        // 조금이라도 끌면 창 이동, 제자리에서 떼면 클릭
        if (down && (Math.Abs(e.X - downAt.X) > 4 || Math.Abs(e.Y - downAt.Y) > 4)) {
            down = false;
            Release();
            if (DragStart != null) DragStart();
        } else if (!down) SetHover(HitTest(e.Location));
        base.OnMouseMove(e);
    }

    void Release() {
        if (press >= 0 && press < items.Count) items[press].Lift.Target = press == hover ? 1 : 0;
        press = -1;
        Animate();
    }

    protected override void OnMouseUp(MouseEventArgs e) {
        int i = HitTest(e.Location);
        bool click = e.Button == MouseButtons.Left && down && i >= 0;
        down = false;
        Release();
        base.OnMouseUp(e);
        if (click && CardClick != null) CardClick(items[i].Ev);
        if (e.Button == MouseButtons.Right && CardMenu != null) CardMenu(i >= 0 ? items[i].Ev : null, e.Location);
    }

    Bitmap FaceOf(Item it) {
        if (it.Face != null) return it.Face;
        it.Face = new Bitmap(it.Rect.Width, it.Rect.Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
        using (var g = Graphics.FromImage(it.Face)) {
            var r = new Rectangle(0, 0, it.Rect.Width, it.Rect.Height);
            if (Rows) painter.Row(g, r, it.Ev, it.Info, Look, k * zoom);
            else painter.Card(g, r, it.Ev, it.Info, Look, k * zoom, view, null);
        }
        return it.Face;
    }

    protected override void Draw(Graphics g) {
        bool rows = Rows;
        // 가리킨 카드는 이웃 위로 커지므로 맨 나중에 그린다
        for (int pass = 0; pass < 2; pass++)
            for (int i = 0; i < items.Count; i++) {
                Item it = items[i];
                if ((i == hover) != (pass == 1)) continue;
                float a = Math.Max(0, Math.Min(1, it.Show.X)), grow = rows ? 0 : S(BLEED) * 0.8f * it.Lift.X;
                var r = new RectangleF(it.X.X - grow, it.Y.X - scroll.X - grow, it.W.X + grow * 2, it.H.X + grow * 2);
                if (a <= 0 || r.Bottom < 0 || r.Y > Height || r.Width < 1 || r.Height < 1) continue;
                if (rows && it.Lift.X > 0.01f)
                    Ui.Plate(g, new RectangleF(r.X, r.Y + 1, r.Width - 1, r.Height - 3), 14 * k, Ui.Fade(Look.Fill, it.Lift.X));
                // 다 커진 카드는 그림을 늘리지 않고 그 크기로 새로 그려 글자가 흐려지지 않게 한다
                if (!rows && a >= 1 && it.Lift.X == 1 && it.W.X == it.Rect.Width && it.H.X == it.Rect.Height) {
                    painter.Card(g, Rectangle.Round(r), it.Ev, it.Info, Look, k * zoom * r.Width / it.Rect.Width, view, null);
                    continue;
                }
                Bitmap f = FaceOf(it);
                bool still = a >= 1 && Math.Abs(r.Width - f.Width) < 0.5f && Math.Abs(r.Height - f.Height) < 0.5f;
                if (still) { g.DrawImageUnscaled(f, (int)Math.Round(r.X), (int)Math.Round(r.Y)); continue; }
                using (var ia = new System.Drawing.Imaging.ImageAttributes()) {
                    var cm = new System.Drawing.Imaging.ColorMatrix();
                    cm.Matrix33 = a;
                    ia.SetColorMatrix(cm);
                    g.InterpolationMode = InterpolationMode.Bilinear;
                    var pts = new PointF[] { r.Location, new PointF(r.Right, r.Y), new PointF(r.X, r.Bottom) };
                    g.DrawImage(f, pts, new RectangleF(0, 0, f.Width, f.Height), GraphicsUnit.Pixel, ia);
                }
            }
        if (contentH > Height) {   // 스크롤 위치 표시 (Scroll indicator)
            float h = Math.Max(S(28), Height * (float)Height / contentH), w = Math.Max(3, S(4));
            float y = Math.Max(0, Math.Min(1, scroll.X / (contentH - Height))) * (Height - h);
            Ui.Plate(g, new RectangleF(Width - w - 1, y, w, h), w / 2f, Look.Faint);
        }
    }
}

// ── 하위 창 공통 (Modal dialog) ──────────────────────────────
class PopupForm : Form {
    protected const int PX = 24, CTA_H = 50;      // 좌우 여백, 아래쪽 큰 버튼 높이
    protected Look look;
    protected readonly int FW;                    // 창 너비 (화면 배율 적용 전, 아래 도우미들도 같은 단위)

    protected PopupForm(string title, int width, Look look) {
        this.look = look;
        Frame = new WindowFrame(this);
        FW = width;
        AutoScaleMode   = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.None;
        Text            = AppInfo.NAME + " " + title;
        ShowInTaskbar   = false;
        TopMost         = true;
        BackColor       = look.Surface;
        KeyPreview      = true;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);

        MouseDown += DragMouseDown;
        AddText(title, 19, FontStyle.Bold, Tone.Main, PX, 22, width - PX * 2 - 40, 32);
        var x = new IconButton { Glyph="close" };
        x.Click += delegate { Close(); };
        Put(x, width - PX - 30, 21, 36, 36);
    }

    protected override CreateParams CreateParams {
        get { var cp = Native.HideFromTaskbar(base.CreateParams); cp.ClassStyle |= 0x20000; return cp; }   // 그림자 (CS_DROPSHADOW)
    }

    protected readonly WindowFrame Frame;
    protected override void Dispose(bool disposing) { if (disposing) Frame.Dispose(); base.Dispose(disposing); }
    protected override void WndProc(ref Message m) { if (Frame == null || !Frame.Erase(ref m)) base.WndProc(ref m); }

    protected override void OnKeyDown(KeyEventArgs e) {
        if (e.KeyCode == Keys.Escape) Close();
        if (e.KeyCode == Keys.Enter) {
            e.Handled = e.SuppressKeyPress = true;
            var focused = ActiveControl as ActionControl;
            // 값을 고르는 컨트롤은 Space와 방향키로 바꾼다. Enter로도 바뀌면 저장하려다 설정이 달라진다
            if (focused == null || focused is ChoiceControl || focused is ToggleSwitch || focused is Slider) Accept(); else focused.Press();
        }
        base.OnKeyDown(e);
    }
    protected virtual void Accept() {}            // Enter를 눌렀을 때 (버튼에 포커스가 있으면 그 버튼이 눌린다)

    protected void DragMouseDown(object s, MouseEventArgs e) {
        if (e.Button == MouseButtons.Left) Native.BeginMove(this);
    }

    // 휠은 마우스가 올라가 있는 목록으로 보낸다
    protected override void OnMouseWheel(MouseEventArgs e) {
        foreach (Control c in Controls) {
            var p = c as ScrollPane;
            if (p != null && p.ClientRectangle.Contains(p.PointToClient(Cursor.Position))) { p.Wheel(e.Delta); return; }
        }
        base.OnMouseWheel(e);
    }

    // ── 배치 도우미 ───────────────────────────────────────
    protected T Put<T>(T c, float x, float y, float w, float h) where T : UiControl {
        c.Look = look;
        c.SetBounds(Ui.Px(x), Ui.Px(y), Ui.Px(w), Ui.Px(h));
        Controls.Add(c);
        return c;
    }

    protected TextLabel AddText(string s, float px, FontStyle st, Tone tone, float x, float y, float w, float h) {
        var l = new TextLabel { Text=s, Px=px, Style=st, Tone=tone };
        l.MouseDown += DragMouseDown;
        return Put(l, x, y, w, h);
    }

    protected PushButton AddButton(string s, bool primary, float x, float y, float w, EventHandler click) {
        var b = new PushButton { Text=s, Primary=primary };
        b.Click += click;
        return Put(b, x, y, w, CTA_H);
    }

    // 내용 높이를 정한다. 화면에 나온 뒤에는 부드럽게 늘고 준다
    readonly Spring height = new Spring(0, 260, 30);
    protected void SetHeight(float h) {
        height.Target = Ui.Px(h);
        if (!Visible) {      // 나오기 전에 크기가 정해져야 화면 가운데에 놓을 수 있다
            height.Jump(height.Target);
            ApplyHeight();
        } else Animator.Run(this, "height", delegate(float dt) { bool go = height.Step(dt); ApplyHeight(); return go; });
    }
    void ApplyHeight() {
        ClientSize = new Size(Ui.Px(FW), (int)Math.Round(height.X));
        Native.RoundCorners(this, Ui.Px(20));
    }

    protected override void OnShown(EventArgs e) { base.OnShown(e); Native.RoundCorners(this, Ui.Px(20)); }

    // 나타날 때 살짝 떠오르며 또렷해진다
    protected override void OnLoad(EventArgs e) {
        base.OnLoad(e);
        Native.RoundCorners(this, Ui.Px(20));
        if (!Animator.Enabled) return;
        var a = new Spring(0, 320, 34) { Target=1 };
        int top = Top, rise = Ui.Px(16);
        Opacity = 0;
        Top     = top + rise;
        Animator.Run(this, "enter", delegate(float dt) {
            bool go = a.Step(dt);
            float t = go ? Math.Max(0, Math.Min(1, a.X)) : 1;
            Opacity = t;
            Top     = top + (int)Math.Round(rise * (1 - t));
            return go;
        });
    }

    // 저장 동작 공통 처리. 실패하면 알리고 false
    protected bool TrySave(MethodInvoker save) {
        try { save(); return true; }
        catch (Exception ex) { AlertForm.Tell(this, look, "저장하지 못했어요", ex.Message); return false; }
    }
}

// ── 확인과 안내 창 (Alert dialog) ────────────────────────────
class AlertForm : PopupForm {
    AlertForm(string title, string text, string ok, bool danger, bool ask, Look look) : base(title, 340, look) {
        var body = new TextLabel { Text=text, Px=14, Tone=Tone.Sub, Wrap=true };
        int w = FW - PX * 2;
        float h = body.HeightFor(Ui.Px(w)) / Ui.Dpi;
        body.MouseDown += DragMouseDown;
        Put(body, PX, 62, w, h);
        float y = 62 + h + 24, half = (w - 8) / 2f;
        if (ask) AddButton("취소", false, PX, y, half, delegate { Close(); });
        var b = AddButton(ok, true, ask ? PX + half + 8 : PX, y, ask ? half : w, delegate { Accept(); });
        b.Danger = danger;
        SetHeight(y + CTA_H + PX);
    }
    protected override void Accept() { DialogResult = DialogResult.OK; Close(); }

    static bool Show(Form owner, AlertForm f) {
        using (f) { Native.CenterOnScreenOf(f, owner); return f.ShowDialog(owner) == DialogResult.OK; }
    }
    public static bool Ask(Form owner, Look look, string title, string text, string ok) {
        return Show(owner, new AlertForm(title, text, ok, true, true, look));
    }
    public static void Tell(Form owner, Look look, string title, string text) {
        Show(owner, new AlertForm(title, text, "확인", false, false, look));
    }
}

// ── 크기를 바꿀 수 있는 하위 창 (Resizable dialog) ───────────
abstract class ResizableForm : PopupForm {
    bool ready;
    protected ResizableForm(string title, int width, Look look) : base(title, width, look) {}

    protected abstract void Arrange(Size size);       // 창 크기에 맞춰 컨트롤을 놓는다
    protected abstract void Remember(Size size);      // 끌어서 정한 크기 (화면 배율 적용 전)

    // 컨트롤을 다 만든 뒤에 부른다. 크기는 모두 화면 배율 적용 전, custom이 Empty면 기본 크기
    protected void StartSize(Size normal, Size least, Size custom) {
        ready = true;
        var wa = Screen.PrimaryScreen.WorkingArea;
        Size want = custom.IsEmpty ? normal : custom;
        MinimumSize = new Size(Ui.Px(least.Width), Ui.Px(least.Height));
        ClientSize  = new Size(Math.Min(wa.Width, Ui.Px(want.Width)), Math.Min(wa.Height, Ui.Px(want.Height)));
        Place(ClientSize);
    }

    // ── 창 크기 조절 (Resize) ─────────────────────────────
    // 테두리가 없는 창이라, 가장자리에 마우스가 오면 Windows에 테두리라고 알려 준다 (Hit test)
    protected override void WndProc(ref Message m) {
        const int WM_NCHITTEST = 0x84, WM_EXITSIZEMOVE = 0x232, WM_WINDOWPOSCHANGING = 0x46;
        base.WndProc(ref m);
        // 크기가 바뀌기 직전에 새 크기의 화면을 미리 그려 둔다
        if (m.Msg == WM_WINDOWPOSCHANGING && ready && Frame.Usable) {
            int at = IntPtr.Size * 2, flags = Marshal.ReadInt32(m.LParam, at + 16);
            var size = new Size(Marshal.ReadInt32(m.LParam, at + 8), Marshal.ReadInt32(m.LParam, at + 12));
            if ((flags & 1) == 0 && size != ClientSize && size.Width > 0) {      // SWP_NOSIZE가 아님
                Animator.CatchUp();
                Place(size);
                Frame.Render(size, delegate(Graphics g) { Ui.Grip(g, size, Ui.Dpi, look.Faint); });
            }
        }
        if (m.Msg == WM_NCHITTEST && (int)m.Result == 1) {
            long v = m.LParam.ToInt64();
            m.Result = (IntPtr)HitTest(PointToClient(new Point((short)(v & 0xFFFF), (short)((v >> 16) & 0xFFFF))));
        }
        if (m.Msg == WM_EXITSIZEMOVE) { Remember(new Size((int)Math.Round(ClientSize.Width / Ui.Dpi), (int)Math.Round(ClientSize.Height / Ui.Dpi))); Frame.Release(); Native.RedrawNow(this); }
    }

    // Windows가 정한 번호: 1 안쪽, 10 왼쪽, 11 오른쪽, 12 위, 15 아래, 13과 14와 16과 17 모서리
    int HitTest(Point p) {
        int e = Ui.Px(8), corner = Ui.Px(18), w = ClientSize.Width, h = ClientSize.Height;
        if (p.X >= w - corner && p.Y >= h - corner) return 17;
        bool l = p.X < e, r = p.X >= w - e, t = p.Y < e, b = p.Y >= h - e;
        if (!(l || r || t || b)) return 1;
        bool nl = p.X < corner, nr = p.X >= w - corner, nt = p.Y < corner;
        if (nt && nl) return 13;
        if (nt && nr) return 14;
        if (nl && p.Y >= h - corner) return 16;
        return l ? 10 : r ? 11 : t ? 12 : 15;
    }

    protected override void OnResize(EventArgs e) {
        base.OnResize(e);
        if (!ready || ClientSize.Width == 0) return;
        if (placed != ClientSize) Place(ClientSize);
        Native.RoundCorners(this, Ui.Px(20));
        if (Frame.Usable) Frame.Present(); else Native.RedrawNow(this);
    }

    protected override void OnPaint(PaintEventArgs e) {
        base.OnPaint(e);
        Ui.Grip(e.Graphics, ClientSize, Ui.Dpi, look.Faint);
    }

    Size placed;      // 지금 배치가 맞춰진 창 크기
    void Place(Size size) {
        placed = size;
        WindowFrame.Moving = Frame.Usable;
        SuspendLayout();
        try { Arrange(size); } finally { WindowFrame.Moving = false; ResumeLayout(false); }
    }
}

// ── 키워드 고르기 창 (Template picker) ───────────────────────
class TemplateForm : ResizableForm {
    // 아이콘과 이름이 있는 칸 하나. Tile = 세로 배치, 아니면 목록 한 줄
    class Cell : ActionControl {
        public EventTemplate T; public bool Tile;
        protected override void Draw(Graphics g) {
            RectangleF r = Squeezed(3);
            Ui.Plate(g, r, Ui.Px(Tile ? 18 : 14), Tile ? Ui.Mix(Look.Fill, Look.FillHover, HoverAnim.X) : Ui.Fade(Look.Fill, HoverAnim.X));
            if (ShowFocus) Ui.Outline(g, r, Ui.Px(Tile ? 18 : 14), Look.Ac, Ui.Px(2));
            if (Tile) {
                float s = Ui.Px(32) * (1 + 0.1f * HoverAnim.X);
                Icons.Draw(g, T.Icon, new RectangleF((Width - s) / 2f, Ui.Px(32) - s / 2f, s, s));
                Ui.Text(g, T.Name, 13, FontStyle.Bold, Look.Tx, new RectangleF(Ui.Px(4), Ui.Px(53), Width - Ui.Px(8), Ui.Px(22)), StringAlignment.Center, true);
            } else {
                float s = Ui.Px(26), a = Ui.Px(10);
                Icons.Draw(g, T.Icon, new RectangleF(Ui.Px(10), (Height - s) / 2f, s, s));
                Ui.Text(g, T.Name, 14.5f, FontStyle.Regular, Look.Tx, new RectangleF(Ui.Px(50), 0, Width - Ui.Px(80), Height), StringAlignment.Near, false);
                Icons.DrawGlyph(g, "right", new RectangleF(Width - Ui.Px(24), (Height - a) / 2f, a, a), Look.Faint);
            }
        }
    }

    const int TOP = 74, TILE_H = 84, CHIP_H = 32, ROW_H = 46, GAP = 8, FOOT = 18;
    public static Size Custom = Size.Empty;      // 직접 정한 창 크기 (화면 배율 적용 전, Empty = 기본)
    public EventTemplate Selected;
    readonly IconButton closeBtn;
    readonly ScrollPane list;
    readonly List<Cell> tiles = new List<Cell>();
    readonly List<ChipButton> chips = new List<ChipButton>();

    public TemplateForm(Look look) : base("어떤 날을 추가할까요?", 420, look) {
        foreach (Control c in Controls) if (c is IconButton) closeBtn = (IconButton)c;
        foreach (var t in EventTemplate.Main) tiles.Add(Put(MkCell(t, true), 0, 0, 1, 1));
        foreach (string cat in EventTemplate.Categories) {
            string key = cat;
            var chip = new ChipButton { Text=cat, Px=13 };
            chip.Click += delegate { Filter(key); };
            chips.Add(Put(chip, 0, 0, 1, CHIP_H));
        }
        list  = Put(new ScrollPane(), 0, 0, 1, 1);
        StartSize(new Size(FW, 720), new Size(360, 580), Custom);
        Filter(EventTemplate.Categories[0]);
    }

    protected override void Remember(Size s) { if (!Custom.IsEmpty || s != new Size(FW, 720)) Custom = s; }

    // 넓어지면 칸 수를 늘린다
    protected override void Arrange(Size size) {
        int w = size.Width - Ui.Px(PX) * 2, x0 = Ui.Px(PX), gap = Ui.Px(GAP), y = Ui.Px(TOP);
        closeBtn.Left = size.Width - Ui.Px(PX + 30);

        int cols = w >= Ui.Px(960) ? 9 : w >= Ui.Px(560) ? 5 : 3;
        for (int i = 0; i < tiles.Count; i++) {
            int l = i % cols * (w + gap) / cols, r = (i % cols + 1) * (w + gap) / cols - gap;
            tiles[i].SetBounds(x0 + l, y + i / cols * Ui.Px(TILE_H + GAP), r - l, Ui.Px(TILE_H));
        }
        y += (tiles.Count + cols - 1) / cols * Ui.Px(TILE_H + GAP) + Ui.Px(10);

        // 글자 너비에 맞추고, 자리가 모자라면 다음 줄로 넘긴다
        int x = 0, chipGap = Ui.Px(6);
        foreach (var chip in chips) {
            int cw = chip.FitWidth(w);
            if (x > 0 && x + cw > w) { x = 0; y += chip.Height + chipGap; }
            chip.SetBounds(x0 + x, y, cw, chip.Height);
            x += cw + chipGap;
        }
        y += Ui.Px(CHIP_H + 8);

        list.SetBounds(x0 - Ui.Px(10), y, w + Ui.Px(20), Math.Max(Ui.Px(ROW_H), size.Height - y - Ui.Px(FOOT)));
        ArrangeRows();
    }

    void ArrangeRows() {
        int w = list.Width - Ui.Px(12), cols = Math.Max(1, w / Ui.Px(270)), n = list.Inner.Controls.Count, h = Ui.Px(ROW_H);
        list.Inner.SuspendLayout();
        for (int i = 0; i < n; i++) list.Inner.Controls[i].SetBounds(i % cols * w / cols, i / cols * h, w / cols, h);
        list.Inner.ResumeLayout(false);
        list.SetContentHeight((n + cols - 1) / cols * h);
    }

    Cell MkCell(EventTemplate t, bool tile) {
        var c = new Cell { T=t, Tile=tile, Look=look };
        c.Click += delegate { Selected = t; DialogResult = DialogResult.OK; Close(); };
        return c;
    }

    void Filter(string cat) {
        foreach (var chip in chips) { chip.On = chip.Text == cat; chip.Invalidate(); }
        list.Clear();
        bool all = cat == EventTemplate.Categories[0];
        if (!all) foreach (var t in EventTemplate.Main) if (t.In(cat)) list.Inner.Controls.Add(MkCell(t, false));
        foreach (var t in EventTemplate.More) if (all || t.In(cat)) list.Inner.Controls.Add(MkCell(t, false));
        ArrangeRows();
        list.SlideIn();
    }
}

// ── 작성 화면 (Editor form) ──────────────────────────────────
class EventForm : PopupForm {
    static readonly string[] ModeNames   = { "디데이", "날짜수", "개월수", "만 나이", "생일" };
    static readonly string[] RepeatNames = { "사용 안 함", "매주", "매월", "매년" };
    static readonly int[]    AlarmDays   = { 0, 1, 3, 7, 30 };
    const int ROW_H = 42;

    // 미리보기 카드 (Live preview)
    class Preview : UiControl {
        public EventForm Owner;
        readonly CardPainter painter = new CardPainter();
        protected override void Dispose(bool d) { if (d) painter.Dispose(); base.Dispose(d); }
        protected override void Draw(Graphics g) {
            var ev = Owner.ev.Clone();
            if (ev.Name.Trim().Length == 0) ev.Name = "제목";
            // 메인 창에 놓인 모습 그대로 보이게 창 바탕색 위에 올린다
            Ui.Plate(g, new RectangleF(0, 0, Width - 1, Height - 1), Ui.Px(24), Look.Bg);
            int m = Ui.Px(12);
            painter.Card(g, new Rectangle(m, m, Width - m * 2, Height - m * 2), ev, DDayCalc.Compute(ev, DateTime.Now),
                         Look, Ui.Dpi, ViewMode.Medium, Owner.newPhoto);
        }
    }

    readonly string path;
    readonly DEvent original;      // null = 새 일정
    readonly DEvent ev;            // 편집 중인 사본
    readonly List<string> groups;
    Bitmap newPhoto;               // 새로 고른 사진 (저장할 때 파일로 만든다)

    readonly Preview preview;
    readonly TextField name;
    readonly DateField date;
    readonly ToggleSwitch lunar;
    readonly SelectRow rMode, rRepeat, rAlarm, rGroup, rIcon, rPhoto;
    readonly TextLabel dateHint;
    ContextMenuStrip menu;

    // original이 있으면 수정, 없으면 draft로 새로 만들기
    public EventForm(string path, DEvent original, DEvent draft, string dateLabel, List<string> groups, Look look)
        : base(original == null ? "일정 추가" : "일정 수정", 420, look) {
        this.path     = path;
        this.original = original;
        this.ev       = original != null ? original.Clone() : draft;
        this.groups   = groups;

        float w = FW - PX * 2, y = 68;
        preview = Put(new Preview { Owner=this }, PX, y, w, 116);
        preview.MouseDown += DragMouseDown;
        y += 126;

        name = Put(new TextField(ev.Name, 16, FontStyle.Bold), PX, y, w, 50);
        name.Box.MaxLength = 100;
        name.Box.TextChanged += delegate { ev.Name = name.Box.Text; preview.Invalidate(); };
        y += 58;

        AddText(dateLabel, 14.5f, FontStyle.Regular, Tone.Main, PX + 4, y, w - 176, 44);
        date = Put(new DateField(ev.Y, ev.M, ev.D, ev.Lunar), PX + w - 160, y, 160, 44);
        date.Changed += delegate {
            if (date.Valid) { ev.Y = date.Y; ev.M = date.M; ev.D = date.D; }
            Changed();
        };
        y += 48;

        AddText("음력", 14.5f, FontStyle.Regular, Tone.Main, PX + 4, y, 60, ROW_H);
        dateHint = AddText("", 12.5f, FontStyle.Regular, Tone.Sub, PX + 70, y, w - 70 - 62, ROW_H);
        dateHint.Align = StringAlignment.Far;
        lunar = Put(new ToggleSwitch(ev.Lunar), PX + w - 50, y + 6, 50, 30);
        lunar.Toggled += delegate { SetLunar(lunar.On); };
        y += ROW_H;

        rMode   = MkRow("세는 방법", ref y, ModeMenu);
        rRepeat = MkRow("반복",      ref y, RepeatMenu);
        rAlarm  = MkRow("알림",      ref y, AlarmMenu);
        rGroup  = MkRow("그룹",      ref y, GroupMenu);
        rIcon   = MkRow("아이콘",    ref y, IconMenu);
        rPhoto  = MkRow("배경 사진", ref y, PhotoMenu);

        AddText("색", 14.5f, FontStyle.Regular, Tone.Main, PX + 4, y, 60, ROW_H);
        var sw = Put(new SwatchRow(ev.ColorKey, ""), PX + w - 280, y + 1, 280, 40);
        sw.Changed += delegate { ev.ColorKey = sw.Key; preview.Invalidate(); };
        y += ROW_H + 16;

        if (original != null) AddButton("삭제", false, PX, y, 96, delegate { DeleteEvent(); }).Danger = true;
        else                  AddButton("취소", false, PX, y, 96, delegate { Close(); });
        AddButton("저장", true, PX + 104, y, w - 104, delegate { SaveEvent(); });
        SetHeight(y + CTA_H + PX);

        Changed();
        Shown += delegate { name.Box.Focus(); name.Box.SelectAll(); };
    }

    protected override void Dispose(bool disposing) {
        if (disposing) {
            if (menu     != null) { menu.Dispose();     menu     = null; }
            if (newPhoto != null) { newPhoto.Dispose(); newPhoto = null; }
        }
        base.Dispose(disposing);
    }

    protected override void Accept() { SaveEvent(); }

    SelectRow MkRow(string label, ref float y, Action<ContextMenuStrip> fill) {
        var r = Put(new SelectRow { Text=label }, PX - 8, y, FW - PX * 2 + 16, ROW_H);
        r.Click += delegate {
            if (menu != null) menu.Dispose();
            menu = FlatMenu.New(look);
            fill(menu);
            menu.Show(r, new Point(r.Width - Ui.Px(8), r.Height), ToolStripDropDownDirection.BelowLeft);
        };
        y += ROW_H;
        return r;
    }

    void SetLunar(bool on) {
        ev.Lunar = on;
        if (on) {
            if (ev.D > 30) ev.D = 30;      // 음력은 한 달이 최대 30일
            if (ev.Repeat == RepeatRule.Weekly || ev.Repeat == RepeatRule.Monthly) ev.Repeat = RepeatRule.None;
        }
        if (!DEvent.IsValidDate(on, ev.Y, ev.M, ev.D)) ev.D = on ? 29 : DateTime.DaysInMonth(ev.Y, ev.M);
        date.SetDate(ev.Y, ev.M, ev.D, on);
        Changed();
    }

    // ── 화면 값 갱신 ──────────────────────────────────────
    void Changed() {
        dateHint.Text = !date.Valid ? "예: 1990.05.15" : ev.Lunar ? "양력 " + DDayCalc.DateStr(ev.BaseDate) : "";
        rMode.Value     = ModeNames[(int)ev.Mode];
        rRepeat.Enabled = ev.Mode == CountMode.DDay;
        rRepeat.Value   = ev.Mode == CountMode.Birthday ? RepeatNames[(int)RepeatRule.Yearly]
                        : ev.Mode == CountMode.DDay     ? RepeatNames[(int)ev.Repeat] : RepeatNames[0];
        var parts = new List<string>();
        ev.Alarms.Sort();
        foreach (int n in ev.Alarms) parts.Add(AlarmName(n));
        rAlarm.Value  = parts.Count == 0 ? "사용 안 함" : string.Join(", ", parts.ToArray());
        rGroup.Value  = ev.Group.Length == 0 ? "없음" : ev.Group;
        rIcon.Value   = Icons.LabelOf(ev.Icon);
        rIcon.IconKey = ev.Icon;
        rPhoto.Value  = newPhoto != null || ev.Image.Length > 0 ? "사용 중" : "없음";
        preview.Invalidate();
    }

    public static string AlarmName(int n) { return n == 0 ? "당일" : n + "일 전"; }

    // ── 메뉴 ──────────────────────────────────────────────
    void ModeMenu(ContextMenuStrip m) {
        for (int i = 0; i < ModeNames.Length; i++) {
            var v = (CountMode)i;
            FlatMenu.Add(m, ModeNames[i], ev.Mode == v, delegate {
                ev.Mode = v;
                if (v != CountMode.DDay) ev.Repeat = RepeatRule.None;
                Changed();
            });
        }
    }

    void RepeatMenu(ContextMenuStrip m) {
        for (int i = 0; i < RepeatNames.Length; i++) {
            var v = (RepeatRule)i;
            if (ev.Lunar && (v == RepeatRule.Weekly || v == RepeatRule.Monthly)) continue;   // 음력은 매년만
            FlatMenu.Add(m, RepeatNames[i], ev.Repeat == v, delegate { ev.Repeat = v; Changed(); });
        }
    }

    void AlarmMenu(ContextMenuStrip m) {
        FlatMenu.Add(m, "사용 안 함", ev.Alarms.Count == 0, delegate { ev.Alarms.Clear(); Changed(); });
        foreach (int day in AlarmDays) {
            int n = day;
            FlatMenu.Add(m, AlarmName(n), ev.Alarms.Contains(n), delegate {
                if (!ev.Alarms.Remove(n)) ev.Alarms.Add(n);
                Changed();
            });
        }
    }

    void GroupMenu(ContextMenuStrip m) {
        FlatMenu.Add(m, "없음", ev.Group.Length == 0, delegate { ev.Group = ""; Changed(); });
        foreach (string name in groups) {
            string g = name;
            FlatMenu.Add(m, g.Replace("&", "&&"), ev.Group == g, delegate { ev.Group = g; Changed(); });
        }
        m.Items.Add(new ToolStripSeparator());
        FlatMenu.Add(m, "새 그룹 만들기", false, delegate {
            using (var f = new InputForm("새 그룹", "", look)) {
                Native.CenterOnScreenOf(f, this);
                if (f.ShowDialog(this) != DialogResult.OK) return;
                ev.Group = f.Value;
                if (!groups.Contains(f.Value)) groups.Add(f.Value);
                Changed();
            }
        });
    }

    void IconMenu(ContextMenuStrip m) {
        foreach (string key in Icons.Keys) {
            string k = key;
            FlatMenu.Add(m, Icons.LabelOf(k), ev.Icon == k, delegate { ev.Icon = k; Changed(); }).Tag = k;   // Tag = 메뉴에 그릴 아이콘
        }
    }

    void PhotoMenu(ContextMenuStrip m) {
        FlatMenu.Add(m, "사진 고르기", false, PickPhoto);
        FlatMenu.Add(m, "사진 없음", newPhoto == null && ev.Image.Length == 0, delegate { SetPhoto(null); });
    }

    void SetPhoto(Bitmap b) {
        if (newPhoto != null) newPhoto.Dispose();
        newPhoto = b;
        ev.Image = "";
        Changed();
    }

    void PickPhoto() {
        using (var d = new OpenFileDialog()) {
            d.Title  = "배경 사진 고르기";
            d.Filter = "사진 (*.jpg;*.jpeg;*.png;*.bmp;*.gif)|*.jpg;*.jpeg;*.png;*.bmp;*.gif";
            if (d.ShowDialog(this) != DialogResult.OK) return;
            try { SetPhoto(ImageStore.ReadScaled(d.FileName)); }
            catch (Exception) { AlertForm.Tell(this, look, "이 사진은 열 수 없어요", "JPG나 PNG 파일을 골라 주세요."); }
        }
    }

    // ── 저장 / 삭제 ───────────────────────────────────────
    void SaveEvent() {
        ev.Name = name.Box.Text.Trim();
        if (ev.Name.Length == 0) { name.Shake(); name.Box.Focus(); return; }
        if (!date.Valid) { date.Shake(); date.Box.Focus(); date.Box.SelectAll(); return; }
        bool ok = TrySave(delegate {
            string added = "";
            if (newPhoto != null) ev.Image = added = ImageStore.Add(newPhoto);
            try { EventStore.Replace(path, original, ev); }
            catch { ImageStore.DeleteIfUnused(added, new List<DEvent>()); throw; }
        });
        if (!ok) return;
        if (original != null) ImageStore.DeleteIfUnused(original.Image, EventStore.Load(path));
        DialogResult = DialogResult.OK;
        Close();
    }

    void DeleteEvent() {
        if (ConfirmDelete(this, look, path, original)) { DialogResult = DialogResult.OK; Close(); }
    }

    public static bool ConfirmDelete(Form owner, Look look, string path, DEvent target) {
        if (!AlertForm.Ask(owner, look, "일정을 삭제할까요?", "'" + target.Name + "' 일정이 목록에서 사라져요.", "삭제")) return false;
        try { EventStore.Replace(path, target, null); }
        catch (Exception ex) { AlertForm.Tell(owner, look, "삭제하지 못했어요", ex.Message); return false; }
        ImageStore.DeleteIfUnused(target.Image, EventStore.Load(path));
        return true;
    }
}

// ── 한 줄 입력 창 ────────────────────────────────────────────
class InputForm : PopupForm {
    readonly TextField field;
    public string Value { get { return EventStore.SanitizeGroup(field.Box.Text); } }

    public InputForm(string title, string value, Look look) : base(title, 320, look) {
        field = Put(new TextField(value, 15, FontStyle.Regular), PX, 70, FW - PX * 2, 50);
        field.Box.MaxLength = 20;
        AddButton("확인", true, PX, 132, FW - PX * 2, delegate { Accept(); });
        SetHeight(132 + CTA_H + PX);
        Shown += delegate { field.Box.Focus(); };
    }
    protected override void Accept() {
        if (Value.Length == 0) { field.Shake(); field.Box.Focus(); return; }
        DialogResult = DialogResult.OK;
        Close();
    }
}

// ── 그룹 관리 창 ─────────────────────────────────────────────
class GroupForm : PopupForm {
    const int ROW_H = 52, MAX_VISIBLE = 7, TOP = 72;
    class Row { public string Old; public UiControl Panel; public TextField Field; }

    readonly List<Row>  rows = new List<Row>();
    readonly ScrollPane list;
    readonly PushButton add, save;
    readonly List<DEvent> events;

    public Dictionary<string, string> Renamed = new Dictionary<string, string>();   // 예전 이름 → 새 이름, 삭제면 ""
    public List<string> Result = new List<string>();

    public GroupForm(List<string> groups, List<DEvent> events, Look look) : base("그룹 관리", 380, look) {
        this.events = events;
        float w = FW - PX * 2;
        list = Put(new ScrollPane(), PX, TOP, w + 12, ROW_H);
        add  = AddButton("그룹 추가", false, PX, 0, 120, delegate {
            AddRow(null); Relayout(); list.ScrollTo(int.MaxValue); rows[rows.Count - 1].Field.Box.Focus();
        });
        save = AddButton("저장", true, PX + 128, 0, w - 128, delegate { Commit(); });
        foreach (string g in groups) AddRow(g);
        Relayout();
    }

    void AddRow(string g) {
        var r = new Row { Old=g, Panel=new UiControl { Look=look } };
        r.Panel.Size = new Size(Ui.Px(FW - PX * 2), Ui.Px(ROW_H));
        r.Field = new TextField(g ?? "", 14.5f, FontStyle.Regular) { Look=look };
        r.Field.SetBounds(0, 0, Ui.Px(236), Ui.Px(44));
        r.Field.Box.MaxLength = 20;
        int n = g == null ? 0 : events.FindAll(delegate(DEvent e) { return e.Group == g; }).Count;
        var count = new TextLabel { Look=look, Text=n + "개", Px=13, Tone=Tone.Sub, Align=StringAlignment.Center };
        count.SetBounds(Ui.Px(240), 0, Ui.Px(52), Ui.Px(44));
        var del = new IconButton { Look=look, Glyph="close", Danger=true };
        del.SetBounds(Ui.Px(294), Ui.Px(4), Ui.Px(36), Ui.Px(36));
        // 삭제 버튼이 자기 클릭 처리 도중 해제되지 않도록 처리 후로 미룸
        del.Click += delegate {
            BeginInvoke((MethodInvoker)delegate {
                if (!rows.Remove(r)) return;
                r.Panel.Dispose();
                Relayout();
            });
        };
        r.Panel.Controls.AddRange(new Control[] { r.Field, count, del });
        rows.Add(r);
        list.Inner.Controls.Add(r.Panel);
        if (g != null) Renamed[g] = "";
    }

    void Relayout() {
        for (int i = 0; i < rows.Count; i++) rows[i].Panel.Top = i * Ui.Px(ROW_H);
        int h = Math.Min(Math.Max(rows.Count, 1), MAX_VISIBLE) * ROW_H;
        list.Height = Ui.Px(h);
        list.SetContentHeight(rows.Count * Ui.Px(ROW_H));
        add.Top = save.Top = Ui.Px(TOP + h + 8);
        SetHeight(TOP + h + 8 + CTA_H + PX);
    }

    protected override void Accept() { Commit(); }

    // 목록에서 지운 그룹의 일정은 삭제하지 않고 '그룹 없음'이 된다
    void Commit() {
        foreach (var r in rows) {
            string v = EventStore.SanitizeGroup(r.Field.Box.Text);
            if (v.Length == 0) v = r.Old ?? "";
            if (v.Length == 0) continue;
            if (r.Old != null) Renamed[r.Old] = v;
            if (!Result.Contains(v)) Result.Add(v);
        }
        DialogResult = DialogResult.OK;
        Close();
    }
}

// ── 전체 편집 창: 모든 일정을 한 표에서 고친다 (Bulk edit) ───
class EventEditorForm : PopupForm {
    class Row {
        public DEvent    Source;   // 표에 없는 값(그룹, 반복 등)은 여기서 그대로 이어받는다
        public UiControl Panel;
        public TextField Name;
        public DateField Date;
        public ColorDot  Dot;
    }

    const int ROW_H = 52, MAX_VISIBLE = 8, TOP = 96, NAME_W = 230, DATE_W = 148;

    readonly string     path, group;         // group = 새 일정이 들어갈 그룹
    readonly ScrollPane list;
    readonly List<Row>  rows = new List<Row>();
    readonly ToolTip    tip  = new ToolTip();
    readonly PushButton addBtn, saveBtn;

    public EventEditorForm(string path, string group, Look look) : base("전체 편집", 540, look) {
        this.path  = path;
        this.group = group;
        float w = FW - PX * 2;
        AddText("이름", 12.5f, FontStyle.Regular, Tone.Sub, PX + 4, 68, 100, 22);
        AddText("날짜", 12.5f, FontStyle.Regular, Tone.Sub, PX + NAME_W + 12, 68, 80, 22);
        AddText("색",   12.5f, FontStyle.Regular, Tone.Sub, PX + NAME_W + DATE_W + 16, 68, 40, 22).Align = StringAlignment.Center;
        list    = Put(new ScrollPane(), PX, TOP, w + 12, ROW_H);
        addBtn  = AddButton("일정 추가", false, PX, 0, 130, delegate {
            AddRow(NewEvent()); Relayout(); list.ScrollTo(int.MaxValue); rows[rows.Count - 1].Name.Box.Focus();
        });
        saveBtn = AddButton("저장", true, PX + 138, 0, w - 138, delegate { Save(); });

        var events = EventStore.Read(path);
        if (events.Count == 0) events.Add(NewEvent());
        foreach (var ev in events) AddRow(ev);
        Relayout();
    }

    protected override void Dispose(bool disposing) {
        if (disposing) tip.Dispose();
        base.Dispose(disposing);
    }

    DEvent NewEvent() {
        var ev = new DEvent { Group=group };
        ev.SetDate(DateTime.Today.AddDays(30));
        return ev;
    }

    void AddRow(DEvent ev) {
        var r = new Row { Source=ev, Panel=new UiControl { Look=look } };
        r.Panel.Size = new Size(Ui.Px(FW - PX * 2), Ui.Px(ROW_H));
        r.Name = new TextField(ev.Name, 14, FontStyle.Regular) { Look=look };
        r.Name.SetBounds(0, 0, Ui.Px(NAME_W), Ui.Px(44));
        r.Date = new DateField(ev.Y, ev.M, ev.D, ev.Lunar) { Look=look };
        r.Date.SetBounds(Ui.Px(NAME_W + 8), 0, Ui.Px(DATE_W), Ui.Px(44));

        r.Dot = new ColorDot { Look=look, Key=ev.ColorKey };
        r.Dot.SetBounds(Ui.Px(NAME_W + DATE_W + 18), Ui.Px(4), Ui.Px(36), Ui.Px(36));
        tip.SetToolTip(r.Dot, "클릭: 다음 색 / 우클릭: 이전 색 / 빈 원: 테마 색");

        var del = new IconButton { Look=look, Glyph="close", Danger=true };
        del.SetBounds(Ui.Px(FW - PX * 2 - 36), Ui.Px(4), Ui.Px(36), Ui.Px(36));
        tip.SetToolTip(del, "삭제");
        // 삭제 버튼이 자기 클릭 처리 도중 해제되지 않도록 처리 후로 미룸
        del.Click += delegate {
            BeginInvoke((MethodInvoker)delegate {
                if (!rows.Remove(r)) return;
                r.Panel.Dispose();
                Relayout();
            });
        };
        r.Panel.Controls.AddRange(new Control[] { r.Name, r.Date, r.Dot, del });
        rows.Add(r);
        list.Inner.Controls.Add(r.Panel);
    }

    void Relayout() {
        for (int i = 0; i < rows.Count; i++) rows[i].Panel.Top = i * Ui.Px(ROW_H);
        int h = Math.Min(Math.Max(rows.Count, 1), MAX_VISIBLE) * ROW_H;
        list.Height = Ui.Px(h);
        list.SetContentHeight(rows.Count * Ui.Px(ROW_H));
        addBtn.Top = saveBtn.Top = Ui.Px(TOP + h + 8);
        SetHeight(TOP + h + 8 + CTA_H + PX);
    }

    // 이름 칸 Enter → 저장 대신 날짜 칸으로 이동
    protected override void Accept() {
        Row r = rows.Find(delegate(Row x) { return x.Name.Box.Focused; });
        if (r == null) { Save(); return; }
        r.Date.Box.Focus();
        r.Date.Box.SelectAll();
    }

    void Save() {
        var outList = new List<DEvent>();
        foreach (var r in rows) {
            string nm = r.Name.Box.Text.Trim();
            if (nm.Length == 0) continue;   // 이름 없는 행은 무시
            if (!r.Date.Valid) {            // 잘못 적은 날짜는 버리지 않고 그 자리로 데려간다
                list.ScrollTo(r.Panel.Top);
                r.Date.Shake(); r.Date.Box.Focus(); r.Date.Box.SelectAll();
                return;
            }
            DEvent ev = r.Source.Clone();
            ev.Name = nm; ev.ColorKey = r.Dot.Key;
            ev.Y = r.Date.Y; ev.M = r.Date.M; ev.D = r.Date.D;
            outList.Add(ev);
        }
        var before = EventStore.Load(path);
        if (!TrySave(delegate { EventStore.Save(path, outList); })) return;
        foreach (var ev in before) ImageStore.DeleteIfUnused(ev.Image, outList);
        DialogResult = DialogResult.OK;
        Close();
    }
}

// ── 설정 창 ──────────────────────────────────────────────────
class SettingsForm : ResizableForm {
    const int ROW_H = 39, HINT_H = 21, TOP = 64, INFO_H = 24, WIDE = 660;
    const int IN = 12;                           // 목록 왼쪽 끝에서 내용까지 (선택 고리가 잘리지 않을 자리)
    public static Size Custom = Size.Empty;      // 직접 정한 창 크기 (화면 배율 적용 전, Empty = 기본)

    // 왼쪽에 이름, 오른쪽에 컨트롤이 있는 한 줄. Hint는 그 아래 작은 설명
    class Row { public TextLabel Name, Hint, Value; public UiControl Ctl; public int W, H; }

    readonly List<Row>       rows = new List<Row>();
    readonly List<TextLabel> info = new List<TextLabel>();      // 이름과 값이 번갈아 나온다
    readonly ScrollPane list = new ScrollPane();
    readonly IconButton closeBtn;
    readonly UiControl  band;                    // 설정과 앱 정보를 나누는 띠
    readonly TextLabel  head, purpose;
    readonly PushButton about, save;
    readonly MethodInvoker apply;

    class Band : UiControl { protected override void Draw(Graphics g) { Ui.Plate(g, new RectangleF(0, 0, Width, Height), Height / 2f, Look.Fill); } }

    public SettingsForm(DDayForm parent, int curOpacity, bool curTopMost, bool curSort, bool curToTray, ColorMode curMode, Look look, string exePath)
        : base("설정", 400, look) {
        foreach (Control c in Controls) if (c is IconButton) closeBtn = (IconButton)c;
        Put(list, 0, 0, 1, 1);
        bool light = look.Light;

        var color = AddRow("테마 색", new SwatchRow(look.ThemeKey, Themes.BASIC), 272, 40, null);
        // 순서는 ColorMode와 같다 (다크, 라이트, 자동)
        var mode  = AddRow("화면 모드", new SegmentedControl(new string[] { "다크", "라이트", "자동" }, (int)curMode), 210, 36, "자동은 Windows의 밝게, 어둡게를 따라가요");

        // 고르는 즉시 이 창의 색으로 미리 보여준다 (Live preview)
        EventHandler preview = delegate {
            light = SystemTheme.IsLight((ColorMode)mode.Selected, light);
            Restyle(new Look(color.Key, light));
        };
        color.Changed += preview;
        mode.Changed  += preview;

        var opacity = AddRow("투명도", new Slider(40, 100, curOpacity), 154, 24, null);
        var pct = rows[rows.Count - 1].Value = In(new TextLabel { Text=curOpacity + "%", Px=14, Style=FontStyle.Bold, Align=StringAlignment.Far });
        opacity.Changed += delegate { pct.Text = opacity.Value + "%"; };

        var bar   = AddRow("작업 표시줄에도 표시", new ToggleSwitch(parent.OnTaskbar), 50, 30, null);
        var auto  = AddRow("Windows 시작할 때 자동 실행", new ToggleSwitch(AutoStart.IsEnabled()), 50, 30, null);
        var close = AddRow("× 버튼을 누르면", new SegmentedControl(new string[] { "완전 종료", "백그라운드 유지" }, curToTray ? 1 : 0), 232, 36, "");
        var hint  = rows[rows.Count - 1].Hint;
        EventHandler explain = delegate {
            hint.Text = close.Selected == 1 ? "창만 숨기고, 트레이 아이콘을 누르면 다시 나와요" : "프로그램을 끝내요. 알림도 오지 않아요";
        };
        close.Changed += explain;
        explain(null, EventArgs.Empty);
        var top  = AddRow("항상 위 표시", new ToggleSwitch(curTopMost), 50, 30, null);
        var sort = AddRow("날짜순 정렬",  new ToggleSwitch(curSort),    50, 30, null);
        auto.Toggled += delegate {
            if (!auto.On) { AutoStart.Disable(); return; }
            if (AutoStart.Enable(exePath)) return;
            auto.On = false;
            AlertForm.Tell(this, this.look, "자동 시작을 켜지 못했어요", "경로: " + exePath);
        };

        band    = In(new Band());
        head    = Label("앱 정보", 13, FontStyle.Bold, Tone.Main);
        purpose = Label(AppInfo.PURPOSE, 13, FontStyle.Regular, Tone.Main);
        AddInfo("앱 이름",  AppInfo.NAME);
        AddInfo("버전",     AppInfo.VERSION);
        AddInfo("업데이트", AppInfo.RELEASE_DATE);
        AddInfo("제작",     AppInfo.COPYRIGHT);
        AddInfo("개발",     AppInfo.BUILT_WITH);
        about = In(new PushButton { Text="앱 정보와 개발 기록" });
        about.Click += delegate {
            using (var f = new AboutForm(this.look)) { Native.CenterOnScreenOf(f, this); f.ShowDialog(this); }
        };

        apply = delegate {
            parent.OnTaskbar = bar.On;
            parent.ApplySettings(color.Key, opacity.Value, top.On, sort.On, close.Selected == 1, (ColorMode)mode.Selected);
            Close();
        };
        save = AddButton("적용", true, PX, 0, 1, delegate { apply(); });
        StartSize(new Size(FW, 795), new Size(FW, 420), Custom);
    }

    protected override void Accept() { apply(); }
    protected override void Remember(Size s) { if (!Custom.IsEmpty || s != new Size(FW, 795)) Custom = s; }

    // ── 만들기. 자리는 Arrange가 정한다 ───────────────────
    T In<T>(T c) where T : UiControl {
        c.Look = look;
        list.Inner.Controls.Add(c);
        if (c is ActionControl) c.GotFocus += delegate { list.Reveal(c); };
        return c;
    }
    TextLabel Label(string s, float px, FontStyle st, Tone tone) {
        var l = In(new TextLabel { Text=s, Px=px, Style=st, Tone=tone });
        l.MouseDown += DragMouseDown;
        return l;
    }
    T AddRow<T>(string name, T ctl, int w, int h, string hint) where T : UiControl {
        var r = new Row { Name=Label(name, 14.5f, FontStyle.Regular, Tone.Main), Ctl=In(ctl), W=w, H=h };
        if (hint != null) { r.Hint = Label(hint, 12, FontStyle.Regular, Tone.Sub); r.Hint.Align = StringAlignment.Far; }
        rows.Add(r);
        return ctl;
    }
    void AddInfo(string key, string value) {
        info.Add(Label(key,   13, FontStyle.Regular, Tone.Sub));
        info.Add(Label(value, 13, FontStyle.Regular, Tone.Main));
    }

    // 높이가 모자라면 넘겨 보고(Scroll), 넓으면 앱 정보를 오른쪽 단으로 옮긴다 (Two-column layout)
    protected override void Arrange(Size size) {
        int m = Ui.Px(PX), all = size.Width - m * 2, foot = size.Height - m - Ui.Px(CTA_H);
        closeBtn.Left = size.Width - Ui.Px(PX + 30);
        save.SetBounds(m, foot, all, Ui.Px(CTA_H));
        list.SetBounds(m - Ui.Px(IN), Ui.Px(TOP), all + Ui.Px(IN + 14), foot - Ui.Px(TOP + 8));

        bool two = all >= Ui.Px(WIDE);
        int  gap = Ui.Px(40), x = Ui.Px(IN), w = two ? (all - gap) / 2 : all, y = Ui.Px(6), h = Ui.Px(ROW_H);
        foreach (Row r in rows) {
            int valueW = r.Value == null ? 0 : Ui.Px(56);
            int nameW  = (int)Math.Ceiling(Ui.Measure(r.Name.Text, r.Name.Px, r.Name.Style)) + Ui.Px(6);
            int want   = r.Ctl is Slider ? Math.Min(Ui.Px(300), w - nameW - valueW - Ui.Px(60)) : Ui.Px(r.W);     // 막대는 창을 따라 길어진다
            int cw = Math.Max(Ui.Px(40), Math.Min(want, w - nameW - valueW - Ui.Px(4))), ch = Ui.Px(r.H), rh = Math.Max(h, ch);
            r.Name.SetBounds(x, y, nameW, r.Hint == null ? h : h - Ui.Px(2));
            r.Ctl.SetBounds(x + w - valueW - cw, y + (rh - ch) / 2, cw, ch);
            if (r.Value != null) r.Value.SetBounds(x + w - Ui.Px(48), y, Ui.Px(48), h);
            y += rh + (r.Ctl is SwatchRow ? Ui.Px(4) : 0);
            if (r.Hint != null) { r.Hint.SetBounds(x, y - Ui.Px(2), w, Ui.Px(20)); y += Ui.Px(HINT_H); }
        }
        int left = y;
        band.Visible = !two;
        if (two) { x += w + gap; y = Ui.Px(12); }
        else     { band.SetBounds(x, y + Ui.Px(16), w, Ui.Px(2)); y += Ui.Px(38); }
        head.SetBounds(x, y, w, Ui.Px(INFO_H));    y += Ui.Px(27);
        purpose.SetBounds(x, y, w, Ui.Px(INFO_H)); y += Ui.Px(26);
        for (int i = 0; i < info.Count; i += 2) {
            info[i].SetBounds(x, y, Ui.Px(76), Ui.Px(INFO_H));
            info[i + 1].SetBounds(x + Ui.Px(80), y, w - Ui.Px(80), Ui.Px(INFO_H));
            y += Ui.Px(INFO_H);
        }
        y += Ui.Px(12);
        about.SetBounds(x, y, w, Ui.Px(CTA_H));
        list.SetContentHeight(Math.Max(left, y + Ui.Px(CTA_H)));
    }

    void Restyle(Look l) {
        look      = l;
        BackColor = l.Surface;
        foreach (Control c in Controls) { var u = c as UiControl; if (u != null) u.Look = l; }
        foreach (Control c in list.Inner.Controls) ((UiControl)c).Look = l;
        Invalidate();
    }
}

// ── 앱 정보와 개발 기록 창 (About dialog) ────────────────────
class AboutForm : PopupForm {
    const int TOP = 124, LIST_H = 500;

    // 제목, 날짜, 여러 줄 글이나 항목으로 된 한 덩어리. 너비에 맞춰 줄을 바꾸고 높이는 내용이 정한다
    class Section : UiControl {
        class Line { public string Text; public float X, Y; public bool First, Last; }
        const float PX_TEXT = 13.5f, LINE_H = 21;
        readonly string title, note;
        readonly bool bullets;                  // 항목마다 앞에 점을 찍는다
        readonly List<Line> lines = new List<Line>();
        public string Link;                     // 누르면 열 주소. 마지막 글을 강조색으로 그린다

        public Section(string title, string note, string[] texts, bool bullets, int width) {
            this.title = title; this.note = note; this.bullets = bullets;
            float x = bullets ? Ui.Px(14) : 0, y = Ui.Px(29);
            for (int i = 0; i < texts.Length; i++) {
                bool first = true;
                foreach (string part in Break(texts[i], width - x)) {
                    lines.Add(new Line { Text=part, X=x, Y=y, First=first, Last=i == texts.Length - 1 });
                    first = false;
                    y += Ui.Px(LINE_H);
                }
                y += Ui.Px(4);
            }
            Size = new Size(width, (int)y + Ui.Px(20));
        }

        // 낱말 사이에서 줄을 바꾼다 (Word wrap). 한 줄보다 긴 낱말만 중간에서 자른다
        static List<string> Break(string text, float width) {
            var all = new List<string>();
            string line = "";
            foreach (string word in text.Split(' ')) {
                string next = line.Length == 0 ? word : line + " " + word;
                if (Fits(next, width)) { line = next; continue; }
                if (line.Length > 0) all.Add(line);
                line = word;
                while (line.Length > 1 && !Fits(line, width)) {
                    int n = line.Length - 1;
                    while (n > 1 && !Fits(line.Substring(0, n), width)) n--;
                    all.Add(line.Substring(0, n));
                    line = line.Substring(n);
                }
            }
            all.Add(line);
            return all;
        }
        static bool Fits(string s, float width) { return Ui.Measure(s, PX_TEXT, FontStyle.Regular) <= width - 2; }

        bool OnLink(Point p) {
            return Link != null && lines.Exists(delegate(Line l) { return l.Last && p.Y >= l.Y && p.Y < l.Y + Ui.Px(LINE_H) && p.X < l.X + Ui.Measure(l.Text, PX_TEXT, FontStyle.Regular); });
        }
        protected override void OnMouseMove(MouseEventArgs e) { Cursor = OnLink(e.Location) ? Cursors.Hand : Cursors.Default; base.OnMouseMove(e); }
        protected override void OnMouseClick(MouseEventArgs e) {
            if (e.Button == MouseButtons.Left && OnLink(e.Location)) try { System.Diagnostics.Process.Start(Link); } catch {}
            base.OnMouseClick(e);
        }

        protected override void Draw(Graphics g) {
            float w = Ui.Measure(title, 15, FontStyle.Bold) + Ui.Px(8);
            Ui.Text(g, title, 15, FontStyle.Bold, Look.Tx, new RectangleF(0, 0, Width, Ui.Px(24)), StringAlignment.Near, false);
            Ui.Text(g, note, 12.5f, FontStyle.Regular, Look.Sub, new RectangleF(w, 0, Width - w, Ui.Px(25)), StringAlignment.Near, true);
            foreach (Line l in lines) {
                if (bullets && l.First) Ui.Plate(g, new RectangleF(Ui.Px(2), l.Y + Ui.Px(LINE_H) / 2f - Ui.Px(2), Ui.Px(4), Ui.Px(4)), Ui.Px(2), Look.Faint);
                Ui.Text(g, l.Text, PX_TEXT, FontStyle.Regular, Link != null && l.Last ? Look.Ac : Look.Tx,
                        new RectangleF(l.X, l.Y, Width - l.X, Ui.Px(LINE_H)), StringAlignment.Near, false);
            }
        }
    }

    readonly ScrollPane list;

    public AboutForm(Look look) : base("앱 정보와 개발 기록", 460, look) {
        float w = FW - PX * 2;
        var tab = Put(new SegmentedControl(new string[] { "앱 정보", "개발 기록" }, 0), PX, 72, w, 38);
        list = Put(new ScrollPane(), PX, TOP, w + 12, LIST_H);
        tab.Changed += delegate { Fill(tab.Selected == 1); };
        AddButton("확인", true, PX, TOP + LIST_H + 14, w, delegate { Close(); });
        SetHeight(TOP + LIST_H + 14 + CTA_H + PX);
        Fill(false);
    }

    void Fill(bool history) {
        list.Clear();
        if (history) foreach (var r in DevLog.Load()) Add(r.Title, r.Date, true, r.Items.ToArray());
        else {
            Add("만든 사람", "", false, AppInfo.AUTHOR, AppInfo.COPYRIGHT);
            Add("만든 이유", "", false, AppInfo.REASON, AppInfo.PURPOSE);
            Add("만든 툴", "지금 버전", true,
                "Claude: 대화하면서 함께 개발",
                "C# 5, Windows Forms: 프로그래밍 언어와 화면을 만드는 도구 (UI framework)",
                ".NET Framework 4: Windows에 들어 있는 실행 환경 (Runtime)과 컴파일러 csc.exe",
                "GitHub: 소스 코드와 변경 기록 보관",
                "외부 라이브러리 (Library)는 쓰지 않음");
            Add("만든 툴", "2024년 첫 버전", true, "Electron, Node.js", "HTML, CSS, JavaScript", "Perplexity의 도움을 받음");
            Add("앱", "", false, AppInfo.NAME + " " + AppInfo.VERSION + " (" + AppInfo.RELEASE_DATE + ")", "MIT License");
            Add("소스 코드", "", false, AppInfo.REPO_LABEL).Link = AppInfo.REPO_URL;
        }
        int y = 0;
        foreach (Control c in list.Inner.Controls) { c.Top = y; y += c.Height; }
        list.SetContentHeight(y);
        list.SlideIn();
    }

    Section Add(string title, string note, bool bullets, params string[] lines) {
        var s = new Section(title, note, lines, bullets, Ui.Px(FW - PX * 2 - 6)) { Look=look };
        list.Inner.Controls.Add(s);
        return s;
    }

    protected override void Accept() { Close(); }

    // 방향키는 포커스를 옮기는 데 먼저 쓰이므로 그 앞에서 받는다
    protected override bool ProcessCmdKey(ref Message msg, Keys key) {
        int page = list.Height - Ui.Px(40), line = Ui.Px(60);
        switch (key) {
            case Keys.PageDown: list.ScrollBy(page);           return true;
            case Keys.PageUp:   list.ScrollBy(-page);          return true;
            case Keys.Down:     list.ScrollBy(line);           return true;
            case Keys.Up:       list.ScrollBy(-line);          return true;
            case Keys.Home:     list.ScrollTo(0);              return true;
            case Keys.End:      list.ScrollTo(int.MaxValue);   return true;
        }
        return base.ProcessCmdKey(ref msg, key);
    }
}

// ── 개발 기록 ────────────────────────────────────────────────
// 실행 파일 안에 넣어 둔 CHANGELOG.md를 읽는다 (Embedded resource). 기록을 한 곳에만 적기 위해서다
class DevLog {
    public string Title, Date = "";
    public readonly List<string> Items = new List<string>();

    public static List<DevLog> Load() {
        using (var s = typeof(DevLog).Assembly.GetManifestResourceStream("CHANGELOG.md")) {
            if (s != null) using (var r = new StreamReader(s, Encoding.UTF8)) return Parse(r.ReadToEnd());
        }
        var none = new DevLog { Title="기록을 찾지 못했어요" };
        none.Items.Add("CHANGELOG.md 없이 만든 실행 파일이에요. " + AppInfo.REPO_LABEL + " 에서 볼 수 있어요");
        return new List<DevLog> { none };
    }

    // "## 제목 (날짜)" 아래에 "- 항목"이 이어지는 형식
    public static List<DevLog> Parse(string text) {
        var all = new List<DevLog>();
        foreach (string raw in text.Split('\n')) {
            string line = raw.Trim().Replace("`", "");
            if (line.StartsWith("## ")) {
                var log = new DevLog { Title=line.Substring(3) };
                int at = log.Title.LastIndexOf(" (");
                if (at > 0 && log.Title.EndsWith(")")) {
                    log.Date  = log.Title.Substring(at + 2, log.Title.Length - at - 3);
                    log.Title = log.Title.Substring(0, at);
                }
                all.Add(log);
            } else if (line.StartsWith("- ") && all.Count > 0) all[all.Count - 1].Items.Add(line.Substring(2));
        }
        return all;
    }
}

// ── 메인 진입점 ──────────────────────────────────────────────
static class Program {
    [STAThread]
    static void Main() {
        Native.SetDpiAware();   // 창을 만들기 전에 불러야 한다
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        using (var one = new SingleInstance(Application.ExecutablePath)) {
            if (!one.IsFirst) { one.Signal(); return; }     // 이미 켜져 있으면 그 창을 앞으로 부르고 끝낸다
            var form = new DDayForm();
            one.Listen(form, form.ShowWidget);
            Application.Run(form);
        }
    }
}

// ── 중복 실행 방지 (Single instance) ─────────────────────────
// 창을 숨겨 둔 채 exe를 다시 실행해도 두 개가 뜨지 않게 한다. 폴더가 다르면 다른 앱으로 본다
class SingleInstance : IDisposable {
    readonly System.Threading.EventWaitHandle signal;
    System.Threading.RegisteredWaitHandle wait;
    public readonly bool IsFirst;

    public SingleInstance(string exePath) {
        uint h = 2166136261;                                // 경로로 만든 이름 (FNV-1a hash)
        foreach (char c in exePath.ToLowerInvariant()) h = unchecked((h ^ c) * 16777619);
        signal = new System.Threading.EventWaitHandle(false, System.Threading.EventResetMode.AutoReset,
                                                      "D-Day_Desk_" + h.ToString("x8"), out IsFirst);
    }
    public void Signal() { Native.AllowForeground(); signal.Set(); }

    public void Listen(Control target, MethodInvoker action) {
        wait = System.Threading.ThreadPool.RegisterWaitForSingleObject(signal, delegate {
            try { if (target.IsHandleCreated) target.BeginInvoke(action); }
            catch (InvalidOperationException) {}            // 막 종료되는 중
        }, null, -1, false);
    }
    public void Dispose() {
        if (wait != null) wait.Unregister(null);
        signal.Close();
    }
}

// ── 앱 정보 ──────────────────────────────────────────────────
static class AppInfo {
    public const string NAME         = "D-Day Desk";
    public const string TAGLINE      = "PC 바탕화면용 디데이 앱";
    public const string VERSION      = "v9.2";
    public const string RELEASE_DATE = "2026.12.25";
    public const string PURPOSE      = "PC 바탕화면에 중요한 디데이를 표시하는 앱";
    public const string AUTHOR       = "김민수 (GitHub binarycraft01)";
    public const string REASON       = "컴퓨터를 켜면 중요한 일정들 D-day가 나왔으면 좋겠어서 이런거 지원하는 프로그램(유료라도 살 의향이 있었건만...)을 찾았으나 없어서 그냥 만들었음.";
    public const string COPYRIGHT    = "© 2026 김민수";
    public const string BUILT_WITH   = "Built with Claude";
    public const string REPO_URL     = "https://github.com/binarycraft01/d-day-app";
    public const string REPO_LABEL   = "github.com/binarycraft01/d-day-app";
}

// ── 공용 Win32 ───────────────────────────────────────────────
static class Native {
    [DllImport("user32.dll")] public static extern bool ReleaseCapture();
    [DllImport("user32.dll")] public static extern int  SendMessage(IntPtr h, int msg, int w, int l);

    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] static extern bool SystemParametersInfo(uint action, uint param, ref int value, uint flags);
    [DllImport("dwmapi.dll")] static extern int  DwmSetWindowAttribute(IntPtr h, int attr, ref int value, int size);

    public static readonly bool IsWindows = Environment.OSVersion.Platform == PlatformID.Win32NT;

    public static bool RoundsWindows { get; private set; }     // 창 관리자가 모서리를 깎아 주는지

    // 방금 실행된 앱이 가진 '맨 앞으로 나올 권한'을 다른 프로세스에 넘긴다
    [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(int processId);
    public static void AllowForeground() { if (IsWindows) AllowSetForegroundWindow(-1); }

    public static void SetDpiAware() { if (IsWindows) SetProcessDPIAware(); }

    // Windows 접근성 설정의 '애니메이션 효과'
    public static bool AnimationsAllowed() {
        int on = 1;
        if (IsWindows) SystemParametersInfo(0x1042, 0, ref on, 0);
        return on != 0;
    }

    // Windows 11은 창 관리자가 모서리를 매끈하게 깎고 그림자를 단다. 그 이전은 창 모양(Region)을 자른다
    public static void RoundCorners(Control c, int radius) {
        if (IsWindows) {
            if (!c.IsHandleCreated) return;      // 핸들이 생길 때 다시 부른다
            try {
                int round = radius > 0 ? 2 : 1;       // 2 둥글게, 1 각지게
                if (DwmSetWindowAttribute(c.Handle, 33, ref round, 4) == 0) { RoundsWindows = true; return; }
            } catch (DllNotFoundException) {} catch (EntryPointNotFoundException) {}
        }
        var old = c.Region;
        if (radius <= 0) c.Region = null;
        else using (var gp = Ui.Rounded(new RectangleF(0, 0, c.Width, c.Height), radius)) c.Region = new Region(gp);
        if (old != null) old.Dispose();
    }

    [DllImport("user32.dll")] static extern bool RedrawWindow(IntPtr h, IntPtr rect, IntPtr region, uint flags);

    // 창과 안쪽 컨트롤을 지금 바로 다 그린다. 미루면(WM_PAINT) 창만 먼저 커져 빈 자리가 보인다
    public static void RedrawNow(Control c) {
        if (!c.IsHandleCreated || !c.Visible) { c.Invalidate(true); return; }
        const uint RDW_INVALIDATE = 1, RDW_ALLCHILDREN = 0x80, RDW_UPDATENOW = 0x100;
        if (IsWindows) RedrawWindow(c.Handle, IntPtr.Zero, IntPtr.Zero, RDW_INVALIDATE | RDW_ALLCHILDREN | RDW_UPDATENOW);
        else c.Refresh();
    }

    // 창 이동 모달 루프 시작. SendMessage는 드래그가 끝나야 반환된다.
    // 작업 표시줄 버튼이 생기지 않는 창 종류(Tool window)로 만든다. Alt+Tab 목록에서도 빠진다
    public static CreateParams HideFromTaskbar(CreateParams cp) {
        const int WS_EX_TOOLWINDOW = 0x80, WS_EX_APPWINDOW = 0x40000;
        cp.ExStyle = (cp.ExStyle | WS_EX_TOOLWINDOW) & ~WS_EX_APPWINDOW;
        return cp;
    }

    public static void BeginMove(Form f) {
        ReleaseCapture();
        SendMessage(f.Handle, 0xA1, 2, 0);
    }

    // 폼을 기준 폼이 있는 모니터의 작업 영역 중앙에 배치
    public static void CenterOnScreenOf(Form f, Control anchor) {
        var wa = Screen.FromControl(anchor).WorkingArea;
        f.StartPosition = FormStartPosition.Manual;
        f.Location = new Point(wa.X + (wa.Width  - f.Width)  / 2,
                               wa.Y + (wa.Height - f.Height) / 2);
    }
}

// ── 메인 위젯 창 ─────────────────────────────────────────────
class DDayForm : Form {
    const float SCALE_MIN = 0.70f, SCALE_MAX = 2.00f;

    string baseDir, eventsFile, posFile, settingsFile;
    Look  look;
    int   opacityPct;
    bool  topMostEnabled;
    bool  sortByDate;
    bool  onTaskbar = true;     // 작업 표시줄에도 버튼을 둔다. 끄면 System Tray에만 있다
    bool  closeToTray;    // 닫으면 종료하지 않고 System Tray에 남는다 (Background)
    ColorMode colorMode;
    bool  lightMode;      // 지금 라이트 화면인지 (Auto면 Windows를 따라 바뀜)
    float scale = 1.0f;

    const string ALL_GROUPS = "전체";
    const int    ALARM_HOUR = 9;
    static readonly string[] ViewNames  = { "작은 카드", "중간 카드", "큰 카드", "목록" };
    static readonly string[] ViewGlyphs = { "small", "medium", "large", "list" };

    ViewMode     view        = ViewMode.Small;
    string       groupFilter = "";                    // "" = 전체
    List<string> groups      = new List<string>();    // 일정이 없는 그룹도 기억
    DateTime     lastAlarm   = DateTime.MinValue;

    readonly CardBoard board = new CardBoard();
    readonly ToolTip   tips  = new ToolTip();
    ContextMenuStrip   popup;
    readonly NotifyIcon tray = new NotifyIcon { Text = AppInfo.NAME };
    Look               trayLook;      // 트레이 메뉴를 만들 때 쓴 색

    // 시계/자동 갱신
    Timer    clockTimer;
    DateTime builtDate;

    // 창 크기 조절
    const int EDGE_L = 1, EDGE_R = 2, EDGE_T = 4, EDGE_B = 8;
    Size      custom = Size.Empty;    // 직접 정한 창 크기 (Empty = 내용에 맞춤, 높이만 0 = 높이는 내용에 맞춤). 파일에는 화면 배율로 나눠 저장한다
    int       resizing;               // 끌고 있는 가장자리 (EDGE_ 조합, 0 = 아님)
    Point     resizeStart;
    Rectangle resizeBounds;
    bool      maximized;              // 모니터 작업 영역을 꽉 채움 (직접 정한 크기는 custom에 그대로 남는다)
    Point     restoreAt;              // 최대화 전 위치

    // 화면 요소. 한 번만 만들고, 바뀔 때는 값과 위치만 고친다
    readonly ChipButton chip    = new ChipButton { Px=16, Arrow=true, Flat=true, TabStop=false };
    readonly Toolbar    toolbar = new Toolbar();
    readonly CaptionButtons caption = new CaptionButtons();
    readonly WindowFrame frame;
    readonly TextLabel  titleLbl, clockLbl, creditLbl, emptyLbl;
    int  autoWidth;
    bool empty;           // 보여줄 일정이 없음

    // 모니터 구성 변경 감지
    EventHandler displayHandler;

    public DDayForm() {
        baseDir      = AppDomain.CurrentDomain.BaseDirectory;
        eventsFile   = Path.Combine(baseDir, "events.txt");
        posFile      = Path.Combine(baseDir, "position.txt");
        settingsFile = Path.Combine(baseDir, "settings.txt");

        frame           = new WindowFrame(this);
        FormBorderStyle = FormBorderStyle.None;
        StartPosition   = FormStartPosition.Manual;
        Text            = AppInfo.NAME;
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);

        string iconPath = Path.Combine(baseDir, "icon.ico");
        tray.Icon = SystemIcons.Application;
        try {
            if (File.Exists(iconPath)) { Icon = new Icon(iconPath); tray.Icon = new Icon(iconPath, SystemInformation.SmallIconSize); }
        } catch (Exception) {}       // 깨진 아이콘 파일 때문에 앱이 안 켜지면 안 된다
        tray.MouseClick        += delegate(object s, MouseEventArgs e) { if (e.Button == MouseButtons.Left) ShowWidget(); };
        tray.BalloonTipClicked += delegate { ShowWidget(); };

        FirstRun.Prepare(baseDir, AutoStart.Migrate(Application.ExecutablePath));

        board.CardClick += delegate(DEvent ev) { BeginInvoke((MethodInvoker)delegate { EditEvent(ev); }); };
        board.CardMenu  += delegate(DEvent ev, Point p) { ShowMainMenu(board, p, ev); };
        board.DragStart += BeginMove;
        Controls.Add(board);

        chip.Click   += delegate { ShowGroupMenu(chip); };
        chip.MouseUp += ChildMouseUp;
        tips.SetToolTip(chip, "그룹 선택");
        Controls.Add(chip);

        AddTool("small",    "보기 방식", ShowViewMenu);
        AddTool("plus",     "일정 추가", delegate { BeginInvoke((MethodInvoker)AddEvent); }).Accent = true;
        AddTool("refresh",  "새로고침",  delegate { toolbar.Spin(2); BeginInvoke((MethodInvoker)Build); });
        AddTool("edit",     "전체 편집", delegate { BeginInvoke((MethodInvoker)OpenEditor); });
        AddTool("settings", "설정",      delegate { BeginInvoke((MethodInvoker)OpenSettings); });
        toolbar.MouseUp += ChildMouseUp;
        Controls.Add(toolbar);

        caption.Minimize       += MinimizeWidget;
        caption.ToggleMaximize += ToggleMaximize;
        caption.CloseWindow    += Close;
        Controls.Add(caption);

        titleLbl  = AddText(Tone.Main,  StringAlignment.Near);
        titleLbl.Style = FontStyle.Bold;
        titleLbl.Text  = AppInfo.NAME;
        clockLbl  = AddText(Tone.Sub,   StringAlignment.Near);
        creditLbl = AddText(Tone.Faint, StringAlignment.Far);
        emptyLbl  = AddText(Tone.Sub,   StringAlignment.Center);
        creditLbl.Text = AppInfo.BUILT_WITH;

        LoadSettings();
        Build();                 // 크기를 먼저 확정해야 위치 검증이 정확함
        Location = LoadPos();

        // 폼 본체 마우스 처리는 생성자에서 한 번만 등록 (Build마다 누적되던 문제 수정)
        MouseDown  += OnFormMouseDown;
        MouseMove  += OnFormMouseMove;
        MouseUp    += OnFormMouseUp;
        MouseCaptureChanged += delegate { if (!Capture) EndResize(); };     // 끄는 도중 다른 창이 끼어든 경우
        MouseLeave += delegate { if (resizing == 0) Cursor = Cursors.Default; };
        FormClosing += delegate(object s, FormClosingEventArgs e) {
            SavePos();
            // ×와 Alt+F4만 숨긴다. 메뉴의 종료나 Windows 종료는 막지 않는다
            if (closeToTray && e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; Hide(); }
        };

        displayHandler = delegate {
            if (IsHandleCreated && !IsDisposed) BeginInvoke((MethodInvoker)delegate { if (maximized) Arrange(); else EnsureOnScreen(); });
        };
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged += displayHandler;

        // 1초 주기: 시:분 갱신 + 날짜가 바뀌면(자정) D-Day 전체 재계산
        clockTimer = new Timer();
        clockTimer.Interval = 1000;
        clockTimer.Tick += delegate(object s, EventArgs e) {
            if (resizing != 0) return;
            if (FollowSystemTheme()) return;
            if (DateTime.Today != builtDate) { Build(); return; }
            clockLbl.Text = FooterNow();
            board.Tick(DateTime.Now);
            CheckAlarms(DateTime.Now);
        };
        clockTimer.Start();
    }

    protected override void Dispose(bool disposing) {
        if (disposing) {
            if (clockTimer != null) { clockTimer.Stop(); clockTimer.Dispose(); clockTimer = null; }
            if (displayHandler != null) {
                // 정적 이벤트라 해제하지 않으면 폼이 GC되지 않음
                Microsoft.Win32.SystemEvents.DisplaySettingsChanged -= displayHandler;
                displayHandler = null;
            }
            if (popup != null) { popup.Dispose(); popup = null; }
            frame.Dispose();
            tray.Visible = false;      // 남겨 두면 종료 뒤에도 빈 아이콘이 보인다
            if (tray.ContextMenuStrip != null) tray.ContextMenuStrip.Dispose();
            tray.Dispose();
            tips.Dispose();
        }
        base.Dispose(disposing);
    }

    protected override CreateParams CreateParams {
        get {
            var cp = base.CreateParams;
            if (!onTaskbar) return Native.HideFromTaskbar(cp);
            cp.Style |= 0x20000 | 0x80000;      // WS_MINIMIZEBOX, WS_SYSMENU: 작업 표시줄 버튼으로 접고 닫을 수 있게
            return cp;
        }
    }

    public bool OnTaskbar { get { return onTaskbar; } set { onTaskbar = value; } }

    // 설정을 창에 반영한다. 창 핸들을 새로 만드는 일이라 하위 창이 다 닫힌 뒤에 부른다
    void ApplyTaskbar() {
        if (ShowInTaskbar == onTaskbar) return;
        if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
        ShowInTaskbar = onTaskbar;
        Native.RoundCorners(this, Corner);
        Native.RedrawNow(this);
    }

    // 작업 표시줄에 있으면 거기로 접고, 아니면 System Tray로 내려간다
    void MinimizeWidget() {
        if (onTaskbar) WindowState = FormWindowState.Minimized; else Hide();
    }

    bool late;       // 접혀 있는 동안 배치가 바뀌었음
    protected override void OnResize(EventArgs e) {
        base.OnResize(e);
        if (!late || WindowState == FormWindowState.Minimized) return;
        late = false;
        BeginInvoke((MethodInvoker)Arrange);
    }

    protected override void WndProc(ref Message m) { if (frame == null || !frame.Erase(ref m)) base.WndProc(ref m); }

    // 화면에 실제로 쓰는 배율. 세로 모니터에서 크게 키워도 버튼이 화면 밖으로 나가지 않게 막는다
    float Fit { get { return Math.Min(scale, Screen.PrimaryScreen.WorkingArea.Width / (390 * Ui.Dpi)); } }
    int S(float v) { return (int)Math.Round(v * Fit * Ui.Dpi); }

    string FooterNow() {
        DateTime n = DateTime.Now;
        return n.ToString("yyyy.MM.dd") + ".(" + DDayCalc.DayKr(n.DayOfWeek) + ") "
             + n.ToString("HH:mm");
    }

    // ── 설정 ──────────────────────────────────────────────
    void LoadSettings() {
        string themeKey = Themes.BASIC;
        bool   tinted   = false;      // v9.0부터 저장한 설정인지
        opacityPct     = 93;
        topMostEnabled = false;
        sortByDate     = true;
        closeToTray    = false;
        onTaskbar      = true;
        colorMode      = File.Exists(settingsFile) ? ColorMode.Dark : ColorMode.Auto;
        scale          = 1.0f;
        // v6.5까지는 줄로 늘어놓은 화면뿐이라 설정에 view가 없다 → 가장 비슷한 목록
        view           = File.Exists(settingsFile) ? ViewMode.List : ViewMode.Small;

        if (File.Exists(settingsFile)) {
            try {
                foreach (var line in File.ReadAllLines(settingsFile, Encoding.UTF8)) {
                    string l = line.Trim();
                    if (l.StartsWith("theme="))   themeKey = l.Substring(6).Trim();
                    if (l == "tinted=true")       tinted   = true;
                    if (l.StartsWith("opacity=")) {
                        int v;
                        if (int.TryParse(l.Substring(8).Trim(), out v) && v >= 40 && v <= 100)
                            opacityPct = v;
                    }
                    if (l.StartsWith("topmost=")) {
                        bool b;
                        if (bool.TryParse(l.Substring(8).Trim(), out b)) topMostEnabled = b;
                    }
                    if (l.StartsWith("sort=")) {
                        bool b;
                        if (bool.TryParse(l.Substring(5).Trim(), out b)) sortByDate = b;
                    }
                    if (l.StartsWith("closetotray=")) {
                        bool b;
                        if (bool.TryParse(l.Substring(12).Trim(), out b)) closeToTray = b;
                    }
                    if (l.StartsWith("taskbar=")) {
                        bool b;
                        if (bool.TryParse(l.Substring(8).Trim(), out b)) onTaskbar = b;
                    }
                    if (l.StartsWith("mode=")) {
                        ColorMode v;
                        if (Enum.TryParse<ColorMode>(l.Substring(5).Trim(), true, out v) &&
                            Enum.IsDefined(typeof(ColorMode), v)) colorMode = v;
                    }
                    if (l.StartsWith("scale=")) {
                        int v;
                        if (int.TryParse(l.Substring(6).Trim(), out v))
                            scale = ClampScale(v / 100f);
                    }
                    if (l.StartsWith("view=")) {
                        // v8.7까지 있던 '기본'(classic)은 목록으로 합쳤다. 알 수 없는 값이라 위에서 정한 목록이 남는다
                        ViewMode v;
                        if (Enum.TryParse<ViewMode>(l.Substring(5).Trim(), true, out v) &&
                            Enum.IsDefined(typeof(ViewMode), v)) view = v;
                    }
                    if (l.StartsWith("size=")) {
                        string[] p = l.Substring(5).Split('x');
                        int w, h;
                        if (p.Length == 2 && int.TryParse(p[0], out w) && int.TryParse(p[1], out h) && w > 0 && h >= 0)
                            custom = new Size(Ui.Px(Math.Min(w, 20000)), Ui.Px(Math.Min(h, 20000)));
                    }
                    if (l.StartsWith("pickersize=")) {     // 일정 추가 창의 크기
                        string[] p = l.Substring(11).Split('x');
                        int w, h;
                        if (p.Length == 2 && int.TryParse(p[0], out w) && int.TryParse(p[1], out h) && w > 0 && h > 0 && w < 10000 && h < 10000)
                            TemplateForm.Custom = new Size(w, h);
                    }
                    if (l.StartsWith("settingssize=")) {   // 설정 창의 크기
                        string[] p = l.Substring(13).Split('x');
                        int w, h;
                        if (p.Length == 2 && int.TryParse(p[0], out w) && int.TryParse(p[1], out h) && w > 0 && h > 0 && w < 10000 && h < 10000)
                            SettingsForm.Custom = new Size(w, h);
                    }
                    if (l.StartsWith("group="))  groupFilter = l.Substring(6).Trim();
                    if (l.StartsWith("groups=")) {
                        groups.Clear();
                        foreach (string g in l.Substring(7).Split('|')) {
                            string v = g.Trim();
                            if (v.Length > 0 && !groups.Contains(v)) groups.Add(v);
                        }
                    }
                    if (l.StartsWith("lastalarm=")) {
                        DateTime v;
                        if (DateTime.TryParseExact(l.Substring(10).Trim(), "yyyy-MM-dd",
                                CultureInfo.InvariantCulture, DateTimeStyles.None, out v)) lastAlarm = v;
                    }
                }
            } catch {}
        }
        // v8.9까지는 고르지 않아도 파랑으로 저장됐고 바탕은 늘 무채색이었다 → 같은 모습인 기본으로 잇는다
        if (!tinted && themeKey == "blue") themeKey = Themes.BASIC;
        lightMode = SystemTheme.IsLight(colorMode, false);
        look      = new Look(themeKey, lightMode);
        Opacity   = opacityPct / 100.0;
        TopMost   = topMostEnabled;
        ShowInTaskbar = onTaskbar;
    }

    void SaveSettings() {
        try {
            File.WriteAllText(settingsFile,
                "theme="   + look.ThemeKey + "\r\ntinted=true\r\n" +
                "opacity=" + opacityPct  + "\r\n" +
                "topmost=" + topMostEnabled.ToString().ToLower() + "\r\n" +
                "sort="    + sortByDate.ToString().ToLower() + "\r\n" +
                "closetotray=" + closeToTray.ToString().ToLower() + "\r\n" +
                "taskbar=" + onTaskbar.ToString().ToLower() + "\r\n" +
                "mode="    + colorMode.ToString().ToLower() + "\r\n" +
                "scale="   + (int)Math.Round(scale * 100) + "\r\n" +
                "view="    + view.ToString().ToLower() + "\r\n" +
                "size="    + (custom.IsEmpty ? "auto" : Math.Round(custom.Width / Ui.Dpi) + "x" + Math.Round(custom.Height / Ui.Dpi)) + "\r\n" +
                "pickersize=" + (TemplateForm.Custom.IsEmpty ? "auto" : TemplateForm.Custom.Width + "x" + TemplateForm.Custom.Height) + "\r\n" +
                "settingssize=" + (SettingsForm.Custom.IsEmpty ? "auto" : SettingsForm.Custom.Width + "x" + SettingsForm.Custom.Height) + "\r\n" +
                "group="   + groupFilter + "\r\n" +
                "groups="  + string.Join("|", groups.ToArray()) + "\r\n" +
                "lastalarm=" + lastAlarm.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                Encoding.UTF8);
        } catch {}
    }

    public void ApplySettings(string themeKey, int opacityVal, bool topMost, bool sort, bool toTray, ColorMode mode) {
        colorMode      = mode;
        lightMode      = SystemTheme.IsLight(mode, lightMode);
        look           = new Look(themeKey, lightMode);
        opacityPct     = opacityVal;
        topMostEnabled = topMost;
        sortByDate     = sort;
        closeToTray    = toTray;
        Opacity        = opacityPct / 100.0;
        TopMost        = topMostEnabled;
        SaveSettings();
        Build();
    }

    // Windows 테마가 바뀌었으면 화면을 다시 만든다 (1초마다 확인)
    bool FollowSystemTheme() {
        bool light = SystemTheme.IsLight(colorMode, lightMode);
        if (light == lightMode) return false;
        lightMode = light;
        look      = new Look(look.ThemeKey, light);
        Build();
        return true;
    }

    static float ClampScale(float s) {
        if (s < SCALE_MIN) return SCALE_MIN;
        if (s > SCALE_MAX) return SCALE_MAX;
        return s;
    }

    // ── 이벤트 ────────────────────────────────────────────
    // 현재 그룹만, 표시 순서대로
    List<DEvent> LoadEvents() {
        var r = EventStore.Load(eventsFile);
        // 메모장에서 그룹 이름을 지웠으면 전체로 돌아간다
        if (groupFilter.Length > 0 && !AllGroups().Contains(groupFilter)) groupFilter = "";
        if (groupFilter.Length > 0) r.RemoveAll(delegate(DEvent e) { return e.Group != groupFilter; });
        if (!sortByDate) return r;

        DateTime now = DateTime.Now;
        var keyed = r.ConvertAll<KeyValuePair<DDayInfo, DEvent>>(delegate(DEvent e) {
            return new KeyValuePair<DDayInfo, DEvent>(DDayCalc.Compute(e, now), e);
        });
        // List.Sort는 같은 날짜의 순서를 보장하지 않으므로 파일 순서로 마저 비교
        keyed.Sort(delegate(KeyValuePair<DDayInfo, DEvent> a, KeyValuePair<DDayInfo, DEvent> b) {
            int c = DDayCalc.Compare(a.Key, b.Key);
            return c != 0 ? c : r.IndexOf(a.Value).CompareTo(r.IndexOf(b.Value));
        });
        return keyed.ConvertAll<DEvent>(delegate(KeyValuePair<DDayInfo, DEvent> p) { return p.Value; });
    }

    // ── 위치 (멀티모니터) ─────────────────────────────────
    // 헤더(드래그 가능 영역)가 어느 모니터 작업 영역에든 충분히 보이면 유효
    bool IsReachable(Rectangle r) {
        var header = new Rectangle(r.X, r.Y, r.Width, Math.Max(S(40), 30));
        foreach (var scr in Screen.AllScreens) {
            var inter = Rectangle.Intersect(scr.WorkingArea, header);
            if (inter.Width >= 80 && inter.Height >= 20) return true;
        }
        return false;
    }

    Point LoadPos() {
        if (File.Exists(posFile)) {
            try {
                var p = File.ReadAllText(posFile).Trim().Split(',');
                int x = int.Parse(p[0].Trim()), y = int.Parse(p[1].Trim());
                if (IsReachable(new Rectangle(x, y, Width, Height)))
                    return new Point(x, y);
            } catch {}
        }
        var wa = Screen.PrimaryScreen.WorkingArea;
        return new Point(wa.X + (wa.Width - Width) / 2, wa.Y + (wa.Height - Height) / 2);
    }

    void SavePos() {
        Point p = maximized ? restoreAt : WindowState == FormWindowState.Minimized ? RestoreBounds.Location : Location;
        try { File.WriteAllText(posFile, p.X + "," + p.Y); } catch {}
    }

    // 모니터 분리나 해상도 변경으로 화면 밖에 남으면 가장 가까운 모니터 안으로 이동
    void EnsureOnScreen() {
        if (IsDisposed || WindowState == FormWindowState.Minimized || IsReachable(Bounds)) return;
        var wa = Screen.FromRectangle(Bounds).WorkingArea;
        int x = Math.Max(wa.Left, Math.Min(Left, wa.Right  - Width));
        int y = Math.Max(wa.Top,  Math.Min(Top,  wa.Bottom - Height));
        Location = new Point(x, y);
        SavePos();
    }

    // ── 마우스: 드래그 이동 / 우하단 배율 조절 ────────────
    // 가장자리 8px, 모서리는 넉넉하게 잡힌다
    int EdgeAt(Point p) {
        if (maximized) return 0;
        int W = ClientSize.Width, H = ClientSize.Height, e = 0;
        int m = Ui.Px(8);
        int corner = Math.Max(S(24), 20);
        if (p.X < m) e |= EDGE_L; else if (p.X >= W - m) e |= EDGE_R;
        if (p.Y < m) e |= EDGE_T; else if (p.Y >= H - m) e |= EDGE_B;
        bool nl = p.X < corner, nr = p.X >= W - corner, nt = p.Y < corner, nb = p.Y >= H - corner;
        if (nr && nb) return EDGE_R | EDGE_B;
        if (e == 0) return 0;
        if (nl && nt) return EDGE_L | EDGE_T;
        if (nr && nt) return EDGE_R | EDGE_T;
        if (nl && nb) return EDGE_L | EDGE_B;
        return e;
    }

    static Cursor CursorFor(int e) {
        switch (e) {
            case 0:                 return Cursors.Default;
            case EDGE_L:
            case EDGE_R:            return Cursors.SizeWE;
            case EDGE_T:
            case EDGE_B:            return Cursors.SizeNS;
            case EDGE_L | EDGE_T:
            case EDGE_R | EDGE_B:   return Cursors.SizeNWSE;
            default:                return Cursors.SizeNESW;
        }
    }

    void ToggleMaximize() {
        if (!maximized) restoreAt = Location;
        maximized = !maximized;
        Arrange();
        if (!maximized) EnsureOnScreen();
    }

    void BeginMove() {
        if (maximized) return;
        Native.BeginMove(this);
        SavePos();   // 드래그 종료 후 1회만 저장 (기존: 이동 중 매 픽셀마다 파일 쓰기)
    }

    // 앱 이름을 두 번 누르면 최대화하거나 되돌린다 (Windows 제목 표시줄과 같음)
    void ChildMouseDown(object s, MouseEventArgs e) {
        if (e.Button != MouseButtons.Left) return;
        if (e.Clicks == 2 && s == titleLbl) ToggleMaximize(); else BeginMove();
    }

    void ChildMouseUp(object s, MouseEventArgs e) {
        if (e.Button == MouseButtons.Right) ShowMainMenu((Control)s, e.Location, null);
    }

    protected override void OnMouseWheel(MouseEventArgs e) {
        if ((ModifierKeys & Keys.Control) != 0) {   // Ctrl + 휠 = 글자와 카드 크기 (Zoom)
            SetScale((float)Math.Round((scale + Math.Sign(e.Delta) * 0.05f) * 20f) / 20f);
            return;
        }
        board.Wheel(e.Delta);
        base.OnMouseWheel(e);
    }

    void OnFormMouseDown(object s, MouseEventArgs e) {
        if (e.Button != MouseButtons.Left) return;
        int edge = EdgeAt(e.Location);
        if (edge != 0) {
            resizing     = edge;
            resizeStart  = Cursor.Position;
            resizeBounds = Bounds;
            Capture      = true;
        } else {
            BeginMove();
        }
    }

    void OnFormMouseMove(object s, MouseEventArgs e) {
        if (resizing == 0) { Cursor = CursorFor(EdgeAt(e.Location)); return; }
        ResizeTo(Cursor.Position.X - resizeStart.X, Cursor.Position.Y - resizeStart.Y);
    }

    // 끌기 시작한 뒤 마우스가 움직인 거리만큼 창 크기를 바꾼다. 반대쪽 가장자리는 제자리에 둔다
    void ResizeTo(int dx, int dy) {
        Rectangle b = resizeBounds;
        Size min = MinSize();
        int w = b.Width  + ((resizing & EDGE_R) != 0 ? dx : (resizing & EDGE_L) != 0 ? -dx : 0);
        int h = b.Height + ((resizing & EDGE_B) != 0 ? dy : (resizing & EDGE_T) != 0 ? -dy : 0);
        w = Math.Max(w, min.Width); h = Math.Max(h, min.Height);
        var size = new Size(w, h);
        if (size == custom) return;
        custom = size;
        Animator.CatchUp();
        Arrange();
    }

    void AutoSizeWindow() {
        if (maximized) ToggleMaximize();
        custom = Size.Empty;
        SaveSettings();
        Build();
        EnsureOnScreen();
    }

    void OnFormMouseUp(object s, MouseEventArgs e) {
        if (e.Button == MouseButtons.Right) { ShowMainMenu(this, e.Location, null); return; }
        EndResize();
    }

    void EndResize() {
        if (resizing == 0) return;
        resizing = 0;
        Capture  = false;
        Cursor   = Cursors.Default;
        board.EndLive();
        Arrange();       // 사진을 제대로 다시 그린다
        SaveSettings();
        SavePos();
        EnsureOnScreen();
    }

    void SetScale(float s) {
        scale = ClampScale(s);
        SaveSettings();
        Build();
        EnsureOnScreen();
    }

    protected override void OnPaint(PaintEventArgs e) {
        base.OnPaint(e);
        DrawGrip(e.Graphics, ClientSize);
    }

    void DrawGrip(Graphics g, Size size) { if (!maximized) Ui.Grip(g, size, Fit * Ui.Dpi, look.Faint); }

    // ── 하위 창 ───────────────────────────────────────────
    void OpenSettings() {
        string exePath = Application.ExecutablePath;
        using (var sf = new SettingsForm(this, opacityPct, topMostEnabled, sortByDate, closeToTray, colorMode, look, exePath)) {
            Native.CenterOnScreenOf(sf, this);
            Size before = SettingsForm.Custom;
            sf.ShowDialog(this);
            if (SettingsForm.Custom != before) SaveSettings();
        }
        ApplyTaskbar();
    }

    // + 버튼: 키워드를 고른 뒤 작성 화면으로 넘어간다
    void AddEvent() {
        EventTemplate t;
        using (var tf = new TemplateForm(look)) {
            Native.CenterOnScreenOf(tf, this);
            Size before = TemplateForm.Custom;
            DialogResult picked = tf.ShowDialog(this);
            if (TemplateForm.Custom != before) SaveSettings();
            if (picked != DialogResult.OK) return;
            t = tf.Selected;
        }
        DEvent draft = t.Create(DateTime.Today);
        if (t == EventTemplate.Custom) { draft.Name = ""; draft.Icon = "calendar"; }
        draft.Group = groupFilter;
        ShowEventForm(null, draft, t.DateLabel);
    }

    void EditEvent(DEvent ev) { ShowEventForm(ev, null, "날짜"); }

    void ShowEventForm(DEvent original, DEvent draft, string dateLabel) {
        using (var f = new EventForm(eventsFile, original, draft, dateLabel, AllGroups(), look)) {
            Native.CenterOnScreenOf(f, this);
            if (f.ShowDialog(this) == DialogResult.OK) Build();
        }
    }

    void DeleteEvent(DEvent ev) {
        if (EventForm.ConfirmDelete(this, look, eventsFile, ev)) Build();
    }

    // ✎ 버튼: 모든 일정을 한 표에서 편집
    void OpenEditor() {
        EventEditorForm form;
        try { form = new EventEditorForm(eventsFile, groupFilter, look); }
        catch (Exception ex) { AlertForm.Tell(this, look, "일정을 읽지 못했어요", ex.Message); return; }
        using (var ed = form) {
            Native.CenterOnScreenOf(ed, this);
            if (ed.ShowDialog(this) == DialogResult.OK) Build();
        }
    }

    void ManageGroups() {
        using (var f = new GroupForm(AllGroups(), EventStore.Load(eventsFile), look)) {
            Native.CenterOnScreenOf(f, this);
            if (f.ShowDialog(this) != DialogResult.OK) return;
            try {
                var list = EventStore.Read(eventsFile);
                foreach (var ev in list) {
                    string v;
                    if (f.Renamed.TryGetValue(ev.Group, out v)) ev.Group = v;
                }
                EventStore.Save(eventsFile, list);
            }
            catch (Exception ex) {
                AlertForm.Tell(this, look, "저장하지 못했어요", ex.Message);
                return;
            }
            string cur;
            if (f.Renamed.TryGetValue(groupFilter, out cur)) groupFilter = cur;
            groups = f.Result;
            SaveSettings();
            Build();
        }
    }

    void OpenEventsFile() {
        try {
            if (!File.Exists(eventsFile)) EventStore.Save(eventsFile, new List<DEvent>());
            System.Diagnostics.Process.Start(eventsFile);
        } catch {}
    }

    // ── 그룹 ──────────────────────────────────────────────
    // 저장된 그룹(빈 그룹 포함) + 일정에만 적혀 있는 그룹
    List<string> AllGroups() {
        var r = new List<string>(groups);
        foreach (var ev in EventStore.Load(eventsFile))
            if (ev.Group.Length > 0 && !r.Contains(ev.Group)) r.Add(ev.Group);
        return r;
    }

    void SetGroupFilter(string g) { groupFilter = g; board.ScrollTo(0); SaveSettings(); Build(); }
    void SetView(ViewMode v)      { view = v;        board.ScrollTo(0); SaveSettings(); Build(); }

    // ── 메뉴 ──────────────────────────────────────────────
    ContextMenuStrip NewMenu() {
        if (popup != null) popup.Dispose();
        popup = FlatMenu.New(look);
        return popup;
    }

    void ShowGroupMenu(Control at) {
        var m   = NewMenu();
        var all = EventStore.Load(eventsFile);
        FlatMenu.Add(m, ALL_GROUPS, groupFilter.Length == 0, delegate { SetGroupFilter(""); })
            .ShortcutKeyDisplayString = all.Count.ToString();
        foreach (string name in AllGroups()) {
            string g = name;
            int n = all.FindAll(delegate(DEvent e) { return e.Group == g; }).Count;
            FlatMenu.Add(m, g.Replace("&", "&&"), groupFilter == g, delegate { SetGroupFilter(g); })
                .ShortcutKeyDisplayString = n.ToString();
        }
        m.Items.Add(new ToolStripSeparator());
        FlatMenu.Add(m, "그룹 관리", false, ManageGroups);
        m.Show(at, new Point(0, at.Height + Ui.Px(6)));
    }

    void ShowViewMenu(Point at) {
        var m = NewMenu();
        for (int i = 0; i < ViewNames.Length; i++) {
            var v = (ViewMode)i;
            FlatMenu.Add(m, ViewNames[i], view == v, delegate { SetView(v); });
        }
        m.Show(toolbar, at, ToolStripDropDownDirection.BelowRight);
    }

    // ev가 있으면 그 카드의 메뉴를 위에 붙인다
    void ShowMainMenu(Control at, Point p, DEvent ev) {
        var m = NewMenu();
        if (ev != null) {
            FlatMenu.Add(m, "수정", false, delegate { EditEvent(ev); });
            FlatMenu.Add(m, "삭제", false, delegate { DeleteEvent(ev); });
            m.Items.Add(new ToolStripSeparator());
        }
        FlatMenu.Add(m, "새로고침",  false, Build);
        FlatMenu.Add(m, "일정 추가", false, AddEvent);
        FlatMenu.Add(m, "전체 편집", false, OpenEditor);
        FlatMenu.Add(m, "그룹 관리", false, ManageGroups);
        FlatMenu.Add(m, "events.txt 직접 열기", false, OpenEventsFile);
        m.Items.Add(new ToolStripSeparator());

        var zoom = FlatMenu.New(look);
        int cur = (int)Math.Round(scale * 100);
        foreach (int pct in new int[] { 70, 85, 100, 125, 150, 200 }) {
            int v = pct;
            FlatMenu.Add(zoom, v + "%", v == cur, delegate { SetScale(v / 100f); });
        }
        m.Items.Add(new ToolStripMenuItem("글자와 카드 크기 (" + cur + "%)") { DropDown=zoom, Padding=new Padding(Ui.Px(2), Ui.Px(6), Ui.Px(12), Ui.Px(6)) });
        FlatMenu.Add(m, "창 크기를 내용에 맞춤", custom.IsEmpty, AutoSizeWindow);
        m.Items.Add(new ToolStripSeparator());
        FlatMenu.Add(m, "설정", false, OpenSettings);
        FlatMenu.Add(m, "종료", false, Application.Exit);
        m.Show(at, p);
    }

    // ── System Tray (작업 표시줄 오른쪽 알림 영역) ───────────
    // 숨겨져 있거나 다른 창에 가려진 위젯을 앞으로 꺼낸다
    public void ShowWidget() {
        if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
        Form dialog = OpenDialog();
        if (dialog != null) { dialog.Activate(); return; }
        Show();
        EnsureOnScreen();
        Activate();
    }

    Form OpenDialog() {
        Form top = null;
        foreach (Form f in Application.OpenForms) if (f is PopupForm && f.Visible) top = f;   // 마지막에 열린 것이 맨 위
        return top;
    }

    // 하위 창이 열려 있을 때는 그 창을 먼저 끝내게 한다
    void FromTray(MethodInvoker action) {
        ShowWidget();
        if (OpenDialog() == null) action();
    }

    void BuildTray() {
        caption.CloseHint = closeToTray ? "닫기 (백그라운드에서 계속 실행)" : "닫기 (완전 종료)";
        if (trayLook != look) {
            trayLook = look;
            if (tray.ContextMenuStrip != null) tray.ContextMenuStrip.Dispose();
            var m = FlatMenu.New(look);
            FlatMenu.Add(m, "위젯 보기", false, ShowWidget);
            var hide = FlatMenu.Add(m, "위젯 숨기기", false, Hide);
            m.Items.Add(new ToolStripSeparator());
            FlatMenu.Add(m, "일정 추가", false, delegate { FromTray(AddEvent); });
            FlatMenu.Add(m, "설정",      false, delegate { FromTray(OpenSettings); });
            m.Items.Add(new ToolStripSeparator());
            FlatMenu.Add(m, "종료", false, Application.Exit);
            m.Opening += delegate { hide.Enabled = Visible && OpenDialog() == null; };
            tray.ContextMenuStrip = m;
        }
    }

    // 창이 처음 나타날 때 아이콘도 함께 띄운다
    protected override void OnLoad(EventArgs e) { base.OnLoad(e); tray.Visible = true; }

    // ── 알림 (Notification) ───────────────────────────────
    public static string AlarmText(List<DEvent> events, DateTime today) {
        var lines = new List<string>();
        foreach (var ev in events) {
            if (ev.Alarms.Count == 0) continue;
            string what;
            int d = DDayCalc.DaysToMilestone(ev, today, out what);
            if (ev.Alarms.Contains(d)) lines.Add(ev.Name + what + (d == 0 ? ": 오늘" : ": " + d + "일 남음"));
        }
        string s = string.Join("\n", lines.ToArray());
        return s.Length <= 250 ? s : s.Substring(0, 249) + "…";   // Windows 풍선 알림은 최대 255자
    }

    // 하루 한 번, 오전 9시 이후 처음 확인할 때 알린다 (앱이 켜져 있어야 함)
    void CheckAlarms(DateTime now) {
        if (now.Hour < ALARM_HOUR || lastAlarm == now.Date) return;
        lastAlarm = now.Date;
        SaveSettings();
        string text = AlarmText(EventStore.Load(eventsFile), now.Date);
        if (text.Length == 0) return;
        tray.ShowBalloonTip(10000, "오늘의 D-Day 알림", text, ToolTipIcon.None);
    }

    // ── 화면 구성 ─────────────────────────────────────────
    Toolbar.Item AddTool(string glyph, string hint, Action<Point> click) {
        var it = new Toolbar.Item { Glyph=glyph, Hint=hint, Click=click };
        toolbar.Items.Add(it);
        return it;
    }

    // 위치와 크기는 Arrange()가 정한다
    TextLabel AddText(Tone tone, StringAlignment a) {
        var l = new TextLabel { Tone=tone, Align=a };
        l.MouseDown += ChildMouseDown;
        l.MouseUp   += ChildMouseUp;
        Controls.Add(l);
        return l;
    }

    // 일정을 다시 읽고 화면 값을 새로 채운다
    void Build() {
        SuspendLayout();
        builtDate = DateTime.Today;
        var  events  = LoadEvents();
        bool rows    = view == ViewMode.List;

        BackColor = look.Bg;
        foreach (Control c in Controls) { var u = c as UiControl; if (u != null) u.Look = look; }

        chip.Text = groupFilter.Length > 0 ? groupFilter : ALL_GROUPS;
        chip.Px   = 17 * Fit;
        toolbar.Items[0].Glyph = ViewGlyphs[(int)view];
        BuildTray();

        titleLbl.Px   = 38 * Fit;
        clockLbl.Text = FooterNow();
        clockLbl.Px   = 12.5f * Fit;
        creditLbl.Px  = 11 * Fit;
        emptyLbl.Px   = 14 * Fit;
        emptyLbl.Text = groupFilter.Length == 0 ? "+ 버튼으로 첫 일정을 추가해 보세요" : "이 그룹에는 아직 일정이 없어요";
        empty = events.Count == 0;      // 창이 뜨기 전에는 Visible이 항상 false로 읽혀 따로 기억한다
        emptyLbl.Visible = empty;
        board.Visible    = !empty;
        board.SetItems(events, look, Fit * Ui.Dpi, view, DateTime.Now);

        // 내용에 맞춘 너비: 카드 2장, 푸터, 줄 보기면 가장 긴 이름 기준
        float footer = Ui.Measure(clockLbl.Text, clockLbl.Px, FontStyle.Regular) + Ui.Measure(creditLbl.Text, creditLbl.Px, FontStyle.Regular);
        autoWidth = Math.Max(S(330), (int)footer + S(20));
        if (rows) autoWidth = Math.Max(autoWidth, CardPainter.RowWidth(events, Fit * Ui.Dpi));

        Arrange();
        ResumeLayout(false);
    }

    const int TITLE_H = 68;       // 맨 위 Caption buttons와 앱 이름이 차지하는 높이
    int ButtonsWidth { get { return S(33) * toolbar.Items.Count; } }

    Size MinSize() {
        // 작은 카드 두 장이 나란히 들어가는 너비, 카드 한 줄이 온전히 보이는 높이
        return new Size(Math.Max(ButtonsWidth + S(96), S(292)) + S(18) * 2, S(62 + TITLE_H) + board.MinBody + S(46));
    }

    // 창 크기에 맞춰 요소를 배치한다 (Layout)
    void Arrange() {
        if (WindowState == FormWindowState.Minimized) { late = true; return; }     // 다시 펼 때 배치한다
        SuspendLayout();
        var wa = IsHandleCreated ? Screen.FromControl(this).WorkingArea : Screen.PrimaryScreen.WorkingArea;
        Size min = MinSize();
        int PX  = S(18), bar = S(16 + TITLE_H), top = S(62 + TITLE_H), foot = S(46);
        int CW  = maximized ? wa.Width - PX * 2 : custom.IsEmpty ? autoWidth
                : Math.Max(min.Width, Math.Min(custom.Width, wa.Width)) - PX * 2;
        int bleed = S(CardBoard.BLEED), boardW = CW + bleed + S(CardBoard.GUTTER);   // 카드가 커지거나 떠오를 자리만큼 넓게

        int bodyH = maximized ? wa.Height : custom.Height > 0 ? Math.Max(min.Height, Math.Min(custom.Height, wa.Height)) : 0;
        if (bodyH > 0) bodyH -= top + foot;            // 0 = 내용에 맞춤
        int fit = board.Relayout(boardW, bodyH, wa.Height - top - foot - S(40), resizing != 0);
        if (bodyH == 0) bodyH = empty ? S(90) : fit;

        // 끄는 중이면 반대쪽 가장자리를 제자리에 둔다
        int   W  = CW + PX * 2, H = top + bodyH + foot;
        Point at = maximized ? wa.Location : caption.Maximized ? restoreAt : Location;
        if (resizing != 0) {
            Rectangle b = resizeBounds;
            at = new Point((resizing & EDGE_L) != 0 ? b.Right - W : b.X, (resizing & EDGE_T) != 0 ? b.Bottom - H : b.Y);
        }

        // 컨트롤을 먼저 옮겨 새 화면을 그려 둔 다음, 창 위치와 크기를 한 번에 바꾼다
        bool whole = frame.Usable;
        WindowFrame.Moving = whole;
        int capW = S(CaptionButtons.CELL * 3), x = PX + CW - ButtonsWidth;
        caption.Maximized = maximized;
        caption.Scale1    = Fit * Ui.Dpi;
        caption.SetBounds(W - capW, 0, capW, S(CaptionButtons.TALL));
        titleLbl.SetBounds(PX + S(3), S(30), CW - S(3), S(50));
        toolbar.SetBounds(x + S(7), bar, ButtonsWidth, S(33));       // 마지막 버튼 그림이 카드 끝과 맞게
        chip.Height = S(33);         // 너비 계산이 높이를 쓰므로 먼저 정한다
        chip.SetBounds(PX + S(4), bar, chip.FitWidth(x - PX - S(6)), chip.Height);

        board.SetBounds(PX - bleed, top - bleed, boardW, Math.Min(bodyH, board.BodyHeight) + bleed * 2);
        board.ScrollTo(board.Scroll);   // 일정이 줄거나 창이 커졌을 때 범위 안으로
        emptyLbl.SetBounds(PX, top, CW, bodyH);

        int fy = top + bodyH + S(13), clockW = (int)Ui.Measure(clockLbl.Text, clockLbl.Px, FontStyle.Regular) + S(12);
        clockLbl.SetBounds(PX + S(4), fy, Math.Min(clockW, CW), S(20));
        creditLbl.SetBounds(clockLbl.Right, fy, Math.Max(0, PX + CW - S(6) - clockLbl.Right), S(20));
        creditLbl.Visible = creditLbl.Width >= Ui.Measure(creditLbl.Text, creditLbl.Px, FontStyle.Regular);

        WindowFrame.Moving = false;
        if (whole) frame.Render(new Size(W, H), delegate(Graphics g) { DrawGrip(g, new Size(W, H)); });
        SetBounds(at.X, at.Y, W, H);
        Native.RoundCorners(this, Corner);
        ResumeLayout(false);
        if (whole) frame.Present(); else Native.RedrawNow(this);
        if (resizing == 0) frame.Release();      // 화면만 한 메모리라 다 쓰면 돌려준다
    }

    int Corner { get { return maximized ? 0 : S(22); } }
    protected override void OnShown(EventArgs e) { base.OnShown(e); Native.RoundCorners(this, Corner); }
}

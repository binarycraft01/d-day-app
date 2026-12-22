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
[assembly: AssemblyVersion("7.1.0.0")]

// ── 테마 정의 ────────────────────────────────────────────────
// 배경/텍스트는 모든 테마 공통 뉴트럴, 테마색은 포인트(accent) 전용
struct ColorTheme {
    public string Key, Label;
    public Color Sample, cBg, cAc, cTx, cSub, cDv, cDi;
}

static class Themes {
    // 다크 뉴트럴 팔레트
    static readonly Color DBg  = Color.FromArgb(26, 27, 31);
    static readonly Color DTx  = Color.FromArgb(230, 232, 237);
    static readonly Color DSub = Color.FromArgb(140, 144, 154);
    static readonly Color DDv  = Color.FromArgb(50, 52, 60);
    static readonly Color DDi  = Color.FromArgb(38, 40, 46);

    // 라이트 뉴트럴 팔레트
    static readonly Color LBg  = Color.FromArgb(246, 247, 249);
    static readonly Color LTx  = Color.FromArgb(32, 34, 40);
    static readonly Color LSub = Color.FromArgb(112, 116, 126);
    static readonly Color LDv  = Color.FromArgb(222, 224, 230);
    static readonly Color LDi  = Color.FromArgb(232, 234, 238);

    // 라이트 모드 accent 최소 명도대비 (WCAG 큰 글씨 기준 3:1 + 여유)
    const float LIGHT_MIN_CONTRAST = 3.4f;

    static ColorTheme Mk(string key, string label, Color accent) {
        return new ColorTheme {
            Key=key, Label=label, Sample=accent,
            cBg=DBg, cAc=accent, cTx=DTx, cSub=DSub, cDv=DDv, cDi=DDi
        };
    }

    public static readonly ColorTheme[] All = new ColorTheme[] {
        Mk("red",    "빨강", Color.FromArgb(255, 107, 107)),
        Mk("orange", "주황", Color.FromArgb(255, 159,  67)),
        Mk("yellow", "노랑", Color.FromArgb(250, 215,  70)),
        Mk("green",  "초록", Color.FromArgb( 72, 219, 140)),
        Mk("blue",   "파랑", Color.FromArgb( 86, 182, 255)),
        Mk("indigo", "남색", Color.FromArgb(133, 133, 255)),
        Mk("violet", "보라", Color.FromArgb(196, 120, 255)),
    };

    public static bool IsValidKey(string key) {
        if (string.IsNullOrEmpty(key)) return false;
        foreach (var c in All) if (c.Key == key) return true;
        return false;
    }

    public static string LabelOf(string key) {
        foreach (var c in All) if (c.Key == key) return c.Label;
        return "기본";
    }

    public static ColorTheme Get(string key) { return Get(key, false); }

    public static ColorTheme Get(string key, bool light) {
        ColorTheme t = All[4];
        foreach (var c in All) if (c.Key == key) { t = c; break; }
        if (light) {
            // 라이트 모드: 뉴트럴 교체 + accent는 명도대비 기준으로 필요한 만큼만 어둡게
            // (고정 20%로는 노랑·초록이 흰 배경에서 대비 부족)
            t.cBg = LBg;  t.cTx = LTx;  t.cSub = LSub;
            t.cDv = LDv;  t.cDi = LDi;
            t.cAc = Ui.EnsureContrast(t.cAc, LBg, LIGHT_MIN_CONTRAST);
        }
        return t;
    }
}

// ── 공용 그리기 유틸 ─────────────────────────────────────────
static class Ui {
    public static GraphicsPath Rounded(Rectangle r, int rad) {
        if (rad < 1) rad = 1;
        var gp = new GraphicsPath();
        gp.AddArc(r.X, r.Y, rad*2, rad*2, 180, 90);
        gp.AddArc(r.Right-rad*2, r.Y, rad*2, rad*2, 270, 90);
        gp.AddArc(r.Right-rad*2, r.Bottom-rad*2, rad*2, rad*2, 0, 90);
        gp.AddArc(r.X, r.Bottom-rad*2, rad*2, rad*2, 90, 90);
        gp.CloseFigure();
        return gp;
    }

    public static Color Blend(Color a, Color b, float t) {
        return Color.FromArgb(
            (int)(a.R + (b.R - a.R) * t),
            (int)(a.G + (b.G - a.G) * t),
            (int)(a.B + (b.B - a.B) * t));
    }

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

    // 주어진 배경 위에 올릴 글자색 (어두운 글자 / 흰 글자)
    public static Color ReadableOn(Color bg) {
        Color dark = Color.FromArgb(22, 23, 27);
        return Contrast(dark, bg) >= Contrast(Color.White, bg) ? dark : Color.White;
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

    // 윤달이 아닌 평달 기준. 그 해에 30일이 없으면 그 달의 마지막 날로 맞춘다
    public static bool TryToSolar(int y, int m, int d, out DateTime solar) {
        solar = DateTime.MinValue;
        try {
            int leap = Cal.GetLeapMonth(y);              // 윤달의 순번 (없으면 0)
            int idx  = (leap > 0 && m >= leap) ? m + 1 : m;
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

    public static List<DEvent> Load(string path) {
        var r = new List<DEvent>();
        if (!File.Exists(path)) return r;
        try {
            foreach (var line in File.ReadAllLines(path, Encoding.UTF8)) {
                DEvent ev = ParseLine(line);
                if (ev != null) r.Add(ev);
            }
        } catch (IOException) {} catch (UnauthorizedAccessException) {}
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

    // 임시 파일에 먼저 쓴 뒤 교체 → 쓰기 도중 실패해도 원본 보존
    public static void Save(string path, List<DEvent> list) {
        var sb = new StringBuilder(Header);
        foreach (var ev in list)
            if (Sanitize(ev.Name).Length > 0) sb.Append(FormatLine(ev)).Append("\r\n");
        string tmp = path + ".tmp";
        try {
            File.WriteAllText(tmp, sb.ToString(), new UTF8Encoding(true));
            File.Copy(tmp, path, true);
        } finally {
            try { if (File.Exists(tmp)) File.Delete(tmp); } catch {}
        }
    }

    // 한 건만 바꾼다. 메모장으로 그 사이 고쳤을 수 있으니 파일을 다시 읽어 같은 줄을 찾는다.
    // before == null 이면 추가, after == null 이면 삭제
    public static void Replace(string path, DEvent before, DEvent after) {
        var list = Load(path);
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
    const int MAX_SIDE = 900;
    public static readonly string Dir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "images");

    // 폴더 밖을 가리키는 값은 무시
    public static string SafeName(string s) {
        try { return Path.GetFileName(s) == s ? s : ""; } catch (ArgumentException) { return ""; }
    }

    // 사진 파일을 읽어 방향 보정 + 축소한 사본을 만든다 (원본 파일은 잠그지 않음)
    public static Bitmap ReadScaled(string file) {
        using (var ms = new MemoryStream(File.ReadAllBytes(file)))
        using (var src = Image.FromStream(ms)) {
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
    EventTemplate Lun(int m, int d)       { Lunar = true; M = m; D = d; return this; }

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

    public static readonly string[] Categories = { "전체", "커플", "가족", "학생", "직장", "건강", "음력" };

    public static readonly EventTemplate[] More = new EventTemplate[] {
        new EventTemplate("가족 모임",   "home",     CountMode.DDay,     "모이는 날",   "가족"),
        new EventTemplate("개학",        "school",   CountMode.DDay,     "개학일",      "학생"),
        new EventTemplate("건강검진",    "health",   CountMode.DDay,     "검진일",      "건강"),
        new EventTemplate("결혼기념일",  "ring",     CountMode.DDay,     "결혼한 날",   "커플").Rep(RepeatRule.Yearly),
        new EventTemplate("결혼식",      "ring",     CountMode.DDay,     "예식일",      "커플"),
        new EventTemplate("금연",        "health",   CountMode.Days,     "금연 시작일", "건강"),
        new EventTemplate("기일",        "calendar", CountMode.DDay,     "음력 날짜",   "음력").Rep(RepeatRule.Yearly).Lun(0, 0),
        new EventTemplate("만 나이",     "calendar", CountMode.Age,      "태어난 날",   "가족"),
        new EventTemplate("방학",        "school",   CountMode.DDay,     "방학식",      "학생"),
        new EventTemplate("설날",        "home",     CountMode.DDay,     "음력 날짜",   "음력").Rep(RepeatRule.Yearly).Lun(1, 1),
        new EventTemplate("월급날",      "work",     CountMode.DDay,     "월급날",      "직장").Rep(RepeatRule.Monthly),
        new EventTemplate("음력 생일",   "cake",     CountMode.Birthday, "음력 생일",   "음력").Lun(0, 0),
        new EventTemplate("이사",        "home",     CountMode.DDay,     "이사일",      "가족"),
        new EventTemplate("입사일",      "work",     CountMode.Days,     "입사한 날",   "직장"),
        new EventTemplate("자격증 시험", "exam",     CountMode.DDay,     "시험일",      "학생"),
        new EventTemplate("추석",        "home",     CountMode.DDay,     "음력 날짜",   "음력").Rep(RepeatRule.Yearly).Lun(8, 15),
        new EventTemplate("프로젝트 마감","work",    CountMode.DDay,     "마감일",      "직장"),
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

    static string Quote(string path) { return "\"" + path + "\""; }

    public static bool IsEnabled() {
        try {
            using (var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RegPath, false)) {
                if (key == null) return false;
                return key.GetValue(RegName) != null;
            }
        } catch { return false; }
    }

    public static bool Enable(string exePath) {
        try {
            using (var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RegPath, true)) {
                if (key == null) return false;
                key.SetValue(RegName, Quote(exePath));
                return key.GetValue(RegName) != null;
            }
        } catch { return false; }
    }

    public static void Disable() {
        try {
            using (var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RegPath, true)) {
                if (key == null) return;
                key.DeleteValue(RegName, false);
                foreach (string old in LegacyNames) key.DeleteValue(old, false);
            }
        } catch {}
    }

    // 시작 시 1회: 예전 이름 등록을 새 이름으로 옮기고,
    // 폴더를 옮겨 등록 경로의 exe가 없어졌으면 현재 위치로 고친다.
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
                bool broken = cur != null && !File.Exists(cur.Trim('"'));
                if (hadLegacy || broken) key.SetValue(RegName, Quote(exePath));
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

// ── 토글 스위치 ──────────────────────────────────────────────
class ToggleSwitch : Control {
    bool _on;
    Color _accentOn  = Color.FromArgb(86, 182, 255);
    Color _accentOff = Color.FromArgb(58, 61, 70);

    public bool On {
        get { return _on; }
        set { _on = value; Invalidate(); }
    }
    public Color AccentOn  { set { _accentOn  = value; Invalidate(); } }
    public Color AccentOff { set { _accentOff = value; Invalidate(); } }
    public event EventHandler Toggled;

    public ToggleSwitch() {
        Size   = new Size(48, 24);
        Cursor = Cursors.Hand;
        SetStyle(
            ControlStyles.UserPaint |
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer, true);
    }

    protected override void OnClick(EventArgs e) {
        _on = !_on;
        Invalidate();
        if (Toggled != null) Toggled(this, EventArgs.Empty);
        base.OnClick(e);
    }

    protected override void OnPaint(PaintEventArgs e) {
        var g = e.Graphics;
        using (var br = new SolidBrush(BackColor)) g.FillRectangle(br, ClientRectangle);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        Color bg = _on ? _accentOn : _accentOff;
        using (var gp = new GraphicsPath()) {
            int h = Height, w = Width;
            gp.AddArc(0, 0, h, h, 90, 180);
            gp.AddArc(w - h, 0, h, h, 270, 180);
            gp.CloseFigure();
            using (var br = new SolidBrush(bg)) g.FillPath(br, gp);
        }
        int pad = 3, kd = Height - pad * 2;
        int kx  = _on ? Width - Height + pad : pad;
        using (var br = new SolidBrush(Color.White))
            g.FillEllipse(br, kx, pad, kd, kd);
    }
}

// ── 아이콘 버튼 (hover 시 둥근 배경 하이라이트) ──────────────
// Glyph가 있으면 글자 대신 Icons의 선 그림을 그린다
class IconButton : Control {
    bool hover;
    public string Glyph = "";
    public Color GlyphColor = Color.Gray;
    public Color GlyphHover = Color.White;
    public Color HoverBack  = Color.FromArgb(50, 52, 60);
    public int   Radius     = 8;

    public IconButton() {
        Cursor = Cursors.Hand;
        SetStyle(
            ControlStyles.UserPaint |
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer, true);
    }

    protected override void OnMouseEnter(EventArgs e) { hover = true;  Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnPaint(PaintEventArgs e) {
        var g = e.Graphics;
        using (var br = new SolidBrush(BackColor)) g.FillRectangle(br, ClientRectangle);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        if (hover) {
            using (var gp = Ui.Rounded(new Rectangle(1, 1, Width-3, Height-3), Radius))
            using (var br = new SolidBrush(HoverBack)) g.FillPath(br, gp);
        }
        Color c = hover ? GlyphHover : GlyphColor;
        if (Glyph.Length > 0) {
            float s = Math.Min(Width, Height) * 0.56f;
            Icons.DrawGlyph(g, Glyph, new RectangleF((Width - s) / 2f, (Height - s) / 2f, s, s), c);
        } else {
            TextRenderer.DrawText(g, Text, Font, ClientRectangle, c,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
    }
}

// ── 아이콘 (직접 그린 벡터 그림) ─────────────────────────────
static class Icons {
    public static readonly string[] Keys = {
        "calendar", "heart", "cake", "star", "exam", "baby", "paw", "plane",
        "scale", "home", "school", "health", "ring", "work"
    };
    static readonly string[] Labels = {
        "달력", "하트", "케이크", "별", "시험지", "아기", "발자국", "비행기",
        "체중계", "집", "학교", "건강", "반지", "가방"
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
                case "classic":
                    for (int i = 0; i < 3; i++) { g.FillRectangle(br, 3, 5 + i * 9, 16, 3); g.FillRectangle(br, 23, 5 + i * 9, 6, 3); }
                    break;
                case "folder":
                    g.FillRectangle(br, 3, 6, 11, 5);
                    g.FillRectangle(br, 3, 9, 26, 17);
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
                case "right":
                    Line(g, c, 4f, 11, 6, 21, 16, 11, 26);
                    break;
            }
        }
        g.Restore(st);
    }
}

// ── 테마에 맞춘 메뉴 (Context menu / Dropdown menu) ──────────
class ThemedMenuRenderer : ToolStripProfessionalRenderer {
    readonly ColorTheme th;

    class Table : ProfessionalColorTable {
        readonly Color back, sel, line;
        public Table(Color back, Color sel, Color line) {
            this.back = back; this.sel = sel; this.line = line;
            UseSystemColors = false;
        }
        public override Color ToolStripDropDownBackground   { get { return back; } }
        public override Color ImageMarginGradientBegin      { get { return back; } }
        public override Color ImageMarginGradientMiddle     { get { return back; } }
        public override Color ImageMarginGradientEnd        { get { return back; } }
        public override Color MenuBorder                    { get { return line; } }
        public override Color MenuItemBorder                { get { return sel; } }
        public override Color MenuItemSelected              { get { return sel; } }
        public override Color MenuItemSelectedGradientBegin { get { return sel; } }
        public override Color MenuItemSelectedGradientEnd   { get { return sel; } }
        public override Color SeparatorDark                 { get { return line; } }
        public override Color SeparatorLight                { get { return back; } }
    }

    ThemedMenuRenderer(ColorTheme th) : base(new Table(th.cDi, th.cDv, th.cDv)) {
        this.th = th;
        RoundedEdges = false;
    }

    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e) {
        var mi = e.Item as ToolStripMenuItem;
        bool badge = mi != null && e.Text == mi.ShortcutKeyDisplayString;
        e.TextColor = !e.Item.Enabled || badge ? th.cSub
                    : mi != null && mi.Checked ? th.cAc : th.cTx;
        base.OnRenderItemText(e);
    }

    protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e) {
        Rectangle r = e.ImageRectangle;
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using (var pen = new Pen(th.cAc, 2f))
            e.Graphics.DrawLines(pen, new Point[] {
                new Point(r.X + 3, r.Y + r.Height / 2),
                new Point(r.X + r.Width / 2 - 1, r.Bottom - 4),
                new Point(r.Right - 2, r.Y + 4) });
    }

    public static ContextMenuStrip NewMenu(ColorTheme th) {
        return new ContextMenuStrip { Renderer = new ThemedMenuRenderer(th), BackColor = th.cDi };
    }

    public static ToolStripMenuItem Add(ContextMenuStrip m, string text, bool check, MethodInvoker action) {
        var it = new ToolStripMenuItem(text) { Checked = check };
        // 메뉴가 닫힌 뒤에 실행 → 메뉴를 해제하거나 새 창을 띄워도 안전
        it.Click += delegate { m.BeginInvoke(action); };
        m.Items.Add(it);
        return it;
    }
}

// ── 그룹 선택 버튼 (Dropdown button) ─────────────────────────
class ChipButton : Control {
    bool hover;
    public Color Fill, HoverFill;
    public bool ShowFolder = true, ShowArrow = true, Flat;   // Flat = 바탕 없이 글자만

    public ChipButton() {
        Cursor = Cursors.Hand;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    }

    // 글자 길이에 맞춘 너비
    public int FitWidth(int max) {
        int w = TextRenderer.MeasureText(Text, Font).Width + Height * 2 / 3;
        if (ShowFolder) w += Height * 2 / 3;
        if (ShowArrow)  w += Height / 2;
        return Math.Min(w, max);
    }

    protected override void OnMouseEnter(EventArgs e) { hover = true;  Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnPaint(PaintEventArgs e) {
        var g = e.Graphics;
        g.Clear(BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        if (!Flat || hover)
            using (var gp = Ui.Rounded(new Rectangle(0, 0, Width - 1, Height - 1), Height / 2 - 1))
            using (var br = new SolidBrush(hover ? HoverFill : Fill)) g.FillPath(br, gp);

        int x = Flat ? Height / 6 : Height / 3, right = Width - Height / 3;
        float s = Height * 0.44f;
        if (ShowFolder) {
            Icons.DrawGlyph(g, "folder", new RectangleF(x, (Height - s) / 2f, s, s), ForeColor);
            x += Height * 2 / 3;
        }
        if (ShowArrow) {
            float a = Height * 0.30f;
            Icons.DrawGlyph(g, "down", new RectangleF(right - a, (Height - a) / 2f, a, a), ForeColor);
            right -= Height / 2;
        }
        TextRenderer.DrawText(g, Text, Font, new Rectangle(x, 0, Math.Max(1, right - x), Height), ForeColor,
            TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix |
            (ShowFolder || ShowArrow ? TextFormatFlags.Left : TextFormatFlags.HorizontalCenter));
    }
}

// ── 카드 그리기 (위젯 목록과 편집 창 미리보기가 같이 쓴다) ───
enum ViewMode { Classic, Small, Medium, Large, List }   // Classic = v6.5까지의 위젯 화면

class CardPainter : IDisposable {
    const string FONT = "Malgun Gothic";
    static readonly Color Ink = Color.FromArgb(28, 30, 36);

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
    static Bitmap Cover(Bitmap src, int w, int h) {
        var bmp = new Bitmap(w, h);
        float k  = Math.Max(w / (float)src.Width, h / (float)src.Height);
        float sw = w / k, sh = h / k;
        using (var g = Graphics.FromImage(bmp)) {
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode   = PixelOffsetMode.HighQuality;
            g.DrawImage(src, new Rectangle(0, 0, w, h),
                (src.Width - sw) / 2f, (src.Height - sh) / 2f, sw, sh, GraphicsUnit.Pixel);
            using (var br = new SolidBrush(Color.FromArgb(105, 0, 0, 0))) g.FillRectangle(br, 0, 0, w, h);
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
        cache[key] = b = src == null ? null : Cover(src, w, h);
        return b;
    }

    static void Text(Graphics g, string s, float px, FontStyle st, Color c, RectangleF r,
                     StringAlignment align, bool shrink) {
        if (s.Length == 0) return;
        using (var sf = new StringFormat(StringFormat.GenericTypographic)) {
            sf.Alignment     = align;
            sf.LineAlignment = StringAlignment.Center;
            sf.FormatFlags   = StringFormatFlags.NoWrap;   // 기본값의 LineLimit은 칸이 낮으면 글자를 통째로 숨긴다
            sf.Trimming      = StringTrimming.EllipsisCharacter;
            var f = new Font(FONT, px, st, GraphicsUnit.Pixel);
            try {
                if (shrink) {
                    float w = g.MeasureString(s, f, PointF.Empty, sf).Width;
                    if (w > r.Width) {
                        f.Dispose();
                        f = new Font(FONT, Math.Max(6f, px * r.Width / w * 0.98f), st, GraphicsUnit.Pixel);
                    }
                }
                using (var br = new SolidBrush(c)) g.DrawString(s, f, br, r, sf);
            } finally { f.Dispose(); }
        }
    }

    // photo: 아직 저장하지 않은 사진 미리보기 (없으면 ev.Image를 읽는다)
    public void Card(Graphics g, Rectangle r, DEvent ev, DDayInfo info, ColorTheme th, float k,
                     ViewMode view, bool hover, Bitmap photo) {
        g.SmoothingMode     = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;

        Bitmap temp = photo == null ? null : Cover(photo, r.Width, r.Height);
        Bitmap bg   = temp ?? Photo(ev.Image, r.Width, r.Height);
        Color fg;
        using (var gp = Ui.Rounded(new Rectangle(r.X, r.Y, r.Width - 1, r.Height - 1), (int)(20 * k))) {
            if (bg != null) {
                using (var tb = new TextureBrush(bg)) {
                    tb.TranslateTransform(r.X, r.Y);
                    g.FillPath(tb, gp);
                }
                fg = Color.White;
            } else {
                Color c = Themes.Get(ev.ColorKey.Length == 0 ? th.Key : ev.ColorKey).Sample;
                using (var lb = new LinearGradientBrush(new Rectangle(r.X - 1, r.Y - 1, r.Width + 2, r.Height + 2),
                           Ui.Blend(c, Color.White, 0.72f), Ui.Blend(c, Color.White, 0.30f), 60f))
                    g.FillPath(lb, gp);
                fg = Ink;
            }
            if (info.Past)
                using (var br = new SolidBrush(Color.FromArgb(110, th.cBg))) g.FillPath(br, gp);
            if (info.Near)   // 임박(D-7 이내)과 당일은 테두리로 강조
                using (var pen = new Pen(Color.FromArgb(235, 77, 75), Math.Max(2f, 2.5f * k))) {
                    pen.Alignment = PenAlignment.Inset;
                    g.DrawPath(pen, gp);
                }
            if (hover)
                using (var pen = new Pen(th.cAc, Math.Max(2f, 2f * k))) g.DrawPath(pen, gp);
        }
        if (temp != null) temp.Dispose();

        Color sub  = Color.FromArgb(bg != null ? 225 : 190, fg);
        bool  big  = view == ViewMode.Large;
        float pad  = (big ? 20 : 14) * k;
        float ic   = (big ? 34 : 26) * k;
        float tx   = r.X + pad + ic + 9 * k;
        float tw   = r.Right - pad - tx;
        float main = (big ? 48 : view == ViewMode.Medium ? 30 : 32) * k;

        // 중간 보기: 왼쪽에 이름, 오른쪽에 숫자
        if (view == ViewMode.Medium) {
            float half = r.Width * 0.46f;
            Icons.Draw(g, ev.Icon, new RectangleF(r.X + pad, r.Y + pad, ic, ic));
            Text(g, ev.Name, 14 * k, FontStyle.Bold, fg,
                 new RectangleF(tx, r.Y + 11 * k, tw, 18 * k), StringAlignment.Near, false);
            Text(g, DDayCalc.InputDateStr(ev), 11 * k, FontStyle.Regular, sub,
                 new RectangleF(tx, r.Y + 29 * k, tw - half * 0.55f, 15 * k), StringAlignment.Near, false);
            Text(g, info.Main, main, FontStyle.Bold, fg,
                 new RectangleF(r.Right - pad - half, r.Bottom - 57 * k, half, 34 * k), StringAlignment.Far, true);
            Text(g, info.Sub, 11 * k, FontStyle.Regular, sub,
                 new RectangleF(r.X + pad, r.Bottom - 23 * k, r.Width - pad * 2, 15 * k), StringAlignment.Far, true);
            return;
        }

        Icons.Draw(g, ev.Icon, new RectangleF(r.X + pad, r.Y + pad, ic, ic));
        float n = big ? 19 : 14, d = big ? 13 : 11;
        Text(g, ev.Name, n * k, FontStyle.Bold, fg,
             new RectangleF(tx, r.Y + pad - 3 * k, tw, (n + 5) * k), StringAlignment.Near, false);
        Text(g, DDayCalc.InputDateStr(ev), d * k, FontStyle.Regular, sub,
             new RectangleF(tx, r.Y + pad + (n + 2) * k, tw, (d + 4) * k), StringAlignment.Near, true);

        float subH = (d + 5) * k;
        var full = new RectangleF(r.X + pad, 0, r.Width - pad * 2, 0);
        Text(g, info.Main, main, FontStyle.Bold, fg,
             new RectangleF(full.X, r.Bottom - pad - subH - main * 1.25f, full.Width, main * 1.25f),
             StringAlignment.Far, true);
        Text(g, info.Sub, d * k, FontStyle.Regular, sub,
             new RectangleF(full.X, r.Bottom - pad - subH + 3 * k, full.Width, subH), StringAlignment.Far, true);
    }

    // 이름과 날짜가 잘리지 않는 줄 너비 (이름은 420까지)
    public static int RowWidth(List<DEvent> events, float k, bool icon) {
        int max = 0;
        using (var fn = new Font(FONT, 13.5f * k, FontStyle.Regular, GraphicsUnit.Pixel))
            foreach (var ev in events)
                max = Math.Max(max, Math.Min(TextRenderer.MeasureText(ev.Name, fn).Width, (int)(420 * k)));
        return max + (int)((104 + 18 + (icon ? 34 : 0)) * k);
    }

    // 목록 보기 한 줄. 긴급도에 따라 색을 달리한다
    public void Row(Graphics g, Rectangle r, DEvent ev, DDayInfo info, ColorTheme th, bool light, float k, bool hover, bool icon) {
        g.SmoothingMode     = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        if (hover)
            using (var gp = Ui.Rounded(new Rectangle(r.X, r.Y, r.Width - 1, r.Height - 1), (int)(10 * k)))
            using (var br = new SolidBrush(th.cDi)) g.FillPath(br, gp);

        Color ac = ev.ColorKey.Length == 0 ? th.cAc : Themes.Get(ev.ColorKey, light).cAc;
        Color name = th.cTx, date = th.cSub, num = ac;
        if (info.Past) {
            name = th.cSub; num = th.cSub;
            date = Ui.Blend(th.cSub, th.cBg, 0.35f);
        } else if (info.Near) {
            // 임박(D-7 이내): 배경과 반대 방향으로 강조
            num = light ? Ui.Blend(ac, Color.Black, 0.22f) : Ui.Blend(ac, Color.White, 0.30f);
        }
        float pad = 6 * k, ic = 24 * k, numW = 104 * k;
        if (icon) Icons.Draw(g, ev.Icon, new RectangleF(r.X + pad, r.Y + (r.Height - ic) / 2f, ic, ic));
        float tx = r.X + pad + (icon ? ic + 10 * k : 0), tw = r.Right - pad - numW - 6 * k - tx;
        Text(g, ev.Name, 13.5f * k, FontStyle.Regular, name, new RectangleF(tx, r.Y + 5 * k, tw, 19 * k), StringAlignment.Near, false);
        Text(g, DDayCalc.InputDateStr(ev), 11 * k, FontStyle.Regular, date, new RectangleF(tx, r.Y + 25 * k, tw, 15 * k), StringAlignment.Near, false);

        var nr = new RectangleF(r.Right - pad - numW, r.Y, numW, r.Height);
        if (info.Diff == 0 && !info.CountingUp) {
            var pill = new Rectangle((int)(nr.Right - 92 * k), (int)(r.Y + (r.Height - 28 * k) / 2f), (int)(92 * k), (int)(28 * k));
            using (var gp = Ui.Rounded(pill, pill.Height / 2 - 1))
            using (var br = new SolidBrush(ac)) g.FillPath(br, gp);
            Text(g, info.Main, 18 * k, FontStyle.Bold, Ui.ReadableOn(ac), pill, StringAlignment.Center, true);
        } else {
            Text(g, info.Main, 20 * k, FontStyle.Bold, num, nr, StringAlignment.Far, true);
        }
    }
}

// ── 카드 목록 (Card grid) ────────────────────────────────────
// 카드마다 컨트롤을 만들지 않고 한 컨트롤이 전부 그린다 (Custom drawing)
class CardBoard : Control {
    class Item { public DEvent Ev; public DDayInfo Info; public Rectangle Rect; }

    readonly CardPainter painter = new CardPainter();
    readonly ToolTip     tip     = new ToolTip();
    readonly List<Item>  items   = new List<Item>();

    ColorTheme theme;
    bool       light;
    float      k = 1f;
    ViewMode   view;
    int        contentH, scrollY, hover = -1;
    Point      downAt;
    bool       down;

    public event Action<DEvent>        CardClick;
    public event Action<DEvent, Point> CardMenu;     // 빈 곳이면 null
    public event MethodInvoker         DragStart;

    public CardBoard() {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer, true);
        SetStyle(ControlStyles.Selectable, false);
    }

    protected override void Dispose(bool disposing) {
        if (disposing) { painter.Dispose(); tip.Dispose(); }
        base.Dispose(disposing);
    }

    int S(float v) { return (int)Math.Round(v * k); }

    // 오른쪽 끝 여백은 스크롤 표시 자리
    public const int GUTTER = 10;
    const int ROW_H = 48;
    int CardsWidth { get { return Width - S(GUTTER); } }

    public int ContentHeight { get { return contentH; } }
    public int Scroll        { get { return scrollY; } }

    // 한 번에 보여줄 최대 높이 (작게 3줄, 중간 5줄, 크게 2줄, 목록 10줄)
    public int PreferredMaxHeight {
        get {
            switch (view) {
                case ViewMode.Small:  return items.Count == 0 ? 0 : items[0].Rect.Height * 3 + S(10) * 2;
                case ViewMode.Medium: return S(92) * 5 + S(10) * 4;
                case ViewMode.Large:  return S(200) * 2 + S(10);
                case ViewMode.Classic: return int.MaxValue;   // 예전처럼 전부 보여주고 화면 높이에서만 제한
                default:              return S(ROW_H) * 10;
            }
        }
    }

    // events는 표시 순서대로. 너비를 먼저 정한 뒤 호출한다
    public void SetItems(List<DEvent> events, ColorTheme theme, bool light, float scale, ViewMode view, DateTime now) {
        this.theme = theme; this.light = light; this.k = scale; this.view = view;
        BackColor = theme.cBg;
        painter.ClearCache();
        items.Clear();
        hover = -1;

        foreach (var ev in events) items.Add(new Item { Ev=ev, Info=DDayCalc.Compute(ev, now) });
        Relayout();
    }

    // 폭에 맞춰 열 수와 카드 크기를 다시 정한다 (Responsive layout)
    public void Relayout() {
        painter.ClearSized();
        bool rows = view == ViewMode.List || view == ViewMode.Classic;
        int gap   = rows ? 0 : S(10), W = CardsWidth;
        int minW  = S(view == ViewMode.Small ? 140 : 300);
        int cols  = rows ? 1 : Math.Max(1, (W + gap) / (minW + gap));
        int w     = (W - gap * (cols - 1)) / cols;
        int h     = view == ViewMode.Small ? w : S(view == ViewMode.Medium ? 92 : view == ViewMode.Large ? 200 : ROW_H);
        for (int i = 0; i < items.Count; i++)
            items[i].Rect = new Rectangle(i % cols * (w + gap), i / cols * (h + gap), w, h);
        contentH = items.Count == 0 ? 0 : items[items.Count - 1].Rect.Bottom;
        Invalidate();
    }

    public void ScrollTo(int y) {
        int v = Math.Max(0, Math.Min(y, contentH - Height));
        if (v == scrollY) return;
        scrollY = v;
        Invalidate();
    }

    // 1초마다: 남은 시간이 보이는 카드만 다시 그린다
    public void Tick(DateTime now) {
        if (view == ViewMode.List || view == ViewMode.Classic) return;   // 남은 시간을 보여주지 않음
        foreach (Item it in items) {
            if (!it.Info.LiveSub) continue;
            it.Info = DDayCalc.Compute(it.Ev, now);
            Rectangle r = it.Rect;
            r.Offset(0, -scrollY);
            if (r.IntersectsWith(ClientRectangle)) Invalidate(r);
        }
    }

    int HitTest(Point p) {
        p.Offset(0, scrollY);
        return items.FindIndex(delegate(Item it) { return it.Rect.Contains(p); });
    }

    void SetHover(int i) {
        if (i == hover) return;
        hover = i;
        Cursor = i >= 0 ? Cursors.Hand : Cursors.Default;
        tip.SetToolTip(this, i >= 0 ? items[i].Ev.Name : "");
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e) { SetHover(-1); base.OnMouseLeave(e); }

    protected override void OnMouseDown(MouseEventArgs e) {
        down   = e.Button == MouseButtons.Left;
        downAt = e.Location;
        base.OnMouseDown(e);
    }

    protected override void OnMouseMove(MouseEventArgs e) {
        // 조금이라도 끌면 창 이동, 제자리에서 떼면 클릭
        if (down && (Math.Abs(e.X - downAt.X) > 4 || Math.Abs(e.Y - downAt.Y) > 4)) {
            down = false;
            if (DragStart != null) DragStart();
        } else if (!down) {
            SetHover(HitTest(e.Location));
        }
        base.OnMouseMove(e);
    }

    protected override void OnMouseUp(MouseEventArgs e) {
        int i = HitTest(e.Location);
        if (e.Button == MouseButtons.Left && down && i >= 0 && CardClick != null) CardClick(items[i].Ev);
        if (e.Button == MouseButtons.Right && CardMenu != null) CardMenu(i >= 0 ? items[i].Ev : null, e.Location);
        down = false;
        base.OnMouseUp(e);
    }

    protected override void OnPaint(PaintEventArgs e) {
        var g = e.Graphics;
        g.Clear(BackColor);
        for (int i = 0; i < items.Count; i++) {
            Rectangle r = items[i].Rect;
            r.Offset(0, -scrollY);
            if (!r.IntersectsWith(e.ClipRectangle)) continue;
            if (view == ViewMode.List || view == ViewMode.Classic)
                painter.Row(g, r, items[i].Ev, items[i].Info, theme, light, k, i == hover, view == ViewMode.List);
            else painter.Card(g, r, items[i].Ev, items[i].Info, theme, k, view, i == hover, null);
        }
        if (contentH > Height) {
            // 스크롤 위치 표시 (Scroll indicator)
            int h = Math.Max(S(24), Height * Height / contentH), w = Math.Max(3, S(4));
            int y = (int)((long)(Height - h) * scrollY / (contentH - Height));
            using (var gp = Ui.Rounded(new Rectangle(Width - w - 1, y, w, h - 1), w / 2))
            using (var br = new SolidBrush(Color.FromArgb(170, theme.cSub))) g.FillPath(br, gp);
        }
    }
}

// ── 색상 고르는 줄 (Color swatch) ────────────────────────────
class SwatchRow : Control {
    static readonly string[] Keys = { "", "red", "orange", "yellow", "green", "blue", "indigo", "violet" };
    string key = "";
    public Color Ring = Color.White, ThemeColor = Color.Gray;
    public event EventHandler Changed;

    public string Key {
        get { return key; }
        set { key = Themes.IsValidKey(value) ? value : ""; Invalidate(); }
    }

    public SwatchRow() {
        Cursor = Cursors.Hand;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer, true);
    }

    protected override void OnMouseUp(MouseEventArgs e) {
        int i = e.X / (Width / Keys.Length);
        if (i >= 0 && i < Keys.Length && Keys[i] != key) {
            Key = Keys[i];
            if (Changed != null) Changed(this, EventArgs.Empty);
        }
        base.OnMouseUp(e);
    }

    protected override void OnPaint(PaintEventArgs e) {
        var g = e.Graphics;
        g.Clear(BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        int cell = Width / Keys.Length, d = Math.Min(cell, Height) - 10;
        for (int i = 0; i < Keys.Length; i++) {
            var r = new Rectangle(i * cell + (cell - d) / 2, (Height - d) / 2, d, d);
            using (var br = new SolidBrush(i == 0 ? ThemeColor : Themes.Get(Keys[i]).Sample)) g.FillEllipse(br, r);
            if (i == 0)   // 첫 칸 = 테마 색 따름
                using (var f = new Font("Malgun Gothic", d * 0.5f, FontStyle.Bold, GraphicsUnit.Pixel))
                    TextRenderer.DrawText(g, "T", f, r, Ui.ReadableOn(ThemeColor),
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            if (Keys[i] == key) {
                r.Inflate(3, 3);
                using (var pen = new Pen(Ring, 2f)) g.DrawEllipse(pen, r);
            }
        }
    }
}

// ── 색상 선택 점 (클릭: 다음 색 / 우클릭: 이전 색) ───────────
class ColorDot : Control {
    static readonly string[] Cycle = { "", "red", "orange", "yellow", "green", "blue", "indigo", "violet" };

    string key = "";
    bool   hover;
    public bool  Light;
    public Color RingColor  = Color.Gray;
    public Color HoverBack  = Color.FromArgb(50, 52, 60);

    public string Key {
        get { return key; }
        set { key = Themes.IsValidKey(value) ? value : ""; Invalidate(); }
    }

    public ColorDot() {
        Cursor = Cursors.Hand;
        SetStyle(
            ControlStyles.UserPaint |
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer, true);
    }

    protected override void OnMouseEnter(EventArgs e) { hover = true;  Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnMouseUp(MouseEventArgs e) {
        int i = Array.IndexOf(Cycle, key);
        if (i < 0) i = 0;
        if (e.Button == MouseButtons.Left)  i = (i + 1) % Cycle.Length;
        if (e.Button == MouseButtons.Right) i = (i + Cycle.Length - 1) % Cycle.Length;
        key = Cycle[i];
        Invalidate();
        base.OnMouseUp(e);
    }

    protected override void OnPaint(PaintEventArgs e) {
        var g = e.Graphics;
        using (var br = new SolidBrush(BackColor)) g.FillRectangle(br, ClientRectangle);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        if (hover) {
            using (var gp = Ui.Rounded(new Rectangle(0, 0, Width-1, Height-1), 6))
            using (var br = new SolidBrush(HoverBack)) g.FillPath(br, gp);
        }
        int d = Math.Min(Width, Height) - 10;
        var r = new Rectangle((Width - d) / 2, (Height - d) / 2, d, d);
        if (key.Length == 0) {
            // 기본 = 테마 색을 따름 → 빈 원
            using (var pen = new Pen(RingColor, 1.6f)) g.DrawEllipse(pen, r);
        } else {
            using (var br = new SolidBrush(Themes.Get(key, Light).cAc)) g.FillEllipse(br, r);
        }
    }
}

// ── 설정 줄 (이름 + 현재 값 + ›), 누르면 메뉴가 열린다 ───────
class SelectRow : Control {
    bool hover;
    string val = "";
    public ColorTheme Th;
    public string IconKey = "";
    public string Value { get { return val; } set { val = value; Invalidate(); } }

    public SelectRow() {
        Cursor = Cursors.Hand;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer, true);
    }
    protected override void OnMouseEnter(EventArgs e) { hover = true;  Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

    protected override void OnPaint(PaintEventArgs e) {
        var g = e.Graphics;
        g.Clear(BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        if (hover && Enabled)
            using (var gp = Ui.Rounded(new Rectangle(0, 0, Width - 1, Height - 1), 8))
            using (var br = new SolidBrush(Th.cDi)) g.FillPath(br, gp);
        TextRenderer.DrawText(g, Text, Font, new Rectangle(8, 0, 110, Height), Th.cSub,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
        int right = Width - 8;
        Icons.DrawGlyph(g, "right", new RectangleF(right - 11, (Height - 11) / 2f, 11, 11),
                        Enabled ? Th.cSub : Th.cDv);
        right -= 18;
        TextRenderer.DrawText(g, val, Font, new Rectangle(118, 0, right - 118, Height), Enabled ? Th.cTx : Th.cSub,
            TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        if (IconKey.Length > 0) {
            int tw = TextRenderer.MeasureText(val, Font).Width;
            Icons.Draw(g, IconKey, new RectangleF(right - tw - 24, (Height - 20) / 2f, 20, 20));
        }
    }
}

// ── 메인 진입점 ──────────────────────────────────────────────
static class Program {
    [STAThread]
    static void Main() {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new DDayForm());
    }
}

// ── 앱 정보 ──────────────────────────────────────────────────
static class AppInfo {
    public const string NAME         = "D-Day Desk";
    public const string TAGLINE      = "PC 바탕화면용 디데이 앱";
    public const string VERSION      = "v7.1";
    public const string RELEASE_DATE = "2026.12.23";
    public const string PURPOSE      = "PC 바탕화면에 중요한 디데이를 표시하는 앱";
    public const string COPYRIGHT    = "© 2026 김민수";
    public const string BUILT_WITH   = "Built with Claude";
    public const string FOOTER_TEXT  = NAME + " · " + BUILT_WITH;
    public const string REPO_URL     = "https://github.com/binarycraft01/d-day-app";
    public const string REPO_LABEL   = "github.com/binarycraft01/d-day-app";
}

// ── 공용 Win32 ───────────────────────────────────────────────
static class Native {
    [DllImport("user32.dll")] public static extern bool ReleaseCapture();
    [DllImport("user32.dll")] public static extern int  SendMessage(IntPtr h, int msg, int w, int l);

    // 창 이동 모달 루프 시작. SendMessage는 드래그가 끝나야 반환된다.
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
    ColorTheme theme;
    int   opacityPct;
    bool  topMostEnabled;
    bool  sortByDate;
    ColorMode colorMode;
    bool  lightMode;      // 지금 라이트 화면인지 (Auto면 Windows를 따라 바뀜)
    float scale = 1.0f;

    const string ALL_GROUPS = "전체";
    const int    ALARM_HOUR = 9;
    static readonly string[] ViewNames  = { "기본", "작게", "중간", "크게", "목록" };
    static readonly string[] ViewGlyphs = { "classic", "small", "medium", "large", "list" };

    ViewMode     view        = ViewMode.Small;
    string       groupFilter = "";                    // "" = 전체
    List<string> groups      = new List<string>();    // 일정이 없는 그룹도 기억
    DateTime     lastAlarm   = DateTime.MinValue;

    readonly CardBoard board    = new CardBoard();
    readonly ToolTip   tips     = new ToolTip();
    readonly Font      menuFont = new Font("Malgun Gothic", 9.5f);
    ContextMenuStrip   popup;
    NotifyIcon         tray;

    // 폰트 멤버
    Font fT, fN, fS, fDate;

    // 시계/자동 갱신
    Timer    clockTimer;
    Label    clockLbl;
    DateTime builtDate;

    // 창 크기 조절
    const int EDGE_L = 1, EDGE_R = 2, EDGE_T = 4, EDGE_B = 8;
    Size      custom = Size.Empty;    // 직접 정한 창 크기 (Empty = 내용에 맞춤)
    int       resizing;               // 끌고 있는 가장자리 (EDGE_ 조합, 0 = 아님)
    Point     resizeStart;
    Rectangle resizeBounds;

    // 화면 요소 (크기가 바뀔 때 다시 만들지 않고 위치만 옮긴다)
    ChipButton chip;
    Label      creditLbl, emptyLbl;
    readonly List<IconButton> headerBtns = new List<IconButton>();
    int        autoWidth;

    // 모니터 구성 변경 감지
    EventHandler displayHandler;

    public DDayForm() {
        baseDir      = AppDomain.CurrentDomain.BaseDirectory;
        eventsFile   = Path.Combine(baseDir, "events.txt");
        posFile      = Path.Combine(baseDir, "position.txt");
        settingsFile = Path.Combine(baseDir, "settings.txt");

        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar   = true;
        StartPosition   = FormStartPosition.Manual;
        Text            = AppInfo.NAME;
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);

        string iconPath = Path.Combine(baseDir, "icon.ico");
        if (File.Exists(iconPath)) Icon = new Icon(iconPath);

        FirstRun.Prepare(baseDir, AutoStart.Migrate(Application.ExecutablePath));

        board.CardClick += delegate(DEvent ev) { BeginInvoke((MethodInvoker)delegate { EditEvent(ev); }); };
        board.CardMenu  += delegate(DEvent ev, Point p) { ShowMainMenu(board, p, ev); };
        board.DragStart += BeginMove;
        Controls.Add(board);

        LoadSettings();
        Build();                 // 크기를 먼저 확정해야 위치 검증이 정확함
        Location = LoadPos();

        // 폼 본체 마우스 처리는 생성자에서 한 번만 등록 (Build마다 누적되던 문제 수정)
        MouseDown  += OnFormMouseDown;
        MouseMove  += OnFormMouseMove;
        MouseUp    += OnFormMouseUp;
        MouseLeave += delegate { if (resizing == 0) Cursor = Cursors.Default; };
        FormClosing += delegate(object s, FormClosingEventArgs e) { SavePos(); };

        displayHandler = delegate {
            if (IsHandleCreated && !IsDisposed) BeginInvoke((MethodInvoker)EnsureOnScreen);
        };
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged += displayHandler;

        // 1초 주기: 시:분 갱신 + 날짜가 바뀌면(자정) D-Day 전체 재계산
        clockTimer = new Timer();
        clockTimer.Interval = 1000;
        clockTimer.Tick += delegate(object s, EventArgs e) {
            if (resizing != 0) return;
            if (FollowSystemTheme()) return;
            if (DateTime.Today != builtDate) { Build(); return; }
            if (clockLbl != null && !clockLbl.IsDisposed) {
                string t = FooterNow();
                if (clockLbl.Text != t) clockLbl.Text = t;
            }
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
            if (tray  != null) { tray.Visible = false; tray.Dispose(); tray = null; }
            tips.Dispose();
            menuFont.Dispose();
            DisposeFonts();
        }
        base.Dispose(disposing);
    }

    int S(int v) { return (int)Math.Round(v * scale); }

    string FooterNow() {
        DateTime n = DateTime.Now;
        return n.ToString("yyyy.MM.dd") + ".(" + DDayCalc.DayKr(n.DayOfWeek) + ") "
             + n.ToString("HH:mm");
    }

    // ── 설정 ──────────────────────────────────────────────
    void LoadSettings() {
        string themeKey = "blue";
        opacityPct     = 93;
        topMostEnabled = false;
        sortByDate     = true;
        colorMode      = File.Exists(settingsFile) ? ColorMode.Dark : ColorMode.Auto;
        scale          = 1.0f;
        // 예전 버전에서 올라온 설정에는 view가 없다 → 쓰던 화면 그대로
        view           = File.Exists(settingsFile) ? ViewMode.Classic : ViewMode.Small;

        if (File.Exists(settingsFile)) {
            try {
                foreach (var line in File.ReadAllLines(settingsFile, Encoding.UTF8)) {
                    string l = line.Trim();
                    if (l.StartsWith("theme="))   themeKey = l.Substring(6).Trim();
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
                        ViewMode v;
                        if (Enum.TryParse<ViewMode>(l.Substring(5).Trim(), true, out v) &&
                            Enum.IsDefined(typeof(ViewMode), v)) view = v;
                    }
                    if (l.StartsWith("size=")) {
                        string[] p = l.Substring(5).Split('x');
                        int w, h;
                        if (p.Length == 2 && int.TryParse(p[0], out w) && int.TryParse(p[1], out h) && w > 0 && h > 0)
                            custom = new Size(w, h);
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
        lightMode = SystemTheme.IsLight(colorMode, false);
        theme     = Themes.Get(themeKey, lightMode);
        Opacity   = opacityPct / 100.0;
        TopMost   = topMostEnabled;
        BackColor = theme.cBg;
    }

    void SaveSettings() {
        try {
            File.WriteAllText(settingsFile,
                "theme="   + theme.Key   + "\r\n" +
                "opacity=" + opacityPct  + "\r\n" +
                "topmost=" + topMostEnabled.ToString().ToLower() + "\r\n" +
                "sort="    + sortByDate.ToString().ToLower() + "\r\n" +
                "mode="    + colorMode.ToString().ToLower() + "\r\n" +
                "scale="   + (int)Math.Round(scale * 100) + "\r\n" +
                "view="    + view.ToString().ToLower() + "\r\n" +
                "size="    + (custom.IsEmpty ? "auto" : custom.Width + "x" + custom.Height) + "\r\n" +
                "group="   + groupFilter + "\r\n" +
                "groups="  + string.Join("|", groups.ToArray()) + "\r\n" +
                "lastalarm=" + lastAlarm.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                Encoding.UTF8);
        } catch {}
    }

    public void ApplySettings(string themeKey, int opacityVal, bool topMost, bool sort, ColorMode mode) {
        colorMode      = mode;
        lightMode      = SystemTheme.IsLight(mode, lightMode);
        theme          = Themes.Get(themeKey, lightMode);
        opacityPct     = opacityVal;
        topMostEnabled = topMost;
        sortByDate     = sort;
        Opacity        = opacityPct / 100.0;
        TopMost        = topMostEnabled;
        BackColor      = theme.cBg;
        SaveSettings();
        Build();
    }

    // Windows 테마가 바뀌었으면 화면을 다시 만든다 (1초마다 확인)
    bool FollowSystemTheme() {
        bool light = SystemTheme.IsLight(colorMode, lightMode);
        if (light == lightMode) return false;
        lightMode = light;
        theme     = Themes.Get(theme.Key, light);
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
        try { File.WriteAllText(posFile, Left + "," + Top); } catch {}
    }

    // 모니터 분리·해상도 변경으로 화면 밖에 남으면 가장 가까운 모니터 안으로 이동
    void EnsureOnScreen() {
        if (IsDisposed || IsReachable(Bounds)) return;
        var wa = Screen.FromRectangle(Bounds).WorkingArea;
        int x = Math.Max(wa.Left, Math.Min(Left, wa.Right  - Width));
        int y = Math.Max(wa.Top,  Math.Min(Top,  wa.Bottom - Height));
        Location = new Point(x, y);
        SavePos();
    }

    // ── 마우스: 드래그 이동 / 우하단 배율 조절 ────────────
    // 가장자리 8px, 모서리는 넉넉하게 잡힌다
    int EdgeAt(Point p) {
        int W = ClientSize.Width, H = ClientSize.Height, e = 0;
        const int m = 8;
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

    void BeginMove() {
        Native.BeginMove(this);
        SavePos();   // 드래그 종료 후 1회만 저장 (기존: 이동 중 매 픽셀마다 파일 쓰기)
    }

    void ChildMouseDown(object s, MouseEventArgs e) {
        if (e.Button == MouseButtons.Left) BeginMove();
    }

    void ChildMouseUp(object s, MouseEventArgs e) {
        if (e.Button == MouseButtons.Right) ShowMainMenu((Control)s, e.Location, null);
    }

    protected override void OnMouseWheel(MouseEventArgs e) {
        if ((ModifierKeys & Keys.Control) != 0) {   // Ctrl + 휠 = 글자와 카드 크기 (Zoom)
            SetScale((float)Math.Round((scale + Math.Sign(e.Delta) * 0.05f) * 20f) / 20f);
            return;
        }
        board.ScrollTo(board.Scroll - e.Delta * S(80) / 120);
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
        custom = new Size(Math.Max(w, min.Width), Math.Max(h, min.Height));
        Arrange();
        Location = new Point((resizing & EDGE_L) != 0 ? b.Right  - Width  : b.X,
                             (resizing & EDGE_T) != 0 ? b.Bottom - Height : b.Y);
    }

    void AutoSizeWindow() {
        custom = Size.Empty;
        SaveSettings();
        Build();
        EnsureOnScreen();
    }

    void OnFormMouseUp(object s, MouseEventArgs e) {
        if (e.Button == MouseButtons.Right) { ShowMainMenu(this, e.Location, null); return; }
        if (resizing == 0) return;
        resizing = 0;
        Capture  = false;
        Cursor   = Cursors.Default;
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
        // 우하단 크기 조절 그립 (점 6개, 흐리게)
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        int W = ClientSize.Width, H = ClientSize.Height;
        int d = Math.Max(2, S(2));
        int[] ox = { 7, 12, 7, 17, 12, 7 };
        int[] oy = { 7, 7, 12, 7, 12, 17 };
        using (var br = new SolidBrush(Ui.Blend(theme.cSub, theme.cBg, 0.45f))) {
            for (int i = 0; i < ox.Length; i++)
                g.FillEllipse(br, W - S(ox[i]) - d / 2, H - S(oy[i]) - d / 2, d, d);
        }
    }

    // ── 하위 창 ───────────────────────────────────────────
    void OpenSettings() {
        string exePath = Application.ExecutablePath;
        using (var sf = new SettingsForm(this, theme.Key, opacityPct, topMostEnabled, sortByDate, colorMode, lightMode, exePath)) {
            Native.CenterOnScreenOf(sf, this);
            sf.ShowDialog(this);
        }
    }

    // + 버튼: 키워드를 고른 뒤 작성 화면으로 넘어간다
    void AddEvent() {
        EventTemplate t;
        using (var tf = new TemplateForm(theme, lightMode)) {
            Native.CenterOnScreenOf(tf, this);
            if (tf.ShowDialog(this) != DialogResult.OK) return;
            t = tf.Selected;
        }
        DEvent draft = t.Create(DateTime.Today);
        if (t == EventTemplate.Custom) { draft.Name = ""; draft.Icon = "calendar"; }
        draft.Group = groupFilter;
        ShowEventForm(null, draft, t.DateLabel);
    }

    void EditEvent(DEvent ev) { ShowEventForm(ev, null, "날짜"); }

    void ShowEventForm(DEvent original, DEvent draft, string dateLabel) {
        using (var f = new EventForm(eventsFile, original, draft, dateLabel, AllGroups(), theme, lightMode)) {
            Native.CenterOnScreenOf(f, this);
            if (f.ShowDialog(this) == DialogResult.OK) Build();
        }
    }

    void DeleteEvent(DEvent ev) {
        if (EventForm.ConfirmDelete(this, eventsFile, ev)) Build();
    }

    // ✎ 버튼: 모든 일정을 한 표에서 편집
    void OpenEditor() {
        using (var ed = new EventEditorForm(eventsFile, groupFilter, theme, lightMode)) {
            Native.CenterOnScreenOf(ed, this);
            if (ed.ShowDialog(this) == DialogResult.OK) Build();
        }
    }

    void ManageGroups() {
        using (var f = new GroupForm(AllGroups(), EventStore.Load(eventsFile), theme, lightMode)) {
            Native.CenterOnScreenOf(f, this);
            if (f.ShowDialog(this) != DialogResult.OK) return;
            var list = EventStore.Load(eventsFile);
            foreach (var ev in list) {
                string v;
                if (f.Renamed.TryGetValue(ev.Group, out v)) ev.Group = v;
            }
            try { EventStore.Save(eventsFile, list); }
            catch (Exception ex) {
                MessageBox.Show(this, "저장하지 못했습니다.\n" + ex.Message, "저장 오류",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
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
        popup = ThemedMenuRenderer.NewMenu(theme);
        popup.Font = menuFont;
        return popup;
    }

    void ShowGroupMenu(Control at) {
        var m   = NewMenu();
        var all = EventStore.Load(eventsFile);
        ThemedMenuRenderer.Add(m, ALL_GROUPS, groupFilter.Length == 0, delegate { SetGroupFilter(""); })
            .ShortcutKeyDisplayString = all.Count.ToString();
        foreach (string name in AllGroups()) {
            string g = name;
            int n = all.FindAll(delegate(DEvent e) { return e.Group == g; }).Count;
            ThemedMenuRenderer.Add(m, g.Replace("&", "&&"), groupFilter == g, delegate { SetGroupFilter(g); })
                .ShortcutKeyDisplayString = n.ToString();
        }
        m.Items.Add(new ToolStripSeparator());
        ThemedMenuRenderer.Add(m, "그룹 관리", false, ManageGroups);
        m.Show(at, new Point(0, at.Height + 4));
    }

    void ShowViewMenu(Control at) {
        var m = NewMenu();
        for (int i = 0; i < ViewNames.Length; i++) {
            var v = (ViewMode)i;
            ThemedMenuRenderer.Add(m, ViewNames[i], view == v, delegate { SetView(v); });
        }
        m.Show(at, new Point(at.Width, at.Height + 4), ToolStripDropDownDirection.BelowLeft);
    }

    // ev가 있으면 그 카드의 메뉴를 위에 붙인다
    void ShowMainMenu(Control at, Point p, DEvent ev) {
        var m = NewMenu();
        if (ev != null) {
            ThemedMenuRenderer.Add(m, "수정", false, delegate { EditEvent(ev); });
            ThemedMenuRenderer.Add(m, "삭제", false, delegate { DeleteEvent(ev); });
            m.Items.Add(new ToolStripSeparator());
        }
        ThemedMenuRenderer.Add(m, "새로고침",  false, Build);
        ThemedMenuRenderer.Add(m, "일정 추가", false, AddEvent);
        ThemedMenuRenderer.Add(m, "전체 편집", false, OpenEditor);
        ThemedMenuRenderer.Add(m, "그룹 관리", false, ManageGroups);
        ThemedMenuRenderer.Add(m, "events.txt 직접 열기", false, OpenEventsFile);
        m.Items.Add(new ToolStripSeparator());

        var zoom = ThemedMenuRenderer.NewMenu(theme);
        zoom.Font = menuFont;
        int cur = (int)Math.Round(scale * 100);
        foreach (int pct in new int[] { 70, 85, 100, 125, 150, 200 }) {
            int v = pct;
            ThemedMenuRenderer.Add(zoom, v + "%", v == cur, delegate { SetScale(v / 100f); });
        }
        m.Items.Add(new ToolStripMenuItem("글자와 카드 크기 (" + cur + "%)") { DropDown = zoom });
        ThemedMenuRenderer.Add(m, "창 크기를 내용에 맞춤", custom.IsEmpty, AutoSizeWindow);
        m.Items.Add(new ToolStripSeparator());
        ThemedMenuRenderer.Add(m, "설정", false, OpenSettings);
        ThemedMenuRenderer.Add(m, "종료", false, delegate { SavePos(); Close(); });
        m.Show(at, p);
    }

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
        if (tray == null) {
            tray = new NotifyIcon { Icon = Icon ?? SystemIcons.Application, Text = AppInfo.NAME };
            tray.BalloonTipClosed  += delegate { tray.Visible = false; };
            tray.BalloonTipClicked += delegate { tray.Visible = false; Activate(); };
        }
        tray.Visible = true;
        tray.ShowBalloonTip(10000, "오늘의 D-Day 알림", text, ToolTipIcon.None);
    }

    // ── 화면 구성 ─────────────────────────────────────────
    void DisposeFonts() {
        if (fT    != null) { fT.Dispose();    fT    = null; }
        if (fN    != null) { fN.Dispose();    fN    = null; }
        if (fS    != null) { fS.Dispose();    fS    = null; }
        if (fDate != null) { fDate.Dispose(); fDate = null; }
    }

    // 위치와 크기는 Arrange()가 정한다
    Label MkLbl(string txt, Font f, Color fc, ContentAlignment a) {
        var l = new Label {
            Text=txt, Font=f, ForeColor=fc, BackColor=theme.cBg, TextAlign=a, AutoEllipsis=true
        };
        l.MouseDown += ChildMouseDown;
        l.MouseUp   += ChildMouseUp;
        Controls.Add(l);
        return l;
    }

    void MkIconBtn(string glyph, Color hoverGlyph, string hint, Action<Control> onClick) {
        var b = new IconButton {
            Glyph=glyph, BackColor=theme.cBg,
            GlyphColor=theme.cSub, GlyphHover=hoverGlyph, HoverBack=theme.cDv, Radius=S(8)
        };
        b.Click   += delegate { onClick(b); };
        b.MouseUp += ChildMouseUp;
        tips.SetToolTip(b, hint);
        Controls.Add(b);
        headerBtns.Add(b);
    }

    void Build() {
        SuspendLayout();
        tips.RemoveAll();
        // foreach 순회 중 Dispose()가 컬렉션을 수정하는 문제 → 선-제거 후-해제
        // 카드 목록은 스크롤 위치를 유지하려고 재사용한다
        for (int i = Controls.Count - 1; i >= 0; i--) {
            Control c = Controls[i];
            if (c == board) continue;
            Controls.Remove(c);
            c.Dispose();
        }

        DisposeFonts();
        fT    = new Font("Malgun Gothic", 10f * scale, FontStyle.Bold);
        fN    = new Font("Malgun Gothic", 10f * scale);
        fS    = new Font("Malgun Gothic",  8f * scale);
        fDate = new Font("Malgun Gothic",  9f * scale);

        BackColor = theme.cBg;
        builtDate = DateTime.Today;
        var events = LoadEvents();

        // ── 내용에 맞춘 너비: 카드 2장, 푸터, 목록이면 가장 긴 이름 기준 ──
        string today = FooterNow();
        int dateW   = TextRenderer.MeasureText(today, fDate).Width + S(12);
        int creditW = TextRenderer.MeasureText(AppInfo.FOOTER_TEXT, fS).Width + S(8);
        bool classic = view == ViewMode.Classic;
        autoWidth = Math.Max(S(322), dateW + creditW);
        if (classic || view == ViewMode.List)
            autoWidth = Math.Max(autoWidth, CardPainter.RowWidth(events, scale, !classic));

        // ── 헤더: 그룹 버튼(좌) / 버튼 6개(우) ─────────────
        chip = new ChipButton {
            Text=groupFilter.Length > 0 ? groupFilter : classic ? "D-DAY" : ALL_GROUPS,
            Font=fT, ForeColor=classic ? theme.cAc : theme.cTx, Flat=classic, ShowFolder=!classic,
            BackColor=theme.cBg, Fill=theme.cDi, HoverFill=theme.cDv, Height=S(32)
        };
        ChipButton at = chip;
        chip.Click   += delegate { ShowGroupMenu(at); };
        chip.MouseUp += ChildMouseUp;
        tips.SetToolTip(chip, "그룹 선택");
        Controls.Add(chip);

        headerBtns.Clear();
        MkIconBtn(ViewGlyphs[(int)view], theme.cTx, "보기 방식", ShowViewMenu);
        MkIconBtn("plus",     theme.cAc, "일정 추가", delegate { BeginInvoke((MethodInvoker)AddEvent); });
        MkIconBtn("refresh",  theme.cTx, "새로고침",  delegate { BeginInvoke((MethodInvoker)Build); });
        MkIconBtn("edit",     theme.cTx, "전체 편집", delegate { BeginInvoke((MethodInvoker)OpenEditor); });
        MkIconBtn("settings", theme.cTx, "설정",      delegate { BeginInvoke((MethodInvoker)OpenSettings); });
        MkIconBtn("close",    Color.FromArgb(255,107,107), "종료", delegate { SavePos(); Close(); });

        // ── 본문과 푸터 ────────────────────────────────────
        board.Visible = events.Count > 0;
        board.SetItems(events, theme, lightMode, scale, view, DateTime.Now);
        emptyLbl = events.Count > 0 ? null
            : MkLbl(groupFilter.Length == 0 ? "+ 버튼으로 일정을 추가하세요" : "이 그룹에는 일정이 없습니다",
                    fN, theme.cSub, ContentAlignment.MiddleCenter);
        clockLbl  = MkLbl(today, fDate, theme.cSub, ContentAlignment.MiddleLeft);
        clockLbl.Width = dateW;
        creditLbl = MkLbl(AppInfo.FOOTER_TEXT, fS, Ui.Blend(theme.cSub, theme.cBg, 0.45f), ContentAlignment.MiddleRight);

        Arrange();
        ResumeLayout(false);
    }

    int ButtonsWidth { get { return S(28) * headerBtns.Count + S(3) * (headerBtns.Count - 1); } }

    Size MinSize() {
        return new Size(ButtonsWidth + S(96) + S(18) * 2, S(60) + S(100) + S(46));
    }

    // 창 크기에 맞춰 요소를 배치한다 (Layout)
    void Arrange() {
        SuspendLayout();
        var wa = IsHandleCreated ? Screen.FromControl(this).WorkingArea : Screen.PrimaryScreen.WorkingArea;
        Size min = MinSize();
        int PX   = S(18), top = S(60), foot = S(46);
        int CW   = custom.IsEmpty ? autoWidth
                 : Math.Max(min.Width, Math.Min(custom.Width, wa.Width)) - PX * 2;

        int btn = S(28), x = PX + CW - ButtonsWidth;
        chip.SetBounds(PX, S(16), chip.FitWidth(x - PX - S(6)), S(32));
        foreach (IconButton b in headerBtns) {
            b.SetBounds(x, S(18), btn, btn);
            x += btn + S(3);
        }

        board.SetBounds(PX, top, CW + S(CardBoard.GUTTER), board.Height);
        board.Relayout();
        int bodyH;
        if (!custom.IsEmpty)
            bodyH = Math.Max(min.Height, Math.Min(custom.Height, wa.Height)) - top - foot;
        else if (emptyLbl != null)
            bodyH = S(60);
        else
            bodyH = Math.Min(board.ContentHeight, Math.Max(S(120), Math.Min(board.PreferredMaxHeight, wa.Height - S(120))));
        board.Height = bodyH;
        board.ScrollTo(board.Scroll);   // 일정이 줄거나 창이 커졌을 때 범위 안으로
        if (emptyLbl != null) emptyLbl.SetBounds(PX, top, CW, bodyH);

        int fy = top + bodyH + S(12);
        clockLbl.SetBounds(PX, fy, Math.Min(clockLbl.Width, CW), S(18));
        creditLbl.SetBounds(PX + clockLbl.Width, fy, Math.Max(0, CW - clockLbl.Width), S(18));
        creditLbl.Visible = creditLbl.Width >= S(60);

        ClientSize = new Size(CW + PX * 2, top + bodyH + foot);

        var oldRgn = Region;
        using (var gp = Ui.Rounded(new Rectangle(0, 0, Width, Height), S(18)))
            Region = new Region(gp);
        if (oldRgn != null) oldRgn.Dispose();

        ResumeLayout(false);
        Invalidate();   // 그립 다시 그리기
    }
}

// ── 하위 창 공통 (Modal dialog) ──────────────────────────────
class PopupForm : Form {
    protected const int PX = 20;
    protected readonly ColorTheme th;
    protected readonly bool  light;
    protected readonly Color bg, fieldBg;
    protected readonly Font  fTitle, fNormal, fBold, fSmall;

    protected PopupForm(string title, int width, ColorTheme theme, bool light) {
        this.th = theme; this.light = light;
        bg      = theme.cBg;
        fieldBg = light ? Color.White : Ui.Blend(theme.cBg, Color.White, 0.07f);
        fTitle  = new Font("Malgun Gothic", 13, FontStyle.Bold);
        fNormal = new Font("Malgun Gothic", 10);
        fBold   = new Font("Malgun Gothic", 10, FontStyle.Bold);
        fSmall  = new Font("Malgun Gothic", 8.5f);

        FormBorderStyle = FormBorderStyle.None;
        Text            = AppInfo.NAME + " " + title;
        ShowInTaskbar   = false;
        TopMost         = true;
        BackColor       = bg;
        KeyPreview      = true;
        ClientSize      = new Size(width, 100);

        MouseDown += DragMouseDown;
        KeyDown   += delegate(object s, KeyEventArgs e) { if (e.KeyCode == Keys.Escape) Close(); };

        MkLabel(title, fTitle, th.cTx, PX, 16, width - 80, 30);
        var x = new IconButton {
            Glyph="close", BackColor=bg, GlyphColor=th.cSub, GlyphHover=Color.FromArgb(255,107,107),
            HoverBack=th.cDv, Size=new Size(30, 30), Location=new Point(width - 46, 16)
        };
        x.Click += delegate { Close(); };
        Controls.Add(x);
    }

    protected override void Dispose(bool disposing) {
        base.Dispose(disposing);   // 컨트롤을 먼저 해제한 뒤 폰트 해제
        if (disposing) { fTitle.Dispose(); fNormal.Dispose(); fBold.Dispose(); fSmall.Dispose(); }
    }

    protected void DragMouseDown(object s, MouseEventArgs e) {
        if (e.Button == MouseButtons.Left) Native.BeginMove(this);
    }

    protected Label MkLabel(string txt, Font f, Color c, int x, int y, int w, int h) {
        var l = new Label {
            Text=txt, Font=f, ForeColor=c, BackColor=bg, UseMnemonic=false, AutoEllipsis=true,
            Location=new Point(x, y), Size=new Size(w, h), TextAlign=ContentAlignment.MiddleLeft
        };
        l.MouseDown += DragMouseDown;
        Controls.Add(l);
        return l;
    }

    protected Button MkButton(string txt, bool primary, int w) {
        Color back = primary ? th.cAc : bg;
        var b = new Button {
            Text=txt, Font=fNormal, BackColor=back, ForeColor=primary ? Ui.ReadableOn(th.cAc) : th.cTx,
            FlatStyle=FlatStyle.Flat, Size=new Size(w, 34), Cursor=Cursors.Hand
        };
        b.FlatAppearance.BorderColor        = primary ? th.cAc : th.cDv;
        b.FlatAppearance.MouseOverBackColor = Ui.Blend(back, light ? Color.Black : Color.White, 0.08f);
        b.FlatAppearance.MouseDownBackColor = Ui.Blend(back, light ? Color.Black : Color.White, 0.15f);
        Controls.Add(b);
        return b;
    }

    protected TextBox MkText(string txt, Font f, int x, int y, int w) {
        return new TextBox {
            Text=txt, Font=f, BorderStyle=BorderStyle.FixedSingle, BackColor=fieldBg, ForeColor=th.cTx,
            Location=new Point(x, y), Width=w
        };
    }

    protected void SetHeight(int h) {
        ClientSize = new Size(ClientSize.Width, h);
        var old = Region;
        using (var gp = Ui.Rounded(new Rectangle(0, 0, Width, Height), 18)) Region = new Region(gp);
        if (old != null) old.Dispose();
    }

    // 저장 동작 공통 처리. 실패하면 알리고 false
    protected bool TrySave(MethodInvoker save) {
        try { save(); return true; }
        catch (Exception ex) {
            MessageBox.Show(this, "저장하지 못했습니다.\n" + ex.Message, "저장 오류",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
            return false;
        }
    }
}

// ── 키워드 고르기 창 (Template picker) ───────────────────────
class TemplateForm : PopupForm {
    // 아이콘과 이름이 있는 칸 하나. Tile = 세로 배치, 아니면 목록 한 줄
    class Cell : Control {
        bool hover;
        public EventTemplate T; public ColorTheme Th; public bool Tile;
        public Cell() {
            Cursor = Cursors.Hand;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer, true);
        }
        protected override void OnMouseEnter(EventArgs e) { hover = true;  Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnPaint(PaintEventArgs e) {
            var g = e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            if (Tile || hover)
                using (var gp = Ui.Rounded(new Rectangle(0, 0, Width - 1, Height - 1), 10))
                using (var br = new SolidBrush(hover ? Th.cDv : Th.cDi)) g.FillPath(br, gp);
            if (Tile) {
                Icons.Draw(g, T.Icon, new RectangleF((Width - 28) / 2f, 14, 28, 28));
                TextRenderer.DrawText(g, T.Name, Font, new Rectangle(0, 46, Width, 24), Th.cTx,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            } else {
                Icons.Draw(g, T.Icon, new RectangleF(10, (Height - 22) / 2f, 22, 22));
                TextRenderer.DrawText(g, T.Name, Font, new Rectangle(42, 0, Width - 70, Height), Th.cTx,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
                Icons.DrawGlyph(g, "right", new RectangleF(Width - 22, (Height - 11) / 2f, 11, 11), Th.cSub);
            }
        }
    }

    const int FW = 400, LIST_H = 200, ROW_H = 40;
    public EventTemplate Selected;
    Panel list;
    readonly List<ChipButton> chips = new List<ChipButton>();

    public TemplateForm(ColorTheme theme, bool light) : base("어떤 날을 추가할까요?", FW, theme, light) {
        int gap = 8, cw = (FW - PX * 2 - gap * 2) / 3, ch = 78, y = 60;
        for (int i = 0; i < EventTemplate.Main.Length; i++) {
            var c = MkCell(EventTemplate.Main[i], true);
            c.SetBounds(PX + i % 3 * (cw + gap), y + i / 3 * (ch + gap), cw, ch);
            Controls.Add(c);
        }
        y += 3 * (ch + gap) + 10;

        int x = PX;
        foreach (string cat in EventTemplate.Categories) {
            var chip = new ChipButton {
                Text=cat, Font=fSmall, BackColor=bg, HoverFill=th.cDv, ShowFolder=false, ShowArrow=false, Height=28
            };
            chip.Width    = 46;
            chip.Location = new Point(x, y);
            x += 46 + 6;
            string key = cat;
            chip.Click += delegate { Filter(key); };
            chips.Add(chip);
            Controls.Add(chip);
        }
        y += 38;

        list = new Panel { AutoScroll=true, BackColor=bg, Location=new Point(PX, y), Size=new Size(FW - PX * 2, LIST_H) };
        Controls.Add(list);
        // 창 어디서든 휠로 목록이 움직이게 포커스를 준다
        list.MouseEnter += delegate { list.Focus(); };
        Filter(EventTemplate.Categories[0]);
        SetHeight(y + LIST_H + 18);
    }

    Cell MkCell(EventTemplate t, bool tile) {
        var c = new Cell { T=t, Th=th, Tile=tile, Font=fNormal, BackColor=bg };
        c.Click += delegate { Selected = t; DialogResult = DialogResult.OK; Close(); };
        if (!tile) c.MouseEnter += delegate { list.Focus(); };
        return c;
    }

    void Filter(string cat) {
        bool all = cat == EventTemplate.Categories[0];
        foreach (var chip in chips) {
            bool on = chip.Text == cat;
            chip.Fill      = on ? th.cAc : th.cDi;
            chip.HoverFill = on ? th.cAc : th.cDv;
            chip.ForeColor = on ? Ui.ReadableOn(th.cAc) : th.cSub;
            chip.Invalidate();
        }
        list.SuspendLayout();
        while (list.Controls.Count > 0) {
            Control c = list.Controls[0];
            list.Controls.Remove(c);
            c.Dispose();
        }
        list.AutoScrollPosition = Point.Empty;
        int y = 0;
        foreach (var t in EventTemplate.More) {
            if (!all && t.Category != cat) continue;
            var c = MkCell(t, false);
            c.SetBounds(0, y, FW - PX * 2 - 20, ROW_H);
            list.Controls.Add(c);
            y += ROW_H;
        }
        list.ResumeLayout();
    }
}

// ── 작성 화면 (Editor form) ──────────────────────────────────
class EventForm : PopupForm {
    static readonly string[] ModeNames   = { "디데이", "날짜수", "개월수", "만 나이", "생일" };
    static readonly string[] RepeatNames = { "사용 안 함", "매주", "매월", "매년" };
    static readonly int[]    AlarmDays   = { 0, 1, 3, 7, 30 };

    const int FW = 400, ROW_H = 36;

    // 미리보기 카드 (Live preview)
    class Preview : Control {
        public EventForm Owner;
        readonly CardPainter painter = new CardPainter();
        public Preview() {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer, true);
        }
        protected override void Dispose(bool d) { if (d) painter.Dispose(); base.Dispose(d); }
        protected override void OnPaint(PaintEventArgs e) {
            e.Graphics.Clear(BackColor);
            var ev = Owner.ev.Clone();
            if (ev.Name.Trim().Length == 0) ev.Name = "제목";
            painter.Card(e.Graphics, ClientRectangle, ev, DDayCalc.Compute(ev, DateTime.Now),
                         Owner.th, 1f, ViewMode.Medium, false, Owner.newPhoto);
        }
    }

    readonly string path;
    readonly DEvent original;      // null = 새 일정
    readonly DEvent ev;            // 편집 중인 사본
    readonly List<string> groups;
    Bitmap newPhoto;               // 새로 고른 사진 (저장할 때 파일로 만든다)

    Preview preview;
    TextBox name, lunarBox;
    DateTimePicker picker;
    ToggleSwitch lunar;
    SelectRow rMode, rRepeat, rAlarm, rGroup, rIcon, rPhoto;
    Label dateHint;
    ContextMenuStrip menu;

    // original이 있으면 수정, 없으면 draft로 새로 만들기
    public EventForm(string path, DEvent original, DEvent draft, string dateLabel, List<string> groups,
                     ColorTheme theme, bool light)
        : base(original == null ? "일정 추가" : "일정 수정", FW, theme, light) {
        this.path     = path;
        this.original = original;
        this.ev       = original != null ? original.Clone() : draft;
        this.groups   = groups;

        int w = FW - PX * 2, y = 56;
        preview = new Preview { Owner=this, BackColor=bg, Location=new Point(PX, y), Size=new Size(w, 96) };
        preview.MouseDown += DragMouseDown;
        y += 108;

        name = MkText(ev.Name, fBold, PX, y, w);
        name.MaxLength = 100;
        name.TextChanged += delegate { ev.Name = name.Text; preview.Invalidate(); };
        y += 38;

        MkLabel(dateLabel, fNormal, th.cSub, PX + 8, y, 130, ROW_H - 4);
        picker = new DateTimePicker {
            Format=DateTimePickerFormat.Custom, CustomFormat="yyyy-MM-dd", Font=fNormal,
            Location=new Point(FW - PX - 130, y + 3), Width=130,
            MinDate=new DateTime(1900, 1, 1), MaxDate=new DateTime(2100, 12, 31)
        };
        lunarBox = MkText("", fNormal, FW - PX - 130, y + 3, 130);
        lunarBox.MaxLength = 10;
        picker.ValueChanged  += delegate { if (!ev.Lunar) { ev.SetDate(picker.Value); Changed(); } };
        lunarBox.TextChanged += delegate { if (ev.Lunar) Changed(); };
        y += ROW_H;

        MkLabel("음력", fNormal, th.cSub, PX + 8, y, 60, ROW_H - 4);
        dateHint = MkLabel("", fSmall, th.cSub, PX + 70, y, w - 130, ROW_H - 4);
        dateHint.TextAlign = ContentAlignment.MiddleRight;
        lunar = new ToggleSwitch { On=ev.Lunar, BackColor=bg, Location=new Point(FW - PX - 48, y + 4) };
        lunar.AccentOn  = th.cAc;
        lunar.AccentOff = Ui.Blend(th.cSub, bg, 0.5f);
        lunar.Toggled  += delegate { SetLunar(lunar.On); };
        y += ROW_H;

        rMode   = MkRow("세는 방법", ref y, ModeMenu);
        rRepeat = MkRow("반복",      ref y, RepeatMenu);
        rAlarm  = MkRow("알림",      ref y, AlarmMenu);
        rGroup  = MkRow("그룹",      ref y, GroupMenu);
        rIcon   = MkRow("아이콘",    ref y, IconMenu);
        rPhoto  = MkRow("배경 사진", ref y, PhotoMenu);

        MkLabel("배경 색", fNormal, th.cSub, PX + 8, y, 80, ROW_H - 2);
        var sw = new SwatchRow {
            BackColor=bg, Ring=th.cTx, ThemeColor=Themes.Get(th.Key).Sample, Key=ev.ColorKey,
            Size=new Size(256, 34), Location=new Point(FW - PX - 256, y)
        };
        sw.Changed += delegate { ev.ColorKey = sw.Key; preview.Invalidate(); };
        y += ROW_H + 12;

        Controls.AddRange(new Control[] { preview, name, picker, lunarBox, lunar, sw });

        var save = MkButton("저장", true, 90);
        save.Location = new Point(FW - PX - 90, y);
        save.Click += delegate { SaveEvent(); };
        var cancel = MkButton("취소", false, 80);
        cancel.Location = new Point(save.Left - 88, y);
        cancel.Click += delegate { Close(); };
        if (original != null) {
            var del = MkButton("삭제", false, 80);
            del.ForeColor = Color.FromArgb(235, 90, 90);
            del.Location  = new Point(PX, y);
            del.Click += delegate { DeleteEvent(); };
        }
        AcceptButton = save;
        SetHeight(y + 34 + 18);

        picker.Value  = ev.Lunar ? DateTime.Today : ev.BaseDate;
        lunarBox.Text = DateText();
        Changed();
        Shown += delegate { name.Focus(); name.SelectAll(); };
    }

    protected override void Dispose(bool disposing) {
        if (disposing) {
            if (menu     != null) { menu.Dispose();     menu     = null; }
            if (newPhoto != null) { newPhoto.Dispose(); newPhoto = null; }
        }
        base.Dispose(disposing);
    }

    string DateText() {
        return string.Format(CultureInfo.InvariantCulture, "{0:0000}-{1:00}-{2:00}", ev.Y, ev.M, ev.D);
    }

    SelectRow MkRow(string label, ref int y, Action<ContextMenuStrip> fill) {
        var r = new SelectRow {
            Text=label, Th=th, Font=fNormal, BackColor=bg,
            Location=new Point(PX, y), Size=new Size(FW - PX * 2, ROW_H - 2)
        };
        r.Click += delegate {
            if (menu != null) menu.Dispose();
            menu = ThemedMenuRenderer.NewMenu(th);
            menu.Font = fNormal;
            fill(menu);
            menu.Show(r, new Point(r.Width, r.Height), ToolStripDropDownDirection.BelowLeft);
        };
        Controls.Add(r);
        y += ROW_H;
        return r;
    }

    // ── 음력 입력 ─────────────────────────────────────────
    // 음력에는 2월 30일처럼 달력에 없는 날짜가 있어 직접 입력받는다
    bool ReadLunar() {
        string[] p = lunarBox.Text.Trim().Replace('.', '-').Replace('/', '-').Split('-');
        int y, m, d;
        if (p.Length != 3 || !int.TryParse(p[0], out y) || !int.TryParse(p[1], out m) || !int.TryParse(p[2], out d)
            || !DEvent.IsValidDate(true, y, m, d)) return false;
        ev.Y = y; ev.M = m; ev.D = d;
        return true;
    }

    void SetLunar(bool on) {
        if (on) {
            ev.Lunar = true;
            if (ev.D > 30) ev.D = 30;
            if (ev.Repeat == RepeatRule.Weekly || ev.Repeat == RepeatRule.Monthly) ev.Repeat = RepeatRule.None;
            lunarBox.Text = DateText();
        } else {
            ev.Lunar = false;
            if (!DEvent.IsValidDate(false, ev.Y, ev.M, ev.D)) ev.D = DateTime.DaysInMonth(ev.Y, ev.M);
            picker.Value = new DateTime(ev.Y, ev.M, ev.D);
        }
        Changed();
    }

    // ── 화면 값 갱신 ──────────────────────────────────────
    void Changed() {
        bool ok = !ev.Lunar || ReadLunar();
        picker.Visible     = !ev.Lunar;
        lunarBox.Visible   = ev.Lunar;
        lunarBox.ForeColor = ok ? th.cTx : Color.FromArgb(235, 90, 90);
        dateHint.Text      = !ev.Lunar ? "" : ok ? "양력 " + DDayCalc.DateStr(ev.BaseDate) : "예: 1990-05-15";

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
            ThemedMenuRenderer.Add(m, ModeNames[i], ev.Mode == v, delegate {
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
            ThemedMenuRenderer.Add(m, RepeatNames[i], ev.Repeat == v, delegate { ev.Repeat = v; Changed(); });
        }
    }

    void AlarmMenu(ContextMenuStrip m) {
        ThemedMenuRenderer.Add(m, "사용 안 함", ev.Alarms.Count == 0, delegate { ev.Alarms.Clear(); Changed(); });
        foreach (int day in AlarmDays) {
            int n = day;
            ThemedMenuRenderer.Add(m, AlarmName(n), ev.Alarms.Contains(n), delegate {
                if (!ev.Alarms.Remove(n)) ev.Alarms.Add(n);
                Changed();
            });
        }
    }

    void GroupMenu(ContextMenuStrip m) {
        ThemedMenuRenderer.Add(m, "없음", ev.Group.Length == 0, delegate { ev.Group = ""; Changed(); });
        foreach (string name in groups) {
            string g = name;
            ThemedMenuRenderer.Add(m, g.Replace("&", "&&"), ev.Group == g, delegate { ev.Group = g; Changed(); });
        }
        m.Items.Add(new ToolStripSeparator());
        ThemedMenuRenderer.Add(m, "새 그룹…", false, delegate {
            using (var f = new InputForm("새 그룹", "", th, light)) {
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
            ThemedMenuRenderer.Add(m, Icons.LabelOf(k), ev.Icon == k, delegate { ev.Icon = k; Changed(); });
        }
    }

    void PhotoMenu(ContextMenuStrip m) {
        ThemedMenuRenderer.Add(m, "사진 고르기…", false, PickPhoto);
        ThemedMenuRenderer.Add(m, "사진 없음 (색 배경)", newPhoto == null && ev.Image.Length == 0,
            delegate { SetPhoto(null); });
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
            catch (Exception) {
                MessageBox.Show(this, "이 사진은 열 수 없습니다. JPG나 PNG 파일을 골라 주세요.",
                    "사진 오류", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
    }

    // ── 저장 / 삭제 ───────────────────────────────────────
    void SaveEvent() {
        ev.Name = name.Text.Trim();
        if (ev.Name.Length == 0) { name.Focus(); return; }
        if (ev.Lunar && !ReadLunar()) { lunarBox.Focus(); lunarBox.SelectAll(); return; }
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
        if (ConfirmDelete(this, path, original)) { DialogResult = DialogResult.OK; Close(); }
    }

    public static bool ConfirmDelete(IWin32Window owner, string path, DEvent target) {
        if (MessageBox.Show(owner, "'" + target.Name + "' 일정을 삭제할까요?", "일정 삭제",
                MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return false;
        try { EventStore.Replace(path, target, null); }
        catch (Exception ex) {
            MessageBox.Show(owner, "삭제하지 못했습니다.\n" + ex.Message, "저장 오류",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
            return false;
        }
        ImageStore.DeleteIfUnused(target.Image, EventStore.Load(path));
        return true;
    }
}

// ── 한 줄 입력 창 ────────────────────────────────────────────
class InputForm : PopupForm {
    readonly TextBox box;
    public string Value { get { return EventStore.SanitizeGroup(box.Text); } }

    public InputForm(string title, string value, ColorTheme theme, bool light) : base(title, 300, theme, light) {
        box = MkText(value, fNormal, PX, 60, 300 - PX * 2);
        box.MaxLength = 20;
        Controls.Add(box);
        var ok = MkButton("확인", true, 80);
        ok.Location = new Point(300 - PX - 80, 100);
        ok.Click += delegate {
            if (Value.Length == 0) { box.Focus(); return; }
            DialogResult = DialogResult.OK;
            Close();
        };
        AcceptButton = ok;
        SetHeight(100 + 34 + 18);
        Shown += delegate { box.Focus(); };
    }
}

// ── 그룹 관리 창 ─────────────────────────────────────────────
class GroupForm : PopupForm {
    const int FW = 340, ROW_H = 38;
    class Row { public string Old; public Panel Panel; public TextBox Box; }

    readonly List<Row> rows = new List<Row>();
    readonly Panel  list;
    readonly Button add, save;
    readonly List<DEvent> events;

    public Dictionary<string, string> Renamed = new Dictionary<string, string>();   // 예전 이름 → 새 이름, 삭제면 ""
    public List<string> Result = new List<string>();

    public GroupForm(List<string> groups, List<DEvent> events, ColorTheme theme, bool light)
        : base("그룹 관리", FW, theme, light) {
        this.events = events;
        list = new Panel { AutoScroll=true, BackColor=bg, Location=new Point(PX, 58) };
        Controls.Add(list);
        add = MkButton("+ 그룹 추가", false, 110);
        add.Click += delegate { AddRow(null); Relayout(); rows[rows.Count - 1].Box.Focus(); };
        save = MkButton("저장", true, 80);
        save.Click += delegate { Commit(); };
        foreach (string g in groups) AddRow(g);
        Relayout();
    }

    void AddRow(string g) {
        var r = new Row { Old=g, Panel=new Panel { BackColor=bg, Size=new Size(FW - PX * 2 - 20, ROW_H) } };
        r.Box = MkText(g ?? "", fNormal, 0, 6, 180);
        r.Box.MaxLength = 20;
        int n = g == null ? 0 : events.FindAll(delegate(DEvent e) { return e.Group == g; }).Count;
        r.Panel.Controls.Add(r.Box);
        r.Panel.Controls.Add(new Label {
            Text=n + "개", Font=fSmall, ForeColor=th.cSub, BackColor=bg,
            Location=new Point(186, 6), Size=new Size(50, 24), TextAlign=ContentAlignment.MiddleRight
        });
        var del = new IconButton {
            Glyph="close", BackColor=bg, GlyphColor=th.cSub, GlyphHover=Color.FromArgb(255,107,107),
            HoverBack=th.cDv, Size=new Size(28, 28), Location=new Point(246, 4)
        };
        // 삭제 버튼이 자기 클릭 처리 도중 해제되지 않도록 처리 후로 미룸
        del.Click += delegate {
            BeginInvoke((MethodInvoker)delegate {
                if (!rows.Remove(r)) return;
                list.Controls.Remove(r.Panel);
                r.Panel.Dispose();
                Relayout();
            });
        };
        r.Panel.Controls.Add(del);
        rows.Add(r);
        list.Controls.Add(r.Panel);
        if (g != null) Renamed[g] = "";
    }

    void Relayout() {
        list.AutoScrollPosition = Point.Empty;
        for (int i = 0; i < rows.Count; i++) rows[i].Panel.Location = new Point(0, i * ROW_H);
        list.Size = new Size(FW - PX * 2, Math.Min(Math.Max(rows.Count, 1), 8) * ROW_H);
        if (rows.Count > 8) list.ScrollControlIntoView(rows[rows.Count - 1].Panel);
        int y = list.Bottom + 12;
        add.Location  = new Point(PX, y);
        save.Location = new Point(FW - PX - 80, y);
        SetHeight(y + 34 + 18);
    }

    // 목록에서 지운 그룹의 일정은 삭제하지 않고 '그룹 없음'이 된다
    void Commit() {
        foreach (var r in rows) {
            string v = EventStore.SanitizeGroup(r.Box.Text);
            if (v.Length == 0) v = r.Old ?? "";
            if (v.Length == 0) continue;
            if (r.Old != null) Renamed[r.Old] = v;
            if (!Result.Contains(v)) Result.Add(v);
        }
        DialogResult = DialogResult.OK;
        Close();
    }
}

// ── 전체 편집 창: 모든 일정을 한 표에서 고친다 (Bulk edit) ───────────────────────────────────────────
class EventEditorForm : Form {
    class Row {
        public DEvent         Source;   // 표에 없는 값(그룹, 반복 등)은 여기서 그대로 이어받는다
        public Panel          Panel;
        public TextBox        Name;
        public DateTimePicker Date;
        public ColorDot       Dot;
    }

    const int FW = 460, PX = 20, ROW_H = 36, MAX_VISIBLE = 8, LIST_TOP = 86;

    string     path, group;         // group = 새 일정이 들어갈 그룹
    ColorTheme th;
    bool       light;
    Color      bg, fieldBg;

    Font efTitle, efNormal, efSmall, efClose;
    FlowLayoutPanel list;
    List<Row> rows = new List<Row>();
    ToolTip   tip  = new ToolTip();
    Label     hint;
    Button    addBtn, saveBtn, cancelBtn;

    public EventEditorForm(string path, string group, ColorTheme theme, bool light) {
        this.path   = path;
        this.group  = group;
        this.th     = theme;
        this.light  = light;
        bg      = theme.cBg;
        fieldBg = light ? Color.White : Ui.Blend(theme.cBg, Color.White, 0.07f);

        FormBorderStyle = FormBorderStyle.None;
        StartPosition   = FormStartPosition.CenterScreen;
        Text            = AppInfo.NAME + " 전체 편집";
        TopMost         = true;
        BackColor       = bg;
        KeyPreview      = true;

        efTitle  = new Font("Malgun Gothic", 13, FontStyle.Bold);
        efNormal = new Font("Malgun Gothic", 10);
        efSmall  = new Font("Malgun Gothic", 8.5f);
        efClose  = new Font("Arial", 13, FontStyle.Bold);

        BuildStatic();

        var events = EventStore.Load(path);
        if (events.Count == 0)
            events.Add(NewEvent());
        foreach (var ev in events) AddRow(ev, false);
        Relayout();

        MouseDown += DragMouseDown;
        KeyDown   += delegate(object s, KeyEventArgs e) {
            if (e.KeyCode == Keys.Escape) Close();
        };
    }

    protected override void Dispose(bool disposing) {
        if (disposing) {
            if (tip      != null) { tip.Dispose();      tip      = null; }
            if (efTitle  != null) { efTitle.Dispose();  efTitle  = null; }
            if (efNormal != null) { efNormal.Dispose(); efNormal = null; }
            if (efSmall  != null) { efSmall.Dispose();  efSmall  = null; }
            if (efClose  != null) { efClose.Dispose();  efClose  = null; }
        }
        base.Dispose(disposing);
    }

    DEvent NewEvent() {
        var ev = new DEvent { Group=group };
        ev.SetDate(DateTime.Today.AddDays(30));
        return ev;
    }

    void DragMouseDown(object s, MouseEventArgs e) {
        if (e.Button == MouseButtons.Left) Native.BeginMove(this);
    }

    Label MkLabel(string txt, Font f, Color fc, int x, int y, int w, int h) {
        var l = new Label {
            Text=txt, Font=f, ForeColor=fc, BackColor=bg,
            Location=new Point(x, y), Size=new Size(w, h),
            TextAlign=ContentAlignment.MiddleLeft
        };
        l.MouseDown += DragMouseDown;
        return l;
    }

    Button MkButton(string txt, Color back, Color fore, Color border, int w) {
        var b = new Button {
            Text=txt, Font=efNormal, BackColor=back, ForeColor=fore,
            FlatStyle=FlatStyle.Flat, Size=new Size(w, 34), Cursor=Cursors.Hand
        };
        b.FlatAppearance.BorderColor        = border;
        b.FlatAppearance.MouseOverBackColor = Ui.Blend(back, light ? Color.Black : Color.White, 0.08f);
        b.FlatAppearance.MouseDownBackColor = Ui.Blend(back, light ? Color.Black : Color.White, 0.15f);
        return b;
    }

    void BuildStatic() {
        Controls.Add(MkLabel("전체 편집", efTitle, th.cAc, PX, 16, 220, 30));

        var xBtn = new IconButton {
            Text="×", Font=efClose, BackColor=bg,
            GlyphColor=th.cSub, GlyphHover=Color.FromArgb(255,107,107), HoverBack=th.cDv,
            Size=new Size(30, 30), Location=new Point(FW - 46, 16)
        };
        xBtn.Click += delegate(object s, EventArgs e) { Close(); };
        Controls.Add(xBtn);

        // 컬럼 헤더
        Controls.Add(MkLabel("이름", efSmall, th.cSub, PX + 2,   60, 100, 20));
        Controls.Add(MkLabel("날짜", efSmall, th.cSub, PX + 212, 60, 80,  20));
        Controls.Add(MkLabel("색",   efSmall, th.cSub, PX + 344, 60, 30,  20));

        list = new FlowLayoutPanel {
            FlowDirection = FlowDirection.TopDown,
            WrapContents  = false,
            AutoScroll    = true,
            BackColor     = bg,
            Location      = new Point(PX, LIST_TOP),
            Size          = new Size(FW - PX * 2, ROW_H),
            Margin        = new Padding(0),
            Padding       = new Padding(0)
        };
        Controls.Add(list);

        hint = MkLabel("색: 클릭 = 다음 색, 우클릭 = 이전 색, 빈 원 = 테마 색",
                       efSmall, Ui.Blend(th.cSub, bg, 0.25f), PX, 0, FW - PX * 2, 18);
        Controls.Add(hint);

        addBtn = MkButton("+ 일정 추가", bg, th.cAc, th.cDv, 110);
        addBtn.Click += delegate(object s, EventArgs e) {
            AddRow(NewEvent(), true);
            Relayout();
        };
        Controls.Add(addBtn);

        cancelBtn = MkButton("취소", bg, th.cSub, th.cDv, 80);
        cancelBtn.Click += delegate(object s, EventArgs e) { Close(); };
        Controls.Add(cancelBtn);

        saveBtn = MkButton("저장", th.cAc, Ui.ReadableOn(th.cAc), th.cAc, 80);
        saveBtn.Click += delegate(object s, EventArgs e) { Save(); };
        Controls.Add(saveBtn);
    }

    void AddRow(DEvent ev, bool focus) {
        var r = new Row { Source=ev };
        r.Panel = new Panel {
            Size=new Size(400, ROW_H), Margin=new Padding(0), BackColor=bg
        };

        r.Name = new TextBox {
            Text=ev.Name, Font=efNormal, BorderStyle=BorderStyle.FixedSingle,
            BackColor=fieldBg, ForeColor=th.cTx,
            Location=new Point(0, 5), Width=204
        };
        r.Date = new DateTimePicker {
            Format=DateTimePickerFormat.Custom, CustomFormat="yyyy-MM-dd",
            Font=efNormal, Location=new Point(212, 5), Width=120
        };
        DateTime dv = ev.BaseDate;
        if (dv < r.Date.MinDate) dv = r.Date.MinDate;
        if (dv > r.Date.MaxDate) dv = r.Date.MaxDate;
        r.Date.Value = dv;

        // 이름 칸 Enter → 경고음 대신 날짜 칸으로 이동
        DateTimePicker dtp = r.Date;
        r.Name.KeyDown += delegate(object s, KeyEventArgs e) {
            if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; dtp.Focus(); }
        };

        r.Dot = new ColorDot {
            Light=light, RingColor=th.cSub, HoverBack=th.cDv, BackColor=bg,
            Size=new Size(28, 28), Location=new Point(340, 4)
        };
        r.Dot.Key = ev.ColorKey;
        tip.SetToolTip(r.Dot, "클릭: 다음 색 / 우클릭: 이전 색");

        var del = new IconButton {
            Text="×", Font=efClose, BackColor=bg,
            GlyphColor=th.cSub, GlyphHover=Color.FromArgb(255,107,107), HoverBack=th.cDv,
            Size=new Size(28, 28), Location=new Point(372, 4)
        };
        tip.SetToolTip(del, "삭제");
        // 삭제 버튼이 자기 클릭 처리 도중 해제되지 않도록 처리 후로 미룸
        del.Click += delegate(object s, EventArgs e) {
            BeginInvoke((MethodInvoker)delegate { RemoveRow(r); });
        };

        r.Panel.Controls.Add(r.Name);
        if (ev.Lunar) {
            // 음력에는 달력에 없는 날짜가 있어 카드를 눌러 여는 창에서만 고친다
            r.Date.Visible = false;
            r.Panel.Controls.Add(new Label {
                Text=DDayCalc.InputDateStr(ev), Font=efSmall, ForeColor=th.cSub, BackColor=bg,
                Location=new Point(212, 4), Size=new Size(124, 26), TextAlign=ContentAlignment.MiddleLeft
            });
        }
        r.Panel.Controls.Add(r.Date);
        r.Panel.Controls.Add(r.Dot);
        r.Panel.Controls.Add(del);

        rows.Add(r);
        list.Controls.Add(r.Panel);

        if (focus) {
            list.ScrollControlIntoView(r.Panel);
            r.Name.Focus();
        }
    }

    void RemoveRow(Row r) {
        if (!rows.Contains(r)) return;
        rows.Remove(r);
        list.Controls.Remove(r.Panel);
        r.Panel.Dispose();   // 자식(TextBox·DTP·Dot·버튼)까지 함께 해제
        Relayout();
    }

    void Relayout() {
        int vis = Math.Min(Math.Max(rows.Count, 1), MAX_VISIBLE);
        list.Height = vis * ROW_H;

        int cy = LIST_TOP + list.Height + 8;
        hint.Location = new Point(PX, cy);
        cy += 28;

        addBtn.Location    = new Point(PX, cy);
        saveBtn.Location   = new Point(FW - PX - saveBtn.Width, cy);
        cancelBtn.Location = new Point(saveBtn.Left - 8 - cancelBtn.Width, cy);
        cy += 34 + 18;

        ClientSize = new Size(FW, cy);

        var oldRgn = Region;
        using (var gp = Ui.Rounded(new Rectangle(0, 0, Width, Height), 18))
            Region = new Region(gp);
        if (oldRgn != null) oldRgn.Dispose();
    }

    void Save() {
        var outList = new List<DEvent>();
        foreach (var r in rows) {
            string nm = r.Name.Text.Trim();
            if (nm.Length == 0) continue;   // 이름 없는 행은 무시
            DEvent ev = r.Source.Clone();
            ev.Name     = nm;
            ev.ColorKey = r.Dot.Key;
            if (!ev.Lunar) ev.SetDate(r.Date.Value);
            outList.Add(ev);
        }
        var before = EventStore.Load(path);
        try {
            EventStore.Save(path, outList);
        } catch (Exception ex) {
            MessageBox.Show(this, "저장하지 못했습니다.\n" + ex.Message,
                "저장 오류", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }
        foreach (var ev in before) ImageStore.DeleteIfUnused(ev.Image, outList);
        DialogResult = DialogResult.OK;
        Close();
    }
}

// ── 설정 창 ──────────────────────────────────────────────────
class SettingsForm : Form {
    const int FW = 360, PX = 22;      // 높이는 내용에 맞춰 BuildUI에서 결정
    const int KEY_W = 78;             // 정보 행 항목 이름 폭

    DDayForm parent;
    string   selTheme;
    int      selOpacity;
    bool     selTopMost;
    bool     selSort;
    ColorMode selMode;
    bool     selLight;      // 미리보기에 쓰는 실제 밝기
    string   exePath;

    // 현재 미리보기 색
    Color sBg, sAc, sTx, sSub, sDi, sToggleOff;

    Font sfTitle, sfHead, sfLabel, sfValue, sfHint, sfClose, sfThemeBtn;

    public SettingsForm(DDayForm parent, string curTheme, int curOpacity,
                        bool curTopMost, bool curSort, ColorMode curMode, bool curLight, string exePath) {
        this.parent     = parent;
        this.selTheme   = curTheme;
        this.selOpacity = curOpacity;
        this.selTopMost = curTopMost;
        this.selSort    = curSort;
        this.selMode    = curMode;
        this.selLight   = curLight;
        this.exePath    = exePath;

        FormBorderStyle = FormBorderStyle.None;
        StartPosition   = FormStartPosition.CenterScreen;
        Text            = AppInfo.NAME + " 설정";
        TopMost         = true;
        Opacity         = 1.0;
        KeyPreview      = true;

        // 폼 본체 마우스·키 처리는 한 번만 등록 (BuildUI 재호출 시 누적 방지)
        MouseDown += DragMouseDown;
        KeyDown   += delegate(object s, KeyEventArgs e) {
            if (e.KeyCode == Keys.Escape) Close();
        };

        BuildUI();
    }

    void DragMouseDown(object s, MouseEventArgs e) {
        if (e.Button == MouseButtons.Left) Native.BeginMove(this);
    }

    // 클릭한 버튼·토글이 자기 클릭 처리 도중 해제되지 않도록 재구성을 미룸
    void BuildUILater() {
        if (IsHandleCreated && !IsDisposed) BeginInvoke((MethodInvoker)BuildUI);
        else BuildUI();
    }

    void DisposeUIFonts() {
        if (sfTitle    != null) { sfTitle.Dispose();    sfTitle    = null; }
        if (sfHead     != null) { sfHead.Dispose();     sfHead     = null; }
        if (sfLabel    != null) { sfLabel.Dispose();    sfLabel    = null; }
        if (sfValue    != null) { sfValue.Dispose();    sfValue    = null; }
        if (sfHint     != null) { sfHint.Dispose();     sfHint     = null; }
        if (sfClose    != null) { sfClose.Dispose();    sfClose    = null; }
        if (sfThemeBtn != null) { sfThemeBtn.Dispose(); sfThemeBtn = null; }
    }

    protected override void Dispose(bool disposing) {
        if (disposing) DisposeUIFonts();
        base.Dispose(disposing);
    }

    void ApplyRoundCorner() {
        var oldRgn = Region;
        using (var gp = Ui.Rounded(new Rectangle(0, 0, Width, Height), 18))
            Region = new Region(gp);
        if (oldRgn != null) oldRgn.Dispose();
    }

    static Color Darken(Color c, int amt) {
        return Color.FromArgb(
            Math.Max(0, c.R - amt),
            Math.Max(0, c.G - amt),
            Math.Max(0, c.B - amt));
    }

    // ── 공용 생성 도우미 ──────────────────────────────────
    Label AddLabel(string txt, Font f, Color fc, int x, int y, int w, int h, ContentAlignment a) {
        var l = new Label {
            Text=txt, Font=f, ForeColor=fc, BackColor=sBg,
            Location=new Point(x, y), Size=new Size(w, h),
            TextAlign=a, AutoEllipsis=true
        };
        Controls.Add(l);
        return l;
    }

    // 섹션 제목: 작은 회색 굵은 글씨
    int AddHead(string txt, int cy) {
        AddLabel(txt, sfHead, sSub, PX, cy, FW - PX * 2, 20, ContentAlignment.MiddleLeft);
        return cy + 24;
    }

    void AddDivider(int cy) {
        Controls.Add(new Panel { BackColor=sDi, Location=new Point(PX, cy), Size=new Size(FW - PX * 2, 1) });
    }

    // 라벨(좌) + 토글(우) 한 줄
    int AddToggleRow(string label, bool on, EventHandler onToggle, out ToggleSwitch ts, int cy) {
        AddLabel(label, sfLabel, sTx, PX, cy + 3, FW - PX * 2 - 60, 26, ContentAlignment.MiddleLeft);
        ts = new ToggleSwitch {
            On=on, Location=new Point(FW - PX - 48, cy + 4), BackColor=sBg
        };
        ts.AccentOn  = sAc;
        ts.AccentOff = sToggleOff;
        ts.Toggled  += onToggle;
        Controls.Add(ts);
        return cy + 34;
    }

    // 항목 이름(회색) + 값 한 줄
    int AddInfoRow(string key, string value, int cy) {
        AddLabel(key,   sfValue, sSub, PX + 2,          cy, KEY_W,                   22, ContentAlignment.MiddleLeft);
        AddLabel(value, sfValue, sTx,  PX + 2 + KEY_W,  cy, FW - PX * 2 - 2 - KEY_W, 22, ContentAlignment.MiddleLeft);
        return cy + 22;
    }

    // ── 화면 구성 ─────────────────────────────────────────
    void BuildUI() {
        SuspendLayout();
        DisposeUIFonts();
        while (Controls.Count > 0) {
            Control c = Controls[0];
            Controls.Remove(c);
            c.Dispose();
        }

        var t = Themes.Get(selTheme, selLight);
        sBg  = Darken(t.cBg, 6);
        sAc  = t.cAc;
        sTx  = t.cTx;
        sSub = t.cSub;
        sDi  = t.cDi;
        sToggleOff = Ui.Blend(t.cSub, sBg, 0.5f);
        BackColor  = sBg;

        sfTitle    = new Font("Malgun Gothic", 13, FontStyle.Bold);
        sfHead     = new Font("Malgun Gothic", 9,  FontStyle.Bold);
        sfLabel    = new Font("Malgun Gothic", 10);
        sfValue    = new Font("Malgun Gothic", 9);
        sfHint     = new Font("Malgun Gothic", 8);
        sfClose    = new Font("Arial", 15, FontStyle.Bold);
        sfThemeBtn = new Font("Malgun Gothic", 8, FontStyle.Bold);

        int cy = 16;

        // ── 타이틀 + × ─────────────────────────────────────
        AddLabel("설정", sfTitle, sAc, PX, cy, 200, 30, ContentAlignment.MiddleLeft);
        var xBtn = new IconButton {
            Text="×", Font=sfClose, BackColor=sBg,
            GlyphColor=sSub, GlyphHover=Color.FromArgb(255,107,107), HoverBack=t.cDv,
            Size=new Size(30,30), Location=new Point(FW - PX - 26, cy)
        };
        xBtn.Click += delegate(object s, EventArgs e) { Close(); };
        Controls.Add(xBtn);
        cy += 40;

        // ── 테마 색상 ──────────────────────────────────────
        cy = AddHead("테마 색상", cy);
        int gap = 5;
        int bw  = (FW - PX * 2 - gap * (Themes.All.Length - 1)) / Themes.All.Length;
        int bh  = 32;
        for (int i = 0; i < Themes.All.Length; i++) {
            var th  = Themes.All[i];
            var btn = new Button {
                Text=th.Label, Font=sfThemeBtn,
                BackColor=th.Sample, ForeColor=Color.FromArgb(20,20,30),
                FlatStyle=FlatStyle.Flat,
                Size=new Size(bw, bh), Location=new Point(PX + i * (bw + gap), cy),
                Cursor=Cursors.Hand
            };
            btn.FlatAppearance.BorderSize         = 2;
            btn.FlatAppearance.BorderColor        = th.Key == selTheme
                ? (selLight ? Color.FromArgb(32,34,40) : Color.White) : th.Sample;
            btn.FlatAppearance.MouseOverBackColor = th.Sample;
            btn.FlatAppearance.MouseDownBackColor = th.Sample;
            string key = th.Key;
            btn.Click += delegate(object s, EventArgs e) { selTheme = key; BuildUILater(); };
            Controls.Add(btn);
        }
        cy += bh + 20;

        // ── 투명도: 라벨(좌) + 값(우) + 슬라이더 ──────────
        AddLabel("투명도", sfLabel, sTx, PX, cy, 160, 24, ContentAlignment.MiddleLeft);
        var opacityVal = AddLabel(selOpacity + "%", sfLabel, sSub, FW - PX - 70, cy, 70, 24,
                                  ContentAlignment.MiddleRight);
        cy += 26;
        var opacityBar = new TrackBar {
            AutoSize=false,   // 기본값이면 Windows가 높이를 약 45px로 늘려 아래 줄을 가림
            Minimum=40, Maximum=100, Value=selOpacity,
            TickFrequency=10, SmallChange=5, LargeChange=10,
            Location=new Point(PX - 6, cy), Size=new Size(FW - PX * 2 + 12, 36),
            BackColor=sBg
        };
        opacityBar.ValueChanged += delegate(object s, EventArgs e) {
            selOpacity      = opacityBar.Value;
            opacityVal.Text = selOpacity + "%";
        };
        Controls.Add(opacityBar);
        cy += 38;

        // ── 토글 3개 (한 줄에 하나) ─────────────────────────
        ToggleSwitch tsAuto, tsTop, tsSort;
        string ep = exePath;
        cy = AddToggleRow("자동 시작", AutoStart.IsEnabled(), null, out tsAuto, cy);
        ToggleSwitch autoRef = tsAuto;
        tsAuto.Toggled += delegate(object s, EventArgs e) {
            if (autoRef.On) {
                if (!AutoStart.Enable(ep)) {
                    MessageBox.Show(this, "자동 시작 등록에 실패했습니다.\n경로: " + ep,
                        "자동 시작 오류", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    autoRef.On = false;
                }
            } else {
                AutoStart.Disable();
            }
        };
        cy = AddToggleRow("항상 위 표시", selTopMost, null, out tsTop, cy);
        ToggleSwitch topRef = tsTop;
        tsTop.Toggled += delegate(object s, EventArgs e) { selTopMost = topRef.On; };

        cy = AddToggleRow("날짜순 정렬", selSort, null, out tsSort, cy);
        ToggleSwitch sortRef = tsSort;
        tsSort.Toggled += delegate(object s, EventArgs e) { selSort = sortRef.On; };

        // ── 화면 모드: 셋 중 하나 (Segmented control) ──────
        AddLabel("화면 모드", sfLabel, sTx, PX, cy + 3, 90, 26, ContentAlignment.MiddleLeft);
        string[] modeNames = { "다크", "라이트", "자동" };
        for (int i = 0; i < modeNames.Length; i++) {
            var mode = (ColorMode)i;
            bool on  = mode == selMode;
            var seg  = new ChipButton {
                Text=modeNames[i], Font=sfValue, ShowFolder=false, ShowArrow=false, BackColor=sBg,
                Fill=on ? sAc : t.cDi, HoverFill=on ? sAc : t.cDv, ForeColor=on ? Ui.ReadableOn(sAc) : sTx,
                Size=new Size(62, 28), Location=new Point(FW - PX - 62 * 3 - 12 + i * 68, cy + 2)
            };
            seg.Click += delegate {
                selMode  = mode;
                selLight = SystemTheme.IsLight(mode, selLight);
                BuildUILater();   // 설정 창도 모드 반영 (미리보기)
            };
            Controls.Add(seg);
        }
        cy += 34;
        AddLabel("자동: Windows의 앱 테마(밝게, 어둡게)를 따라 바뀝니다", sfHint, sSub, PX, cy, FW - PX * 2, 18,
                 ContentAlignment.MiddleRight);
        cy += 18;

        cy += 8;
        AddDivider(cy);
        cy += 14;

        // ── 버전 정보 ──────────────────────────────────────
        cy = AddHead("버전 정보", cy);
        cy = AddInfoRow("앱 이름",  AppInfo.NAME,         cy);
        cy = AddInfoRow("버전",     AppInfo.VERSION,      cy);
        cy = AddInfoRow("업데이트", AppInfo.RELEASE_DATE, cy);
        cy += 10;

        // ── 제작자 정보 ────────────────────────────────────
        cy = AddHead("제작자 정보", cy);
        AddLabel(AppInfo.PURPOSE, sfValue, sTx, PX + 2, cy, FW - PX * 2 - 2, 22, ContentAlignment.MiddleLeft);
        cy += 24;
        cy = AddInfoRow("제작", AppInfo.COPYRIGHT,  cy);
        cy = AddInfoRow("개발", AppInfo.BUILT_WITH, cy);

        AddLabel("소스 코드", sfValue, sSub, PX + 2, cy, KEY_W, 22, ContentAlignment.MiddleLeft);
        var repoLink = new LinkLabel {
            Text=AppInfo.REPO_LABEL, Font=sfValue, BackColor=sBg,
            LinkColor=sAc, ActiveLinkColor=sAc, VisitedLinkColor=sAc,
            LinkBehavior=LinkBehavior.HoverUnderline,
            Location=new Point(PX + 2 + KEY_W, cy), AutoSize=true,
            Padding=new Padding(0, 3, 0, 3)
        };
        repoLink.LinkClicked += delegate(object s, LinkLabelLinkClickedEventArgs e) {
            try { System.Diagnostics.Process.Start(AppInfo.REPO_URL); } catch {}
        };
        Controls.Add(repoLink);
        cy += 22;

        cy += 14;
        AddDivider(cy);
        cy += 16;

        // ── 적용 ───────────────────────────────────────────
        var applyBtn = new Button {
            Text="적용", Font=sfLabel,
            BackColor=sAc, ForeColor=Ui.ReadableOn(sAc),
            FlatStyle=FlatStyle.Flat,
            Size=new Size(88, 34), Location=new Point(FW - PX - 88, cy),
            Cursor=Cursors.Hand
        };
        applyBtn.FlatAppearance.BorderColor = sAc;
        applyBtn.Click += delegate(object s, EventArgs e) {
            parent.ApplySettings(selTheme, selOpacity, selTopMost, selSort, selMode);
            Close();
        };
        Controls.Add(applyBtn);
        cy += 34 + 18;

        ClientSize = new Size(FW, cy);
        ApplyRoundCorner();

        // 라벨·구분선만 창 드래그 (조작 컨트롤은 제외해야 클릭이 먹히지 않음)
        foreach (Control c in Controls) {
            if ((c is Label && !(c is LinkLabel)) || c is Panel)
                c.MouseDown += DragMouseDown;
        }
        ResumeLayout(false);
    }
}

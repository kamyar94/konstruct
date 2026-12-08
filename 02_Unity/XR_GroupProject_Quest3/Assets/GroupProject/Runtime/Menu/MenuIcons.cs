using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace XRE.GroupProject
{
    // The main menu's line icons
    public static class MenuIcons
    {
        static readonly Dictionary<string, string[]> Icons = new Dictionary<string, string[]>
        {
            // The sidebar's sections
            ["status"] = new[] { "c 12 12 8.5", "p M8 12.5 L11 15 L16 9" },
            ["eye"] = new[] { "p M2.5 12 C5 7.5 8.5 5.5 12 5.5 C15.5 5.5 19 7.5 21.5 12 C19 16.5 15.5 18.5 12 18.5 C8.5 18.5 5 16.5 2.5 12 Z", "c 12 12 3" },
            ["room"] = new[] { "p M4 7 L12 3.5 L20 7 L20 17 L12 20.5 L4 17 Z", "p M4 7 L12 10.5 L20 7 M12 10.5 L12 20.5" },
            ["cameras"] = new[] { "r 3 7 13 10 2", "p M16 10.5 L21 8 L21 16 L16 13.5" },
            ["calibrate"] = new[] { "r 5 5 14 14 0", "p M5 12 H19 M12 5 V19", "f 5 5 1.6" },
            ["objects"] = new[] { "p M12 3.5 L20 7.5 L20 16.5 L12 20.5 L4 16.5 L4 7.5 Z", "p M4 7.5 L12 11.5 L20 7.5 M12 11.5 V20.5" },
            ["trainee"] = new[] { "c 12 8 3.5", "p M5 20 C5 15.5 8 13.5 12 13.5 C16 13.5 19 15.5 19 20" },
            ["target"] = new[] { "c 12 12 7.5", "c 12 12 3", "p M12 2.5 V5.5 M12 18.5 V21.5 M2.5 12 H5.5 M18.5 12 H21.5" },
            ["headset"] = new[] { "p M3.5 10 C3.5 8 5 7 7 7 H17 C19 7 20.5 8 20.5 10 V13.5 C20.5 15.5 19 16.5 17.5 16.5 H15 L13 14.5 H11 L9 16.5 H6.5 C5 16.5 3.5 15.5 3.5 13.5 Z" },
            ["phone"] = new[] { "r 7 3 10 18 2", "p M11 17.5 H13" },
            // The Status check cards
            ["refine"] = new[] { "c 12 12 3.5", "p M12 3 V5.5 M12 18.5 V21 M3 12 H5.5 M18.5 12 H21 M5.6 5.6 L7.4 7.4 M16.6 16.6 L18.4 18.4 M5.6 18.4 L7.4 16.6 M16.6 7.4 L18.4 5.6" },
            ["figure"] = new[] { "c 12 4.8 2", "p M12 7.5 L11 13 L8 20 M11 13 L15 19.5 M8 10 L12 9 L16 11" },
            ["speaker"] = new[] { "p M4 9.5 H7.5 L12 5.5 V18.5 L7.5 14.5 H4 Z", "p M15.5 9 C17 10.5 17 13.5 15.5 15 M18 6.5 C21 9.5 21 14.5 18 17.5" },
            ["microphone"] = new[] { "r 9 3.5 6 11 3", "p M6 11.5 C6 15 8.7 17.5 12 17.5 C15.3 17.5 18 15 18 11.5 M12 17.5 V20.5" },
            ["wand"] = new[] { "c 12 7 4.5", "p M10.5 11 L10.5 20.5 H13.5 L13.5 11" },
            ["grid"] = new[] { "r 5 5 14 14 0", "p M5 12 H19 M12 5 V19", "f 5 5 1.6" },
        };

        public static bool Has(string name) => Icons.ContainsKey(name);

        // Draws the icon in the shapes' box, in one colour
        public static void Draw(UiShapes g, string name, Color c)
        {
            g.Clear();
            g.Feather = 0.5f;
            if (Icons.TryGetValue(name, out var shapes))
            {
                var box = g.rectTransform.sizeDelta;
                float s = Mathf.Min(box.x, box.y) / 24f, w = Mathf.Max(0.8f, 1.8f * s - 0.5f);
                foreach (var shape in shapes) DrawShape(g, shape, s, w, c);
            }
            g.Commit();
        }

        static float F(string v) => float.Parse(v, CultureInfo.InvariantCulture);

        static void DrawShape(UiShapes g, string shape, float s, float w, Color c)
        {
            var parts = shape.Split(new[] { ' ' }, 2);
            string kind = parts[0], rest = parts.Length > 1 ? parts[1] : "";
            var n = rest.Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries);
            switch (kind)
            {
                case "c":
                    g.Ring(new Vector2(F(n[0]), F(n[1])) * s, F(n[2]) * s, w, c);
                    break;
                case "f":
                    g.Disc(new Vector2(F(n[0]), F(n[1])) * s, F(n[2]) * s, c);
                    break;
                case "r":
                    var pts = RoundedRect(F(n[0]), F(n[1]), F(n[2]), F(n[3]), F(n[4]));
                    for (int i = 0; i < pts.Count; i++) pts[i] *= s;
                    g.Polyline(pts, w, c);
                    break;
                case "p":
                    foreach (var run in Path(rest))
                    {
                        for (int i = 0; i < run.Count; i++) run[i] *= s;
                        if (run.Count >= 2) g.Polyline(run, w, c);
                    }
                    break;
            }
        }

        // A closed outline of a rectangle with rounded corners
        static List<Vector2> RoundedRect(float x, float y, float w, float h, float r)
        {
            r = Mathf.Min(r, w / 2f, h / 2f);
            var pts = new List<Vector2>();
            if (r <= 0f)
            {
                pts.AddRange(new[] { new Vector2(x, y), new Vector2(x + w, y), new Vector2(x + w, y + h), new Vector2(x, y + h), new Vector2(x, y) });
                return pts;
            }
            void Corner(float cx, float cy, float from)
            {
                for (int i = 0; i <= 6; i++)
                {
                    float a = (from + 90f * i / 6f) * Mathf.Deg2Rad;
                    pts.Add(new Vector2(cx + r * Mathf.Cos(a), cy + r * Mathf.Sin(a)));
                }
            }
            // y downwards
            Corner(x + r, y + r, 180f);
            Corner(x + w - r, y + r, 270f);
            Corner(x + w - r, y + h - r, 0f);
            Corner(x + r, y + h - r, 90f);
            pts.Add(pts[0]);
            return pts;
        }

        // A path's runs, with cubic curves in 10 steps, in the path's own units
        public static List<List<Vector2>> Path(string d)
        {
            var runs = new List<List<Vector2>>();
            List<Vector2> run = null;
            var spaced = System.Text.RegularExpressions.Regex.Replace(d.Replace(",", " "), "([MLHVCZ])", " $1 ");
            var tokens = spaced.Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries);
            int i = 0;
            Vector2 at = Vector2.zero, start = Vector2.zero;
            char cmd = 'M';
            while (i < tokens.Length)
            {
                if (char.IsLetter(tokens[i][0]) && tokens[i].Length == 1)
                {
                    cmd = tokens[i][0];
                    i++;
                    if (cmd == 'Z')
                    {
                        if (run != null) run.Add(start);
                        at = start;
                        continue;
                    }
                }
                switch (cmd)
                {
                    case 'M':
                        at = start = new Vector2(F(tokens[i]), F(tokens[i + 1]));
                        i += 2;
                        run = new List<Vector2> { at };
                        runs.Add(run);
                        cmd = 'L';
                        break;
                    case 'L':
                        at = new Vector2(F(tokens[i]), F(tokens[i + 1]));
                        i += 2;
                        run?.Add(at);
                        break;
                    case 'H':
                        at = new Vector2(F(tokens[i]), at.y);
                        i += 1;
                        run?.Add(at);
                        break;
                    case 'V':
                        at = new Vector2(at.x, F(tokens[i]));
                        i += 1;
                        run?.Add(at);
                        break;
                    case 'C':
                        Vector2 c1 = new Vector2(F(tokens[i]), F(tokens[i + 1])), c2 = new Vector2(F(tokens[i + 2]), F(tokens[i + 3])),
                            end = new Vector2(F(tokens[i + 4]), F(tokens[i + 5]));
                        i += 6;
                        for (int k = 1; k <= 10; k++)
                        {
                            float t = k / 10f, u = 1f - t;
                            run?.Add(u * u * u * at + 3f * u * u * t * c1 + 3f * u * t * t * c2 + t * t * t * end);
                        }
                        at = end;
                        break;
                    default:
                        i++;
                        break;
                }
            }
            return runs;
        }
    }
}

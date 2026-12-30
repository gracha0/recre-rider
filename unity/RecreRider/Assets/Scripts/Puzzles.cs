using System.Collections.Generic;
using System.Linq;

namespace RecreRider
{
    public enum PuzzleKind { Question, Memory, ExactSum }

    public class Puzzle
    {
        public PuzzleKind kind; public string text; public string[] answers = new string[3]; public int correct;
        public string[] show;            // panneau à mémoriser
        public int target; public int[] numbers; // compte juste : nombres posés sur la route
    }

    /// <summary>Énigmes. Niveau 1 (facile) à 5 (très dur). Le niveau monte avec le parcours, la difficulté choisie et la deuxième moitié de course.</summary>
    public static class Puzzles
    {
        static readonly string[] Names = { "Léo", "Zoé", "Max", "Inès", "Sami", "Lina", "Tom", "Jade", "Noé", "Emma" };
        public static readonly string[] Symbols = { "Vélo", "Cloche", "Livre", "Ballon", "Craie", "Pomme" };
        static int I(System.Random r, int a, int b) => r.Next(a, b + 1);
        static List<T> Shuffle<T>(System.Random r, IEnumerable<T> s) => s.OrderBy(_ => r.Next()).ToList();

        static Puzzle Pack(System.Random r, string q, object good, params object[] lures)
        {
            var o = new List<string> { good.ToString() };
            foreach (var l in lures) if (o.Count < 3 && !o.Contains(l.ToString())) o.Add(l.ToString());
            for (int k = 1; o.Count < 3; k++) { string s = good is int g ? (g + k * (r.Next(2) == 0 ? -1 : 1)).ToString() : good + " " + k; if (!o.Contains(s)) o.Add(s); }
            o = Shuffle(r, o); return new Puzzle { text = q, answers = o.ToArray(), correct = o.IndexOf(good.ToString()) };
        }

        public static Puzzle Question(System.Random r, int tier)
        {
            int a, b, c, k;
            switch (tier <= 1 ? I(r, 0, 2) : tier == 2 ? I(r, 1, 5) : tier == 3 ? I(r, 3, 9) : tier == 4 ? I(r, 6, 13) : I(r, 8, 15))
            {
                case 0: a = I(r, 3, 9); b = I(r, 3, 9); return Pack(r, $"{a} + {b} = ?", a + b, a + b + 1, a + b - 2);
                case 1: a = I(r, 12, 60); b = I(r, 12, 39); return Pack(r, $"{a} + {b} = ?", a + b, a + b + 10, a + b - 1);
                case 2: a = I(r, 20, 90); b = I(r, 5, 19); return Pack(r, $"{a} - {b} = ?", a - b, a - b + 10, a - b - 1);
                case 3: a = I(r, 3, 9); b = I(r, 4, 9); return Pack(r, $"{a} × {b} = ?", a * b, a * b + a, a * b - b);
                case 4: a = I(r, 3, 9); b = I(r, 3, 9); return Pack(r, $"? × {b} = {a * b}", a, a + 1, a - 1);
                case 5: a = I(r, 1, 20); k = I(r, 3, 9); return Pack(r, $"{a}, {a + k}, {a + 2 * k}, {a + 3 * k}, ?", a + 4 * k, a + 4 * k + 1, a + 5 * k);
                case 6: a = I(r, 2, 9); b = I(r, 2, 6); c = I(r, 3, 7); return Pack(r, $"{a} + {b} × {c} = ?", a + b * c, (a + b) * c, a + b + c);
                case 7: { var n = Shuffle(r, Names); return Pack(r, $"{n[0]} est plus grand que {n[1]}. {n[2]} est plus petit que {n[1]}. Qui est le plus petit ?", n[2], n[0], n[1]); }
                case 8: a = I(r, 1, 4); return Pack(r, $"{a * a}, {(a + 1) * (a + 1)}, {(a + 2) * (a + 2)}, {(a + 3) * (a + 3)}, ?", (a + 4) * (a + 4), (a + 4) * (a + 4) - 2, (a + 3) * (a + 4));
                case 9: { k = I(r, 3, 7); int x; do x = I(r, 12, 60); while (x % k == 0); return Pack(r, $"Quel nombre n'est pas dans la table de {k} ?", x, k * I(r, 3, 5), k * I(r, 6, 9)); }
                case 10: { a = I(r, 1, 4); b = I(r, a + 1, 6); int s2 = a + b, s3 = b + s2, s4 = s2 + s3; return Pack(r, $"{a}, {b}, {s2}, {s3}, {s4}, ?", s3 + s4, s4 + s2, s3 + s4 + 1); }
                case 11: { int h = I(r, 13, 17), m = I(r, 1, 5) * 10, add = I(r, 5, 11) * 5, t = h * 60 + m + add; string F(int z) => $"{z / 60}h{z % 60:00}"; return Pack(r, $"Il est {F(h * 60 + m)}. Quelle heure sera-t-il dans {add} minutes ?", F(t), F(t + 10), F(t - 5)); }
                case 12: { var n = Shuffle(r, Names); return Pack(r, $"{n[0]} arrive avant {n[1]}, mais après {n[2]}. Qui est 2e ?", n[0], n[1], n[2]); }
                case 13: { int p = new[] { 10, 20, 25, 50 }[r.Next(4)], n = new[] { 40, 60, 80, 120, 200 }[r.Next(5)]; return Pack(r, $"{p} % de {n} = ?", n * p / 100, n * p / 100 + 5, n * p / 50); }
                case 14: { a = I(r, 3, 9); b = I(r, 2, 9); return Pack(r, $"Je pense à un nombre. Je le double, j'ajoute {b}, j'obtiens {2 * a + b}. Mon nombre ?", a, a + 2, 2 * a); }
                default: { a = I(r, 2, 5); return Pack(r, $"{a} chats attrapent {a} souris en {a} minutes. Combien de minutes pour 1 chat et 1 souris ?", a, 1, a * a); }
            }
        }

        public static Puzzle Memory(System.Random r, int tier)
        {
            var s = Shuffle(r, Symbols).Take(3).ToArray(); int p = I(r, 0, tier < 3 ? 2 : 3); Puzzle z;
            if (p == 3) z = Pack(r, "Quel mot n'était PAS sur le panneau ?", Symbols.First(x => !s.Contains(x)), s[0], s[2]);
            else z = Pack(r, $"Quel mot était {new[] { "à gauche", "au milieu", "à droite" }[p]} ?", s[p], s[(p + 1) % 3], s[(p + 2) % 3]);
            z.kind = PuzzleKind.Memory; z.show = s; return z;
        }

        /// <summary>Compte juste : ramasser les bons nombres pour tomber pile sur la cible. Une seule combinaison possible.</summary>
        public static Puzzle Exact(System.Random r, int tier)
        {
            int count = tier <= 2 ? 4 : tier == 3 ? 5 : 6, need = tier <= 2 ? 2 : 3, max = tier <= 2 ? 9 : tier <= 4 ? 15 : 25;
            for (int tries = 0; tries < 400; tries++)
            {
                var n = Shuffle(r, Enumerable.Range(2, max - 1)).Take(count).ToArray(); int target = n.OrderBy(_ => r.Next()).Take(need).Sum(), ways = 0;
                for (int m = 1; m < 1 << count; m++) { int s = 0; for (int i = 0; i < count; i++) if ((m >> i & 1) == 1) s += n[i]; if (s == target) ways++; }
                if (ways == 1) return new Puzzle { kind = PuzzleKind.ExactSum, text = $"Ramasse pile {target}", target = target, numbers = n };
            }
            return new Puzzle { kind = PuzzleKind.ExactSum, text = "Ramasse pile 11", target = 11, numbers = new[] { 2, 9, 4, 6 } };
        }
    }
}

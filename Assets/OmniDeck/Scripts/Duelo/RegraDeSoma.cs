using System.Collections.Generic;
using System.Linq;

namespace MDPro3
{
    // As mesmas contas que o motor faz ao conferir "cartas cuja soma de niveis seja X".
    // Sem nada da Unity: o pente-fino usa este arquivo para conferir as respostas no motor de verdade.
    public static class RegraDeSoma
    {
        /// <summary>O valor de uma carta. Algumas valem por dois niveis diferentes, e cada uma escolhe o seu.</summary>
        public readonly struct Valor
        {
            public readonly int a, b;
            public Valor(int a, int b) { this.a = a; this.b = b == 0 ? a : b; }
            public int Menor => a < b ? a : b;
            public int Maior => a > b ? a : b;
        }

        /// <summary>A escolha ja pode ser enviada. aoMenos: a soma pode passar do alvo, mas sem carta sobrando.</summary>
        public static bool Vale(IReadOnlyCollection<Valor> fixas, IReadOnlyCollection<Valor> marcadas, int alvo, int min, int max, bool aoMenos)
        {
            var todas = fixas.Concat(marcadas).ToList();
            if (todas.Count == 0)
                return false;
            if (aoMenos)
                return todas.Sum(v => v.Maior) >= alvo && todas.Sum(v => v.Menor) - todas.Min(v => v.Menor) < alvo;
            if (marcadas.Count < min || marcadas.Count > max)
                return false;
            return Somas(todas, alvo).Contains(alvo);
        }

        /// <summary>A partir do que esta marcado, ainda da para chegar a uma escolha valida com as que restam.</summary>
        public static bool AindaDa(IReadOnlyCollection<Valor> fixas, IReadOnlyCollection<Valor> marcadas, IReadOnlyCollection<Valor> restantes, int alvo, int min, int max, bool aoMenos)
        {
            var todas = fixas.Concat(marcadas).ToList();
            return aoMenos ? AindaDaAoMenos(todas, restantes, alvo) : AindaDaExata(todas, marcadas.Count, restantes, alvo, min, max);
        }

        static HashSet<int> Somas(List<Valor> cartas, int alvo)
        {
            var somas = new HashSet<int> { 0 };
            foreach (var v in cartas)
            {
                var novas = new HashSet<int>();
                foreach (var s in somas)
                {
                    if (s + v.a <= alvo) novas.Add(s + v.a);
                    if (s + v.b <= alvo) novas.Add(s + v.b);
                }
                somas = novas;
            }
            return somas;
        }

        static bool AindaDaExata(List<Valor> todas, int marcadas, IReadOnlyCollection<Valor> restantes, int alvo, int min, int max)
        {
            if (marcadas > max)
                return false;
            // Acima do que interessa, a quantidade nao precisa ser distinguida.
            var teto = max >= marcadas + restantes.Count ? (min > marcadas ? min : marcadas) : max + 1;
            var quantas = new HashSet<int>[teto + 1];
            for (var i = 0; i <= teto; i++)
                quantas[i] = new HashSet<int>();
            quantas[marcadas].UnionWith(Somas(todas, alvo));
            foreach (var v in restantes)
                for (var n = teto; n >= marcadas; n--)
                {
                    var destino = quantas[n < teto ? n + 1 : teto];
                    foreach (var s in quantas[n].ToArray())
                    {
                        if (s + v.a <= alvo) destino.Add(s + v.a);
                        if (s + v.b <= alvo) destino.Add(s + v.b);
                    }
                }
            for (var n = min; n <= max && n <= teto; n++)
                if (quantas[n].Contains(alvo))
                    return true;
            return false;
        }

        static bool AindaDaAoMenos(List<Valor> todas, IReadOnlyCollection<Valor> restantes, int alvo)
        {
            var menorMarcada = todas.Count > 0 ? todas.Min(v => v.Menor) : int.MaxValue;
            // Para cada menor carta possivel: o maior total alcancavel sem que ela fique sobrando.
            foreach (var menor in todas.Concat(restantes).Select(v => v.Menor).Where(m => m <= menorMarcada).Distinct())
            {
                var limite = alvo - 1 + menor;
                var somaMarcada = todas.Sum(v => v.Menor);
                if (somaMarcada > limite)
                    continue;
                var melhor = new Dictionary<int, int> { [somaMarcada] = todas.Sum(v => v.Maior) };
                foreach (var v in restantes.Where(v => v.Menor >= menor))
                    foreach (var (s, total) in melhor.ToArray())
                        if (s + v.Menor <= limite && (!melhor.TryGetValue(s + v.Menor, out var ja) || ja < total + v.Maior))
                            melhor[s + v.Menor] = total + v.Maior;
                if (melhor.Values.Any(total => total >= alvo))
                    return true;
            }
            return false;
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace OmniDeck.Decks
{
    /// <summary>
    /// Quais fichas as cartas de um deck criam e quantas cabem em campo. Tudo sai do script de cada carta, o mesmo que o duelo usa.
    /// Nao depende da Unity.
    /// </summary>
    public static class FichasDoDeck
    {
        /// <summary>Zonas de Monstros Principais de um duelista: mais fichas que isso nao cabem no campo dele.</summary>
        public const int Zonas = 5;

        [Flags]
        public enum Campo { Meu = 1, Oponente = 2, Qualquer = Meu | Oponente }

        /// <summary>Um efeito que cria fichas. Mais de um codigo e a mesma ficha com artes diferentes.</summary>
        public sealed class Fonte
        {
            public int[] Fichas;
            public int Quantas;
            public Campo Campo;
            /// <summary>A carta fica em campo e cria fichas de novo: o limite e o campo.</summary>
            public bool Repete;
        }

        static readonly RegexOptions Linhas = RegexOptions.Multiline | RegexOptions.CultureInvariant;
        static readonly Regex Funcao = new Regex(@"^function ([\w.:]+)\([^\n]*\n(.*?)^end", Linhas | RegexOptions.Singleline);
        static readonly Regex Criar = new Regex(@"(?:(\w+)\s*=\s*)?Duel\.CreateToken\([^,]+,([^)]+)\)", Linhas);
        static readonly Regex Por = new Regex(@"for (\w+)=1,(\w+) do", Linhas);
        static readonly Regex Declarada = new Regex(@"SetOperationInfo\(0,CATEGORY_TOKEN,[^,]*,([^,]+),", Linhas);
        static readonly Regex Invocar = new Regex(@"Duel\.SpecialSummon(?:Step)?\((\w+),[^,]*,[^,]*,([^,]+),", Linhas);
        static readonly Regex Sai = new Regex(@"Duel\.(?:Release|SendtoGrave|SendtoDeck|SendtoHand|Remove)\((?:e:GetHandler\(\)|c),", Linhas);

        /// <param name="ehFicha">Diz se o codigo existe no banco como ficha.</param>
        public static List<Fonte> Ler(int carta, string script, Func<int, bool> ehFicha)
        {
            var saida = new List<Fonte>();
            if (script == null || !script.Contains("CreateToken"))
                return saida;
            script = script.Replace("\r", string.Empty);
            var funcoes = Funcao.Matches(script).Cast<Match>().Select(m => (nome: m.Groups[1].Value, corpo: m.Groups[2].Value)).ToList();
            // Sem numero fixo, a carta enche o campo.
            var declaradas = Declarada.Matches(script).Cast<Match>().Select(m => int.TryParse(m.Groups[1].Value, out var n) ? n : Zonas).ToList();
            var quantas = Math.Min(Zonas, declaradas.DefaultIfEmpty(1).Max());
            foreach (var (nome, corpo) in funcoes)
                foreach (Match criar in Criar.Matches(corpo))
                {
                    var fichas = Codigos(carta, criar.Groups[2].Value, corpo, ehFicha);
                    if (fichas.Length == 0)
                        continue;
                    var campo = NoCampo(corpo, criar.Groups[1].Value);
                    var repete = Repete(nome, funcoes);
                    var igual = saida.FirstOrDefault(f => f.Fichas.SequenceEqual(fichas));
                    if (igual == null)
                        saida.Add(new Fonte { Fichas = fichas, Quantas = Math.Max(quantas, declaradas.Count == 0 ? fichas.Length : 1), Campo = campo, Repete = repete });
                    else
                        (igual.Campo, igual.Repete) = (igual.Campo | campo, igual.Repete | repete);
                }
            return saida;
        }

        // "123", "id+o", "id+o*2", "123+i" dentro de "for i=1,3".
        static int[] Codigos(int carta, string conta, string corpo, Func<int, bool> ehFicha)
        {
            var o = carta < 100000000 ? 1 : 100;
            var (soma, passo) = (0, 0);
            foreach (var parte in conta.Replace(" ", string.Empty).Split('+'))
            {
                var fatores = parte.Split('*').Select(f => f == "id" ? carta : f == "o" ? o : int.TryParse(f, out var n) ? n : (int?)null).ToList();
                var conhecido = fatores.Where(f => f != null).Aggregate(1, (a, f) => a * f.Value);
                if (fatores.All(f => f != null))
                    soma += conhecido;
                else
                    passo = conhecido;
            }
            if (passo == 0)
                return ehFicha(soma) ? new[] { soma } : Array.Empty<int>();
            var volta = Por.Match(corpo);
            var ate = volta.Success && int.TryParse(volta.Groups[2].Value, out var fim) ? fim : Zonas;
            return Enumerable.Range(1, ate).Select(i => soma + passo * i).TakeWhile(ehFicha).ToArray();
        }

        static Campo NoCampo(string corpo, string variavel)
        {
            var todas = Invocar.Matches(corpo).Cast<Match>().ToList();
            var daFicha = todas.Where(m => m.Groups[1].Value == variavel).ToList();
            var campo = (daFicha.Count > 0 ? daFicha : todas).Aggregate((Campo)0, (soma, m) => soma | (m.Groups[2].Value switch { "tp" => Campo.Meu, "1-tp" => Campo.Oponente, _ => Campo.Qualquer }));
            return campo == 0 ? Campo.Meu : campo;
        }

        static bool Repete(string operacao, List<(string nome, string corpo)> funcoes)
        {
            foreach (var (_, corpo) in funcoes)
                foreach (Match uso in Regex.Matches(corpo, @"(\w+):SetOperation\(" + Regex.Escape(operacao) + @"\)"))
                {
                    var nome = uso.Groups[1].Value;
                    var comeco = Math.Max(0, corpo.LastIndexOf("local " + nome + "=", uso.Index, StringComparison.Ordinal));
                    var fim = corpo.IndexOf("RegisterEffect(" + nome, uso.Index, StringComparison.Ordinal);
                    var efeito = corpo.Substring(comeco, (fim < 0 ? corpo.Length : fim) - comeco);
                    var onde = Regex.Match(efeito, @":SetRange\(([^)]*)\)").Groups[1].Value;
                    if (onde.Length == 0 || !Regex.IsMatch(onde, @"^(LOCATION_([MSFP]ZONE|ONFIELD)\+?)+$") || efeito.Contains("EFFECT_TYPE_ACTIVATE") || efeito.Contains("COUNT_CODE_DUEL"))
                        continue;
                    var custo = Regex.Match(efeito, @":SetCost\(([^)]*)\)").Groups[1].Value;
                    if (!funcoes.Any(f => (f.nome == custo || f.nome == operacao) && Sai.IsMatch(f.corpo)))
                        return true;
                }
            return false;
        }

        /// <summary>As fichas para o deck, na ordem das cartas que as criam. Cada ficha vem ate o que cabe nos campos onde ela entra.</summary>
        /// <param name="mesma">A ficha principal, quando o codigo e so outra arte dela.</param>
        public static List<int> Do(IEnumerable<int> deck, Func<int, IReadOnlyList<Fonte>> fontes, Func<int, int> mesma)
        {
            var grupos = new List<(int ficha, List<Fonte> fontes)>();
            foreach (var carta in deck)
                foreach (var fonte in fontes(carta))
                {
                    var ficha = mesma(fonte.Fichas[0]);
                    var grupo = grupos.FirstOrDefault(g => g.ficha == ficha).fontes;
                    if (grupo == null)
                        grupos.Add((ficha, grupo = new List<Fonte>()));
                    grupo.Add(fonte);
                }
            var saida = new List<int>();
            foreach (var (_, grupo) in grupos)
            {
                int Total(Campo campo) => Math.Min(Zonas, grupo.Where(f => f.Campo == campo).Sum(f => f.Repete ? Zonas : f.Quantas));
                var limite = Math.Min(2 * Zonas, Total(Campo.Meu) + Total(Campo.Oponente) + Total(Campo.Qualquer));
                // As artes se revezam, para nenhuma ficar de fora.
                var filas = grupo.GroupBy(f => f).Select(f => Enumerable.Range(0, f.Key.Repete ? limite : f.Key.Quantas * f.Count()).Select(i => f.Key.Fichas[i % f.Key.Fichas.Length]).ToList()).ToList();
                var fichas = new List<int>();
                for (var i = 0; fichas.Count < limite; i++)
                    fichas.AddRange(filas.Where(fila => i < fila.Count).Select(fila => fila[i]).Take(limite - fichas.Count));
                saida.AddRange(fichas.OrderBy(id => id));
            }
            return saida;
        }
    }
}

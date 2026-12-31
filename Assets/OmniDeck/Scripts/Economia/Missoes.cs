using System;
using System.Collections.Generic;
using System.Linq;
using MDPro3;

namespace OmniDeck.Economia
{
    public enum Ciclo { Diaria, Semanal, Mensal }
    public enum Evento { Duelo, Vitoria, Invocacao, Especial, Efeito, Dano, Booster }

    public class Missao
    {
        public string id, texto;
        public Ciclo ciclo;
        public Evento evento;
        public int meta, moedas, pontos;

        public string Texto => InterString.Get(texto, meta.ToString("N0"));
        public int Progresso => Math.Min(meta, Missoes.De(ciclo).progresso.TryGetValue(id, out var feito) ? feito : 0);
        public bool Resgatada => Missoes.De(ciclo).resgatadas.Contains(id);
        public bool Pronta => !Resgatada && Progresso >= meta;
    }

    /// <summary>Missoes por dia, semana (segunda-feira) e mes. O que ficou pronto e nao foi resgatado e pago na virada.</summary>
    public static class Missoes
    {
        const int DiariasPorDia = 4;

        /// <summary>So para o teste automatico poder virar o dia.</summary>
        public static Func<DateTime> Agora = () => DateTime.Now;

        static readonly Missao[] todas =
        {
            Nova("d_duelo", Ciclo.Diaria, Evento.Duelo, 2, "Dispute [?] duelos", 50, 100),
            Nova("d_vitoria", Ciclo.Diaria, Evento.Vitoria, 1, "Vença [?] duelo", 50, 100),
            Nova("d_invocacao", Ciclo.Diaria, Evento.Invocacao, 4, "Faça [?] Invocações-Normais", 50, 100),
            Nova("d_especial", Ciclo.Diaria, Evento.Especial, 6, "Faça [?] Invocações-Especiais", 50, 100),
            Nova("d_efeito", Ciclo.Diaria, Evento.Efeito, 12, "Ative [?] cards ou efeitos", 50, 100),
            Nova("d_dano", Ciclo.Diaria, Evento.Dano, 8000, "Cause [?] de dano ao oponente", 50, 100),

            Nova("s_duelo", Ciclo.Semanal, Evento.Duelo, 10, "Dispute [?] duelos", 250, 250),
            Nova("s_vitoria", Ciclo.Semanal, Evento.Vitoria, 5, "Vença [?] duelos", 250, 250),
            Nova("s_especial", Ciclo.Semanal, Evento.Especial, 40, "Faça [?] Invocações-Especiais", 250, 250),
            Nova("s_dano", Ciclo.Semanal, Evento.Dano, 40000, "Cause [?] de dano ao oponente", 250, 250),

            Nova("m_duelo", Ciclo.Mensal, Evento.Duelo, 40, "Dispute [?] duelos", 800, 600),
            Nova("m_vitoria", Ciclo.Mensal, Evento.Vitoria, 20, "Vença [?] duelos", 800, 600),
            Nova("m_efeito", Ciclo.Mensal, Evento.Efeito, 250, "Ative [?] cards ou efeitos", 800, 600),
            Nova("m_booster", Ciclo.Mensal, Evento.Booster, 10, "Abra [?] boosters", 800, 600),
        };

        static Missao Nova(string id, Ciclo ciclo, Evento evento, int meta, string texto, int moedas, int pontos) =>
            new Missao { id = id, ciclo = ciclo, evento = evento, meta = meta, texto = texto, moedas = moedas, pontos = pontos };

        public static Conta.Periodo De(Ciclo ciclo)
        {
            var chave = ciclo.ToString();
            if (!Conta.Atual.missoes.TryGetValue(chave, out var periodo))
                Conta.Atual.missoes[chave] = periodo = new Conta.Periodo();
            return periodo;
        }

        static string Chave(Ciclo ciclo, DateTime dia) => ciclo switch
        {
            Ciclo.Diaria => dia.ToString("yyyy-MM-dd"),
            Ciclo.Semanal => InicioDaSemana(dia).ToString("yyyy-MM-dd"),
            _ => dia.ToString("yyyy-MM")
        };

        static DateTime InicioDaSemana(DateTime dia) => dia.Date.AddDays(-(((int)dia.DayOfWeek + 6) % 7));

        public static DateTime Virada(Ciclo ciclo)
        {
            var agora = Agora();
            return ciclo switch
            {
                Ciclo.Diaria => agora.Date.AddDays(1),
                Ciclo.Semanal => InicioDaSemana(agora).AddDays(7),
                _ => new DateTime(agora.Year, agora.Month, 1).AddMonths(1)
            };
        }

        public static List<Missao> Lista(Ciclo ciclo) => Lista(ciclo, De(ciclo).chave);

        // As diarias mudam a cada dia: a de disputar duelos e fixa, as outras saem do proprio dia.
        static List<Missao> Lista(Ciclo ciclo, string chave)
        {
            var lista = todas.Where(m => m.ciclo == ciclo).ToList();
            if (ciclo != Ciclo.Diaria || !DateTime.TryParse(chave, out var dia))
                return lista;
            var sorteio = new Random((int)(dia.Date - new DateTime(2020, 1, 1)).TotalDays);
            return lista.Take(1).Concat(lista.Skip(1).OrderBy(_ => sorteio.Next())).Take(DiariasPorDia).ToList();
        }

        /// <summary>Troca o que venceu. Chamada ao abrir o jogo, as telas e a cada evento.</summary>
        public static void Renovar()
        {
            var agora = Agora();
            foreach (Ciclo ciclo in Enum.GetValues(typeof(Ciclo)))
            {
                var periodo = De(ciclo);
                var chave = Chave(ciclo, agora);
                if (periodo.chave == chave)
                    continue;
                foreach (var missao in Lista(ciclo, periodo.chave).Where(m => periodo.chave != string.Empty && m.Pronta))
                    Pagar(missao);
                periodo.chave = chave;
                periodo.progresso.Clear();
                periodo.resgatadas.Clear();
                Conta.Alterar();
            }
            Passe.Renovar(agora); // depois das missoes: os pontos delas ainda valem para o passe que termina
        }

        static void Pagar(Missao missao)
        {
            Conta.Creditar(missao.moedas, missao.Texto);
            Conta.Atual.passePontos += missao.pontos;
        }

        public static void Registrar(Evento evento, int quantidade, bool gravar)
        {
            if (quantidade <= 0)
                return;
            Renovar();
            foreach (Ciclo ciclo in Enum.GetValues(typeof(Ciclo)))
                foreach (var missao in Lista(ciclo).Where(m => m.evento == evento && m.Progresso < m.meta))
                    De(ciclo).progresso[missao.id] = missao.Progresso + quantidade;
            Conta.Alterar(gravar);
        }

        public static bool Resgatar(Missao missao)
        {
            Renovar();
            if (!missao.Pronta || !Lista(missao.ciclo).Contains(missao))
                return false;
            De(missao.ciclo).resgatadas.Add(missao.id);
            Pagar(missao);
            Conta.Alterar();
            return true;
        }

        public static int Prontas(Ciclo ciclo) => Lista(ciclo).Count(m => m.Pronta);
        public static int Prontas() => Prontas(Ciclo.Diaria) + Prontas(Ciclo.Semanal) + Prontas(Ciclo.Mensal);
    }
}

using System;
using System.Collections.Generic;

namespace OmniDeck.Decks
{
    /// <summary>
    /// Onde cada carta fica na folha A4. Medidas em milimetros, a partir do canto superior esquerdo.
    /// A grade fica no centro exato da folha: e isso que faz a frente e o verso cairem no mesmo lugar depois de virar o papel.
    /// </summary>
    public static class FolhasDeImpressao
    {
        public const double LarguraCarta = 59, AlturaCarta = 86, LarguraFolha = 210, AlturaFolha = 297;
        public const int Colunas = 3, Linhas = 3, PorFolha = Colunas * Linhas;
        const double Vao = 4, Afastada = 0.75, Marca = 2.5;

        public static double MargemX => (LarguraFolha - Colunas * LarguraCarta - (Colunas - 1) * Vao) / 2;
        public static double MargemY => (AlturaFolha - Linhas * AlturaCarta - (Linhas - 1) * Vao) / 2;

        public static int Folhas(int cartas) => (cartas + PorFolha - 1) / PorFolha;

        public static (double x, double y) Canto(int lugar) => (MargemX + lugar % Colunas * (LarguraCarta + Vao), MargemY + lugar / Colunas * (AlturaCarta + Vao));

        /// <summary>
        /// Lugar do verso na pagina de tras. Virar pela borda longa troca esquerda e direita; pela borda curta, cima e baixo.
        /// </summary>
        public static int LugarDoVerso(int lugar, bool bordaLonga)
        {
            int coluna = lugar % Colunas, linha = lugar / Colunas;
            return bordaLonga ? linha * Colunas + (Colunas - 1 - coluna) : (Linhas - 1 - linha) * Colunas + coluna;
        }

        /// <summary>Riscos por fora dos quatro cantos de cada carta, na direcao do corte. Nenhum encosta em uma carta.</summary>
        public static List<(double x0, double y0, double x1, double y1)> Marcas(IEnumerable<int> lugares)
        {
            var riscos = new HashSet<(double, double, double, double)>();
            foreach (var lugar in lugares)
            {
                var (x, y) = Canto(lugar);
                foreach (var corte in new[] { x, x + LarguraCarta })
                {
                    Por(corte, y - Afastada - Marca, corte, y - Afastada);
                    Por(corte, y + AlturaCarta + Afastada, corte, y + AlturaCarta + Afastada + Marca);
                }
                foreach (var corte in new[] { y, y + AlturaCarta })
                {
                    Por(x - Afastada - Marca, corte, x - Afastada, corte);
                    Por(x + LarguraCarta + Afastada, corte, x + LarguraCarta + Afastada + Marca, corte);
                }
            }
            return new List<(double, double, double, double)>(riscos);
            // Vizinhas dividem o mesmo risco no vao.
            void Por(double x0, double y0, double x1, double y1) => riscos.Add((Math.Round(x0, 4), Math.Round(y0, 4), Math.Round(x1, 4), Math.Round(y1, 4)));
        }
    }
}

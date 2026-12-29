using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;

namespace OmniDeck.Decks
{
    /// <summary>abertura.json: medidas em 1920 x 1080, y para baixo, tempos em ms. Nenhum desses numeros fica no codigo.</summary>
    public sealed class AberturaConfig
    {
        public sealed class DadosPacote { public float centroX, centroY, escala, spriteLargura, spriteAltura, entradaMs; }
        public sealed class DadosVoo { public float vx, vy, gravidade, giro, vidaMs; }
        public sealed class DadosRasgo
        {
            public float linhaY, inicioX, fimX, faixaAcima, faixaAbaixo, pontaFora, pontaDentro, saltoMaximo, completarEm, velocidadeMaxima,
                curvaComprimento, curvaAnguloMax, automaticoMs, papeisPorSegundo;
            public int colunas;
            public DadosVoo voo;
        }
        public sealed class DadosSaida { public float luzMs, subirMs, subirPx, corpoDescerMs, abrirLequeMs, intervaloMs; }
        public sealed class DadosCartas { public float largura, altura, espaco, centroY; }
        public sealed class DadosDestaque { public float centroX, centroY, irMs, voltarMs; }
        public sealed class DadosRepouso { public float escala, opacidade; }
        public sealed class DadosBotao { public float x, y, largura, altura; }
        public sealed class DadosPular
        {
            public DadosBotao botao;
            public float pacoteEscala, pacotePasso, pacoteCentroY, rasgoMs, cartaLargura, cartaAltura, passoX, passoY, topoY, voarMs, voarIntervaloMs,
                viradaMs, viradaIntervaloMs, altasIntervaloMs, melhorEsperaMs, brilhoTamanho;
            public string altasAPartirDe;
        }
        public sealed class DadosSeguranca { public float claraoMaximo, claraoIntervaloMs; }
        public sealed class DadosParticulas { public string sprite; public int quantidade; public float velocidade, vidaMs; public string[] cores; }
        public sealed class Raridade
        {
            public string id, cor, brilho;
            public float antecipacaoMs, viradaMs, pausaMs, brilhoTamanho, brilhoOpacidade, brilhoGirosPorMinuto, escurecer, zoom, clarao, tremorPx;
            public DadosParticulas particulas;
            public string[] peliculas;
        }

        public DadosPacote pacote;
        public DadosRasgo rasgo;
        public DadosSaida saida;
        public DadosCartas cartas;
        public DadosDestaque destaque;
        public DadosRepouso repouso;
        public DadosPular pular;
        public DadosSeguranca seguranca;
        public List<Raridade> raridades;

        public Raridade De(string id) => raridades.First(r => r.id == id);

        public static AberturaConfig Ler(string json) => JsonConvert.DeserializeObject<AberturaConfig>(json);
    }
}

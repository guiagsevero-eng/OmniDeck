using System;

namespace OmniDeck.Decks
{
    /// <summary>Regra do rasgo de um pacote, no espaco do sprite (500 x 720, y para baixo). So avanca; nunca fecha.</summary>
    public sealed class Rasgo
    {
        public enum Situacao { Fechado, Rasgando, Aberto }

        readonly AberturaConfig.DadosRasgo dados;
        float sozinhoMs, sozinhoT, sozinhoDe, espera;
        bool sozinho;

        public Rasgo(AberturaConfig.DadosRasgo dados) => this.dados = dados;

        public Situacao Estado { get; private set; }
        /// <summary>1 da esquerda para a direita, -1 ao contrario, 0 antes de comecar.</summary>
        public int Direcao { get; private set; }
        /// <summary>Ponta desenhada: persegue o mouse com velocidade limitada.</summary>
        public float Ponta { get; private set; }
        public float Alvo { get; private set; }
        public float Inicio => Direcao >= 0 ? dados.inicioX : dados.fimX;
        public float Fim => Direcao >= 0 ? dados.fimX : dados.inicioX;
        public float Progresso => Direcao == 0 ? 0f : Math.Abs(Ponta - Inicio) / (dados.fimX - dados.inicioX);

        public void Fechar()
        {
            Estado = Situacao.Fechado;
            Direcao = 0;
            Ponta = Alvo = 0f;
            sozinho = false;
        }

        public bool NaFaixa(float x, float y) => y > dados.linhaY - dados.faixaAcima && y < dados.linhaY + dados.faixaAbaixo;

        /// <summary>O mouse passou por este ponto. Devolve verdadeiro se isso comecou o rasgo.</summary>
        public bool Passar(float x, float y)
        {
            if (Estado == Situacao.Aberto || sozinho || !NaFaixa(x, y))
                return false;
            var comecou = false;
            if (Estado == Situacao.Fechado)
            {
                var esquerda = x >= dados.inicioX - dados.pontaFora && x <= dados.inicioX + dados.pontaDentro;
                var direita = x <= dados.fimX + dados.pontaFora && x >= dados.fimX - dados.pontaDentro;
                if (!esquerda && !direita)
                    return false;
                Comecar(esquerda ? 1 : -1);
                comecou = true;
            }
            var avanco = (x - Alvo) * Direcao;
            if (avanco > 0f && avanco < dados.saltoMaximo)
                Alvo = Math.Min(dados.fimX, Math.Max(dados.inicioX, x));
            if (Math.Abs(Alvo - Inicio) >= dados.completarEm * (dados.fimX - dados.inicioX))
                Alvo = Fim;
            return comecou;
        }

        void Comecar(int direcao)
        {
            Direcao = direcao;
            Ponta = Alvo = Inicio;
            Estado = Situacao.Rasgando;
        }

        /// <summary>Rasga sem o mouse, a partir de onde estiver.</summary>
        public void Sozinho(float ms, float esperaMs = 0f)
        {
            if (Estado == Situacao.Aberto)
                return;
            sozinho = true;
            sozinhoMs = Math.Max(1f, ms);
            sozinhoT = 0f;
            espera = esperaMs;
            sozinhoDe = -1f;
        }

        public void Completar()
        {
            if (Direcao == 0)
                Comecar(1);
            Ponta = Alvo = Fim;
            Estado = Situacao.Aberto;
        }

        /// <summary>Devolve verdadeiro no quadro em que o rasgo termina.</summary>
        public bool Avancar(float ms)
        {
            if (Estado == Situacao.Aberto)
                return false;
            if (sozinho)
            {
                if ((espera -= ms) > 0f)
                    return false;
                if (Estado == Situacao.Fechado)
                    Comecar(1);
                if (sozinhoDe < 0f)
                    sozinhoDe = Ponta;
                sozinhoT = Math.Min(sozinhoMs, sozinhoT + ms);
                Ponta = Alvo = sozinhoDe + (Fim - sozinhoDe) * (sozinhoT / sozinhoMs);
            }
            if (Estado != Situacao.Rasgando)
                return false;
            var passo = dados.velocidadeMaxima * ms / 1000f;
            Ponta += Math.Min(passo, Math.Max(-passo, Alvo - Ponta));
            if (Progresso < 0.999f)
                return false;
            Ponta = Fim;
            Estado = Situacao.Aberto;
            return true;
        }
    }
}

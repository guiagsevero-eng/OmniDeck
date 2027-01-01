using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MDPro3;
using Newtonsoft.Json.Linq;
using OmniDeck.Acesso;
using OmniDeck.Economia;
using UnityEngine;

namespace OmniDeck.Perfil
{
    public enum EstadoNome { Livre, EmUso, Reservado, SemServico }

    /// <summary>
    /// Nome e foto da conta. O nome e unico porque cada um e um documento no Firestore que so pode ser criado uma vez
    /// (regras em firebase/firestore.rules). Sem servico, fica guardado aqui e a reserva e tentada nas proximas entradas.
    /// </summary>
    public static class PerfilDoJogador
    {
        const string DonoDaConfig = "PerfilDaConta", Nomes = "omnideck_nomes", Jogadores = "omnideck_jogadores";
        const int Opcoes = 12;

        public static bool TemNome => !string.IsNullOrEmpty(Conta.Atual.nome);
        public static List<Items.Item> Fotos => Program.items.faces.Take(Opcoes).ToList();

        /// <summary>A aparencia e o nome ficam na configuracao do computador; aqui eles passam a ser os desta conta.</summary>
        public static void Aplicar()
        {
            if (!TemNome)
                return;
            if (Config.Get(DonoDaConfig, string.Empty) == Conta.Caminho)
                LerFoto();
            else if (Cosmeticos.Possui(Conta.Atual.foto))
                Config.Set("DuelFace0", Conta.Atual.foto.ToString());
            Config.Set(DonoDaConfig, Conta.Caminho);
            Config.Set("DuelPlayerName0", Conta.Atual.nome);
            Config.Save();
        }

        /// <summary>O progresso veio da conta: a foto dela vale, e nao a que estava neste computador.</summary>
        public static void Restaurar()
        {
            Config.Set(DonoDaConfig, string.Empty);
            Aplicar();
        }

        /// <summary>A foto tambem pode ser trocada na tela de aparencia.</summary>
        public static void LerFoto()
        {
            if (TemNome && Config.Get(DonoDaConfig, string.Empty) == Conta.Caminho && int.TryParse(Config.Get("DuelFace0", string.Empty), out var foto)
                && foto != Conta.Atual.foto && Cosmeticos.TipoDe(foto) == Items.ItemType.Face)
            {
                Conta.Atual.foto = foto;
                Conta.Alterar();
            }
        }

        static void Guardar(string nome, int foto, bool reservado)
        {
            var d = Conta.Atual;
            d.nome = nome;
            d.foto = foto;
            d.nomeReservado = reservado;
            d.fotoEnviada = reservado ? foto : 0;
            d.itens.Add(foto);
            Config.Set(DonoDaConfig, string.Empty);
            Aplicar();
            Conta.Alterar();
        }

        /// <summary>Ao entrar no jogo. Devolve falso quando o jogador precisa escolher um nome; o motivo vem junto se ja tinha um.</summary>
        public static async Task<(bool pronto, string motivo)> EntrarAsync(CancellationToken ct)
        {
            var d = Conta.Atual;
            if (!TemNome)
            {
                // A conta pode ja ter perfil, feito em outro computador.
                var (codigo, documento) = await Pedir("GET", $"{Jogadores}/{Contas.Atual.Id}", null, ct);
                var nome = Campo(documento, "nome", "stringValue");
                if (codigo != 200 || string.IsNullOrEmpty(nome))
                    return (false, null);
                Guardar(nome, int.TryParse(Campo(documento, "foto", "integerValue"), out var foto) && Cosmeticos.TipoDe(foto) == Items.ItemType.Face ? foto : Fotos[0].id, true);
                return (true, null);
            }
            if (!d.nomeReservado)
            {
                if (await ReservarAsync(d.nome, d.foto, ct) == EstadoNome.EmUso)
                    return (false, InterString.Get("Enquanto você estava sem conexão, outra pessoa ficou com o nome \"[?]\". Escolha outro.", d.nome));
            }
            else if (d.foto != d.fotoEnviada)
            {
                var (codigo, _) = await Pedir("POST", ":commit", new JObject { ["writes"] = new JArray(Jogador(d.nome, d.foto, true)) }, ct);
                if (codigo == 200)
                {
                    d.fotoEnviada = d.foto;
                    Conta.Alterar();
                }
            }
            return (true, null);
        }

        public static async Task<EstadoNome> ConsultarAsync(string nome, CancellationToken ct)
        {
            var (codigo, documento) = await Pedir("GET", $"{Nomes}/{NomeDeJogador.Chave(nome)}", null, ct);
            return codigo == 404 ? EstadoNome.Livre : codigo != 200 ? EstadoNome.SemServico
                : Campo(documento, "uid", "stringValue") == Contas.Atual.Id ? EstadoNome.Reservado : EstadoNome.EmUso;
        }

        /// <summary>Tenta ficar com o nome e guarda o perfil, a nao ser que o nome seja de outra pessoa.</summary>
        public static async Task<EstadoNome> ReservarAsync(string nome, int foto, CancellationToken ct)
        {
            var estado = await ConsultarAsync(nome, ct);
            if (estado == EstadoNome.Livre)
            {
                var documento = Escrita($"{Nomes}/{NomeDeJogador.Chave(nome)}", new JObject { ["uid"] = Texto(Contas.Atual.Id), ["nome"] = Texto(nome) }, false);
                var (codigo, _) = await Pedir("POST", ":commit", new JObject { ["writes"] = new JArray(documento, Jogador(nome, foto, false)) }, ct);
                // Recusado: alguem pode ter pego o nome entre a consulta e a reserva.
                estado = codigo == 200 ? EstadoNome.Reservado : await ConsultarAsync(nome, ct) switch
                {
                    EstadoNome.EmUso => EstadoNome.EmUso,
                    EstadoNome.Reservado => EstadoNome.Reservado,
                    _ => EstadoNome.SemServico
                };
            }
            if (estado != EstadoNome.EmUso)
                Guardar(nome, foto, estado == EstadoNome.Reservado);
            return estado;
        }

        static Task<(long, JObject)> Pedir(string metodo, string caminho, JObject corpo, CancellationToken ct) => Contas.Atual.DadosAsync(metodo, caminho, corpo, ct);

        static JObject Texto(string valor) => new JObject { ["stringValue"] = valor };
        static string Campo(JObject documento, string nome, string tipo) => (string)documento?["fields"]?[nome]?[tipo];

        static JObject Jogador(string nome, int foto, bool existe) => Escrita($"{Jogadores}/{Contas.Atual.Id}",
            new JObject { ["nome"] = Texto(nome), ["chave"] = Texto(NomeDeJogador.Chave(nome)), ["foto"] = new JObject { ["integerValue"] = foto.ToString() } }, existe);

        static JObject Escrita(string documento, JObject campos, bool existe) => new JObject
        {
            ["update"] = new JObject { ["name"] = Contas.Atual.RaizDosDados + "/" + documento, ["fields"] = campos },
            ["currentDocument"] = new JObject { ["exists"] = existe }
        };
    }
}

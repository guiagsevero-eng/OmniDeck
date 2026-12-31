using UnityEngine;

namespace OmniDeck.Decks
{
    /// <summary>Chaves de tempo e valor, como [[0, 1], [617, 1.6]]. Entre duas chaves a curva e suave e nunca passa do valor delas.</summary>
    public static class Trilha
    {
        public static float Fim(float[][] chaves) => chaves[chaves.Length - 1][0];

        public static float Em(float[][] chaves, float t)
        {
            if (t <= chaves[0][0])
                return chaves[0][1];
            for (var i = 1; i < chaves.Length; i++)
                if (t < chaves[i][0])
                {
                    float t0 = chaves[i - 1][0], v0 = chaves[i - 1][1], dt = chaves[i][0] - t0, v1 = chaves[i][1];
                    float m0 = Inclinacao(chaves, i - 1) * dt, m1 = Inclinacao(chaves, i) * dt, s = (t - t0) / dt, s2 = s * s, s3 = s2 * s;
                    return (2f * s3 - 3f * s2 + 1f) * v0 + (s3 - 2f * s2 + s) * m0 + (3f * s2 - 2f * s3) * v1 + (s3 - s2) * m1;
                }
            return chaves[chaves.Length - 1][1];
        }

        /// <summary>Primeiro instante em que o valor chega ao pedido, para sincronizar luz e som.</summary>
        public static float Quando(float[][] chaves, float valor)
        {
            for (var t = 0f; t < Fim(chaves); t += 4f)
                if (Em(chaves, t) >= valor)
                    return t;
            return Fim(chaves);
        }

        // Nas pontas e nos picos a curva para; no meio de uma subida segue a menor das duas inclinacoes.
        static float Inclinacao(float[][] c, int i)
        {
            if (i == 0 || i == c.Length - 1)
                return 0f;
            float a = (c[i][1] - c[i - 1][1]) / (c[i][0] - c[i - 1][0]), b = (c[i + 1][1] - c[i][1]) / (c[i + 1][0] - c[i][0]);
            return a * b <= 0f ? 0f : Mathf.Sign(a) * Mathf.Min(Mathf.Abs(a), Mathf.Abs(b)) * 1.5f;
        }
    }
}

using System.Data;

namespace YGOSharp.OCGWrapper
{
    public class NamedCard : Card
    {
        public string Name { get; private set; }
        public string Description { get; private set; }

        internal NamedCard(IDataRecord reader) : base(reader)
        {
            Name = reader.GetString(10);
            Description = reader.GetString(11);
        }

        public static new NamedCard Get(int id)
        {
            return NamedCardsManager.GetCard(id);
        }

        // Artes alternativas usam o mesmo script. Cartas que so contam como o mesmo nome tem script proprio. (WindBot, licenca MIT)
        public int NonAltartCode => IsAltartAlias(Id, Alias) ? Alias : Id;

        public int OriginalCodeRule
        {
            get
            {
                if (Alias <= 0) return Id;
                if (NonAltartCode != Id)
                {
                    int ruleCode = Get(Alias)?.Alias ?? 0;
                    if (ruleCode > 0) return ruleCode;
                }
                return Alias;
            }
        }

        public static int GetNonAltartCode(int cardId) => Get(cardId)?.NonAltartCode ?? cardId;
        public static int GetOriginalCodeRule(int cardId) => Get(cardId)?.OriginalCodeRule ?? cardId;

        public static bool IsAltartAlias(int cardId, int alias)
        {
            if (cardId == 5405695) // conta como o monstro de Ritual, mas nao e arte alternativa
                return false;
            return cardId > 0 && alias > 0 && System.Math.Abs(cardId - alias) < 20;
        }

        public bool HasSetcode(int setcode)
        {
            long num = setcode;
            int num2 = setcode & 0xFFF;
            int num3 = setcode & 0xF000;
            while(num > 0)
            {
                long num4 = num & 0xFFFF;
                num >>= 16;
                if((num4 & 0xFFF) == num2 && (num4 & 0xF000 & num3) == num3)
                    return true;
            }
            return false;
        }
    }
}

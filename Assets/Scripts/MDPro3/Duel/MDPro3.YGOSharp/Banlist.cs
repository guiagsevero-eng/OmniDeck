using System;
using System.Collections.Generic;

namespace MDPro3.YGOSharp
{
    public class Banlist
    {
        public IList<int> BannedIds { get; private set; }
        public IList<int> LimitedIds { get; private set; }
        public IList<int> SemiLimitedIds { get; private set; }
        public uint Hash { get; private set; }
        public string Name = "";
        /// <summary>Lista "$whitelist": so valem as cartas citadas; as demais contam como proibidas.</summary>
        public bool IsWhitelist;
        readonly HashSet<int> listedIds = new();

        public Banlist()
        {
            BannedIds = new List<int>();
            LimitedIds = new List<int>();
            SemiLimitedIds = new List<int>();
            Hash = 0x7dfcee6a;
        }

        public int GetQuantity(int cardId)
        {
            int al = 0;
            try
            {
                al = CardsManager.Get(cardId).Alias;
            }
            catch (Exception)
            {
            }
            int id = al == 0 ? cardId : al;
            if (BannedIds.Contains(id))
                return 0;
            if (LimitedIds.Contains(id))
                return 1;
            if (SemiLimitedIds.Contains(id))
                return 2;
            if (IsWhitelist && !listedIds.Contains(id) && !listedIds.Contains(cardId))
                return 0;
            return 3;
        }

        public void Add(int cardId, int quantity)
        {
            listedIds.Add(cardId);
            if (quantity < 0 || quantity > 2)
                return;
            switch (quantity)
            {
                case 0:
                    BannedIds.Add(cardId);
                    break;
                case 1:
                    LimitedIds.Add(cardId);
                    break;
                case 2:
                    SemiLimitedIds.Add(cardId);
                    break;
            }
            uint code = (uint)cardId;
            Hash = Hash ^ ((code << 18) | (code >> 14)) ^ ((code << (27 + quantity)) | (code >> (5 - quantity)));
        }
    }
}
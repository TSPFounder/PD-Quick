using System;
using System.Collections.Generic;
using System.Linq;

namespace FEMAP_Library
{
    //  *****************************************************************************************
    //  FEMAP_TRANSFERREPORT
    //
    //  What an Export or Import moved, and what it had to leave behind.  A transfer does not
    //  stop on an entity it cannot map; it records it in Skipped and carries on.
    //  ************************************************************
    public class FEMAP_TransferReport
    {
        //  *****************************************************************************************
        //  PROPERTIES
        //
        //  ************************************************************
        #region
        public Dictionary<FEMAP_Entity.FEMAP_EntityTypeEnum, int> Counts { get; } = new();
        public List<string> Skipped { get; } = new();
        public bool IsComplete => Skipped.Count == 0;
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  METHODS
        //
        //  ************************************************************
        #region
        public int CountOf(FEMAP_Entity.FEMAP_EntityTypeEnum type) => Counts.TryGetValue(type, out var n) ? n : 0;

        internal void Add(FEMAP_Entity.FEMAP_EntityTypeEnum type, int count = 1) =>
            Counts[type] = CountOf(type) + count;

        internal void Skip(string reason) => Skipped.Add(reason);

        public override string ToString()
        {
            var moved = string.Join(", ", Counts.Where(kv => kv.Value > 0).Select(kv => $"{kv.Value} {kv.Key}"));
            return Skipped.Count == 0
                ? $"Transferred {moved}."
                : $"Transferred {moved}; skipped {Skipped.Count}:{Environment.NewLine}  " + string.Join(Environment.NewLine + "  ", Skipped);
        }
        #endregion
        //  *****************************************************************************************
    }
}

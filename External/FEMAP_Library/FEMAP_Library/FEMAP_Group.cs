using System;
using System.Collections.Generic;
using System.Linq;

namespace FEMAP_Library
{
    //  *****************************************************************************************
    //  FEMAP_GROUP
    //
    //  A named selection of entities.  Members are stored by type and ID, the same way FEMAP
    //  groups store them, so a group can reference entities that are not loaded.
    //  ************************************************************
    public class FEMAP_Group : FEMAP_Entity
    {
        //  *****************************************************************************************
        //  DECLARATIONS
        //
        //  ************************************************************
        #region
        private readonly Dictionary<FEMAP_EntityTypeEnum, SortedSet<int>> _Members = new();
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  FEMAP_GROUP CONSTRUCTOR
        //
        //  ************************************************************
        #region
        public FEMAP_Group() { }

        public FEMAP_Group(int femapId, string? name = null) : base(femapId, name) { }
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  PROPERTIES
        //
        //  ************************************************************
        #region
        public override FEMAP_EntityTypeEnum EntityType => FEMAP_EntityTypeEnum.Group;
        public int Count => _Members.Values.Sum(ids => ids.Count);
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  METHODS
        //
        //  ************************************************************
        #region
        public void Add(IFEMAP_Entity entity)
        {
            ArgumentNullException.ThrowIfNull(entity);
            Add(entity.EntityType, entity.FEMAP_ID);
        }

        public void Add(IEnumerable<IFEMAP_Entity> entities)
        {
            foreach (var entity in entities) Add(entity);
        }

        public void Add(FEMAP_EntityTypeEnum type, int femapId)
        {
            if (!_Members.TryGetValue(type, out var ids))
                _Members[type] = ids = new SortedSet<int>();
            ids.Add(femapId);
        }

        public bool Remove(IFEMAP_Entity entity) =>
            _Members.TryGetValue(entity.EntityType, out var ids) && ids.Remove(entity.FEMAP_ID);

        public bool Contains(IFEMAP_Entity entity) =>
            _Members.TryGetValue(entity.EntityType, out var ids) && ids.Contains(entity.FEMAP_ID);

        public IReadOnlyCollection<int> IDsOf(FEMAP_EntityTypeEnum type) =>
            _Members.TryGetValue(type, out var ids) ? ids : Array.Empty<int>();

        public void Clear() => _Members.Clear();
        #endregion
        //  *****************************************************************************************
    }
}

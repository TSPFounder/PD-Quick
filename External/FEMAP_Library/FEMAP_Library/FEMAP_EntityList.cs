using System;
using System.Collections.Generic;
using System.Linq;

namespace FEMAP_Library
{
    //  *****************************************************************************************
    //  FEMAP_ENTITYLIST
    //
    //  ID bookkeeping shared by the model and the sets.  An entity whose FEMAP_ID is 0 or less
    //  is treated as unnumbered and gets the next free ID, as FEMAP's "Next ID" does.
    //  ************************************************************
    public static class FEMAP_EntityList
    {
        public static int NextID<T>(IEnumerable<T> entities) where T : IFEMAP_Entity =>
            entities.Select(e => e.FEMAP_ID).DefaultIfEmpty(0).Max() + 1;

        public static T? Find<T>(IEnumerable<T> entities, int femapId) where T : IFEMAP_Entity =>
            entities.FirstOrDefault(e => e.FEMAP_ID == femapId);

        public static T Add<T>(List<T> entities, T entity) where T : IFEMAP_Entity
        {
            ArgumentNullException.ThrowIfNull(entity);
            if (entity.FEMAP_ID <= 0)
                entity.FEMAP_ID = NextID(entities);
            else if (Find(entities, entity.FEMAP_ID) is not null)
                throw new InvalidOperationException($"{entity.EntityType} {entity.FEMAP_ID} already exists.");

            entities.Add(entity);
            return entity;
        }
    }
}

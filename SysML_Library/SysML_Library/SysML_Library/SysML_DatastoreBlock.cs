using System;
using System.Collections.Generic;

namespace SysML
{
    public sealed class SysML_DatastoreBlock : SysML_Block
    {
        public SysML_DatastoreBlock(string name, string? description = null)
            : base(SysML_BlockTypeEnum.Datastore, name, description)
        {
        }

        public string? Engine { get; private set; }

        public Uri? Endpoint { get; private set; }

        public IList<string> Schemas { get; } = new List<string>();

        public void Configure(string? engine, Uri? endpoint)
        {
            Engine = string.IsNullOrWhiteSpace(engine) ? null : engine.Trim();
            Endpoint = endpoint;
            Touch();
        }

        public void AddSchema(string schemaName)
        {
            if (string.IsNullOrWhiteSpace(schemaName))
            {
                return;
            }

            Schemas.Add(schemaName.Trim());
            Touch();
        }
    }
}

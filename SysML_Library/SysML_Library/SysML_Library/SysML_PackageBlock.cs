using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace SysML
{
    public sealed class SysML_PackageBlock : SysML_Block
    {
        public SysML_PackageBlock(string name, string? description = null)
            : base(SysML_BlockTypeEnum.Package, name, description)
        {
        }

        public string? Namespace { get; private set; }

        public IReadOnlyCollection<SysML_Block> Members => OwnedBlocks.ToList().AsReadOnly();

        public void SetNamespace(string? value)
        {
            Namespace = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
            Touch();
        }

        public SysML_Block AddMember(SysML_Block block) => AddOwnedBlock(block);

        public bool RemoveMember(SysML_Block block)
        {
            if (block is null)
            {
                return false;
            }

            var removed = OwnedBlocks.Remove(block);
            if (removed)
            {
                block.Owners.Remove(this);
                Touch();
            }

            return removed;
        }
    }
}

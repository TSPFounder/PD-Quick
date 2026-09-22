using System.Collections.Generic;

namespace SysML
{
    public sealed class SysML_ViewBlock : SysML_Block
    {
        public SysML_ViewBlock(string name, string? description = null)
            : base(SysML_BlockTypeEnum.View, name, description)
        {
        }

        public string? Purpose { get; private set; }

        public IList<string> Perspectives { get; } = new List<string>();

        public void DefinePurpose(string? purpose)
        {
            Purpose = string.IsNullOrWhiteSpace(purpose) ? null : purpose.Trim();
            Touch();
        }

        public void AddPerspective(string perspective)
        {
            if (string.IsNullOrWhiteSpace(perspective))
            {
                return;
            }

            Perspectives.Add(perspective.Trim());
            Touch();
        }
    }
}

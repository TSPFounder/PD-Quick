using System.Collections.Generic;

namespace SysML
{
    public sealed class SysML_ViewPointBlock : SysML_Block
    {
        public SysML_ViewPointBlock(string name, string? description = null)
            : base(SysML_BlockTypeEnum.ViewPoint, name, description)
        {
        }

        public string? Concern { get; private set; }

        public string? Stakeholder { get; private set; }

        public IList<string> GoverningRules { get; } = new List<string>();

        public void DefineStakeholderPerspective(string? stakeholder, string? concern)
        {
            Stakeholder = string.IsNullOrWhiteSpace(stakeholder) ? null : stakeholder.Trim();
            Concern = string.IsNullOrWhiteSpace(concern) ? null : concern.Trim();
            Touch();
        }

        public void AddRule(string rule)
        {
            if (string.IsNullOrWhiteSpace(rule))
            {
                return;
            }

            GoverningRules.Add(rule.Trim());
            Touch();
        }
    }
}

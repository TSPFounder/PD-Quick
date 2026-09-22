using System.Collections.Generic;

namespace SysML
{
    public sealed class SysML_RequirementsBlock : SysML_Block
    {
        public SysML_RequirementsBlock(string name, string? description = null)
            : base(SysML_BlockTypeEnum.Requirement, name, description)
        {
        }

        public IList<string> AcceptanceCriteria { get; } = new List<string>();

        public IList<string> Requirements { get; } = new List<string>();

        public void AddRequirement(string requirement)
        {
            if (string.IsNullOrWhiteSpace(requirement))
            {
                return;
            }

            Requirements.Add(requirement.Trim());
            Touch();
        }

        public void AddAcceptanceCriterion(string criterion)
        {
            if (string.IsNullOrWhiteSpace(criterion))
            {
                return;
            }

            AcceptanceCriteria.Add(criterion.Trim());
            Touch();
        }
    }
}

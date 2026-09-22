using System;
using System.Collections.Generic;
using System.Linq;

namespace SysML
{
    public sealed class SysML_ConstraintBlock : SysML_Block
    {
        public SysML_ConstraintBlock(string name, string? description = null)
            : base(SysML_BlockTypeEnum.Constraint, name, description)
        {
        }

        public IList<string> Expressions { get; } = new List<string>();

        public IDictionary<string, double> Parameters { get; } = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);

        public void AddExpression(string expression)
        {
            if (string.IsNullOrWhiteSpace(expression))
            {
                return;
            }

            Expressions.Add(expression.Trim());
            Touch();
        }

        public void SetParameter(string name, double value)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                return;
            }

            Parameters[name.Trim()] = value;
            Touch();
        }

        public bool Validate(Func<string, bool> validator)
        {
            ArgumentNullException.ThrowIfNull(validator);
            return Expressions.All(validator);
        }
    }
}

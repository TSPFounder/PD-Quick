using System;
using System.Collections.Generic;

namespace SysML
{
    public sealed class SysML_TestCaseBlock : SysML_Block
    {
        public SysML_TestCaseBlock(string name, string? description = null)
            : base(SysML_BlockTypeEnum.TestCase, name, description)
        {
        }

        public IList<string> Steps { get; } = new List<string>();

        public bool IsAutomated { get; private set; }

        public TestExecutionRecord? LastExecution { get; private set; }

        public void AddStep(string instruction)
        {
            if (string.IsNullOrWhiteSpace(instruction))
            {
                return;
            }

            Steps.Add(instruction.Trim());
            Touch();
        }

        public void ClearSteps()
        {
            Steps.Clear();
            Touch();
        }

        public void SetAutomation(bool automated)
        {
            IsAutomated = automated;
            Touch();
        }

        public void RecordExecution(bool passed, string? notes = null)
        {
            LastExecution = new TestExecutionRecord(DateTimeOffset.UtcNow, passed, notes);
            Touch();
        }

        public record TestExecutionRecord(DateTimeOffset ExecutedOn, bool Passed, string? Notes);
    }
}

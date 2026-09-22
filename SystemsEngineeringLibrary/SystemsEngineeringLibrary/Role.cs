#nullable enable

using System;
using System.Collections.Generic;

using Mathematics;

using Documents;
using System.IO;
using System.Reflection.PortableExecutable;

namespace SE_Library
{
    /// <summary>
    /// Describes a role a person can play in the system (developer, user, adversary, etc.).
    /// </summary>
    public sealed class Role
    {
        // -----------------------------
        // Enums
        // -----------------------------

        /// <summary>
        /// High-level grouping of the role.
        /// </summary>
        public enum RoleGroupEnum
        {
            Founder = 0,
            Supporter,
            Developer,
            User,
            Regulator,            
            Other
        }

        /// <summary>
        /// Developer roles (when <see cref="Group"/> is <see cref="RoleGroupEnum.Developer"/>).
        /// </summary>
        public enum DeveloperRoleEnum
        {
            ProjectManager = 0,
            SystemsEngineer,
            DesignEngineer,
            AnalysisEngineer,
            ManufacturingEngineer,
            QualityEngineer,
            TestEngineer,
            FacilitiesEngineer,
            SoftwareEngineer,
            SafetyEngineer,
            ConfigurationManager,
            ResourceManager,
            IT_Manager,
            CommunicationsManager,
            CostEstimator,
            RiskManager,
            Other
        }

        
        // -----------------------------
        // Constructors
        // -----------------------------

        public Role()
        {
            //RequiredSkills = new List<Skill>();
        }

        public Role(string name, RoleGroupEnum group)
            : this()
        {
            Name = name;
            Group = group;
        }

        // -----------------------------
        // Identification
        // -----------------------------

        /// <summary>
        /// Display name of the role (e.g., "Lead Systems Engineer").
        /// </summary>
        public string Name { get; set; } = string.Empty;

        /// <summary>
        /// Unique role identifier.
        /// </summary>
        public string RoleID { get; set; } = string.Empty;

        // -----------------------------
        // Data
        // -----------------------------

        /// <summary>
        /// Human-readable description of the responsibilities / context.
        /// </summary>
        public string RoleDescription { get; set; } = string.Empty;

        /// <summary>
        /// High-level grouping for this role.
        /// </summary>
        public RoleGroupEnum Group { get; set; } = RoleGroupEnum.Other;

        /// <summary>
        /// Developer role classification (used when <see cref="Group"/> = <see cref="RoleGroupEnum.Developer"/>).
        /// </summary>
        public DeveloperRoleEnum DeveloperRole { get; set; } = DeveloperRoleEnum.Other;        

        // -----------------------------
        // Skills
        // -----------------------------

        /// <summary>
        /// Currently selected / focused required skill for UI or editing scenarios.
        /// </summary>
        /// 
        /*
        public Skill? CurrentRequiredSkill { get; set; }

        /// <summary>
        /// Collection of skills required for this role.
        /// </summary>
        public List<Skill> RequiredSkills { get; }

        // -----------------------------
        // Convenience helpers
        // -----------------------------

        /// <summary>
        /// Adds a required skill to the role and sets it as <see cref="CurrentRequiredSkill"/>.
        /// </summary>
        public void AddRequiredSkill(Skill skill)
        {
            if (skill == null) throw new ArgumentNullException(nameof(skill));
            RequiredSkills.Add(skill);
            CurrentRequiredSkill = skill;
        }

        /// <summary>
        /// Removes a required skill from the role.
        /// </summary>
        public bool RemoveRequiredSkill(Skill skill)
        {
            if (skill == null) throw new ArgumentNullException(nameof(skill));
            var removed = RequiredSkills.Remove(skill);
            if (removed && ReferenceEquals(CurrentRequiredSkill, skill))
            {
                CurrentRequiredSkill = RequiredSkills.Count > 0 ? RequiredSkills[^1] : null;
            }
            return removed;
        }
        */
        public override string ToString() =>
            $"{Name} (Group={Group}, DevRole={DeveloperRole})";
    }
}

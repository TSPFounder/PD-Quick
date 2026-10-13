// DWM_Project.cs
// Top-level DWM project container: community profile + mission objectives.
// Part of the OOSEM Mission Layer — ties community context to engineering items.

#nullable enable

using System;
using System.Collections.Generic;

namespace SE_Library
{
    // ─── Enumerations shared across OOSEM classes ─────────────────────────────

    /// <summary>Terrain type for the community world.</summary>
    public enum TerrainType
    {
        Mountainous,
        Plains,
        Coastal,
        Island,
        ForestWoodland,
        RiverValley,
        DesertArid,
        RollingHills
    }

    /// <summary>Built environment type for the community world.</summary>
    public enum EnvironmentType
    {
        Urban,
        Suburban,
        SmallTown,
        SmallIsland,
        Rural
    }

    // ─── CommunityProfile ─────────────────────────────────────────────────────

    /// <summary>
    /// Describes the cooperative community the user founded.
    /// Carries the terrain/environment choices made during the office meeting
    /// and the running fund balance.
    /// </summary>
    public class CommunityProfile
    {
        public CommunityProfile(string communityId, string name, TerrainType terrain, EnvironmentType environment)
        {
            CommunityId = communityId ?? Guid.NewGuid().ToString();
            Name = name ?? throw new ArgumentNullException(nameof(name));
            Terrain = terrain;
            Environment = environment;
            FoundedAt = DateTime.UtcNow;
        }

        public string CommunityId { get; }
        public string Name { get; set; }
        public TerrainType Terrain { get; set; }
        public EnvironmentType Environment { get; set; }
        public double FundBalance { get; private set; }
        public DateTime FoundedAt { get; }

        /// <summary>Deposit funds into the community bank.</summary>
        public void Deposit(double amount)
        {
            if (amount <= 0) throw new ArgumentOutOfRangeException(nameof(amount), "Deposit must be positive.");
            FundBalance += amount;
        }

        /// <summary>Allocate funds to a project. Returns false if insufficient balance.</summary>
        public bool Allocate(double amount)
        {
            if (amount <= 0) throw new ArgumentOutOfRangeException(nameof(amount), "Allocation must be positive.");
            if (amount > FundBalance) return false;
            FundBalance -= amount;
            return true;
        }
    }

    // ─── MissionObjective ─────────────────────────────────────────────────────

    /// <summary>
    /// A high-level objective the community wants to achieve,
    /// expressed as a set of mission scenarios and use cases.
    /// </summary>
    public class MissionObjective
    {
        public MissionObjective(string name, string? description = null)
        {
            ObjectiveId = Guid.NewGuid().ToString();
            Name = name ?? throw new ArgumentNullException(nameof(name));
            Description = description;
        }

        public string ObjectiveId { get; }
        public string Name { get; set; }
        public string? Description { get; set; }

        public List<UseCase> UseCases { get; } = new();
    }

    // ─── DWM_Project ──────────────────────────────────────────────────────────

    /// <summary>
    /// Top-level project record. Created once per community via DWM_ProjectManager.
    /// Owns the community profile and the list of mission objectives that
    /// guide the engineering pipeline.
    /// </summary>
    public class DWM_Project
    {
        public DWM_Project(string projectId, string name, CommunityProfile community)
        {
            ProjectId = projectId ?? Guid.NewGuid().ToString();
            Name = name ?? throw new ArgumentNullException(nameof(name));
            Community = community ?? throw new ArgumentNullException(nameof(community));
            CreatedAt = DateTime.UtcNow;
        }

        public string ProjectId { get; }
        public string Name { get; set; }
        public CommunityProfile Community { get; }
        public DateTime CreatedAt { get; }

        public List<MissionObjective> MissionObjectives { get; } = new();

        /// <summary>Add a new mission objective and return it.</summary>
        public MissionObjective AddObjective(string name, string? description = null)
        {
            var obj = new MissionObjective(name, description);
            MissionObjectives.Add(obj);
            return obj;
        }
    }
}

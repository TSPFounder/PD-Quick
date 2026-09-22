// Actor.cs
// OOSEM Actor layer — base Actor class and specialisations.
// Actors participate in use cases and drive requirements discovery.

#nullable enable

using System;
using System.Collections.Generic;

namespace SE_Library
{
    /// <summary>Kind of actor in the system context.</summary>
    public enum ActorType
    {
        Human,
        System,
        ExternalSystem
    }

    /// <summary>
    /// Abstract base for all OOSEM actors.
    /// An actor is a role played by a human, another system, or an external
    /// entity that interacts with the item under design.
    /// </summary>
    public abstract class Actor
    {
        protected Actor(string name, ActorType type, string? description = null)
        {
            ActorId = Guid.NewGuid().ToString();
            Name = name ?? throw new ArgumentNullException(nameof(name));
            Type = type;
            Description = description;
        }

        public string ActorId { get; }
        public string Name { get; set; }
        public string? Description { get; set; }
        public string? Role { get; set; }
        public ActorType Type { get; }

        /// <summary>Use cases this actor participates in as primary or secondary actor.</summary>
        public List<UseCase> UseCases { get; } = new();
    }

    /// <summary>A human actor — a person who interacts with the designed item.</summary>
    public class HumanActor : Actor
    {
        public HumanActor(string name, string? description = null)
            : base(name, ActorType.Human, description) { }
    }

    /// <summary>A system actor — a subsystem or component within the design boundary.</summary>
    public class SystemActor : Actor
    {
        public SystemActor(string name, string? description = null)
            : base(name, ActorType.System, description) { }
    }

    /// <summary>An external system actor — a system outside the design boundary that interfaces with the item.</summary>
    public class ExternalSystemActor : Actor
    {
        public ExternalSystemActor(string name, string? description = null)
            : base(name, ActorType.ExternalSystem, description) { }
    }
}

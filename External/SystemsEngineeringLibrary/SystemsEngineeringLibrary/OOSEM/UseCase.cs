// UseCase.cs
// OOSEM Use Case layer — UseCase, UseCaseStep, UseCaseRelationship.
// Use cases capture what actors do with the designed item and drive
// requirements derivation.

#nullable enable

using System;
using System.Collections.Generic;

namespace SE_Library
{
    // ─── UseCaseStep ─────────────────────────────────────────────────────────

    /// <summary>A single step in a use case main success scenario or alternative flow.</summary>
    public class UseCaseStep
    {
        public UseCaseStep(int stepNumber, string description, string? actorOrSystem = null)
        {
            StepNumber = stepNumber;
            Description = description ?? throw new ArgumentNullException(nameof(description));
            ActorOrSystem = actorOrSystem;
        }

        public int StepNumber { get; set; }
        public string Description { get; set; }

        /// <summary>Name of the actor or system component performing this step.</summary>
        public string? ActorOrSystem { get; set; }
    }

    // ─── AlternativeFlow ─────────────────────────────────────────────────────

    /// <summary>An alternative or exceptional flow within a use case.</summary>
    public class AlternativeFlow
    {
        public AlternativeFlow(string name, string? description = null)
        {
            Name = name ?? throw new ArgumentNullException(nameof(name));
            Description = description;
        }

        public string Name { get; set; }
        public string? Description { get; set; }
        public List<UseCaseStep> Steps { get; } = new();
    }

    // ─── UseCaseRelationshipType ─────────────────────────────────────────────

    public enum UseCaseRelationshipType { Include, Extend, Generalize }

    // ─── UseCaseRelationship ─────────────────────────────────────────────────

    /// <summary>A structural relationship between two use cases (include, extend, or generalise).</summary>
    public class UseCaseRelationship
    {
        public UseCaseRelationship(UseCaseRelationshipType type, UseCase baseUseCase, UseCase relatedUseCase)
        {
            Type = type;
            BaseUseCase = baseUseCase ?? throw new ArgumentNullException(nameof(baseUseCase));
            RelatedUseCase = relatedUseCase ?? throw new ArgumentNullException(nameof(relatedUseCase));
        }

        public UseCaseRelationshipType Type { get; }
        public UseCase BaseUseCase { get; }
        public UseCase RelatedUseCase { get; }
    }

    // ─── UseCase ─────────────────────────────────────────────────────────────

    /// <summary>
    /// An OOSEM use case.
    /// Captures how a primary actor (and optional secondary actors) interact
    /// with the item under design to achieve a goal.
    /// Requirements are derived from use cases and stored in DerivedRequirements.
    /// </summary>
    public class UseCase
    {
        public UseCase(string name, Actor primaryActor, string? description = null)
        {
            UseCaseId = Guid.NewGuid().ToString();
            Name = name ?? throw new ArgumentNullException(nameof(name));
            PrimaryActor = primaryActor ?? throw new ArgumentNullException(nameof(primaryActor));
            Description = description;
        }

        public string UseCaseId { get; }
        public string Name { get; set; }
        public string? Description { get; set; }
        public Actor PrimaryActor { get; set; }

        public string? Precondition { get; set; }
        public string? Postcondition { get; set; }

        /// <summary>UModel diagram reference (file path + diagram name).</summary>
        public string? UModelDiagramRef { get; set; }

        public List<Actor> SecondaryActors { get; } = new();
        public List<UseCaseStep> MainSuccessScenario { get; } = new();
        public List<AlternativeFlow> AlternativeFlows { get; } = new();

        /// <summary>SE_Requirements derived from this use case.</summary>
        public List<DWM_SE_Requirement> DerivedRequirements { get; } = new();

        /// <summary>
        /// Convenience: add a step to the main success scenario in order.
        /// </summary>
        public UseCaseStep AddStep(string description, string? actorOrSystem = null)
        {
            var step = new UseCaseStep(MainSuccessScenario.Count + 1, description, actorOrSystem);
            MainSuccessScenario.Add(step);
            return step;
        }
    }
}

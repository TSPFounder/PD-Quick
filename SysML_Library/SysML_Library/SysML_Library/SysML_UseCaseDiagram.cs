// SysML_UseCaseDiagram.cs
// Typed use case diagram — holds actors, use cases, and their relationships.
// Corresponds to DiagramTypeEnum.UseCase in SysML_Diagram.

#nullable enable

using System;
using System.Collections.Generic;

namespace SysML
{
    /// <summary>
    /// A SysML Use Case Diagram.
    /// Contains typed lists of actors and use cases, plus association lines
    /// between them. The base SysML_Diagram.Blocks / Lines collections are
    /// also populated for generic rendering.
    /// </summary>
    public class SysML_UseCaseDiagram : SysML_Diagram
    {
        // MATLAB-compatible explicit overloads.

        /// <summary>Create a use case diagram with name only.</summary>
        public SysML_UseCaseDiagram(string name)
        {
            Configure(name, DiagramTypeEnum.UseCase);
        }

        /// <summary>Create a use case diagram with name and item ID — MATLAB-callable overload.</summary>
        public SysML_UseCaseDiagram(string name, string itemId)
        {
            Configure(name, DiagramTypeEnum.UseCase);
            ItemId = string.IsNullOrEmpty(itemId) ? null : itemId;
        }

        /// <summary>DWM item GUID that owns this diagram.</summary>
        public string? ItemId { get; set; }

        public List<SysML_Actor> Actors { get; } = new();
        public List<SysML_UseCase> UseCases { get; } = new();

        // ── Typed add helpers ─────────────────────────────────────────────────

        public SysML_Actor AddActor(string name, bool isExternal = false, string? description = null)
        {
            var actor = new SysML_Actor(name, isExternal ? 1 : 0, description ?? string.Empty);
            Actors.Add(actor);

            // Register as a block in the base diagram for generic renderers
            var block = new SysML_Block(SysML_Block.SysML_BlockTypeEnum.Actor, name, description);
            AddBlock(block);

            return actor;
        }

        public SysML_UseCase AddUseCase(string name, string? description = null)
        {
            var uc = new SysML_UseCase(name, description ?? string.Empty);
            UseCases.Add(uc);
            return uc;
        }

        public void AssociateActorWithUseCase(SysML_Actor actor, SysML_UseCase useCase)
        {
            ArgumentNullException.ThrowIfNull(actor);
            ArgumentNullException.ThrowIfNull(useCase);

            if (!actor.AssociatedUseCases.Contains(useCase))
                actor.AssociatedUseCases.Add(useCase);
        }
    }
}

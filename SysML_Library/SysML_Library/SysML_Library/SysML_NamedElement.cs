using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace SysML
{
    public abstract class SysML_NamedElement
    {
        protected SysML_NamedElement(string name, string? description = null)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                throw new ArgumentException("Name must be provided", nameof(name));
            }

            Id = Guid.NewGuid();
            Name = name.Trim();
            Description = description?.Trim();
        }

        public Guid Id { get; }

        public string Name { get; private set; }

        public string? Description { get; private set; }

        public DateTimeOffset CreatedOn { get; } = DateTimeOffset.UtcNow;

        public DateTimeOffset LastUpdatedOn { get; private set; } = DateTimeOffset.UtcNow;

        public IList<string> Tags { get; } = new List<string>();

        public IDictionary<string, string> Metadata { get; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        public IReadOnlyDictionary<string, string> ReadOnlyMetadata => new ReadOnlyDictionary<string, string>(Metadata);

        public void Rename(string newName)
        {
            if (string.IsNullOrWhiteSpace(newName))
            {
                throw new ArgumentException("Name must be provided", nameof(newName));
            }

            Name = newName.Trim();
            Touch();
        }

        public void UpdateDescription(string? description)
        {
            Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
            Touch();
        }

        public void SetMetadata(string key, string value)
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                throw new ArgumentException("Metadata key must be provided", nameof(key));
            }

            Metadata[key.Trim()] = value;
            Touch();
        }

        public bool RemoveMetadata(string key)
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                return false;
            }

            var removed = Metadata.Remove(key.Trim());
            if (removed)
            {
                Touch();
            }

            return removed;
        }

        public bool AddTag(string tag)
        {
            if (string.IsNullOrWhiteSpace(tag))
            {
                return false;
            }

            var normalized = tag.Trim();
            if (Tags.Any(existing => string.Equals(existing, normalized, StringComparison.OrdinalIgnoreCase)))
            {
                return false;
            }

            Tags.Add(normalized);
            Touch();
            return true;
        }

        public bool RemoveTag(string tag)
        {
            if (string.IsNullOrWhiteSpace(tag))
            {
                return false;
            }

            var removed = Tags.Remove(tag.Trim());
            if (removed)
            {
                Touch();
            }

            return removed;
        }

        public void ReplaceTags(IEnumerable<string> tags)
        {
            Tags.Clear();
            if (tags != null)
            {
                foreach (var tag in tags)
                {
                    if (!string.IsNullOrWhiteSpace(tag))
                    {
                        Tags.Add(tag.Trim());
                    }
                }
            }

            Touch();
        }

        protected void Touch() => LastUpdatedOn = DateTimeOffset.UtcNow;
    }
}
